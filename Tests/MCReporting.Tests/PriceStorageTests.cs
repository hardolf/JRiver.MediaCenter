// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.MCReporting.Tests
{

    /// <summary>
    /// Tests of the price settings in <see cref="ReportSettings"/> and the price collections of <see cref="ReportDatabase"/>.
    /// </summary>
    [TestClass]
    public class PriceStorageTests
    {

        private const string _required = "[McWs]\nAccessKey=a\nUrl=u\nUsername=n\nPassword=p\n";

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


        private static ReportSettings Settings(string ini)
            => ReportSettings.FromIni(IniFile.Parse(_required + ini), out _);


        // Settings

        [TestMethod]
        public void Settings_HaveTheAgreedDefaults()
        {
            var settings = Settings(string.Empty);

            Assert.AreEqual(50, settings.DiscogsCallsPerMinute);
            Assert.AreEqual(3, settings.DiscogsMaxReleases);
            foreach (var format in new[] { null, "vinyl", "CD", "Cassette" })
            {
                Assert.IsEmpty(settings.GetReleaseCountries(format), $"Any country for {format ?? "any format"}");
                Assert.IsNull(settings.GetReleaseYears(format), $"Any year for {format ?? "any format"}");
            }

            CollectionAssert.AreEqual(new[] { string.Empty }, settings.DiscogsFormatNames.ToList(), "No format has countries or years of its own");
            Assert.AreSame(DiscogsCondition.VeryGoodPlus, settings.PriceCondition);
            Assert.IsNull(settings.PriceMaxAgeHours);
            Assert.AreEqual("Cassette", settings.DiscogsFormats["mc"].ToString());
            Assert.AreEqual("Vinyl/LP", settings.DiscogsFormats["LP"].ToString());
            Assert.AreEqual("Vinyl/7\"", settings.DiscogsFormats["single"].ToString());
            Assert.IsEmpty(settings.PriceSettingErrors);
        }


        [TestMethod]
        public void Settings_TheTemplateKeepsTheDefaults()
        {
            var settings = ReportSettings.FromIni(IniFile.Parse(ReportFiles.ReadTemplate()), out _);

            Assert.AreEqual(50, settings.DiscogsCallsPerMinute);
            Assert.AreSame(DiscogsCondition.VeryGoodPlus, settings.PriceCondition);
            Assert.IsEmpty(settings.PriceSettingErrors);
        }


        [TestMethod]
        public void Settings_ReadThePriceKeys()
        {
            var settings = Settings("[Discogs]\nCallsPerMinute=30\nReleases=UK, Germany ,uk\nReleases.Vinyl=US\nYears.Vinyl=-\nYears.CD=1983-1999\n"
                + "MaxReleases=5\nFormats=Plade:Vinyl/LP, Spole:Reel\nReleases.Reel=Japan\nYears=1970-\n"
                + "[Prices]\nCondition=nm\nPriceMaxAgeHours=6\n");

            Assert.AreEqual(30, settings.DiscogsCallsPerMinute);
            Assert.AreEqual(5, settings.DiscogsMaxReleases);
            CollectionAssert.AreEqual(new[] { "UK", "Germany" }, settings.GetReleaseCountries(null).ToList());
            CollectionAssert.AreEqual(new[] { "UK", "Germany" }, settings.GetReleaseCountries("Cassette").ToList(), "Releases is for formats without their own");
            CollectionAssert.AreEqual(new[] { "US" }, settings.GetReleaseCountries("Vinyl").ToList());
            CollectionAssert.AreEqual(new[] { "UK", "Germany" }, settings.GetReleaseCountries("CD").ToList(), "Releases is for CD too, without Releases.CD");
            CollectionAssert.AreEqual(new[] { "Japan" }, settings.GetReleaseCountries("Reel").ToList(), "A format from Formats has its own key");
            Assert.IsNull(settings.GetReleaseYears("Vinyl"), "- is any year");
            Assert.AreEqual("1983-1999", settings.GetReleaseYears("CD").ToString());
            Assert.AreEqual("1970-", settings.GetReleaseYears("Cassette").ToString(), "Years is for formats without their own");
            Assert.AreEqual("Vinyl/LP", settings.DiscogsFormats["PLADE"].ToString());
            Assert.AreEqual("Vinyl/LP", settings.DiscogsFormats["LP"].ToString(), "The defaults stay");
            Assert.AreSame(DiscogsCondition.NearMint, settings.PriceCondition);
            Assert.AreEqual(6, settings.PriceMaxAgeHours);
            Assert.IsEmpty(settings.PriceSettingErrors);
        }


        [TestMethod]
        public void Settings_AFormatKeyOfADash_IsAnyCountryOrYear_InsteadOfTheGeneralKey()
        {
            var settings = Settings("[Discogs]\nReleases=UK, Germany\nReleases.CD=-\nYears=1970-\nYears.CD=-\n");

            CollectionAssert.AreEqual(new[] { "UK", "Germany" }, settings.GetReleaseCountries("Vinyl").ToList());
            Assert.IsEmpty(settings.GetReleaseCountries("CD"));
            Assert.AreEqual("1970-", settings.GetReleaseYears("Vinyl").ToString());
            Assert.IsNull(settings.GetReleaseYears("CD"));
            Assert.IsEmpty(settings.PriceSettingErrors);
        }


        [TestMethod]
        public void Settings_HomeCurrency_IsTheRegionsUnlessSet()
        {
            ReportSettings Read(string ini, string region) => ReportSettings.FromIni(IniFile.Parse(_required + ini), out _, region);

            var fromRegion = Read(string.Empty, "DKK");
            var fromIni = Read("[Prices]\nHomeCurrency= usd \n", "DKK");
            var bad = Read("[Prices]\nHomeCurrency=XYZ\n", "SEK");

            Assert.AreEqual("DKK", fromRegion.HomeCurrency);
            Assert.AreEqual(ReportSettings.HomeCurrencyFromRegion, fromRegion.HomeCurrencyOrigin);
            Assert.AreEqual("USD", fromIni.HomeCurrency);
            Assert.AreEqual(ReportSettings.HomeCurrencyFromIni, fromIni.HomeCurrencyOrigin);
            Assert.AreEqual("SEK", bad.HomeCurrency, "A bad code is reported, and the region's used");
            Assert.IsTrue(bad.PriceSettingErrors.Any(e => e.Contains("[Prices] HomeCurrency")));
            Assert.AreEqual("EUR", Read(string.Empty, string.Empty).HomeCurrency, "A region without a currency");
        }


        [TestMethod]
        public void Settings_ReportBadPriceKeys_AndFallBackToTheDefaults()
        {
            var settings = Settings("[Discogs]\nCallsPerMinute=61\nMaxReleases=x\nFormats=Vinyl, LP:Vinyl/\nYears.Vinyl=1982-1965\n"
                + "[Prices]\nCondition=Excellent\nPriceMaxAgeHours=-1\n");

            Assert.AreEqual(50, settings.DiscogsCallsPerMinute, "Never above Discogs' own limit");
            Assert.AreEqual(3, settings.DiscogsMaxReleases);
            Assert.AreSame(DiscogsCondition.VeryGoodPlus, settings.PriceCondition);
            Assert.IsNull(settings.PriceMaxAgeHours);
            Assert.IsNull(settings.GetReleaseYears("Vinyl"), "Any year, the default");
            Assert.AreEqual("Vinyl/LP", settings.DiscogsFormats["LP"].ToString());
            Assert.HasCount(7, settings.PriceSettingErrors);
            Assert.IsTrue(settings.PriceSettingErrors.Any(e => e.Contains("[Discogs] Years.Vinyl")));
            Assert.IsTrue(settings.PriceSettingErrors.Any(e => e.Contains("[Discogs] CallsPerMinute") && e.Contains("1 to 60")));
            Assert.IsTrue(settings.PriceSettingErrors.Any(e => e.Contains("[Prices] Condition")));
        }


        [TestMethod]
        public void Settings_ReadThePinnedMasters()
        {
            var settings = Settings("[Discogs]\nMasters=Enya / Watermark: 27697; Eagles / Long Road Out Of Eden:60125 ;Neil Young / Live: Rust / Sleeps: 7; Enya / My Mix: 0\n");

            Assert.IsEmpty(settings.PriceSettingErrors);
            Assert.AreEqual(27697, settings.GetDiscogsMaster("ENYA", "watermark"));
            Assert.AreEqual(60125, settings.GetDiscogsMaster("Eagles", "Long Road Out Of Eden (CD 2)"), "A set is pinned as one");
            Assert.AreEqual(7, settings.GetDiscogsMaster("Neil Young", "Live: Rust / Sleeps"), "Only the last colon counts");
            Assert.AreEqual(ReportSettings.ExcludedMaster, settings.GetDiscogsMaster("Enya", "My Mix"));
            Assert.IsNull(settings.GetDiscogsMaster("Enya", "The Celts"));
        }


        [TestMethod]
        public void Settings_ReadPinnedMasters_FromEveryLine()
        {
            var settings = Settings("[Discogs]\nMasters=Enya / Watermark: 1; Enya / The Celts: 2\nMaxReleases=1\nMaxReleases=2\nMasters=\n; Masters=Enya / Amarantine: 5\nmasters=Abba / Gold: 3\nMasters=Enya / Watermark: 4\n");

            Assert.IsEmpty(settings.PriceSettingErrors);
            Assert.HasCount(3, settings.DiscogsMasters);
            Assert.AreEqual(2, settings.GetDiscogsMaster("Enya", "The Celts"));
            Assert.AreEqual(3, settings.GetDiscogsMaster("Abba", "Gold"));
            Assert.AreEqual(4, settings.GetDiscogsMaster("Enya", "Watermark"), "The last one counts");
            Assert.AreEqual(2, settings.DiscogsMaxReleases, "Other keys have their last value, as before");
        }


        [TestMethod]
        [DataRow("Enya / Watermark")]
        [DataRow("Watermark: 27697")]
        [DataRow("Enya / Watermark: m27697")]
        [DataRow("Enya / Watermark: -1")]
        public void Settings_ReportABadPin(string pin)
        {
            var settings = Settings($"[Discogs]\nMasters={pin}; Eagles / Long Road Out Of Eden: 60125\n");

            Assert.Contains("[Discogs] Masters", settings.PriceSettingErrors.Single());
            Assert.AreEqual(1, settings.DiscogsMasters.Count, "The good one is kept");
        }


        [TestMethod]
        public void PriceKey_SeparatesArtistAlbumAndMedia()
        {
            var a = new AlbumRow { Artist = "A B", Album = "C", Media = "CD" };
            var b = new AlbumRow { Artist = "A", Album = "B C", Media = "CD" };

            Assert.AreNotEqual(a.PriceKey, b.PriceKey);
        }


        // Database

        private ReportDatabase Database() => new ReportDatabase(Path.Combine(_folder, "MCReporting.db"));


        private static AlbumPriceResult Result(string albumKey, params decimal[] prices)
        {
            return new AlbumPriceResult
            {
                Match = new PriceMatch
                {
                    Id = PriceMatch.CreateId("Discogs", albumKey),
                    Site = "Discogs",
                    AlbumKey = albumKey,
                    Format = "Vinyl",
                    MasterId = 10362,
                    ReleaseIds = new List<int> { 1, 2 },
                    Url = "https://www.discogs.com/shop/list?master=10362&formatName=Vinyl",
                    CheckedUtc = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc),
                },
                Quotes = prices.Select((p, i) => new PriceQuote
                {
                    Site = "Discogs",
                    AlbumKey = albumKey,
                    ReleaseId = i + 1,
                    Condition = "VG+",
                    Value = p,
                    Currency = "EUR",
                    FetchedUtc = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc),
                }).ToList(),
            };
        }


        [TestMethod]
        public void Database_IsEmpty_BeforeAnyPrice()
        {
            Assert.IsEmpty(Database().LoadPriceMatches("Discogs"));
            Assert.IsEmpty(Database().LoadPriceQuotes());
            Assert.AreEqual(0, Database().DeletePriceQuotes(DateTime.UtcNow));
        }


        [TestMethod]
        public void Database_SavesAndLoadsMatchesAndPrices()
        {
            var db = Database();

            db.SavePriceResult(Result("k1", 9.8m, 20.5m));
            db.SavePriceResult(Result("k2", 5m));

            var matches = db.LoadPriceMatches("Discogs");

            Assert.HasCount(2, matches);
            Assert.AreEqual(10362, matches["k1"].MasterId);
            CollectionAssert.AreEqual(new[] { 1, 2 }, matches["k1"].ReleaseIds);
            Assert.IsEmpty(db.LoadPriceMatches("Tradera"));

            var quotes = db.LoadPriceQuotes();

            Assert.HasCount(3, quotes);
            Assert.AreEqual(20.5m, quotes.Single(q => (q.AlbumKey == "k1") && (q.ReleaseId == 2)).Value);
        }


        [TestMethod]
        public void Database_ReplacesAnAlbumsPrices_AndLeavesTheOthers()
        {
            var db = Database();

            db.SavePriceResult(Result("k1", 9.8m, 20.5m));
            db.SavePriceResult(Result("k2", 5m));
            db.SavePriceResult(Result("k1", 11m));

            var quotes = db.LoadPriceQuotes();

            Assert.HasCount(2, quotes);
            Assert.AreEqual(11m, quotes.Single(q => q.AlbumKey == "k1").Value);
            Assert.AreEqual(5m, quotes.Single(q => q.AlbumKey == "k2").Value);
        }


        [TestMethod]
        public async Task Database_TwoSitesSavingAtTheSameTime_TakeTurns()
        {
            const int albums = 40;
            var db = Database();
            var start = new ManualResetEventSlim();

            Task Save(string site) => Task.Run(() =>
            {
                start.Wait();

                for (var i = 0; i < albums; i++)
                {
                    var result = Result("k" + i, i);

                    result.Match.Site = site;
                    result.Match.Id = PriceMatch.CreateId(site, result.Match.AlbumKey);
                    result.Quotes[0].Site = site;
                    db.SavePriceResult(result);
                    Assert.IsNotEmpty(db.LoadPriceMatches(site), "Reads take turns too");
                }
            });

            using (start)
            {
                var both = Task.WhenAll(Save("Discogs"), Save("Tradera"));

                start.Set();
                await both;
            }

            Assert.HasCount(albums, db.LoadPriceMatches("Discogs"));
            Assert.HasCount(albums, db.LoadPriceMatches("Tradera"));
            Assert.HasCount(2 * albums, db.LoadPriceQuotes());
        }


        [TestMethod]
        public void Database_KeepsPricesWhenTracksAreReplaced()
        {
            var db = Database();

            db.SavePriceResult(Result("k1", 9.8m));
            db.ReplaceTracks(Array.Empty<TrackInfo>(), DateTime.UtcNow, OptionalColumns.All, string.Empty);

            Assert.HasCount(1, db.LoadPriceQuotes());
            Assert.HasCount(1, db.LoadPriceMatches("Discogs"));
        }


        [TestMethod]
        public void Database_DeletesOldPrices_AndKeepsTheMatches()
        {
            var db = Database();

            db.SavePriceResult(Result("k1", 9.8m));

            Assert.AreEqual(0, db.DeletePriceQuotes(new DateTime(2026, 12, 13, 11, 0, 0, DateTimeKind.Utc)));
            Assert.AreEqual(1, db.DeletePriceQuotes(new DateTime(2026, 12, 13, 13, 0, 0, DateTimeKind.Utc)));
            Assert.IsEmpty(db.LoadPriceQuotes());
            Assert.HasCount(1, db.LoadPriceMatches("Discogs"));
        }

    }

}
