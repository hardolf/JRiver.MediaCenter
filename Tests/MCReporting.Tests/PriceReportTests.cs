// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.MCReporting.Tests
{

    /// <summary>
    /// Tests of <see cref="PriceReport"/>, <see cref="MasterData"/> and the price data of <see cref="ReportService"/>.
    /// </summary>
    [TestClass]
    public class PriceReportTests
    {

        private static readonly CultureInfo _danish = CultureInfo.GetCultureInfo("da-DK");
        private static readonly DateTime _now = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

        private static readonly IReadOnlyDictionary<string, ExchangeRate> _rates = new Dictionary<string, ExchangeRate>(StringComparer.OrdinalIgnoreCase)
        {
            ["EUR"] = new ExchangeRate { Id = "EUR", Name = "Euro", PerEuro = 1m, RateDate = "2026-12-11", Source = EcbRates.Source },
            ["DKK"] = new ExchangeRate { Id = "DKK", Name = "Danish Krone", PerEuro = 7.5m, RateDate = "2026-12-11", Source = EcbRates.Source },
        };

        private static readonly HomeCurrency _home = new HomeCurrency(_rates, "DKK", ReportSettings.HomeCurrencyFromIni);

        private string _folder;


        [TestInitialize]
        public void Initialize()
        {
            _folder = Path.Combine(Path.GetTempPath(), "MCReporting.Tests." + Guid.NewGuid().ToString("N"));
        }


        [TestCleanup]
        public void Cleanup()
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, true);
        }


        private static AlbumRow Album(string title, string media = "LP") => new AlbumRow { Artist = "Artist", Album = title, Media = media };


        private static PriceMatch Match(AlbumRow album, string issue = "", string note = "")
            => new PriceMatch { Id = PriceMatch.CreateId("Discogs", album.PriceKey), Site = "Discogs", AlbumKey = album.PriceKey, Url = "u/" + album.Album, Issue = issue, Note = note, CheckedUtc = _now };


        private static PriceQuote Quote(AlbumRow album, decimal value, string currency = "EUR")
            => new PriceQuote { Site = "Discogs", AlbumKey = album.PriceKey, ReleaseId = 1, Condition = "VG+", Value = value, Currency = currency, FetchedUtc = _now };


        private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, PriceMatch>> Matches(params PriceMatch[] matches)
        {
            return new Dictionary<string, IReadOnlyDictionary<string, PriceMatch>>
            {
                ["Discogs"] = matches.ToDictionary(m => m.AlbumKey),
            };
        }


        /// <summary>A priced LP (100 - 1000 kr.), a priced CD (75 kr.), and an LP not found.</summary>
        private static IReadOnlyList<AlbumPrices> Collection(HomeCurrency home = null)
        {
            var lp = Album("Dark Side");
            var cd = Album("Desire", "CD");
            var missing = Album("Unknown");

            return PriceReport.Build(new[] { lp, cd, missing },
                Matches(Match(lp, note: "no release from 1965-1982, used others"), Match(cd), Match(missing, "no match")),
                new[] { Quote(lp, 100m / 7.5m * 1m), Quote(lp, 1000m / 7.5m), Quote(lp, 5m, "SEK"), Quote(cd, 75m, "DKK") },
                home ?? _home);
        }


        [TestMethod]
        public void Build_JoinsAlbumsMatchesAndPrices_InKroner()
        {
            var albums = Collection();

            Assert.HasCount(3, albums);
            Assert.HasCount(3, albums[0].Sites[0].Quotes);
            Assert.HasCount(2, albums[0].Sites[0].Home, "SEK has no rate");
            Assert.AreEqual("100 - 1.000", PriceSpan.Format(albums[0].Home, _danish));
            Assert.AreEqual("u/Dark Side", albums[0].Sites[0].Url);
            Assert.AreEqual("no release from 1965-1982, used others", albums[0].Sites[0].Note);
            Assert.AreEqual(string.Empty, albums[0].Sites[0].Issue, "A note is no issue");
            Assert.IsTrue(albums[1].IsPriced);
            Assert.IsFalse(albums[2].IsPriced);
            Assert.AreEqual("no match", albums[2].Sites[0].Issue);
        }


        [TestMethod]
        public void Build_LeavesOutSitesWithoutAMatch()
        {
            var albums = PriceReport.Build(new[] { Album("A") }, Matches(), Array.Empty<PriceQuote>(), _home);

            Assert.IsEmpty(albums[0].Sites);
            Assert.AreEqual(string.Empty, albums[0].Span);
        }


        [TestMethod]
        public void Sum_AddsEachAlbumsLowestAndHighest()
        {
            var (low, high, priced, total) = PriceReport.Sum(Collection().ToList());

            Assert.AreEqual(175m, low);
            Assert.AreEqual(1075m, high);
            Assert.AreEqual(2, priced);
            Assert.AreEqual(3, total);
        }


        [TestMethod]
        public void ValueLine_SaysTheSpanTheShareAndTheRates()
        {
            Assert.AreEqual("Collection value: 175 - 1.075 DKK (2 of 3 albums priced on Discogs, VG+; exchange rates of 11-12-2026)",
                PriceReport.ValueLine(Collection().ToList(), DiscogsCondition.VeryGoodPlus, _home, _danish));
        }


        [TestMethod]
        public void ValueLine_SaysWhatIsMissing()
        {
            var album = Album("A");
            var unpriced = PriceReport.Build(new[] { album }, Matches(Match(album, "no match")), Array.Empty<PriceQuote>(), _home).ToList();
            var noRates = PriceReport.Build(new[] { album }, Matches(Match(album)), new[] { Quote(album, 10m) }, new HomeCurrency(new Dictionary<string, ExchangeRate>(), "DKK", ReportSettings.HomeCurrencyFromIni)).ToList();

            Assert.AreEqual("Collection value: no prices yet. Click Get Prices.", PriceReport.ValueLine(unpriced, DiscogsCondition.VeryGoodPlus, _home));
            Assert.AreEqual("Collection value: no exchange rates yet. Click Get Prices.", PriceReport.ValueLine(noRates, DiscogsCondition.VeryGoodPlus, _home));
        }


        [TestMethod]
        public void SpansByMedia_SumsEachMedia()
        {
            var spans = PriceReport.SpansByMedia(Collection(), PriceReport.Sites, _danish);

            CollectionAssert.AreEqual(new[] { "CD", "LP" }, spans.Select(s => s.Media).ToList());
            CollectionAssert.AreEqual(new[] { "75", string.Empty }, spans[0].Spans.ToList(), "Nothing on Tradera");
            Assert.AreEqual("100 - 1.000", spans[1].Spans[0], "The LP not found adds nothing");
        }


        [TestMethod]
        public void SiteSpans_SumsEachSiteOnItsOwn_AndLeavesAnUnknownSiteEmpty()
        {
            var lp = Album("Dark Side");
            var cd = Album("Desire", "CD");
            var tradera = new PriceMatch { Id = PriceMatch.CreateId("Tradera", lp.PriceKey), Site = "Tradera", AlbumKey = lp.PriceKey, Url = "t", CheckedUtc = _now };
            var matches = new Dictionary<string, IReadOnlyDictionary<string, PriceMatch>>
            {
                ["Discogs"] = new[] { Match(lp), Match(cd) }.ToDictionary(m => m.AlbumKey),
                ["Tradera"] = new[] { tradera }.ToDictionary(m => m.AlbumKey),
            };
            var quotes = new[]
            {
                Quote(lp, 20m, "DKK"), Quote(lp, 40m, "DKK"), Quote(cd, 75m, "DKK"),
                new PriceQuote { Site = "Tradera", AlbumKey = lp.PriceKey, ReleaseId = 1, Condition = "Used", Value = 300m, Currency = "DKK", FetchedUtc = _now },
                new PriceQuote { Site = "Tradera", AlbumKey = lp.PriceKey, ReleaseId = 3, Condition = "Used", Value = 500m, Currency = "DKK", FetchedUtc = _now },
            };
            var albums = PriceReport.Build(new[] { lp, cd }, matches, quotes, _home);

            CollectionAssert.AreEqual(new[] { "95 - 115", "300 - 500", string.Empty },
                PriceReport.SiteSpans(albums, new[] { "Discogs", "Tradera", "eBay" }, _danish).ToList(),
                "Discogs priced both albums, Tradera only the LP, and eBay is not built yet");
        }


        [TestMethod]
        public void Table_GivesSpansLinkAndScreenTipPerSite_AndCollectsNotesAndIssues()
        {
            var lp = Album("Dark Side");
            var missing = Album("Unknown");
            var match = Match(lp, note: "no release from 1965-1982, used others");

            match.ReleaseIds = new List<int> { 367104, 7722180 };
            match.ReleaseLabels = new List<string> { "US 1973", string.Empty };

            var q1 = Quote(lp, 32.4m);
            var q2 = Quote(lp, 131.9m);

            q1.ReleaseId = 367104;
            q2.ReleaseId = 7722180;

            var rows = PriceReport.Table(PriceReport.Build(new[] { lp, missing }, Matches(match, Match(missing, "no match")), new[] { q1, q2 }, _home), _danish);

            CollectionAssert.AreEqual(new object[] { "Artist", "Dark Side", null, "LP", "32 - 132", "243 - 989", "u/Dark Side" }, rows[0].Take(7).ToList());
            Assert.HasCount(4 + PriceReport.ColumnsPerSite + 2, rows[0], "Discogs alone: Tradera is neither set up nor priced");
            Assert.AreEqual("Discogs: no release from 1965-1982, used others", rows[0][8], "Notes");
            Assert.AreEqual(string.Empty, rows[0][9], "A note is no issue");

            var tip = (string)rows[0][7];

            Assert.StartsWith("Fetched ", tip);
            Assert.Contains("\nUS 1973 (367104): 32,40 EUR", tip);
            Assert.Contains("\nRelease (7722180): 131,90 EUR", tip);

            Assert.AreEqual(string.Empty, rows[1][4]);
            Assert.AreEqual("No price: no match", rows[1][7]);
            Assert.AreEqual(string.Empty, rows[1][8], "No notes");
            Assert.AreEqual("Discogs: no match", rows[1][9]);
        }


        [TestMethod]
        public void Table_LeavesTheSiteEmpty_WithoutAMatch()
        {
            var row = PriceReport.Table(PriceReport.Build(new[] { Album("A") }, Matches(), Array.Empty<PriceQuote>(), _home)).Single();

            CollectionAssert.AreEqual(new object[] { string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty }, row.Skip(4).ToList());
        }


        /// <summary>A set of two discs priced 75 - 150 kr. as one, after an LP of 15 kr.</summary>
        private static IReadOnlyList<AlbumPrices> SetOfDiscs()
        {
            var lp = Album("Desire");
            var first = Album("Eden (CD 1)", "CD");
            var second = Album("Eden (CD 2)", "CD");

            return PriceReport.Build(new[] { lp, first, second }, Matches(Match(lp), Match(first, note: "compilation, matched on title")),
                new[] { Quote(lp, 2m), Quote(first, 10m), Quote(first, 20m) }, _home);
        }


        [TestMethod]
        public void Table_ShowsASetOfDiscsAtItsFirst_AndRefersTheOthersToIt()
        {
            var rows = PriceReport.Table(SetOfDiscs(), _danish);

            CollectionAssert.AreEqual(new object[] { "10 - 20", "75 - 150", "u/Eden (CD 1)" }, rows[1].Skip(4).Take(3).ToList());
            CollectionAssert.AreEqual(new object[] { "see (CD 1)", "see (CD 1)", "u/Eden (CD 1)" }, rows[2].Skip(4).Take(3).ToList());
            Assert.AreEqual(rows[1][7], rows[2][7], "The ScreenTip");
            Assert.AreEqual(string.Empty, rows[2][8], "Notes");
            Assert.AreEqual("see (CD 1)", SetOfDiscs()[2].Span);
        }


        [TestMethod]
        public void Sum_CountsTheValueOfASetOnce_AndEveryDiscAsPriced()
        {
            var (low, high, priced, total) = PriceReport.Sum(SetOfDiscs().ToList());

            Assert.AreEqual(90m, low);
            Assert.AreEqual(165m, high);
            Assert.AreEqual(3, priced);
            Assert.AreEqual(3, total);
        }


        [TestMethod]
        public void Table_GivesNoIssue_ForMediaTheSiteDoesNotPrice()
        {
            var first = Album("Var Her! (CD 1)", "Internet");
            var second = Album("Var Her! (CD 2)", "Internet");
            var match = Match(first, PriceMatch.NotPricedPrefix + "media \"Internet\" has no Discogs format");

            match.Url = null;

            foreach (var row in PriceReport.Table(PriceReport.Build(new[] { first, second }, Matches(match), Array.Empty<PriceQuote>(), _home)))
            {
                CollectionAssert.AreEqual(new object[]
                {
                    string.Empty, string.Empty, string.Empty, "Not priced: media \"Internet\" has no Discogs format", string.Empty, string.Empty,
                }, row.Skip(4).ToList());
            }
        }


        [TestMethod]
        public void ScreenTip_IsCutAtExcelsLimit()
        {
            var prices = new SitePrices
            {
                Site = "Discogs",
                Quotes = Enumerable.Range(1, 20).Select(i => new PriceQuote { ReleaseId = i, Value = i, Currency = "EUR", FetchedUtc = _now }).ToList(),
            };

            Assert.HasCount(PriceReport.MaxScreenTip, PriceReport.ScreenTip(prices, _danish));
        }


        [TestMethod]
        public void Headings_GiveEachSiteItsCurrency_EurUntilPriced()
        {
            var lp = Album("A");

            Assert.AreEqual("EUR", PriceReport.Headings(PriceReport.Build(new[] { lp }, Matches(), Array.Empty<PriceQuote>(), _home)).Single()[1]);
            Assert.AreEqual("USD", PriceReport.Headings(PriceReport.Build(new[] { lp }, Matches(Match(lp)), new[] { Quote(lp, 1m, "USD") }, _home)).Single()[1]);
            Assert.AreEqual("Discogs", PriceReport.Headings(Array.Empty<AlbumPrices>()).Single()[0]);
        }


        // MasterData

        private static ReportSettings Settings(string ini = "")
            => ReportSettings.FromIni(IniFile.Parse(SettingsTests.CompleteIni + ini), out _);


        private static Dictionary<string, object> AsDictionary(IEnumerable<object[]> rows) => rows.ToDictionary(r => (string)r[0], r => r[1]);


        [TestMethod]
        public void MasterData_Settings_ShowTheValuesInEffect()
        {
            var rows = AsDictionary(MasterData.Settings(Settings("[Discogs]\nReleases.Vinyl=US, Denmark\nSkipKinds=-\n")));

            Assert.AreEqual(50, rows["[Discogs] CallsPerMinute"]);
            Assert.AreEqual("US, Denmark", rows["[Discogs] Releases.Vinyl"]);
            Assert.AreEqual("any year", rows["[Discogs] Years.Vinyl"]);
            Assert.AreEqual("any country", rows["[Discogs] Releases"]);
            Assert.AreEqual("any year", rows["[Discogs] Years"]);
            Assert.AreEqual("-", rows["[Discogs] SkipKinds"]);
            Assert.AreEqual("Yes", rows["[Discogs] SkipCollectorsItems"]);
            Assert.AreEqual("VG+", rows["[Prices] Condition"]);
            Assert.AreEqual("prices kept", rows["[Prices] PriceMaxAgeHours"]);
            Assert.AreEqual("none pinned", rows["[Discogs] Masters"]);
            Assert.AreEqual("2 pinned, 1 excluded", AsDictionary(MasterData.Settings(Settings("[Discogs]\nMasters=A / B: 1; A / C: 2; A / D: 0\n")))["[Discogs] Masters"]);
            Assert.Contains("LP:Vinyl/LP", (string)rows["[Discogs] Formats"]);
        }


        [TestMethod]
        public void MasterData_Settings_ShowTheHomeCurrency_AndWhyAnotherIsUsed()
        {
            var settings = Settings("[Prices]\nHomeCurrency=ARS\n");

            Assert.AreEqual("ARS (MCReporting.ini)", AsDictionary(MasterData.Settings(settings))["[Prices] HomeCurrency"]);

            var home = new HomeCurrency(_rates, settings.HomeCurrency, settings.HomeCurrencyOrigin);
            var text = (string)AsDictionary(MasterData.Settings(settings, home))["[Prices] HomeCurrency"];

            Assert.AreEqual("EUR *: ARS (set in MCReporting.ini) has no exchange rate from the European Central Bank, so the prices are shown in EUR.", text);
        }


        [TestMethod]
        public void ValueLine_MarksTheEuro_AndSaysWhy_WhenTheHomeCurrencyHasNoRate()
        {
            var home = new HomeCurrency(_rates, "ARS", ReportSettings.HomeCurrencyFromRegion);
            var line = PriceReport.ValueLine(Collection(home).ToList(), DiscogsCondition.VeryGoodPlus, home, _danish);

            Assert.AreEqual("EUR *", home.Heading);
            Assert.AreEqual("DKK", _home.Heading, "Not marked when the currency is the one asked for");
            Assert.AreEqual("Collection value: 23 - 143 EUR * (2 of 3 albums priced on Discogs, VG+; exchange rates of 11-12-2026)"
                + " * ARS (the currency of your Windows region) has no exchange rate from the European Central Bank, so the prices are shown in EUR.", line);
        }


        [TestMethod]
        public void MasterData_Currencies_AreThoseThePricesAreIn()
        {
            var rows = MasterData.Currencies(Collection(), _home);

            CollectionAssert.AreEqual(new[] { "DKK", "EUR", "SEK" }, rows.Select(r => (string)r[0]).ToList());
            Assert.AreEqual(1.0, rows[0][2], "DKK per DKK");
            Assert.AreEqual(7.5, rows[1][2], "DKK per EUR");
            Assert.AreEqual("no rate yet", rows[2][3]);
            Assert.AreEqual(EcbRates.Source, rows[1][4]);
        }


        [TestMethod]
        public void MasterData_Sources_CountPricedAndNotFound()
        {
            var row = MasterData.Sources(Collection().ToList(), Settings()).Single();

            Assert.AreEqual("Discogs", row[0]);
            Assert.AreEqual("https://www.discogs.com", row[1]);
            Assert.AreEqual("Very Good Plus (VG+)", row[3]);
            Assert.AreEqual(2, row[6]);
            Assert.AreEqual(1, row[7]);
        }


        [TestMethod]
        public void MasterData_PriceIssues_CountEachCausePerMedia()
        {
            var albums = new[] { Album("A", "CD"), Album("B (CD 1)", "CD"), Album("B (CD 2)", "CD"), Album("C"), Album("D", "Internet"), Album("E") };
            var rows = MasterData.PriceIssues(PriceReport.Build(albums,
                Matches(
                    Match(albums[0], "no VG+ price suggestion", "no release from 1982-, used others"),
                    Match(albums[1], "no match"),
                    Match(albums[3], "no match"),
                    Match(albums[4], PriceMatch.NotPricedPrefix + "media \"Internet\" has no Discogs format"),
                    Match(albums[5], note: "compilation, matched on title; no release from 1982-, used others; title differs: X: Y")),
                Array.Empty<PriceQuote>(), _home));

            CollectionAssert.AreEqual(new object[] { "no match", "Discogs", "Issue", 3, "CD 2, LP 1" }, rows[0]);
            CollectionAssert.AreEqual(new object[] { "no VG+ price suggestion", "Discogs", "Issue", 1, "CD 1" }, rows[1]);
            CollectionAssert.AreEqual(new object[] { "media \"Internet\" has no Discogs format", "Discogs", "Not priced", 1, "Internet 1" }, rows[2]);
            CollectionAssert.AreEqual(new object[] { "no release from 1982-, used others", "Discogs", "Note", 2, "CD 1, LP 1" }, rows[3]);
            CollectionAssert.AreEqual(new object[] { "compilation, matched on title", "Discogs", "Note", 1, "LP 1" }, rows[4]);
            CollectionAssert.AreEqual(new object[] { "title differs", "Discogs", "Note", 1, "LP 1" }, rows[5], "One cause, whatever the title");
            Assert.HasCount(6, rows);
        }


        [TestMethod]
        public void MasterData_Conditions_MarkTheOneUsed()
        {
            var rows = MasterData.Conditions(Settings("[Prices]\nCondition=NM\n"));

            Assert.HasCount(DiscogsCondition.All.Count, rows);
            Assert.AreEqual(ReportService.BorrowedMark, rows.Single(r => (string)r[0] == "NM")[2], "No Tradera column any more");
            Assert.AreEqual("Very Good Plus (VG+)", rows.Single(r => (string)r[0] == "VG+")[1]);
            Assert.AreEqual(1, rows.Count(r => (string)r[2] == ReportService.BorrowedMark));
        }


        [TestMethod]
        public void MasterData_Notice_HasDiscogsWording()
        {
            Assert.Contains("not affiliated with, sponsored or endorsed by Discogs", (string)MasterData.Notice()[0][0]);
        }


        // ReportService

        private ReportService Service()
        {
            var service = new ReportService(new ReportFiles(_folder), _ => new FakeMcReadService());
            var db = new ReportDatabase(Path.Combine(_folder, "MCReporting.db"));
            var lp = new AlbumRow { Artist = "A", Album = "X", Media = "LP" };

            Directory.CreateDirectory(_folder);
            File.WriteAllText(service.IniPath, SettingsTests.CompleteIni + "[Prices]\nHomeCurrency=DKK\n");
            db.ReplaceTracks(new[] { new TrackInfo { Id = 1, AlbumArtist = "A", Album = "X", Media = "LP" } }, _now, OptionalColumns.All, string.Empty);
            db.SaveExchangeRates(_rates.Values);
            db.SavePriceResult(new AlbumPriceResult { Match = Match(lp), Quotes = new[] { Quote(lp, 10m), Quote(lp, 20m) } });

            return service;
        }


        [TestMethod]
        public void Service_GivesThePriceSpanOnAlbums_AndTheTotals()
        {
            var service = Service();
            var table = service.GetAlbumTable();

            Assert.AreEqual("Price Span", ReportService.AlbumColumns[5], "The workbook adds the currency");
            Assert.AreEqual("DKK", service.GetHomeCurrency());
            Assert.AreEqual(PriceSpan.Format(new[] { 75m, 150m }), table[0, 5]);
            Assert.StartsWith("Collection value: ", service.GetPriceTotals());
            Assert.Contains("(1 of 1 albums priced on Discogs, VG+", service.GetPriceTotals());
            var byMedia = service.GetPriceSpansByMedia();

            Assert.AreEqual(1 + PriceReport.Sites.Count, byMedia.GetLength(1));
            CollectionAssert.AreEqual(new[] { "Media", "Discogs", "Tradera" }, Enumerable.Range(0, 3).Select(c => byMedia[0, c]).ToList(), "The sites name the columns");
            Assert.AreEqual("LP", byMedia[1, 0]);
            Assert.AreEqual(string.Empty, byMedia[2, 0], "The total");
            Assert.AreEqual(PriceSpan.Format(new[] { 75m, 150m }), byMedia[1, 1]);
            Assert.AreEqual(byMedia[1, 1], byMedia[2, 1]);
            Assert.AreEqual(string.Empty, byMedia[2, 2], "Nothing on Tradera");
        }


        [TestMethod]
        public void Service_GivesEachMasterDataTable_AndRefusesOthers()
        {
            var service = Service();

            foreach (var table in new[] { "Settings", "currencies", "Sources", "Conditions", "Notice" })
                Assert.IsNotNull(service.GetMasterData(table), table);

            Assert.IsNull(service.GetMasterData("PriceIssues"), "The only album is priced as asked");
            Assert.ThrowsExactly<ArgumentException>(() => service.GetMasterData("Albums"));
        }


        [TestMethod]
        public void Service_WithoutAlbums_GivesNoTotals()
        {
            var service = new ReportService(new ReportFiles(_folder), _ => new FakeMcReadService());

            Assert.AreEqual(string.Empty, service.GetPriceTotals());
            Assert.IsNull(service.GetPriceSpansByMedia());
            Assert.IsNull(service.GetMasterData("Currencies"));
        }

    }

}
