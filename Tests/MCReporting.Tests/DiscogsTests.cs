// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.MCReporting.Tests
{

    /// <summary>
    /// Tests of <see cref="RateLimiter"/>, <see cref="DiscogsClient"/>, <see cref="DiscogsPriceFetcher"/>,
    /// <see cref="DiscogsCondition"/> and <see cref="PriceSpan"/>, without the network.
    /// </summary>
    [TestClass]
    public class DiscogsTests
    {

        private const string _token = "secret-test-token";

        private const string _suggestions = "{"
            + "\"Very Good (VG)\": {\"currency\": \"EUR\", \"value\": 6.78},"
            + "\"Very Good Plus (VG+)\": {\"currency\": \"EUR\", \"value\": 9.7973057},"
            + "\"Near Mint (NM or M-)\": {\"currency\": \"EUR\", \"value\": 12.81}}";

        private DateTime _now;
        private List<TimeSpan> _waits;


        [TestInitialize]
        public void Initialize()
        {
            _now = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
            _waits = new List<TimeSpan>();
        }


        /// <summary>A limiter on a fake clock: waiting moves the clock instead of sleeping.</summary>
        private RateLimiter Limiter(int callsPerMinute = 60)
            => new RateLimiter(callsPerMinute, () => _now, (d, _) => { _waits.Add(d); _now += d; return Task.CompletedTask; });


        private DiscogsClient Client(FakeHttpHandler handler, RateLimiter limiter = null)
            => new DiscogsClient(_token, limiter ?? Limiter(), handler);


        /// <summary>
        /// Countries and years as an owner might set them; the built-in defaults are any. A test's own keys come after
        /// these, and the last value of a key wins.
        /// </summary>
        private const string _ownerReleases = "[Discogs]\nReleases.Vinyl=US, Denmark, UK\nReleases.CD=Europe, UK & Europe, Denmark, Germany\n"
            + "Releases=Denmark, Europe, UK & Europe, UK\nYears.Vinyl=1965-1982\nYears.CD=1982-\n";


        private static ReportSettings Settings(string ini = "")
            => ReportSettings.FromIni(IniFile.Parse("[McWs]\nAccessKey=a\nUrl=u\nUsername=n\nPassword=p\n" + _ownerReleases + ini), out _);


        private static ReportSettings DefaultSettings()
            => ReportSettings.FromIni(IniFile.Parse("[McWs]\nAccessKey=a\nUrl=u\nUsername=n\nPassword=p\n"), out _);


        private static AlbumRow Album(string artist = "Pink Floyd", string album = "The Dark Side Of The Moon", string media = "Vinyl")
            => new AlbumRow { Artist = artist, Album = album, Media = media };


        // RateLimiter

        [TestMethod]
        public async Task RateLimiter_SpacesCallsEvenly()
        {
            var limiter = Limiter(60);

            await limiter.WaitAsync(CancellationToken.None);
            await limiter.WaitAsync(CancellationToken.None);
            await limiter.WaitAsync(CancellationToken.None);

            CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1) }, _waits);
        }


        [TestMethod]
        public async Task RateLimiter_DoesNotWait_WhenTheIntervalHasPassed()
        {
            var limiter = Limiter(30);

            await limiter.WaitAsync(CancellationToken.None);
            _now += TimeSpan.FromSeconds(5);
            await limiter.WaitAsync(CancellationToken.None);

            Assert.IsEmpty(_waits);
        }


        [TestMethod]
        public async Task RateLimiter_BacksOff_WhenFewCallsAreLeft()
        {
            var limiter = Limiter(60);

            await limiter.WaitAsync(CancellationToken.None);
            limiter.Report(RateLimiter.LowRemaining);
            await limiter.WaitAsync(CancellationToken.None);

            CollectionAssert.AreEqual(new[] { RateLimiter.LowRemainingPause }, _waits);
        }


        [TestMethod]
        public async Task RateLimiter_IgnoresPlentyLeft_AndBacksOffOnRequest()
        {
            var limiter = Limiter(60);

            limiter.Report(40);
            limiter.Report(null);
            await limiter.WaitAsync(CancellationToken.None);
            limiter.BackOff(TimeSpan.FromMinutes(1));
            await limiter.WaitAsync(CancellationToken.None);

            CollectionAssert.AreEqual(new[] { TimeSpan.FromMinutes(1) }, _waits);
        }


        [TestMethod]
        public void RateLimiter_RefusesLessThanOneCallPerMinute()
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new RateLimiter(0));
        }


        // DiscogsClient

        [TestMethod]
        public async Task Client_SendsTokenAndUserAgentInHeaders_NeverInTheUrl()
        {
            var handler = new FakeHttpHandler().On("database/search", "{\"results\": [{\"id\": 10362, \"type\": \"master\", \"title\": \"Pink Floyd - The Dark Side Of The Moon\"}]}");

            using (var client = Client(handler))
                await client.SearchAsync("Pink Floyd", "The Dark Side Of The Moon", "Vinyl", null, CancellationToken.None);

            var request = handler.Requests.Single();

            Assert.AreEqual("Discogs token=" + _token, request.Headers.GetValues("Authorization").Single());
            Assert.StartsWith("MCReporting/", request.Headers.GetValues("User-Agent").First());
            Assert.DoesNotContain(_token, request.RequestUri.ToString());
        }


        [TestMethod]
        public async Task Client_Search_FindsAMasterFirst()
        {
            var handler = new FakeHttpHandler().On("type=master", "{\"results\": [{\"id\": 10362, \"title\": \"Pink Floyd - The Dark Side Of The Moon\"}]}");

            DiscogsSearchHit hit;

            using (var client = Client(handler))
                hit = await client.SearchAsync("Pink Floyd", "The Dark Side Of The Moon", "Vinyl", null, CancellationToken.None);

            Assert.AreEqual(10362, hit.MasterId);
            Assert.IsNull(hit.ReleaseId);
            Assert.Contains("artist=Pink Floyd", handler.Paths.Single());
            Assert.Contains("release_title=The Dark Side Of The Moon", handler.Paths.Single());
            Assert.Contains("format=Vinyl", handler.Paths.Single());
        }


        [TestMethod]
        public async Task Client_Search_PrefersTheExactTitle_OverDiscogsFirstHit()
        {
            // As Discogs answered on 2026-12-13: a promo EP ranked first
            var handler = new FakeHttpHandler().On("type=master", "{\"results\": ["
                + "{\"id\": 1411610, \"title\": \"Pink Floyd - Dark Side Of The Moon\", \"community\": {\"have\": 183}},"
                + "{\"id\": 10362, \"title\": \"Pink Floyd - The Dark Side Of The Moon\", \"community\": {\"have\": 824823}},"
                + "{\"id\": 2750483, \"title\": \"Pink Floyd - The Dark Side Of The Moon Demo\", \"community\": {\"have\": 415}}]}");

            DiscogsSearchHit hit;

            using (var client = Client(handler))
                hit = await client.SearchAsync("Pink Floyd", "The Dark Side Of The Moon", "Vinyl", null, CancellationToken.None);

            Assert.AreEqual(10362, hit.MasterId);
        }


        [TestMethod]
        public void BestHit_RanksArtistAndTitle_ThenTitle_ThenOwners()
        {
            LiteDB.BsonValue H(int id, string title, int have)
                => LiteDB.JsonSerializer.Deserialize($"{{\"id\": {id}, \"title\": \"{title}\", \"community\": {{\"have\": {have}}}}}");

            var hits = new[] { H(1, "Other - Desire", 900), H(2, "Bob Dylan (2) - Desire", 10), H(3, "Bob Dylan - Desire!", 50), H(4, "Bob Dylan - Desire Live", 5000) };

            Assert.AreEqual(3, DiscogsClient.BestHit(hits, "Bob Dylan", "Desire")["id"].AsInt32, "Both match; most owners");
            Assert.AreEqual(1, DiscogsClient.BestHit(new[] { hits[0], hits[3] }, "Bob Dylan", "Desire")["id"].AsInt32, "Only the title matches");
            Assert.AreEqual(4, DiscogsClient.BestHit(new[] { H(5, "X - Y", 1), hits[3] }, "Bob Dylan", "Desire")["id"].AsInt32, "No match; most owners");
            Assert.IsNull(DiscogsClient.BestHit(Array.Empty<LiteDB.BsonValue>(), "A", "B"));
        }


        [TestMethod]
        public void BestHit_PrefersTheKindWanted_ThenNoPromo_AmongEquals()
        {
            LiteDB.BsonValue H(int id, int have, params string[] formats)
                => LiteDB.JsonSerializer.Deserialize($"{{\"id\": {id}, \"title\": \"Bob Dylan - Hurricane\", \"community\": {{\"have\": {have}}}, "
                    + $"\"format\": [{string.Join(", ", formats.Select(f => "\"" + f.Replace("\"", "\\\"") + "\""))}]}}");

            var single = H(1, 5000, "Vinyl", "7\"", "45 RPM");
            var lp = H(2, 400, "Vinyl", "LP", "Album");
            var promoLp = H(3, 900, "Vinyl", "LP", "Promo");

            Assert.AreEqual(2, DiscogsClient.BestHit(new[] { single, promoLp, lp }, "Bob Dylan", "Hurricane", "LP")["id"].AsInt32, "An LP, and no promo");
            Assert.AreEqual(1, DiscogsClient.BestHit(new[] { lp, single }, "Bob Dylan", "Hurricane", "7\"")["id"].AsInt32, "A single");
            Assert.AreEqual(1, DiscogsClient.BestHit(new[] { lp, single }, "Bob Dylan", "Hurricane")["id"].AsInt32, "Any kind; most owners");
        }


        [TestMethod]
        public async Task Client_Search_PrefersAReleaseWithTheTitle_OverAMasterWithout()
        {
            // As Discogs answered on 2026-12-15: the album's master is filed as vinyl, so a CD search finds only a bootleg's
            var handler = new FakeHttpHandler()
                .On("type=master", "{\"results\": [{\"id\": 1652948, \"title\": \"Enya - (2 In 1) Watermark / The Celts\"}]}")
                .On("type=release", "{\"results\": [{\"id\": 324316, \"master_id\": 27697, \"title\": \"Enya - Watermark\"}]}");

            using (var client = Client(handler))
                Assert.AreEqual(27697, (await client.SearchAsync("Enya", "Watermark", "CD", null, CancellationToken.None)).MasterId);
        }


        [TestMethod]
        public async Task Client_Search_TakesAMasterWithAnotherTitle_WhenNoReleaseHasIt()
        {
            var handler = new FakeHttpHandler()
                .On("type=master", "{\"results\": [{\"id\": 5, \"title\": \"X - Y And More\"}]}")
                .On("type=release", "{\"results\": [{\"id\": 6, \"master_id\": 7, \"title\": \"X - Y Again\"}]}");

            using (var client = Client(handler))
                Assert.AreEqual(5, (await client.SearchAsync("X", "Y", "CD", null, CancellationToken.None)).MasterId);

            Assert.HasCount(2, handler.Requests);
        }


        [TestMethod]
        public async Task Client_Search_FindsTheNameAReleaseCreditsTheArtistBy_Anywhere()
        {
            // As Discogs answered on 2026-12-15: the artist is filed as Bill Haley And His Comets; * marks another credit
            var handler = new FakeHttpHandler()
                .On("query=", "{\"results\": ["
                    + "{\"id\": 605746, \"title\": \"Bill Haley And His Comets - Rockin'\", \"community\": {\"have\": 99000}},"
                    + "{\"id\": 287041, \"title\": \"Bill Haley And The Comets* - Rockin'\", \"community\": {\"have\": 15530}}]}")
                .On("artist=", "{\"results\": []}");

            using (var client = Client(handler))
                Assert.AreEqual(287041, (await client.SearchAsync("Bill Haley & The Comets", "Rockin'", "Vinyl", null, CancellationToken.None)).MasterId);

            Assert.Contains("query=Bill Haley The Comets Rockin'", handler.Paths.Last());
        }


        [TestMethod]
        [DataRow("B. B. King", "artist=B.B. King", 2)]
        [DataRow("C. V. Jørgensen", "artist=C. V. Jørgensen", 4)]
        public async Task Client_Search_TriesInitialsTogetherAndApart(string artist, string spelling, int calls)
        {
            // As Discogs answered on 2026-12-15: it has the one artist without the space, the other with it
            var handler = new FakeHttpHandler()
                .On("type=release&" + spelling, $"{{\"results\": [{{\"id\": 8, \"master_id\": 9, \"title\": \"{artist} - Live\"}}]}}")
                .On("type=master&" + spelling, "{\"results\": []}")
                .On("database/search", "{\"results\": []}");

            using (var client = Client(handler))
                Assert.AreEqual(9, (await client.SearchAsync(artist, "Live", "CD", null, CancellationToken.None)).MasterId);

            Assert.HasCount(calls, handler.Requests);
        }


        [TestMethod]
        public async Task Client_Search_Anywhere_NeedsBothArtistAndTitle()
        {
            var handler = new FakeHttpHandler()
                .On("query=", "{\"results\": [{\"id\": 1, \"title\": \"Other - Y\"}, {\"id\": 2, \"title\": \"X - Y Live\"}]}")
                .On("artist=", "{\"results\": []}");

            using (var client = Client(handler))
                Assert.IsNull(await client.SearchAsync("X", "Y", "CD", null, CancellationToken.None));
        }


        [TestMethod]
        public async Task Client_SearchCompilation_NeedsTheVeryTitle()
        {
            var handler = new FakeHttpHandler().On("database/search", "{\"results\": [{\"id\": 848770, \"master_id\": 848770, \"title\": \"Various - Now Dance 3\"}]}");

            using (var client = Client(handler))
                Assert.IsNull(await client.SearchCompilationAsync("Now 3", "Vinyl", null, null, CancellationToken.None));

            Assert.Contains("artist=Various", handler.Paths[0]);
        }


        [TestMethod]
        public async Task Client_SearchCompilation_PrefersTheAlbumsYears()
        {
            var handler = new FakeHttpHandler()
                .On("type=master", "{\"results\": [{\"id\": 1, \"title\": \"Various - Irish Moments\", \"year\": \"2010\"}]}")
                .On("type=release", "{\"results\": ["
                    + "{\"id\": 26067112, \"master_id\": 0, \"title\": \"Various - Irish Moments\", \"year\": \"2003\", \"community\": {\"have\": 900}},"
                    + "{\"id\": 10694229, \"master_id\": 0, \"title\": \"Various - Irish Moments\", \"year\": \"1999\", \"community\": {\"have\": 21}}]}");

            using (var client = Client(handler))
            {
                Assert.AreEqual(10694229, (await client.SearchCompilationAsync("Irish Moments", "CD", null, new YearRange(1998, 2000), CancellationToken.None)).ReleaseId);
                Assert.AreEqual(1, (await client.SearchCompilationAsync("Irish Moments", "CD", null, new YearRange(1970, 1972), CancellationToken.None)).MasterId, "None from the years");
                Assert.AreEqual(1, (await client.SearchCompilationAsync("Irish Moments", "CD", null, null, CancellationToken.None)).MasterId, "No year known");
            }
        }

        [TestMethod]
        public async Task Client_Search_FallsBackToARelease_AndPrefersItsMaster()
        {
            var handler = new FakeHttpHandler()
                .On("type=master", "{\"results\": []}")
                .On("type=release", "{\"results\": [{\"id\": 555, \"master_id\": 777, \"title\": \"X - Y\"}]}");

            DiscogsSearchHit hit;

            using (var client = Client(handler))
                hit = await client.SearchAsync("X", "Y", null, null, CancellationToken.None);

            Assert.AreEqual(777, hit.MasterId);
            Assert.IsNull(hit.ReleaseId);
            Assert.DoesNotContain("format=", handler.Paths[0]);
        }


        [TestMethod]
        public async Task Client_Search_ReturnsAReleaseWithoutMaster()
        {
            var handler = new FakeHttpHandler()
                .On("type=master", "{\"results\": []}")
                .On("type=release", "{\"results\": [{\"id\": 555, \"master_id\": 0, \"title\": \"X - Y\"}]}");

            DiscogsSearchHit hit;

            using (var client = Client(handler))
                hit = await client.SearchAsync("X", "Y", "CD", null, CancellationToken.None);

            Assert.IsNull(hit.MasterId);
            Assert.AreEqual(555, hit.ReleaseId);
        }


        [TestMethod]
        public async Task Client_Search_ReturnsNull_WhenNothingIsFound()
        {
            var handler = new FakeHttpHandler().On("database/search", "{\"results\": []}");

            using (var client = Client(handler))
                Assert.IsNull(await client.SearchAsync("X", "Y", "CD", null, CancellationToken.None));
        }


        [TestMethod]
        public async Task Client_Versions_AsksForOneCountry_AndPutsTheMostOwnedFirst()
        {
            // As Discogs answers: the format is one text, the owners are under stats.community
            var handler = new FakeHttpHandler().On("masters/10362/versions", "{\"versions\": ["
                + "{\"id\": 1873013, \"country\": \"UK\", \"released\": \"1973\", \"format\": \"LP, Album\", \"stats\": {\"community\": {\"in_collection\": 900}}},"
                + "{\"id\": 2, \"country\": \"UK\", \"released\": \"1979-05-01\", \"format\": \"LP, Album, Reissue\", \"stats\": {\"community\": {\"in_wantlist\": 7000, \"in_collection\": 5000}}},"
                + "{\"id\": 3, \"country\": \"UK\", \"released\": \"\"}]}");

            IReadOnlyList<DiscogsVersion> versions;

            using (var client = Client(handler))
                versions = await client.GetVersionsAsync(10362, "Vinyl", "UK", CancellationToken.None);

            CollectionAssert.AreEqual(new[] { 2, 1873013, 3 }, versions.Select(v => v.Id).ToList());
            Assert.AreEqual("UK", versions[0].Country);
            Assert.AreEqual(1979, versions[0].Year);
            Assert.AreEqual(5000L, versions[0].Owners);
            Assert.AreEqual(7000L, versions[0].Wanted);
            Assert.IsTrue(versions[0].IsCollectorsItem);
            Assert.IsFalse(versions[1].IsCollectorsItem);
            CollectionAssert.AreEqual(new[] { "LP", "Album", "Reissue" }, versions[0].Descriptions.ToList());
            Assert.IsNull(versions[2].Year);
            Assert.IsEmpty(versions[2].Descriptions);

            var path = handler.Paths.Single();

            foreach (var part in new[] { "format=Vinyl", "country=UK", "per_page=100" })
                Assert.Contains(part, path);

            Assert.DoesNotContain("sort", path);
        }


        [TestMethod]
        public async Task Client_Versions_AreEmpty_ForAnUnknownMaster()
        {
            using (var client = Client(new FakeHttpHandler()))
                Assert.IsEmpty(await client.GetVersionsAsync(1, "Vinyl", "UK", CancellationToken.None));
        }


        [TestMethod]
        public async Task Client_PriceSuggestions_AreReadPerCondition()
        {
            var handler = new FakeHttpHandler().On("marketplace/price_suggestions/1873013", _suggestions);

            IReadOnlyDictionary<string, DiscogsPrice> prices;

            using (var client = Client(handler))
                prices = await client.GetPriceSuggestionsAsync(1873013, CancellationToken.None);

            Assert.HasCount(3, prices);
            Assert.AreEqual("EUR", prices["Very Good Plus (VG+)"].Currency);
            Assert.AreEqual(9.7973057m, prices["Very Good Plus (VG+)"].Value);
        }


        [TestMethod]
        public async Task Client_PriceSuggestions_AreEmpty_WhenDiscogsHasNone()
        {
            var handler = new FakeHttpHandler().On("marketplace/price_suggestions/", "{}");

            using (var client = Client(handler))
                Assert.IsEmpty(await client.GetPriceSuggestionsAsync(1, CancellationToken.None));
        }


        [TestMethod]
        public async Task Client_RetriesAfterTooManyRequests_AfterAWholeWindow()
        {
            var handler = new FakeHttpHandler().OnSequence("marketplace/price_suggestions/",
                () => FakeHttpHandler.Response((HttpStatusCode)429, "{\"message\": \"You are making requests too quickly.\"}"),
                () => FakeHttpHandler.Response(HttpStatusCode.OK, _suggestions));

            IReadOnlyDictionary<string, DiscogsPrice> prices;

            using (var client = Client(handler))
                prices = await client.GetPriceSuggestionsAsync(1, CancellationToken.None);

            Assert.HasCount(3, prices);
            Assert.HasCount(2, handler.Requests);
            CollectionAssert.AreEqual(new[] { DiscogsClient.TooManyRequestsPause }, _waits);
        }


        [TestMethod]
        public async Task Client_GivesUp_AfterMaxAttempts()
        {
            var handler = new FakeHttpHandler().On("marketplace/price_suggestions/", "{\"message\": \"Server error\"}", HttpStatusCode.InternalServerError);

            using (var client = Client(handler))
            {
                var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => client.GetPriceSuggestionsAsync(1, CancellationToken.None));

                Assert.Contains("HTTP 500", ex.Message);
            }

            Assert.HasCount(DiscogsClient.MaxAttempts, handler.Requests);
        }


        [TestMethod]
        public async Task Client_ABadToken_StopsWithAHint_WithoutTheToken()
        {
            var handler = new FakeHttpHandler().On("database/search", "{\"message\": \"You must authenticate to access this resource.\"}", HttpStatusCode.Unauthorized);

            using (var client = Client(handler))
            {
                var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => client.SearchAsync("X", "Y", null, null, CancellationToken.None));

                Assert.Contains("[Discogs] Token", ex.Message);
                Assert.Contains("You must authenticate", ex.Message);
                Assert.DoesNotContain(_token, ex.Message);
            }

            Assert.HasCount(1, handler.Requests);
        }


        [TestMethod]
        public async Task Client_ReportsRemainingCallsToTheLimiter()
        {
            var handler = new FakeHttpHandler().On("database/search", "{\"results\": []}", remaining: 1);

            using (var client = Client(handler))
                await client.SearchAsync("X", "Y", null, null, CancellationToken.None);

            // Each search left 1 call, so each of the three after the first waited for the back-off
            CollectionAssert.AreEqual(Enumerable.Repeat(RateLimiter.LowRemainingPause, 3).ToList(), _waits);
        }


        [TestMethod]
        public void Client_RefusesAnEmptyToken()
        {
            Assert.ThrowsExactly<ArgumentException>(() => new DiscogsClient(" ", Limiter()));
        }


        // DiscogsPriceFetcher

        private static FakeHttpHandler DarkSideHandler()
        {
            return new FakeHttpHandler()
                .On("type=master", "{\"results\": [{\"id\": 10362, \"title\": \"Pink Floyd - The Dark Side Of The Moon\"}]}")
                .On("country=US", "{\"versions\": [{\"id\": 11, \"released\": \"1973\"}, {\"id\": 12, \"released\": \"1976\"}]}")
                .On("country=Denmark", "{\"versions\": []}")
                .On("country=Europe", "{\"versions\": [{\"id\": 11, \"released\": \"1973\"}, {\"id\": 12, \"released\": \"1976\"}]}")
                .On("country=UK", "{\"versions\": [{\"id\": 21, \"released\": \"1973\"}, {\"id\": 22, \"released\": \"1981\"}]}")
                .On("price_suggestions/11", _suggestions)
                .On("price_suggestions/21", "{\"Very Good Plus (VG+)\": {\"currency\": \"EUR\", \"value\": 20.5}}")
                .On("price_suggestions/12", "{}");
        }


        [TestMethod]
        public async Task Fetcher_FindsPicksAndPricesAnAlbum()
        {
            var handler = DarkSideHandler();
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings(), true, () => _now).FetchAsync(Album(), null, CancellationToken.None);

            var match = result.Match;

            Assert.AreEqual(10362, match.MasterId);
            Assert.AreEqual("Vinyl", match.Format);
            Assert.AreEqual("https://www.discogs.com/shop/list?master=10362&formatName=Vinyl", match.Url);
            CollectionAssert.AreEqual(new[] { 11, 21, 12 }, match.ReleaseIds, "Denmark has none, so US and UK make up for it");
            Assert.AreEqual("US,Denmark,UK|1965-1982|3|collectors," + string.Join(",", ReportSettings.DefaultDiscogsSkipKinds) + "|" + DiscogsPriceFetcher.MatchRules, match.Selection);
            Assert.AreEqual(string.Empty, match.Issue ?? string.Empty);
            Assert.AreEqual(string.Empty, match.Note);

            Assert.HasCount(2, result.Quotes, "Release 12 has no suggestion");
            Assert.AreEqual(9.80m, result.Quotes[0].Value);
            Assert.AreEqual("VG+", result.Quotes[0].Condition);
            Assert.AreEqual("EUR", result.Quotes[0].Currency);
            Assert.AreEqual(match.AlbumKey, result.Quotes[1].AlbumKey);
        }


        [TestMethod]
        public async Task Fetcher_ReusesAKnownMatch_WithoutSearching()
        {
            var handler = DarkSideHandler();
            var known = new PriceMatch { MasterId = 10362, Format = "Vinyl", Selection = DiscogsPriceFetcher.CreateSelection(Settings(), "Vinyl"), ReleaseIds = new List<int> { 21 }, Url = "u" };
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(Album(), known, CancellationToken.None);

            Assert.HasCount(1, handler.Requests);
            Assert.Contains("price_suggestions/21", handler.Paths.Single());
            Assert.AreEqual(20.5m, result.Quotes.Single().Value);
            Assert.AreEqual("u", result.Match.Url);
        }


        [TestMethod]
        public async Task Fetcher_PicksAgain_WithoutSearching_WhenTheSettingsChanged()
        {
            var handler = DarkSideHandler();
            var known = new PriceMatch { MasterId = 10362, Format = "Vinyl", Selection = "Denmark,Europe,UK||3||" + DiscogsPriceFetcher.MatchRules, ReleaseIds = new List<int> { 99 }, Url = "u" };
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(Album(), known, CancellationToken.None);

            Assert.IsFalse(handler.Paths.Any(p => p.Contains("database/search")));
            CollectionAssert.AreEqual(new[] { 11, 21, 12 }, result.Match.ReleaseIds);
            Assert.AreEqual(DiscogsPriceFetcher.CreateSelection(Settings(), "Vinyl"), result.Match.Selection);
            Assert.AreEqual("https://www.discogs.com/shop/list?master=10362&formatName=Vinyl", result.Match.Url);
        }


        [TestMethod]
        public async Task Fetcher_SearchesAgain_WhenTheAlbumWasMatchedByOlderRules()
        {
            var handler = DarkSideHandler();
            var known = new PriceMatch { MasterId = 1, Format = "Vinyl", Selection = "US,Denmark,UK|1965-1982|3|collectors", ReleaseIds = new List<int> { 99 } };
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(Album(), known, CancellationToken.None);

            Assert.AreEqual(10362, result.Match.MasterId);
        }


        [TestMethod]
        public async Task Fetcher_UsesAPinnedMaster_WithoutSearching()
        {
            var handler = DarkSideHandler();
            var settings = Settings("[Discogs]\nMasters=Other / Album: 5; pink floyd / the dark side of the moon: 10362\n");
            AlbumPriceResult first, second;

            using (var client = Client(handler))
            {
                var fetcher = new DiscogsPriceFetcher(client, settings, true);

                first = await fetcher.FetchAsync(Album(), new PriceMatch { MasterId = 1, Format = "Vinyl", Selection = DiscogsPriceFetcher.CreateSelection(settings, "Vinyl"), ReleaseIds = new List<int> { 99 } }, CancellationToken.None);

                var calls = handler.Requests.Count;

                second = await fetcher.FetchAsync(Album(), first.Match, CancellationToken.None);

                Assert.HasCount(calls + first.Match.ReleaseIds.Count, handler.Requests, "The second time only the prices are fetched");
            }

            Assert.IsFalse(handler.Paths.Any(p => p.Contains("database/search")));
            Assert.AreEqual(10362, first.Match.MasterId);
            CollectionAssert.AreEqual(new[] { 11, 21, 12 }, first.Match.ReleaseIds);
            CollectionAssert.AreEqual(first.Match.ReleaseIds, second.Match.ReleaseIds);
        }


        [TestMethod]
        public async Task Fetcher_SearchesAgain_WhenThePinIsRemoved()
        {
            var handler = DarkSideHandler();
            var known = new PriceMatch { MasterId = 1, Format = "Vinyl", Selection = DiscogsPriceFetcher.CreateSelection(Settings(), "Vinyl") + "|pinned", ReleaseIds = new List<int> { 99 } };
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(Album(), known, CancellationToken.None);

            Assert.AreEqual(10362, result.Match.MasterId);
        }


        [TestMethod]
        public async Task Fetcher_SearchesWithoutDiscAndEdition()
        {
            var handler = DarkSideHandler();

            using (var client = Client(handler))
                await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(Album(album: "The Dark Side Of The Moon (Deluxe Edition) (LP 1)"), null, CancellationToken.None);

            Assert.Contains("release_title=The Dark Side Of The Moon&", handler.Paths[0]);
        }


        [TestMethod]
        public async Task Fetcher_MatchesACompilationOnItsTitle_AndPrefersItsYears()
        {
            var handler = new FakeHttpHandler()
                .On("type=master", "{\"results\": [{\"id\": 50, \"title\": \"Various - Hits 2\", \"year\": \"1972\"}]}")
                .On("country=US", "{\"versions\": ["
                    + "{\"id\": 1, \"released\": \"1980\", \"format\": \"LP\", \"stats\": {\"community\": {\"in_collection\": 900}}},"
                    + "{\"id\": 2, \"released\": \"1973\", \"format\": \"LP\", \"stats\": {\"community\": {\"in_collection\": 10}}}]}")
                .On("versions", "{\"versions\": []}")
                .On("price_suggestions/", _suggestions);
            var album = Album("(Multiple Artists)", "Hits 2");
            AlbumPriceResult result;

            album.Year = "1972";

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(album, null, CancellationToken.None);

            CollectionAssert.AreEqual(new[] { 2 }, result.Match.ReleaseIds);
            Assert.AreEqual("compilation, matched on title", result.Match.Note);
            Assert.EndsWith("|1971-1973", result.Match.Selection);
        }


        [TestMethod]
        public async Task Fetcher_NotesATitleThatDiffers_AndKeepsTheNote_WhenItPicksAgain()
        {
            var handler = new FakeHttpHandler()
                .On("type=master", "{\"results\": [{\"id\": 10362, \"title\": \"Pink Floyd - Dark Side; Live\"}]}")
                .On("type=release", "{\"results\": []}")
                .On("versions", "{\"versions\": [{\"id\": 11, \"released\": \"1973\"}]}")
                .On("price_suggestions/", _suggestions);
            AlbumPriceResult found, pickedAgain, pinned;

            using (var client = Client(handler))
            {
                found = await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(Album(), null, CancellationToken.None);
                pickedAgain = await new DiscogsPriceFetcher(client, Settings("[Discogs]\nMaxReleases=1\n"), true).FetchAsync(Album(), found.Match, CancellationToken.None);
                pinned = await new DiscogsPriceFetcher(client, Settings("[Discogs]\nMasters=Pink Floyd / The Dark Side Of The Moon: 10362\n"), true).FetchAsync(Album(), found.Match, CancellationToken.None);
            }

            Assert.AreEqual("title differs: Dark Side, Live", found.Match.Note);
            Assert.AreEqual(found.Match.Note, pickedAgain.Match.Note);
            Assert.AreEqual(string.Empty, pinned.Match.Note, "The user has confirmed it");
        }


        [TestMethod]
        [DataRow("{\"id\": 5, \"master_id\": 0, \"title\": \"Various - Hits 2\", \"year\": \"1972\"}", "1985", "; other year: 1972")]
        [DataRow("{\"id\": 5, \"master_id\": 0, \"title\": \"Various - Hits 2\", \"year\": \"1984\"}", "1985", "")]
        [DataRow("{\"id\": 5, \"master_id\": 0, \"title\": \"Various - Hits 2\"}", "1985", "")]
        [DataRow("{\"id\": 5, \"master_id\": 0, \"title\": \"Various - Hits 2\", \"year\": \"1972\"}", "", "")]
        [DataRow("{\"id\": 5, \"master_id\": 50, \"title\": \"Various - Hits 2\", \"year\": \"1972\"}", "1985", "; other year: 1970-1972")]
        public async Task Fetcher_NotesACompilationFromAnotherYear(string release, string year, string note)
        {
            var handler = new FakeHttpHandler()
                .On("type=master", "{\"results\": []}")
                .On("type=release", "{\"results\": [" + release + "]}")
                .On("versions", "{\"versions\": [{\"id\": 1, \"released\": \"1972\"}, {\"id\": 2, \"released\": \"1970\"}]}")
                .On("price_suggestions/", _suggestions);
            var album = Album("(Multiple Artists)", "Hits 2");
            AlbumPriceResult result;

            album.Year = year;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(album, null, CancellationToken.None);

            Assert.AreEqual("compilation, matched on title" + note, result.Match.Note);
        }


        [TestMethod]
        [DataRow("1972", 1971, 1973)]
        [DataRow("1955-1972", null, null)]
        [DataRow("", null, null)]
        public void YearsAround_NeedsOneYear(string year, int? from, int? to)
        {
            var years = DiscogsPriceFetcher.YearsAround(year);

            Assert.AreEqual(from, years?.From);
            Assert.AreEqual(to, years?.To);
        }


        [TestMethod]
        public async Task Fetcher_DoesNotSearchForAnUnknownAlbum()
        {
            var handler = DarkSideHandler();
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(Album(album: "Unknown Album"), null, CancellationToken.None);

            Assert.AreEqual("album title unknown", result.Match.Issue);
            Assert.IsEmpty(handler.Requests);
        }


        [TestMethod]
        public async Task Fetcher_SearchesAgain_WhenTheFormatChanged()
        {
            var handler = DarkSideHandler();
            var known = new PriceMatch { MasterId = 1, Format = "Vinyl/7\"", Selection = DiscogsPriceFetcher.CreateSelection(Settings(), "Vinyl"), ReleaseIds = new List<int> { 99 } };
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(Album(), known, CancellationToken.None);

            Assert.IsTrue(handler.Paths.Any(p => p.Contains("database/search")));
            Assert.AreEqual(10362, result.Match.MasterId);
        }


        [TestMethod]
        public async Task Fetcher_PricesAnLp_FromLpsOfItsYears_MostOwnedFirst()
        {
            var handler = new FakeHttpHandler()
                .On("type=master", "{\"results\": [{\"id\": 10362, \"title\": \"Pink Floyd - The Dark Side Of The Moon\", \"format\": [\"Vinyl\", \"LP\"]}]}")
                .On("country=US", "{\"versions\": ["
                    + "{\"id\": 1, \"released\": \"1973\", \"format\": \"7\\\", Single\", \"stats\": {\"community\": {\"in_collection\": 9000}}},"
                    + "{\"id\": 2, \"released\": \"1973\", \"format\": \"LP, Album\", \"stats\": {\"community\": {\"in_collection\": 100}}},"
                    + "{\"id\": 3, \"released\": \"1978\", \"format\": \"LP, Album\", \"stats\": {\"community\": {\"in_collection\": 700}}},"
                    + "{\"id\": 4, \"released\": \"2016\", \"format\": \"LP, Album, Reissue\", \"stats\": {\"community\": {\"in_collection\": 8000}}}]}")
                .On("versions", "{\"versions\": []}")
                .On("price_suggestions/", _suggestions);
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(Album(media: "LP"), null, CancellationToken.None);

            Assert.AreEqual("Vinyl/LP", result.Match.Format);
            CollectionAssert.AreEqual(new[] { 3, 2 }, result.Match.ReleaseIds, "LPs from 1965-1982 only, the most owned first");
            CollectionAssert.AreEqual(new[] { "1978", "1973" }, result.Match.ReleaseLabels, "No country in the answer");
            Assert.Contains("format=Vinyl", handler.Paths[0]);
        }


        [TestMethod]
        public async Task Fetcher_UsesTheConditionFromTheSettings()
        {
            var handler = DarkSideHandler();
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings("[Prices]\nCondition=NM\n"), true).FetchAsync(Album(), null, CancellationToken.None);

            Assert.AreEqual(12.81m, result.Quotes.Single().Value);
            Assert.AreEqual("NM", result.Quotes.Single().Condition);
        }


        [TestMethod]
        public async Task Fetcher_SearchesAnyFormat_WithoutTheMediaColumn()
        {
            var handler = DarkSideHandler();
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings(), false).FetchAsync(Album(media: string.Empty), null, CancellationToken.None);

            Assert.IsFalse(handler.Paths.Any(p => p.Contains("format=")));
            Assert.AreEqual("https://www.discogs.com/shop/list?master=10362", result.Match.Url);
        }


        [TestMethod]
        public async Task Fetcher_DoesNotPriceAnExcludedAlbum_AndSearchesAgain_WhenItNoLongerIs()
        {
            var handler = DarkSideHandler();
            AlbumPriceResult excluded, again;

            using (var client = Client(handler))
            {
                excluded = await new DiscogsPriceFetcher(client, Settings("[Discogs]\nMasters=Pink Floyd / The Dark Side Of The Moon: 0\n"), true).FetchAsync(Album(), null, CancellationToken.None);

                Assert.IsEmpty(handler.Requests);

                again = await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(Album(), excluded.Match, CancellationToken.None);
            }

            Assert.AreEqual("not priced: excluded in MCReporting.ini", excluded.Match.Issue);
            Assert.IsEmpty(excluded.Quotes);
            Assert.AreEqual(10362, again.Match.MasterId);
        }


        [TestMethod]
        [DataRow("Internet", "not priced: media \"Internet\" has no Discogs format")]
        [DataRow("CD + Vinyl", "more than one media")]
        [DataRow("(none)", "not priced: media \"(none)\" has no Discogs format")]
        public async Task Fetcher_SkipsMediaItCannotPrice_WithoutCallingDiscogs(string media, string issue)
        {
            var handler = DarkSideHandler();
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(Album(media: media), null, CancellationToken.None);

            Assert.AreEqual(issue, result.Match.Issue);
            Assert.IsEmpty(handler.Requests);
        }


        [TestMethod]
        public async Task Fetcher_TakesFormatsFromTheSettings()
        {
            var handler = DarkSideHandler();
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings("[Discogs]\nFormats=Plade:Vinyl\n"), true).FetchAsync(Album(media: "plade"), null, CancellationToken.None);

            Assert.AreEqual("Vinyl", result.Match.Format);
            Assert.HasCount(2, result.Quotes);
        }


        [TestMethod]
        public async Task Fetcher_ReportsNoMatch()
        {
            var handler = new FakeHttpHandler().On("database/search", "{\"results\": []}");
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(Album(), null, CancellationToken.None);

            Assert.AreEqual("no match", result.Match.Issue);
            Assert.IsEmpty(result.Quotes);
        }


        [TestMethod]
        public async Task Fetcher_ReportsNoReleaseInTheFormat_ButKeepsTheLink()
        {
            var handler = new FakeHttpHandler()
                .On("type=master", "{\"results\": [{\"id\": 10362}]}")
                .On("versions", "{\"versions\": []}");
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(Album(), null, CancellationToken.None);

            Assert.AreEqual("no Vinyl release", result.Match.Issue);
            Assert.AreEqual(10362, result.Match.MasterId);
            Assert.StartsWith("https://www.discogs.com/shop/list?master=10362", result.Match.Url);
        }


        [TestMethod]
        public async Task Fetcher_UsesReleasesFromAnyCountry_WhenTheChosenHaveNone_AndSaysSo()
        {
            // The fake takes the first rule that matches, so the last answers the call without a country
            var handler = new FakeHttpHandler()
                .On("type=master", "{\"results\": [{\"id\": 46491, \"title\": \"Pink Floyd - The Dark Side Of The Moon\"}]}")
                .On("country=", "{\"versions\": []}")
                .On("versions", "{\"versions\": ["
                    + "{\"id\": 1, \"country\": \"Canada\", \"released\": \"1975\", \"format\": \"LP\", \"stats\": {\"community\": {\"in_collection\": 5}}},"
                    + "{\"id\": 2, \"country\": \"Japan\", \"released\": \"1990\", \"format\": \"LP\", \"stats\": {\"community\": {\"in_collection\": 50}}}]}")
                .On("price_suggestions/", _suggestions);
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(Album(), null, CancellationToken.None);

            CollectionAssert.AreEqual(new[] { 1 }, result.Match.ReleaseIds, "The years still apply");
            Assert.AreEqual("no US/Denmark/UK release, used others", result.Match.Note);
            Assert.HasCount(1, result.Quotes);
        }


        [TestMethod]
        public async Task Fetcher_ByDefault_PricesTheMostOwnedReleases_OfAnyCountryAndYear()
        {
            var handler = new FakeHttpHandler()
                .On("type=master", "{\"results\": [{\"id\": 46491, \"title\": \"Pink Floyd - The Dark Side Of The Moon\"}]}")
                .On("versions", "{\"versions\": ["
                    + "{\"id\": 1, \"country\": \"Canada\", \"released\": \"1975\", \"format\": \"LP\", \"stats\": {\"community\": {\"in_collection\": 5}}},"
                    + "{\"id\": 2, \"country\": \"Japan\", \"released\": \"1990\", \"format\": \"LP\", \"stats\": {\"community\": {\"in_collection\": 50}}}]}")
                .On("price_suggestions/", _suggestions);
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, DefaultSettings(), true).FetchAsync(Album(), null, CancellationToken.None);

            CollectionAssert.AreEqual(new[] { 2, 1 }, result.Match.ReleaseIds, "Any year, the most owned first");
            Assert.AreEqual(string.Empty, result.Match.Note, "No countries were asked for, so none are missing");
            Assert.IsFalse(handler.Paths.Any(p => p.Contains("country=")), "One call for the versions, of any country");
        }


        [TestMethod]
        public async Task Fetcher_ReportsAMissingArtist_WithoutCallingDiscogs()
        {
            var handler = DarkSideHandler();
            AlbumPriceResult result;

            using (var client = Client(handler))
                result = await new DiscogsPriceFetcher(client, Settings(), true).FetchAsync(Album(artist: AlbumBuilder.None), null, CancellationToken.None);

            Assert.AreEqual("artist or album missing", result.Match.Issue);
            Assert.IsEmpty(handler.Requests);
        }


        private static DiscogsVersion Version(int id, string released, long owners, params string[] descriptions)
            => new DiscogsVersion { Id = id, Released = released, Owners = owners, Descriptions = descriptions };


        [TestMethod]
        public void SelectVersions_KeepsTheKindAndYears_MostOwnedFirst()
        {
            var perCountry = new IReadOnlyList<DiscogsVersion>[]
            {
                new[] { Version(1, "1973", 10, "LP"), Version(2, "1977", 50, "LP"), Version(3, "1977", 90, "7\""), Version(4, "2016", 99, "LP") },
                new DiscogsVersion[0],
            };

            var kept = DiscogsPriceFetcher.SelectVersions(perCountry, new DiscogsFormat("Vinyl", "LP"), new YearRange(1965, 1982), null, out var note);

            CollectionAssert.AreEqual(new[] { 2, 1 }, kept[0].Select(v => v.Id).ToList());
            Assert.IsEmpty(kept[1]);
            Assert.AreEqual(string.Empty, note);
        }


        [TestMethod]
        public void SelectVersions_LeavesOutCollectorsItems_UnlessThereIsNothingElse()
        {
            // As Discogs answered on 2026-12-13 for The Dark Side Of The Moon: the only Danish LP is wanted by 551, owned by 48
            var danish = new DiscogsVersion { Id = 28569415, Released = "1973", Owners = 48, Wanted = 551, Descriptions = new[] { "LP" } };
            var british = new DiscogsVersion { Id = 1873013, Released = "1973", Owners = 32701, Wanted = 20801, Descriptions = new[] { "LP" } };
            var format = new DiscogsFormat("Vinyl", "LP");

            var kept = DiscogsPriceFetcher.SelectVersions(new IReadOnlyList<DiscogsVersion>[] { new[] { danish }, new[] { british } }, format, null, v => v.IsCollectorsItem, out var note);

            Assert.IsEmpty(kept[0]);
            CollectionAssert.AreEqual(new[] { 1873013 }, kept[1].Select(v => v.Id).ToList());
            Assert.AreEqual(string.Empty, note);

            kept = DiscogsPriceFetcher.SelectVersions(new IReadOnlyList<DiscogsVersion>[] { new[] { danish } }, format, null, v => v.IsCollectorsItem, out note);

            CollectionAssert.AreEqual(new[] { 28569415 }, kept[0].Select(v => v.Id).ToList(), "Nothing else");
            Assert.AreEqual(string.Empty, note);
        }


        [TestMethod]
        public async Task Fetcher_LeavesOutSpecialReleases_AsTheSettingsSay()
        {
            // As Discogs answered on 2026-12-13: the 1979 Mobile Fidelity edition is popular, but no BX copy
            var versions = "{\"versions\": ["
                + "{\"id\": 367104, \"released\": \"1973\", \"format\": \"LP, Album\", \"stats\": {\"community\": {\"in_wantlist\": 14902, \"in_collection\": 52918}}},"
                + "{\"id\": 416621, \"released\": \"1979\", \"format\": \"LP, Album, Limited Edition, Reissue\", \"stats\": {\"community\": {\"in_wantlist\": 4717, \"in_collection\": 10166}}},"
                + "{\"id\": 9, \"released\": \"1975\", \"format\": \"LP, Album\", \"stats\": {\"community\": {\"in_wantlist\": 900, \"in_collection\": 800}}},"
                + "{\"id\": 7722180, \"released\": \"1973\", \"format\": \"LP, Album, Stereo\", \"stats\": {\"community\": {\"in_wantlist\": 2711, \"in_collection\": 5932}}}]}";

            async Task<IReadOnlyList<int>> Pick(string ini)
            {
                var handler = new FakeHttpHandler()
                    .On("type=master", "{\"results\": [{\"id\": 10362, \"title\": \"Pink Floyd - The Dark Side Of The Moon\"}]}")
                    .On("country=US", versions)
                    .On("versions", "{\"versions\": []}")
                    .On("price_suggestions/", _suggestions);

                using (var client = Client(handler))
                    return (await new DiscogsPriceFetcher(client, Settings("[Discogs]\nReleases.Vinyl=US\n" + ini), true).FetchAsync(Album(media: "LP"), null, CancellationToken.None)).Match.ReleaseIds;
            }

            CollectionAssert.AreEqual(new[] { 367104, 7722180 }, (await Pick(string.Empty)).ToList(), "The defaults leave out both");
            CollectionAssert.AreEqual(new[] { 367104, 7722180, 9 }, (await Pick("SkipCollectorsItems=No\n")).ToList());
            CollectionAssert.AreEqual(new[] { 367104, 416621, 7722180 }, (await Pick("SkipKinds=-\n")).ToList());
            CollectionAssert.AreEqual(new[] { 367104, 416621, 7722180 }, (await Pick("SkipKinds=Picture Disc\n")).ToList());
        }


        [TestMethod]
        public void SelectVersions_LetsGoOfTheYears_ThenTheKind_AndSaysSo()
        {
            var reissues = new IReadOnlyList<DiscogsVersion>[] { new[] { Version(1, "2016", 10, "LP"), Version(2, "1977", 50, "7\"") } };
            var singles = new IReadOnlyList<DiscogsVersion>[] { new[] { Version(2, "1977", 50, "7\"") } };

            var kept = DiscogsPriceFetcher.SelectVersions(reissues, new DiscogsFormat("Vinyl", "LP"), new YearRange(1965, 1982), null, out var note);

            CollectionAssert.AreEqual(new[] { 1 }, kept[0].Select(v => v.Id).ToList());
            Assert.AreEqual("no release from 1965-1982, used others", note);

            kept = DiscogsPriceFetcher.SelectVersions(singles, new DiscogsFormat("Vinyl", "LP"), new YearRange(1965, 1982), null, out note);

            CollectionAssert.AreEqual(new[] { 2 }, kept[0].Select(v => v.Id).ToList());
            Assert.AreEqual("no LP release, used others", note);

            kept = DiscogsPriceFetcher.SelectVersions(new IReadOnlyList<DiscogsVersion>[] { new DiscogsVersion[0] }, null, null, null, out note);

            Assert.IsEmpty(kept[0]);
            Assert.AreEqual(string.Empty, note);
        }


        [TestMethod]
        [DataRow("Vinyl/LP", "Vinyl", "LP")]
        [DataRow(" Vinyl / 7\" ", "Vinyl", "7\"")]
        [DataRow("CD", "CD", "")]
        public void DiscogsFormat_ParsesFormatAndKind(string text, string format, string kind)
        {
            Assert.IsTrue(DiscogsFormat.TryParse(text, out var parsed));
            Assert.AreEqual(format, parsed.Format);
            Assert.AreEqual(kind, parsed.Kind);
            Assert.IsTrue(parsed.HasKind(new[] { "lp", "7\"", "Album" }));
            Assert.AreEqual(parsed.HasKind(new[] { "Album" }), kind.Length == 0);
        }


        [TestMethod]
        [DataRow("")]
        [DataRow("Vinyl/")]
        [DataRow("/LP")]
        public void DiscogsFormat_RefusesBadText(string text)
        {
            Assert.IsFalse(DiscogsFormat.TryParse(text, out _));
        }


        [TestMethod]
        [DataRow("1965-1982", 1965, 1982, "1965-1982")]
        [DataRow("1982-", 1982, null, "1982-")]
        [DataRow(" - 1982", null, 1982, "-1982")]
        [DataRow("1975", 1975, 1975, "1975")]
        [DataRow("-", null, null, "-")]
        public void YearRange_ParsesOpenAndClosedRanges(string text, int? from, int? to, string shown)
        {
            Assert.IsTrue(YearRange.TryParse(text, out var range));
            Assert.AreEqual(from, range.From);
            Assert.AreEqual(to, range.To);
            Assert.AreEqual(shown, range.ToString());
        }


        [TestMethod]
        [DataRow("")]
        [DataRow("1982-1965")]
        [DataRow("65-82")]
        [DataRow("1965-1982-1990")]
        public void YearRange_RefusesBadText(string text)
        {
            Assert.IsFalse(YearRange.TryParse(text, out _));
        }


        [TestMethod]
        public void YearRange_ContainsKnownYearsOnly_UnlessAny()
        {
            var range = new YearRange(1965, 1982);

            Assert.IsTrue(range.Contains(1965));
            Assert.IsTrue(range.Contains(1982));
            Assert.IsFalse(range.Contains(1983));
            Assert.IsFalse(range.Contains(null), "An unknown year");
            Assert.IsTrue(new YearRange(null, null).Contains(null));
            Assert.AreEqual(1973, YearRange.ReleaseYear("1973-03-01"));
            Assert.IsNull(YearRange.ReleaseYear("0"));
        }


        [TestMethod]
        public void PickReleases_TakesOneFromEachCountryFirst_ThenFillsUp()
        {
            IReadOnlyList<DiscogsVersion> V(params int[] ids) => ids.Select(i => new DiscogsVersion { Id = i }).ToList();

            CollectionAssert.AreEqual(new[] { 1, 11, 21 }, DiscogsPriceFetcher.PickReleases(new[] { V(1, 2), V(11, 12), V(21, 22) }, 3).ToList());
            CollectionAssert.AreEqual(new[] { 11, 21, 12 }, DiscogsPriceFetcher.PickReleases(new[] { V(), V(11, 12), V(21, 22) }, 3).ToList());
            CollectionAssert.AreEqual(new[] { 21, 22, 23 }, DiscogsPriceFetcher.PickReleases(new[] { V(), V(), V(21, 22, 23) }, 3).ToList());
            CollectionAssert.AreEqual(new[] { 1, 2 }, DiscogsPriceFetcher.PickReleases(new[] { V(1), V(1, 2) }, 3).ToList(), "No repeats");
            Assert.IsEmpty(DiscogsPriceFetcher.PickReleases(new[] { V(), V() }, 3));
        }


        [TestMethod]
        public void CreateUrl_LinksAReleaseWithoutMaster_ToItsPage()
        {
            Assert.AreEqual("https://www.discogs.com/release/555", DiscogsPriceFetcher.CreateUrl(null, 555, "CD"));
            Assert.AreEqual(string.Empty, DiscogsPriceFetcher.CreateUrl(null, null, "CD"));
        }


        // DiscogsCondition and PriceSpan

        [TestMethod]
        [DataRow("VG+", "Very Good Plus (VG+)")]
        [DataRow(" vg+ ", "Very Good Plus (VG+)")]
        [DataRow("Near Mint (NM or M-)", "Near Mint (NM or M-)")]
        [DataRow("nm", "Near Mint (NM or M-)")]
        public void Condition_ParsesCodesAndNames(string text, string name)
        {
            Assert.IsTrue(DiscogsCondition.TryParse(text, out var condition));
            Assert.AreEqual(name, condition.Name);
        }


        [TestMethod]
        public void Condition_RefusesUnknownGrades()
        {
            Assert.IsFalse(DiscogsCondition.TryParse("Excellent", out _));
            Assert.IsFalse(DiscogsCondition.TryParse(null, out _));
        }


        [TestMethod]
        public void PriceSpan_FormatsNoneOneAndSeveral()
        {
            var danish = CultureInfo.GetCultureInfo("da-DK");

            Assert.AreEqual(string.Empty, PriceSpan.Format(Array.Empty<decimal>(), danish));
            Assert.AreEqual("350", PriceSpan.Format(new[] { 349.6m }, danish));
            Assert.AreEqual("120 - 1.480", PriceSpan.Format(new[] { 480m, 120.4m, 1480m }, danish));
            Assert.AreEqual("75", PriceSpan.Format(new[] { 74.5m, 75.4m }, danish), "Both round to 75");
        }

    }

}
