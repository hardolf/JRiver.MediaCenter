// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.MCReporting.Tests
{

    /// <summary>
    /// Tests of <see cref="PriceJob"/> with a fake site, and of <see cref="ReportService.CreatePriceJob"/>.
    /// </summary>
    [TestClass]
    public class PriceJobTests
    {

        private static readonly DateTime _now = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

        private string _folder;
        private List<PriceJobProgress> _reports;
        private TimeSpan _elapsed; // On the job's clock, since _now


        [TestInitialize]
        public void Initialize()
        {
            _folder = Path.Combine(Path.GetTempPath(), "MCReporting.Tests." + Guid.NewGuid().ToString("N"));
            _reports = new List<PriceJobProgress>();
        }


        [TestCleanup]
        public void Cleanup()
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, true);
        }


        private ReportDatabase Database() => new ReportDatabase(Path.Combine(_folder, "MCReporting.db"));


        private static IReadOnlyList<AlbumRow> Albums(params string[] titles)
            => titles.Select(t => new AlbumRow { Artist = "Artist", Album = t, Media = "LP" }).ToList();


        private PriceJob Job(FakePricer pricer, IReadOnlyList<AlbumRow> albums, ReportDatabase db = null,
            Func<CancellationToken, Task<IReadOnlyList<ExchangeRate>>> rates = null, int? maxAge = null)
        {
            return new PriceJob(pricer, albums, db ?? Database(), rates, maxAge, p =>
            {
                lock (_reports)
                    _reports.Add(p);

                pricer.Reported?.Invoke(p);
            }, () => _now + _elapsed);
        }


        private static AlbumPriceResult Result(AlbumRow album, string issue = null, params decimal[] prices)
        {
            return new AlbumPriceResult
            {
                Match = new PriceMatch
                {
                    Id = PriceMatch.CreateId("Discogs", album.PriceKey),
                    Site = "Discogs",
                    AlbumKey = album.PriceKey,
                    Issue = issue ?? string.Empty,
                    CheckedUtc = _now,
                },
                Quotes = prices.Select(p => new PriceQuote
                {
                    Site = "Discogs",
                    AlbumKey = album.PriceKey,
                    ReleaseId = 1,
                    Condition = "VG+",
                    Value = p,
                    Currency = "EUR",
                    FetchedUtc = _now,
                }).ToList(),
            };
        }


        /// <summary>A site that answers at once, unless told otherwise, and records the albums in the order asked.</summary>
        private sealed class FakePricer : IAlbumPricer
        {

            public FakePricer(string site = "Discogs")
            {
                Site = site;
            }


            public string Site { get; }

            public List<string> Order { get; } = new List<string>();

            public Func<AlbumRow, CancellationToken, Task> OnFetch { get; set; }

            public Func<AlbumRow, AlbumPriceResult> Answer { get; set; } = a => Result(a, null, 10m);

            public Action<PriceJobProgress> Reported { get; set; }


            public async Task<AlbumPriceResult> FetchAsync(AlbumRow album, PriceMatch known, CancellationToken cancellationToken)
            {
                Order.Add(album.Album);

                if (OnFetch != null)
                    await OnFetch(album, cancellationToken);

                var result = Answer(album);

                // The answers are made for Discogs
                result.Match.Site = Site;
                result.Match.Id = PriceMatch.CreateId(Site, album.PriceKey);

                foreach (var quote in result.Quotes)
                    quote.Site = Site;

                return result;
            }

        }


        /// <summary>Gets the closing message below the lines with the times.</summary>
        private static string Summary(PriceJobProgress end) => end.Message.Substring(end.Message.IndexOf("\n\n", StringComparison.Ordinal) + 2);


        [TestMethod]
        public async Task Run_TellsWhenItStartedAndEnded_AboveTheSummary()
        {
            var end = await Job(new FakePricer(), Albums("A")).RunAsync();

            Assert.StartsWith(PriceJob.Times(_now, _now, TimeSpan.Zero) + "\n\nDiscogs: 1 of 1 albums priced", end.Message);
        }


        [TestMethod]
        [DataRow(0, 0, 7, "0:00")]
        [DataRow(1, 38, 5, "1:38")]
        [DataRow(26, 3, 0, "26:03")]
        public void Times_AreInHoursAndMinutes(int hours, int minutes, int seconds, string duration)
        {
            var ended = _now + new TimeSpan(hours, minutes, seconds);
            var lines = PriceJob.Times(_now, ended, TimeSpan.Zero).Split('\n');

            Assert.AreEqual("Started: " + _now.ToLocalTime().ToString("d") + _now.ToLocalTime().ToString(" HH:mm"), lines[0]);
            Assert.AreEqual("Ended: " + ended.ToLocalTime().ToString("d") + ended.ToLocalTime().ToString(" HH:mm"), lines[1]);
            Assert.AreEqual("Pause duration: 0:00", lines[2], "Shown without a pause too");
            Assert.AreEqual("Total duration: " + duration, lines[3]);
        }


        [TestMethod]
        public async Task Run_PricesEveryAlbum_SavesEach_AndReportsProgress()
        {
            var db = Database();
            var pricer = new FakePricer();
            var job = Job(pricer, Albums("A", "B", "C"), db);

            var end = await job.RunAsync();

            Assert.AreEqual(PriceJobState.Finished, end.State);
            Assert.AreEqual("Discogs: 3 of 3 albums priced, 0 not found, 0 without a price.", Summary(end));
            Assert.HasCount(3, db.LoadPriceQuotes());
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 3 }, _reports.Select(r => r.Done).ToList());
            Assert.AreEqual(PriceJobState.Finished, _reports.Last().State);
            Assert.IsFalse(job.IsActive);
        }


        [TestMethod]
        public async Task Run_TakesAlbumsNeverLookedUpFirst_ThenTheOldestChecked()
        {
            var db = Database();
            var albums = Albums("A", "B", "C");

            db.SavePriceResult(WithChecked(Result(albums[0]), new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc)));
            db.SavePriceResult(WithChecked(Result(albums[1]), new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc)));

            var pricer = new FakePricer();

            await Job(pricer, albums, db).RunAsync();

            CollectionAssert.AreEqual(new[] { "C", "B", "A" }, pricer.Order);
        }


        private static AlbumPriceResult WithChecked(AlbumPriceResult result, DateTime checkedUtc)
        {
            result.Match.CheckedUtc = checkedUtc;

            return result;
        }


        [TestMethod]
        public async Task Run_CountsAlbumsNotFound_AndWithoutAPrice()
        {
            var pricer = new FakePricer
            {
                Answer = a => (a.Album == "A") ? Result(a, null, 5m) : (a.Album == "B") ? Result(a, "no match") : Result(a, "no VG+ price suggestion"),
            };

            var end = await Job(pricer, Albums("A", "B", "C")).RunAsync();

            Assert.AreEqual("Discogs: 1 of 3 albums priced, 1 not found, 1 without a price.", Summary(end));
        }


        [TestMethod]
        public async Task Run_CountsMediaTheSiteDoesNotPrice_OnTheirOwn()
        {
            var pricer = new FakePricer
            {
                Answer = a => (a.Album == "A") ? Result(a, null, 5m) : Result(a, PriceMatch.NotPricedPrefix + "media \"Internet\" has no Discogs format"),
            };

            var end = await Job(pricer, Albums("A", "B", "C")).RunAsync();

            Assert.AreEqual("Discogs: 1 of 3 albums priced, 0 not found, 0 without a price, 2 not priced (media without a Discogs format).", Summary(end));
        }


        [TestMethod]
        public async Task Run_CountsExcludedAlbums_OnTheirOwn()
        {
            var pricer = new FakePricer { Answer = a => (a.Album == "A") ? Result(a, null, 5m) : Result(a, PriceMatch.Excluded) };

            var end = await Job(pricer, Albums("A", "B")).RunAsync();

            Assert.AreEqual("Discogs: 1 of 2 albums priced, 0 not found, 0 without a price, 1 excluded.", Summary(end));
        }


        [TestMethod]
        public async Task Run_PricesAlbumsThatDifferInCaseOnly_Once_AndBothGetThePrice()
        {
            var db = Database();
            var pricer = new FakePricer();
            var albums = Albums("Play Gaelic", "Play gaelic", "Other");

            for (var run = 1; run <= 2; run++)
            {
                pricer.Order.Clear();

                var end = await Job(pricer, albums, db).RunAsync();

                Assert.HasCount(2, pricer.Order, "Run " + run);
                Assert.AreEqual("Discogs: 3 of 3 albums priced, 0 not found, 0 without a price.", Summary(end));
            }

            var matches = new Dictionary<string, IReadOnlyDictionary<string, PriceMatch>> { ["Discogs"] = db.LoadPriceMatches("Discogs") };
            var rates = new Dictionary<string, ExchangeRate> { ["EUR"] = new ExchangeRate { Id = "EUR", PerEuro = 1m, RateDate = "2026-12-11" } };
            var prices = PriceReport.Build(albums, matches, db.LoadPriceQuotes(), new HomeCurrency(rates, "EUR", ReportSettings.HomeCurrencyFromIni));

            Assert.IsTrue(prices.All(p => p.IsPriced));
            Assert.AreEqual(prices[0].Home.Min() + prices[2].Home.Min(), PriceReport.Sum(prices).Low, "The value counts it once");
        }


        [TestMethod]
        public async Task Run_PricesASetOfDiscsOnce_AndCountsEveryDisc()
        {
            var db = Database();
            var pricer = new FakePricer();

            var end = await Job(pricer, Albums("Eden (CD 2)", "Eden (CD 1)", "Other"), db).RunAsync();

            CollectionAssert.AreEqual(new[] { "Eden (CD 1)", "Other" }, pricer.Order);
            Assert.AreEqual("Discogs: 3 of 3 albums priced, 0 not found, 0 without a price.", Summary(end));
            CollectionAssert.AreEqual(new[] { 0, 2, 3, 3 }, _reports.Select(r => r.Done).ToList());
            Assert.HasCount(2, db.LoadPriceQuotes());
        }


        [TestMethod]
        public async Task Run_DeletesMatchesAndPricesOfAlbumsThatAreGone()
        {
            var db = Database();
            var gone = new AlbumRow { Artist = "Artist", Album = "Gone", Media = "(none)" };
            var other = Result(gone, null, 2m);

            db.SavePriceResult(Result(gone, null, 1m));
            other.Match.Site = other.Quotes[0].Site = "Elsewhere";
            other.Match.Id = PriceMatch.CreateId("Elsewhere", gone.PriceKey);
            db.SavePriceResult(other);

            await Job(new FakePricer(), Albums("A"), db).RunAsync();

            CollectionAssert.AreEqual(Albums("A").Select(a => a.PriceKey).ToList(), db.LoadPriceMatches("Discogs").Keys.ToList());
            Assert.HasCount(1, db.LoadPriceMatches("Elsewhere"), "Another site's are its own");
            CollectionAssert.AreEquivalent(new[] { "Discogs", "Elsewhere" }, db.LoadPriceQuotes().Select(q => q.Site).ToList());
        }


        [TestMethod]
        public async Task Pause_WaitsAfterTheAlbumInProgress_AndResumeCarriesOn()
        {
            var paused = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var pricer = new FakePricer();
            PriceJob job = null;

            pricer.OnFetch = (a, ct) =>
            {
                if (a.Album == "A")
                    job.Pause();

                return Task.CompletedTask;
            };
            pricer.Reported = p =>
            {
                if (p.State == PriceJobState.Paused)
                    paused.TrySetResult(true);
            };
            job = Job(pricer, Albums("A", "B", "C"));

            var run = job.RunAsync();

            await paused.Task;

            Assert.HasCount(1, pricer.Order, "A is done, B waits");
            Assert.AreEqual(PriceJobState.Paused, job.Progress.State);
            Assert.AreEqual(1, job.Progress.Done);
            Assert.StartsWith("Paused - Discogs 1 / 3", job.Progress.Text);
            Assert.IsTrue(job.IsActive);

            job.Resume();

            var end = await run;

            Assert.AreEqual(PriceJobState.Finished, end.State);
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, pricer.Order);
        }


        [TestMethod]
        [DataRow(false, "Pause duration: 1:20\nTotal duration: 1:35\n\n")]
        [DataRow(true, "Pause duration: 0:40\nTotal duration: 0:45\n\n")]
        public async Task Run_AddsUpThePauses_AndCountsThemInTheTotal(bool stop, string times)
        {
            var pricer = new FakePricer();
            PriceJob job = null;

            pricer.OnFetch = (a, ct) =>
            {
                _elapsed += TimeSpan.FromMinutes(5);

                if (a.Album != "C")
                    job.Pause();

                return Task.CompletedTask;
            };
            pricer.Reported = p =>
            {
                if (p.State != PriceJobState.Paused)
                    return;

                _elapsed += TimeSpan.FromMinutes(40);

                if (stop)
                    job.Stop();
                else
                    job.Resume();
            };
            job = Job(pricer, Albums("A", "B", "C"));

            var end = await job.RunAsync();

            Assert.AreEqual(stop ? PriceJobState.Stopped : PriceJobState.Finished, end.State);
            Assert.Contains(times, end.Message);
        }


        [TestMethod]
        public async Task Stop_WhilePaused_EndsTheJob_AsStopped()
        {
            var paused = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var pricer = new FakePricer();
            PriceJob job = null;

            pricer.OnFetch = (a, ct) =>
            {
                job.Pause();
                return Task.CompletedTask;
            };
            pricer.Reported = p =>
            {
                if (p.State == PriceJobState.Paused)
                    paused.TrySetResult(true);
            };
            job = Job(pricer, Albums("A", "B"));

            var run = job.RunAsync();

            await paused.Task;
            job.Stop();

            var end = await run;

            Assert.AreEqual(PriceJobState.Stopped, end.State);
            Assert.Contains("1 of 2 albums priced", end.Message);
            Assert.Contains("the next Get Prices continues", end.Message);
            Assert.HasCount(1, pricer.Order);
        }


        [TestMethod]
        public async Task Stop_DuringAFetch_LeavesThatAlbumAsItWas()
        {
            var db = Database();
            var pricer = new FakePricer();
            PriceJob job = null;

            pricer.OnFetch = async (a, ct) =>
            {
                if (a.Album == "B")
                {
                    job.Stop();
                    await Task.Delay(Timeout.Infinite, ct);
                }
            };
            job = Job(pricer, Albums("A", "B", "C"), db);

            var end = await job.RunAsync();

            Assert.AreEqual(PriceJobState.Stopped, end.State);
            Assert.AreEqual(1, end.Done);
            Assert.HasCount(1, db.LoadPriceQuotes());
        }


        [TestMethod]
        public async Task Run_EndsAsFailed_WhenTheSiteRefuses()
        {
            var pricer = new FakePricer
            {
                OnFetch = (a, ct) => throw new InvalidOperationException("Discogs answered HTTP 401: You must authenticate."),
            };

            var end = await Job(pricer, Albums("A", "B")).RunAsync();

            Assert.AreEqual(PriceJobState.Failed, end.State);
            Assert.AreEqual("Discogs: Discogs answered HTTP 401: You must authenticate.", Summary(end));
            Assert.HasCount(1, pricer.Order);
        }


        [TestMethod]
        public async Task Run_SavesTheExchangeRates()
        {
            var db = Database();
            IReadOnlyList<ExchangeRate> rates = new[] { new ExchangeRate { Id = "DKK", PerEuro = 7.4751m, RateDate = "2026-12-11" } };

            await Job(new FakePricer(), Albums("A"), db, ct => Task.FromResult(rates)).RunAsync();

            Assert.AreEqual(7.4751m, db.LoadExchangeRates()["DKK"].PerEuro);
        }


        [TestMethod]
        public async Task Run_KeepsTheOldRates_AndSaysSo_WhenNewOnesCannotBeFetched()
        {
            var db = Database();

            db.SaveExchangeRates(new[] { new ExchangeRate { Id = "DKK", PerEuro = 7.46m, RateDate = "2026-12-10" } });

            var end = await Job(new FakePricer(), Albums("A"), db, ct => throw new InvalidOperationException("The European Central Bank answered HTTP 503 for the exchange rates.")).RunAsync();

            Assert.AreEqual(PriceJobState.Finished, end.State);
            Assert.Contains("Exchange rates not updated: The European Central Bank answered HTTP 503", end.Message);
            Assert.AreEqual(7.46m, db.LoadExchangeRates()["DKK"].PerEuro);
        }


        [TestMethod]
        public async Task Run_DeletesPricesOlderThanPriceMaxAgeHours()
        {
            var db = Database();
            var old = Result(new AlbumRow { Artist = "X", Album = "Old", Media = "LP" }, null, 1m);

            old.Quotes[0].FetchedUtc = _now.AddHours(-7);
            db.SavePriceResult(old);

            await Job(new FakePricer(), Albums("A"), db, maxAge: 6).RunAsync();

            CollectionAssert.AreEqual(new[] { "A" }, db.LoadPriceQuotes().Select(q => q.AlbumKey.Split(AlbumRow.KeySeparator)[1]).ToList());
        }


        [TestMethod]
        public void Progress_ShowsSiteCountsAndWholePercent()
        {
            var culture = CultureInfo.CurrentCulture;

            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("da-DK");

                var progress = new PriceJobProgress { State = PriceJobState.Running, Site = "Discogs", Done = 312, Total = 1850 };

                Assert.AreEqual("Discogs 312 / 1.850 (16 %)", progress.Text);
                Assert.AreEqual(312.0 / 1850, progress.Fraction);

                progress.State = PriceJobState.Paused;

                Assert.AreEqual("Paused - Discogs 312 / 1.850 (16 %)", progress.Text);
                Assert.AreEqual(0, new PriceJobProgress { Site = "Discogs" }.Fraction);
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        }


        // Several sites

        private PriceJob Job(IReadOnlyList<FakePricer> pricers, IReadOnlyList<AlbumRow> albums, ReportDatabase db = null, Action<PriceJobProgress> reported = null)
        {
            return new PriceJob(pricers, albums, db ?? Database(), null, null, p =>
            {
                lock (_reports)
                    _reports.Add(p);

                reported?.Invoke(p);
            }, () => _now + _elapsed);
        }


        [TestMethod]
        public async Task Run_RunsTheSitesAtTheSameTime_ASlowSiteDoesNotHoldBackTheOthers()
        {
            var db = Database();
            var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var fastDone = new TaskCompletionSource<PriceJobProgress>(TaskCreationOptions.RunContinuationsAsynchronously);
            var slow = new FakePricer("Slow") { OnFetch = (a, ct) => release.Task };
            var fast = new FakePricer("Fast");
            var job = Job(new[] { slow, fast }, Albums("A", "B", "C"), db, p =>
            {
                if (p.Sites.Single(s => s.Site == "Fast").State == PriceJobState.Finished)
                    fastDone.TrySetResult(p);
            });

            var run = job.RunAsync();
            var progress = await fastDone.Task;

            CollectionAssert.AreEqual(new[] { "A" }, slow.Order, "Slow waits at its first album");
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, fast.Order);
            Assert.AreEqual(PriceJobState.Running, progress.State);
            Assert.AreEqual(0.5, progress.Fraction, "Fast done of two sites is half the job");
            Assert.StartsWith(PriceJobProgress.AllSites + " 3 / 6 (50 %)", progress.Text);
            Assert.AreEqual("Fast 3 / 3 (100 %) - done", progress.Sites[1].Text);

            release.TrySetResult(true);

            var end = await run;

            Assert.AreEqual(PriceJobState.Finished, end.State);
            Assert.AreEqual("Slow: 3 of 3 albums priced, 0 not found, 0 without a price.\n"
                + "Fast: 3 of 3 albums priced, 0 not found, 0 without a price.", Summary(end), "A line per site, in their order");
            Assert.HasCount(3, db.LoadPriceMatches("Slow"));
            Assert.HasCount(3, db.LoadPriceMatches("Fast"));
            Assert.HasCount(6, db.LoadPriceQuotes());
        }


        [TestMethod]
        public async Task Run_TheOtherSitesGoOn_WhenOneFails_AndTheJobEndsAsFailed()
        {
            var failing = new FakePricer("Failing") { OnFetch = (a, ct) => throw new InvalidOperationException("Failing answered HTTP 401.") };
            var good = new FakePricer("Good");

            var end = await Job(new[] { failing, good }, Albums("A", "B")).RunAsync();

            Assert.AreEqual(PriceJobState.Failed, end.State);
            Assert.AreEqual("Failing: Failing answered HTTP 401.\nGood: 2 of 2 albums priced, 0 not found, 0 without a price.", Summary(end));
            CollectionAssert.AreEqual(new[] { "A", "B" }, good.Order);
            Assert.AreEqual(PriceJobState.Failed, end.Sites[0].State);
            Assert.AreEqual(PriceJobState.Finished, end.Sites[1].State);
        }


        [TestMethod]
        public async Task Pause_WaitsUntilEverySiteWaits_AndResumeCarriesThemAllOn()
        {
            var paused = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var first = new FakePricer("First");
            var second = new FakePricer("Second");
            var pausedReports = 0;
            PriceJob job = null;

            first.OnFetch = (a, ct) =>
            {
                if (a.Album == "A")
                    job.Pause();

                return Task.CompletedTask;
            };
            job = Job(new[] { first, second }, Albums("A", "B"), null, p =>
            {
                if (p.State == PriceJobState.Paused)
                {
                    Interlocked.Increment(ref pausedReports);
                    paused.TrySetResult(true);
                }
            });

            var run = job.RunAsync();

            await paused.Task;

            Assert.HasCount(1, first.Order, "First did A, then waits");
            Assert.IsEmpty(second.Order, "Second waits before its first album");
            Assert.AreEqual(PriceJobState.Paused, job.Progress.State);
            Assert.AreEqual(1, pausedReports, "Paused once, not once per site");

            job.Resume();

            var end = await run;

            Assert.AreEqual(PriceJobState.Finished, end.State);
            CollectionAssert.AreEqual(new[] { "A", "B" }, first.Order);
            CollectionAssert.AreEqual(new[] { "A", "B" }, second.Order);
        }


        [TestMethod]
        public async Task Stop_StopsEverySite()
        {
            var db = Database();
            var first = new FakePricer("First");
            var second = new FakePricer("Second") { OnFetch = (a, ct) => Task.Delay(Timeout.Infinite, ct) };
            PriceJob job = null;

            first.OnFetch = async (a, ct) =>
            {
                if (a.Album == "B")
                {
                    job.Stop();
                    await Task.Delay(Timeout.Infinite, ct);
                }
            };
            job = Job(new[] { first, second }, Albums("A", "B", "C"), db);

            var end = await job.RunAsync();

            Assert.AreEqual(PriceJobState.Stopped, end.State);
            Assert.IsTrue(end.Sites.All(s => s.State == PriceJobState.Stopped));
            Assert.EndsWith("\nStopped; the next Get Prices continues.", end.Message);
            Assert.AreEqual(1, end.Done, "First did A; Second never got an answer");
            Assert.HasCount(1, db.LoadPriceQuotes());
        }


        [TestMethod]
        public void Dialog_ShowsALinePerSite_OnlyWhenThereAreSeveral()
        {
            var nl = Environment.NewLine;
            var one = new PriceJobProgress
            {
                State = PriceJobState.Running, Site = "Discogs", Done = 1, Total = 4,
                Sites = new[] { new SitePriceProgress { Site = "Discogs", State = PriceJobState.Running, Done = 1, Total = 4 } },
            };
            var two = new PriceJobProgress
            {
                State = PriceJobState.Paused, Site = PriceJobProgress.AllSites, Done = 5, Total = 8,
                Sites = new[]
                {
                    new SitePriceProgress { Site = "Discogs", State = PriceJobState.Running, Done = 1, Total = 4 },
                    new SitePriceProgress { Site = "Tradera", State = PriceJobState.Finished, Done = 4, Total = 4 },
                },
            };

            Assert.AreEqual("Getting prices: Discogs 1 / 4 (25 %)." + nl + nl
                + "Pause after the album in progress, or stop? What is fetched is kept, and the next Get Prices continues.", PriceJobDialog.Message(one));
            Assert.AreEqual("Getting prices is paused at All 5 / 8 (62 %):" + nl + "Discogs 1 / 4 (25 %)" + nl + "Tradera 4 / 4 (100 %) - done" + nl + nl
                + "Resume, or stop? What is fetched is kept, and the next Get Prices continues.", PriceJobDialog.Message(two));
        }


        [TestMethod]
        public void Constructor_RefusesNoSites_AndASiteTwice()
        {
            Assert.ThrowsExactly<ArgumentException>(() => Job(Array.Empty<FakePricer>(), Albums("A")));
            Assert.ThrowsExactly<ArgumentException>(() => Job(new[] { new FakePricer(), new FakePricer() }, Albums("A")));
        }


        // ReportService.CreatePriceJob

        private ReportService Service(string ini)
        {
            var service = new ReportService(new ReportFiles(_folder), _ => new FakeMcReadService());

            Directory.CreateDirectory(_folder);
            File.WriteAllText(service.IniPath, SettingsTests.CompleteIni + ini);

            return service;
        }


        [TestMethod]
        public void CreatePriceJob_NeedsADiscogsToken()
        {
            var ex = Assert.ThrowsExactly<InvalidOperationException>(() => Service(string.Empty).CreatePriceJob(p => { }));

            Assert.Contains("[Discogs] Token", ex.Message);
        }


        [TestMethod]
        public void CreatePriceJob_RefusesBadPriceSettings()
        {
            var ex = Assert.ThrowsExactly<InvalidOperationException>(() => Service("[Discogs]\nToken=t\nCallsPerMinute=99\n").CreatePriceJob(p => { }));

            Assert.Contains("[Discogs] CallsPerMinute", ex.Message);
        }


        [TestMethod]
        public void CreatePriceJob_NeedsAlbums()
        {
            var ex = Assert.ThrowsExactly<InvalidOperationException>(() => Service("[Discogs]\nToken=t\n").CreatePriceJob(p => { }));

            Assert.Contains("Refresh Data first", ex.Message);
        }


        [TestMethod]
        public void CreatePriceJob_CoversEveryAlbum()
        {
            var service = Service("[Discogs]\nToken=t\n");

            Database().ReplaceTracks(new[]
            {
                new TrackInfo { Id = 1, AlbumArtist = "A", Album = "X", Media = "LP" },
                new TrackInfo { Id = 2, AlbumArtist = "B", Album = "Y", Media = "CD" },
            }, _now, OptionalColumns.All, string.Empty);

            var (job, resources) = service.CreatePriceJob(p => { });

            using (resources)
            {
                Assert.AreEqual(2, job.Progress.Total);
                Assert.AreEqual(PriceJobState.NotStarted, job.Progress.State);
                Assert.IsTrue(job.IsActive);
            }
        }

    }

}
