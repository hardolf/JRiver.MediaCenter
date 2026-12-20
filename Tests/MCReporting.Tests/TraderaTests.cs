// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.MCReporting.Tests
{

    /// <summary>
    /// Tests of Tradera: <see cref="TraderaClient"/>, <see cref="TraderaPriceFetcher"/>, its settings, and how its
    /// prices are shown, with a fake HTTP handler.
    /// </summary>
    [TestClass]
    public class TraderaTests
    {

        private const string _required = "[McWs]\nAccessKey=a\nUrl=u\nUsername=n\nPassword=p\n";

        private static readonly DateTime _now = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

        private static readonly CultureInfo _danish = CultureInfo.GetCultureInfo("da-DK");


        private static ReportSettings Settings(string ini = "")
            => ReportSettings.FromIni(IniFile.Parse(_required + ini), out _, "DKK");


        private static ReportSettings WithTradera(string ini = "")
            => Settings("[Tradera]\nAppId=1234\nAppKey=aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee\n" + ini);


        private static RateLimiter NoWait() => new RateLimiter(1000, null, (t, c) => Task.CompletedTask);


        private static TraderaPriceFetcher Fetcher(FakeHttpHandler handler, ReportSettings settings = null, bool useMedia = true)
        {
            settings = settings ?? WithTradera();

            return new TraderaPriceFetcher(new TraderaClient(settings.TraderaAppId, settings.TraderaAppKey, NoWait(), handler), settings, useMedia, () => _now);
        }


        private static string Sold(params (decimal Price, string Condition)[] items)
        {
            var list = items.Select((s, i) => string.Format(CultureInfo.InvariantCulture,
                "{{\"itemId\":{0},\"url\":\"https://www.tradera.com/item/{0}\",\"title\":\"Abba Arrival LP\",\"categoryId\":2108,\"soldPrice\":{1},\"currency\":\"SEK\",\"itemType\":\"Auction\",\"bidCount\":2{2}}}",
                700000 + i, s.Price, (s.Condition is null) ? string.Empty : ",\"condition\":\"" + s.Condition + "\""));

            return "{\"items\":[" + string.Join(",", list) + "]}";
        }


        private static AlbumRow Album(string artist = "ABBA", string title = "Arrival", string media = "LP")
            => new AlbumRow { Artist = artist, Album = title, Media = media };


        // Settings

        [TestMethod]
        public void Settings_TraderaIsSkipped_WithoutKeys_AndHasCategoriesByDefault()
        {
            var settings = Settings();

            Assert.IsFalse(settings.HasTradera);
            Assert.AreEqual(25, settings.TraderaCallsPerMinute);
            Assert.IsFalse(settings.TraderaSearchFewerWords, "Off by default");
            Assert.AreEqual(2108, settings.TraderaCategories["lp"]);
            Assert.AreEqual(2101, settings.TraderaCategories["CD"]);
            Assert.AreEqual(2102, settings.TraderaCategories["MC"]);
            Assert.IsEmpty(settings.PriceSettingErrors);
        }


        [TestMethod]
        public void Settings_ReadTheKeys_AndTheCategories()
        {
            var settings = WithTradera("CallsPerMinute=30\nCategories=Plade:2108, CD:-, Kassette:2102\n");

            Assert.IsTrue(settings.HasTradera);
            Assert.AreEqual(1234, settings.TraderaAppId);
            Assert.AreEqual(30, settings.TraderaCallsPerMinute);
            Assert.AreEqual(2108, settings.TraderaCategories["Plade"]);
            Assert.IsFalse(settings.TraderaCategories.ContainsKey("CD"), "- leaves a default out");
            Assert.AreEqual(2102, settings.TraderaCategories["Kassette"]);
            Assert.IsEmpty(settings.PriceSettingErrors);
        }


        [TestMethod]
        [DataRow("[Tradera]\nAppId=abc\nAppKey=k\n", "[Tradera] AppId")]
        [DataRow("[Tradera]\nAppId=1234\n", "[Tradera] AppId and AppKey are needed both")]
        [DataRow("[Tradera]\nCallsPerMinute=31\n", "[Tradera] CallsPerMinute")]
        [DataRow("[Tradera]\nCategories=Plade\n", "[Tradera] Categories")]
        public void Settings_ReportBadTraderaKeys(string ini, string error)
        {
            var settings = Settings(ini);

            Assert.IsFalse(settings.HasTradera);
            Assert.IsTrue(settings.PriceSettingErrors.Any(e => e.StartsWith(error, StringComparison.Ordinal)), string.Join(" | ", settings.PriceSettingErrors));
        }


        [TestMethod]
        public void Settings_TheTemplateHasEmptyTraderaKeys()
        {
            var settings = ReportSettings.FromIni(IniFile.Parse(ReportFiles.ReadTemplate()), out _);

            Assert.IsFalse(settings.HasTradera);
            Assert.AreEqual(ReportSettings.DefaultTraderaCallsPerMinute, settings.TraderaCallsPerMinute);
            Assert.IsEmpty(settings.PriceSettingErrors);
        }


        // The search

        [TestMethod]
        [DataRow("ABBA", "Arrival", "ABBA Arrival")]
        [DataRow("The Beatles", "Abbey Road (Remastered)", "Beatles Abbey Road")]
        [DataRow("AC/DC", "Back In Black [Deluxe]", "AC DC Back Black")]
        [DataRow("The Beatles", "Sgt. Pepper's Lonely Hearts Club Band", "Beatles Sgt Pepper Lonely Hearts Club Band")]
        [DataRow("Joan Baez", "Diamonds & Rust", "Joan Baez Diamonds Rust")]
        [DataRow("Glen Campbell", "Glen Campbell\u2019s Greatest Hits", "Glen Campbell Glen Campbell Greatest Hits")]
        [DataRow(null, "This Is Rock 'n' Roll", "This Rock Roll")]
        [DataRow(null, "The The", "The The")]
        [DataRow(null, "Absolute Country 2", "Absolute Country 2")]
        [DataRow("Sigur Rós", "( )", "Sigur Rós")]
        public void Query_IsTheWordsOfArtistAndTitle(string artist, string title, string query)
        {
            Assert.AreEqual(query, TraderaPriceFetcher.Query(artist, title));
        }


        [TestMethod]
        public void Query_IsCutBetweenWords_AtTraderasLongest()
        {
            var query = TraderaPriceFetcher.Query("Artist", string.Join(" ", Enumerable.Repeat("Word", 40)));

            Assert.IsTrue(query.Length <= 100, query);
            Assert.EndsWith("Word", query);
        }


        [TestMethod]
        [DataRow("ABBA", "Arrival", "")]
        [DataRow("ABBA", "The Visitors Deluxe", "")]
        [DataRow("Pink Floyd", "The Dark Side Of The Moon", "Pink Floyd Dark Side")]
        [DataRow("Bruce Springsteen", "Live 1975-85", "Bruce Springsteen Live")]
        [DataRow(null, "Absolute Music 12 Volume Two", "Absolute Music")]
        public void ShortQuery_IsTheArtistAndTwoWordsOfTheTitle_AfterALongSearch(string artist, string title, string query)
        {
            Assert.AreEqual(query, TraderaPriceFetcher.ShortQuery(artist, title));
        }


        [TestMethod]
        public void Spread_IsTheQuartiles_FromFourPrices_ElseLowestAndHighest()
        {
            Assert.AreEqual((100m, 100m, 100m), TraderaPriceFetcher.Spread(new[] { 100m }));
            Assert.AreEqual((100m, 150m, 300m), TraderaPriceFetcher.Spread(new[] { 300m, 100m, 150m }));
            Assert.AreEqual((150m, 200m, 450m), TraderaPriceFetcher.Spread(new[] { 100m, 200m, 150m, 1000m, 450m }), "One sealed first pressing does not stretch the span");
        }


        // The fetcher

        [TestMethod]
        public async Task Fetch_PricesUsedCopies_InTheMediasCategory_WithTheKeysInHeadersOnly()
        {
            var handler = new FakeHttpHandler().On("pricing/sold-items", Sold((100m, "Used"), (200m, "Used"), (150m, null), (1000m, "New")));

            var result = await Fetcher(handler).FetchAsync(Album(), null, CancellationToken.None);

            var request = handler.Requests.Single();
            var url = Uri.UnescapeDataString(request.RequestUri.PathAndQuery);

            Assert.Contains("query=ABBA Arrival", url);
            Assert.Contains("categoryId=2108", url);
            Assert.Contains("soldFrom=" + _now.AddDays(-120).AddMinutes(5).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) + "+00:00", url,
                "A time, as a date alone is midnight, more than 120 days ago");
            Assert.DoesNotContain("aaaaaaaa", request.RequestUri.ToString(), "The key never goes in the address");
            Assert.AreEqual("1234", request.Headers.GetValues("X-App-Id").Single());
            Assert.AreEqual("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", request.Headers.GetValues("X-App-Key").Single());

            Assert.AreEqual(string.Empty, result.Match.Issue);
            Assert.AreEqual(3, result.Match.SoldCount, "The new copy is left out");
            CollectionAssert.AreEqual(new[] { 100m, 150m, 200m }, result.Quotes.Select(q => q.Value).ToList());
            Assert.IsTrue(result.Quotes.All(q => (q.Currency == "SEK") && (q.Site == "Tradera") && (q.Condition == "Used")));
            Assert.AreEqual("https://www.tradera.com/search?q=ABBA%20Arrival", result.Match.Url);
        }


        [TestMethod]
        public async Task Fetch_TakesNewCopies_OnlyWhenNothingElseSold_AndSaysSo()
        {
            var handler = new FakeHttpHandler().On("pricing/sold-items", Sold((400m, "New")));

            var result = await Fetcher(handler).FetchAsync(Album(), null, CancellationToken.None);

            Assert.AreEqual(400m, result.Quotes[1].Value);
            Assert.AreEqual("New", result.Quotes[0].Condition);
            Assert.AreEqual("new items only", result.Match.Note);
        }


        [TestMethod]
        public async Task Fetch_SearchesWithFewerWords_WhenALongSearchFindsNothing_AndNotesIt()
        {
            var handler = new FakeHttpHandler()
                .On("query=Pink Floyd Dark Side Moon&", "{\"items\":[]}")
                .On("query=Pink Floyd Dark Side&", Sold((250m, "Used")));

            var result = await Fetcher(handler, WithTradera("SearchFewerWords=1\n")).FetchAsync(Album("Pink Floyd", "The Dark Side Of The Moon"), null, CancellationToken.None);

            Assert.HasCount(2, handler.Requests);
            Assert.AreEqual(250m, result.Quotes[1].Value);
            Assert.AreEqual(TraderaPriceFetcher.FewerWords, result.Match.Note);
            Assert.AreEqual("Pink Floyd Dark Side", result.Match.Selection);
            Assert.AreEqual("https://www.tradera.com/search?q=Pink%20Floyd%20Dark%20Side", result.Match.Url);
        }


        [TestMethod]
        public async Task Fetch_SearchesOnce_WithoutSearchFewerWords()
        {
            var handler = new FakeHttpHandler().On("pricing/sold-items", "{\"items\":[]}");

            var result = await Fetcher(handler).FetchAsync(Album("Pink Floyd", "The Dark Side Of The Moon"), null, CancellationToken.None);

            Assert.HasCount(1, handler.Requests);
            Assert.AreEqual("no match", result.Match.Issue);
        }


        [TestMethod]
        public async Task Fetch_TakesNoShortSearch_ThatFindsTooManySales()
        {
            var many = Sold(Enumerable.Range(1, TraderaPriceFetcher.ShortQueryMaxSold + 1).Select(_ => (100m, "Used")).ToArray());
            var handler = new FakeHttpHandler()
                .On("query=Pink Floyd Dark Side Moon&", "{\"items\":[]}")
                .On("query=Pink Floyd Dark Side&", many);

            var result = await Fetcher(handler, WithTradera("SearchFewerWords=1\n")).FetchAsync(Album("Pink Floyd", "The Dark Side Of The Moon"), null, CancellationToken.None);

            Assert.HasCount(2, handler.Requests);
            Assert.AreEqual("no match", result.Match.Issue);
            Assert.AreEqual("Pink Floyd Dark Side Moon", result.Match.Selection, "The search that was meant");
        }


        [TestMethod]
        public async Task Fetch_NoSale_IsNoMatch()
        {
            var handler = new FakeHttpHandler().On("pricing/sold-items", "{\"items\":[]}");

            var result = await Fetcher(handler).FetchAsync(Album(), null, CancellationToken.None);

            Assert.AreEqual("no match", result.Match.Issue);
            Assert.IsEmpty(result.Quotes);
        }


        [TestMethod]
        public async Task Fetch_AMediaWithoutCategory_IsNotPriced_WithoutACall()
        {
            var handler = new FakeHttpHandler();

            var result = await Fetcher(handler).FetchAsync(Album(media: "Internet"), null, CancellationToken.None);

            Assert.IsTrue(PriceMatch.IsNotPriced(result.Match.Issue));
            Assert.Contains("has no Tradera category", result.Match.Issue);
            Assert.IsEmpty(handler.Requests);
        }


        [TestMethod]
        public async Task Fetch_WithoutAMediaColumn_SearchesAllOfMusik()
        {
            var handler = new FakeHttpHandler().On("pricing/sold-items", Sold((100m, "Used")));

            await Fetcher(handler, useMedia: false).FetchAsync(Album(media: null), null, CancellationToken.None);

            Assert.Contains("categoryId=21&", Uri.UnescapeDataString(handler.Requests.Single().RequestUri.PathAndQuery));
        }


        [TestMethod]
        public async Task Fetch_ReadsEveryPage()
        {
            var handler = new FakeHttpHandler()
                .On("cursor=next", Sold((300m, "Used")))
                .On("pricing/sold-items", Sold((100m, "Used")).Replace("]}", "],\"nextCursor\":\"next\"}"));

            var result = await Fetcher(handler).FetchAsync(Album(), null, CancellationToken.None);

            Assert.HasCount(2, handler.Requests);
            Assert.AreEqual(2, result.Match.SoldCount);
        }


        [TestMethod]
        public async Task Fetch_TellsTraderasOwnReason_WhenItRefusesTheSearch()
        {
            var handler = new FakeHttpHandler().On("pricing/sold-items",
                "{\"error\":{\"code\":\"PeriodValidationError\",\"message\":\"soldFrom must be before soldTo and before now.\"}}", HttpStatusCode.BadRequest);

            var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Fetcher(handler).FetchAsync(Album(), null, CancellationToken.None));

            Assert.AreEqual("Tradera answered HTTP 400: soldFrom must be before soldTo and before now.", ex.Message);
        }


        [TestMethod]
        public async Task Fetch_ThrowsSiteLimit_WhenTraderaKeepsRefusingForTooManyCalls()
        {
            var handler = new FakeHttpHandler().On("pricing/sold-items", "{}", (HttpStatusCode)429);

            var ex = await Assert.ThrowsExactlyAsync<SiteLimitException>(() => Fetcher(handler).FetchAsync(Album(), null, CancellationToken.None));

            Assert.HasCount(TraderaClient.MaxAttempts, handler.Requests, "Retried, as it may be the limit per minute");
            Assert.Contains("the next Get Prices continues", ex.Message);
        }


        [TestMethod]
        public async Task Fetch_TellsWhichKeysToCheck_WhenRefused()
        {
            var handler = new FakeHttpHandler().On("pricing/sold-items", "{\"title\":\"Unauthorized\"}", HttpStatusCode.Unauthorized);

            var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Fetcher(handler).FetchAsync(Album(), null, CancellationToken.None));

            Assert.AreEqual("Tradera answered HTTP 401: Unauthorized. Check [Tradera] AppId and AppKey in MCReporting.ini.", ex.Message);
        }


        // The job

        [TestMethod]
        public async Task Job_ASiteAtItsLimit_StopsAlone_AndTheJobFinishes()
        {
            var folder = Path.Combine(Path.GetTempPath(), "MCReporting.Tests." + Guid.NewGuid().ToString("N"));

            try
            {
                var db = new ReportDatabase(Path.Combine(folder, "MCReporting.db"));
                var limited = new LimitedPricer();
                var albums = new[] { Album(title: "A"), Album(title: "B"), Album(title: "C") };

                var end = await new PriceJob(new IAlbumPricer[] { limited }, albums, db, null, null, p => { }, () => _now).RunAsync();

                Assert.AreEqual(PriceJobState.Finished, end.State);
                Assert.AreEqual(PriceJobState.Stopped, end.Sites[0].State);
                Assert.EndsWith("Tradera: 1 of 3 albums priced, 0 not found, 0 without a price. Limit reached; the next Get Prices continues.", end.Message);
            }
            finally
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }


        /// <summary>A site that prices one album and then is at its limit.</summary>
        private sealed class LimitedPricer : IAlbumPricer
        {

            private int _calls;


            public string Site => TraderaPriceFetcher.Site;


            public Task<AlbumPriceResult> FetchAsync(AlbumRow album, PriceMatch known, CancellationToken cancellationToken)
            {
                if (_calls++ > 0)
                    throw new SiteLimitException("Limit reached; the next Get Prices continues.");

                return Task.FromResult(new AlbumPriceResult
                {
                    Match = new PriceMatch { Id = PriceMatch.CreateId(Site, album.PriceKey), Site = Site, AlbumKey = album.PriceKey, Issue = string.Empty, CheckedUtc = _now },
                    Quotes = new[] { new PriceQuote { Site = Site, AlbumKey = album.PriceKey, ReleaseId = 1, Value = 100m, Currency = "SEK", FetchedUtc = _now } },
                });
            }

        }


        // How the prices are shown

        private static readonly HomeCurrency _home = new HomeCurrency(new Dictionary<string, ExchangeRate>(StringComparer.OrdinalIgnoreCase)
        {
            ["EUR"] = new ExchangeRate { Id = "EUR", PerEuro = 1m, RateDate = "2026-12-18" },
            ["DKK"] = new ExchangeRate { Id = "DKK", PerEuro = 7.5m, RateDate = "2026-12-18" },
            ["SEK"] = new ExchangeRate { Id = "SEK", PerEuro = 11m, RateDate = "2026-12-18" },
        }, "DKK", ReportSettings.HomeCurrencyFromIni);


        private static IReadOnlyList<AlbumPrices> TwoSites()
        {
            var a = Album(title: "A");
            var b = Album(title: "B");
            var c = Album(title: "C");
            PriceMatch Match(string site, AlbumRow album, int? sold = null)
                => new PriceMatch
                {
                    Id = PriceMatch.CreateId(site, album.PriceKey), Site = site, AlbumKey = album.PriceKey, Url = "u", Issue = string.Empty, CheckedUtc = _now,
                    SoldCount = sold,
                    ReleaseIds = (site == "Tradera") ? new List<int> { 1, 2, 3 } : new List<int> { 1 },
                    ReleaseLabels = (site == "Tradera") ? TraderaPriceFetcher.Labels.ToList() : new List<string> { "US 1976" },
                };
            PriceQuote Quote(string site, AlbumRow album, int id, decimal value, string currency)
                => new PriceQuote { Site = site, AlbumKey = album.PriceKey, ReleaseId = id, Condition = "VG+", Value = value, Currency = currency, FetchedUtc = _now };

            var matches = new Dictionary<string, IReadOnlyDictionary<string, PriceMatch>>
            {
                ["Discogs"] = new[] { Match("Discogs", a), Match("Discogs", b) }.ToDictionary(m => m.AlbumKey),
                ["Tradera"] = new[] { Match("Tradera", a, 5) }.ToDictionary(m => m.AlbumKey),
            };
            var quotes = new[]
            {
                Quote("Discogs", a, 1, 10m, "EUR"),
                Quote("Discogs", b, 1, 20m, "EUR"),
                Quote("Tradera", a, 1, 110m, "SEK"),
                Quote("Tradera", a, 2, 165m, "SEK"),
                Quote("Tradera", a, 3, 220m, "SEK"),
            };

            return PriceReport.Build(new[] { a, b, c }, matches, quotes, _home);
        }


        [TestMethod]
        public void ValueLine_WithSeveralSites_LeavesTheSitesToTheirHeadingNotes()
        {
            Assert.AreEqual("Collection value: 225 - 300 DKK (2 of 3 albums priced; exchange rates of 18-12-2026)",
                PriceReport.ValueLine(TwoSites().ToList(), DiscogsCondition.VeryGoodPlus, _home, _danish));
        }


        [TestMethod]
        public void SiteNote_TellsWhatEachSitePriced()
        {
            var albums = TwoSites().ToList();

            Assert.AreEqual("Discogs: 2 of 3 albums priced. Price suggestions for VG+, of up to 3 releases per album. Not set up: fill in [Discogs] Token in MCReporting.ini.",
                PriceReport.SiteNote("Discogs", albums, WithTradera(), _danish));
            Assert.AreEqual("Tradera: 1 of 3 albums priced. What used copies sold for in the last 120 days: the low and high quartile and the median, in SEK. Prices from Tradera.",
                PriceReport.SiteNote("Tradera", albums, WithTradera(), _danish));
        }


        [TestMethod]
        public void Headings_ShowTradera_WhenSetUpOrPriced_WithItsCurrencyAndNote()
        {
            var albums = TwoSites();
            var none = Array.Empty<AlbumPrices>();

            CollectionAssert.AreEqual(new[] { "Discogs", "Tradera" }, PriceReport.Shown(albums).ToList(), "Priced");
            CollectionAssert.AreEqual(new[] { "Discogs" }, PriceReport.Shown(none).ToList(), "Neither");
            CollectionAssert.AreEqual(new[] { "Discogs", "Tradera" }, PriceReport.Shown(none, s => s == "Tradera").ToList(), "Set up");

            var headings = PriceReport.Headings(none, new[] { "Discogs", "Tradera" }, s => s + ": note");

            CollectionAssert.AreEqual(new object[] { "Tradera", "SEK", "Tradera: note" }, headings[1]);
        }


        [TestMethod]
        public void ScreenTip_OfTradera_TellsTheSalesAndWhereTheyAreFrom()
        {
            var tradera = TwoSites()[0].Sites.Single(s => s.Site == "Tradera");
            var tip = PriceReport.ScreenTip(tradera, _danish);

            Assert.AreEqual("Fetched " + _now.ToLocalTime().ToString("g", _danish) + "\n5 sold in the last 120 days\nlow: 110 SEK\nmedian: 165 SEK\nhigh: 220 SEK\nPrices from Tradera", tip);
        }

    }

}
