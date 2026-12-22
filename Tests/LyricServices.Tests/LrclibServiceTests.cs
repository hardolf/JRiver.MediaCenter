// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using MediaCenter.LyricsFinder.Model;
using MediaCenter.LyricsFinder.Model.LyricServices;
using MediaCenter.McWs;
using MediaCenter.SharedComponents;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Newtonsoft.Json;


namespace MediaCenter.LyricsFinder.ServiceTests
{

    /// <summary>
    /// Unit tests of <see cref="LrclibService"/> with a simulated LRCLIB.
    /// </summary>
    [TestClass]
    public class LrclibServiceTests
    {

        /// <summary>
        /// The service with the network replaced by fixed answers, and without the pause between the requests.
        /// </summary>
        private sealed class SimulatedLrclibService : LrclibService
        {

            private readonly Func<string> _answer;

            public List<Uri> RequestUris { get; } = new List<Uri>();

            public IReadOnlyDictionary<string, string> Headers => RequestHeaders;

            public int RealPause => base.MinimumPauseMilliSeconds;

            protected override int MinimumPauseMilliSeconds => 0;


            public SimulatedLrclibService(Func<string> answer)
            {
                _answer = answer;
                Credit.ServiceName = "LRCLIB";
                Credit.ServiceUrl = new Uri("https://lrclib.invalid/api");
                LyricsFinderData = new LyricsFinderDataType();
                LyricsFinderData.MainData.DelayMilliSecondsBetweenSearches = 0;
            }


            protected override Task<string> SendHttpGetAsync(Uri requestUri, CancellationToken cancellationToken)
            {
                RequestUris.Add(requestUri);

                return Task.FromResult(_answer());
            }

        }


        private static object Record(long id, string lyric, double duration = 200, string album = "Album",
            string title = "Sultans of Swing", string artist = "Dire Straits")
        {
            return new { id, trackName = title, artistName = artist, albumName = album, duration, instrumental = (lyric == null), plainLyrics = lyric };
        }


        private static SimulatedLrclibService Service(params object[] records)
        {
            var json = JsonConvert.SerializeObject(records);

            return new SimulatedLrclibService(() => json);
        }


        private static McMplItem Item(string duration = "200", string album = "Album", string title = "Sultans of Swing", string artist = "Dire Straits")
        {
            return new McMplItem { Artist = artist, Album = album, Name = title, Duration = duration };
        }


        private static async Task<List<string>> SearchAsync(LrclibService service, McMplItem item, bool isGetAll = false)
        {
            var result = await service.ProcessAsync(item, CancellationToken.None, isGetAll);

            return result.FoundLyricList.Select(l => l.LyricText).ToList();
        }


        [TestMethod]
        public async Task AutomaticSearch_TakesTheNearestDuration()
        {
            var service = Service(Record(1, "Live lyric", 654), Record(2, "Studio lyric", 349), Record(3, "Short lyric", 266));

            CollectionAssert.AreEqual(new[] { "Studio lyric" }, await SearchAsync(service, Item("344,5")));
            Assert.HasCount(1, service.RequestUris, "One request is enough");
        }


        [TestMethod]
        [DataRow("349,4259999999999877")]
        [DataRow("349.4259999999999877")]
        public async Task Duration_IsReadWithAnyDecimalSeparator(string duration)
        {
            var service = Service(Record(1, "Wrong lyric", 200), Record(2, "Right lyric", 349));

            CollectionAssert.AreEqual(new[] { "Right lyric" }, await SearchAsync(service, Item(duration)));
        }


        [TestMethod]
        public async Task AutomaticSearch_TakesTheAlbum_WhenTheDurationsAreAlike()
        {
            var service = Service(Record(1, "Other lyric", 200, "Other"), Record(2, "Album lyric", 201, "Album"));

            CollectionAssert.AreEqual(new[] { "Album lyric" }, await SearchAsync(service, Item()));
        }


        [TestMethod]
        [DataRow("Dire Straits", "Sultans Of Swing", true)]
        [DataRow("dire straits/Mark Knopfler", "Sultans of Swing", true)]
        [DataRow("Dire Straits", "Sultans of Swing (Remastered 1996)", true)]
        [DataRow("Dire Straits", "Sultans of Swing - Live", true)]
        [DataRow("Dire Straits", "Sultans of Swing (Part 2)", false)]
        [DataRow("Dire Straitsmen", "Sultans of Swing", false)]
        [DataRow("Dire Straits", "Sultans", false)]
        [DataRow("", "Sultans of Swing", false)]
        public async Task AutomaticSearch_NeedsTheArtistAndTheTitle(string artist, string title, bool isFound)
        {
            var service = Service(Record(1, "Lyric", title: title, artist: artist));

            Assert.HasCount(isFound ? 1 : 0, await SearchAsync(service, Item()));
            Assert.AreEqual(isFound ? LyricsResultEnum.Found : LyricsResultEnum.NotFound, service.LyricResult);
        }


        [TestMethod]
        public async Task Accents_AreIgnored()
        {
            var service = Service(Record(1, "Lyric", title: "Deja Vu", artist: "Beyonce"));

            Assert.HasCount(1, await SearchAsync(service, Item(title: "Déjà Vu", artist: "Beyoncé")));
        }


        [TestMethod]
        public async Task ManualSearch_ShowsEveryDifferentLyric_TheBestFirst()
        {
            var service = Service(
                Record(1, "Cover lyric", artist: "Someone Else"),
                Record(2, "A lyric,\nin two lines", 300),
                Record(3, "Another lyric", 200),
                Record(4, "a lyric\nin two lines!", 400));

            var lyrics = await SearchAsync(service, Item(), isGetAll: true);

            CollectionAssert.AreEqual(new[] { "Another lyric", "A lyric,\r\nin two lines", "Cover lyric" }, lyrics);
        }


        [TestMethod]
        public async Task SongByAnotherArtist_IsOnlyFoundManually()
        {
            var records = new[] { Record(1, "Dylan's lyric", title: "Farewell, Angelina", artist: "Bob Dylan"), Record(2, "Other song", title: "Angelina", artist: "Joan Baez") };
            var item = Item(title: "Farewell, Angelina", artist: "Joan Baez");
            var automatic = Service(records);
            var manual = Service(records);
            var strict = Service(records);

            strict.LyricsFinderData.MainData.StrictSearchOnly = true;

            Assert.IsEmpty(await SearchAsync(automatic, item));
            Assert.HasCount(1, automatic.RequestUris);

            CollectionAssert.AreEqual(new[] { "Dylan's lyric" }, await SearchAsync(manual, item, isGetAll: true));
            Assert.HasCount(2, manual.RequestUris, "The second search is for the title alone");
            Assert.DoesNotContain("artist_name", manual.RequestUris[1].Query);
            Assert.IsTrue(manual.FoundLyricList[0].IsOtherArtist);

            Assert.IsEmpty(await SearchAsync(strict, item, isGetAll: true));
        }


        [TestMethod]
        public async Task ManualSearch_TakesAtMostMaxLyrics()
        {
            var service = Service(Record(1, "First lyric"), Record(2, "Second lyric"), Record(3, "Third lyric"));

            service.LyricsFinderData.MainData.MaxLyricsPerService = 2;

            Assert.HasCount(2, await SearchAsync(service, Item(), isGetAll: true));
        }


        [TestMethod]
        public async Task InstrumentalTrack_IsNotFound()
        {
            var service = Service(Record(1, null), Record(2, ""));

            Assert.IsEmpty(await SearchAsync(service, Item(), isGetAll: true));
            Assert.AreEqual(LyricsResultEnum.NotFound, service.LyricResult);
        }


        [TestMethod]
        public async Task NoRecords_IsNotFound()
        {
            var service = Service();

            Assert.IsEmpty(await SearchAsync(service, Item()));
            Assert.AreEqual(LyricsResultEnum.NotFound, service.LyricResult);
        }


        [TestMethod]
        public async Task MissingTitle_SendsNoRequest()
        {
            var service = Service();

            Assert.IsEmpty(await SearchAsync(service, Item(title: "")));
            Assert.IsEmpty(service.RequestUris);
        }


        [TestMethod]
        public async Task Request_IsEncoded()
        {
            var service = Service();

            await SearchAsync(service, Item(title: "You & Me", artist: "AC/DC"));

            Assert.AreEqual("https://lrclib.invalid/api/search?track_name=You%20%26%20Me&artist_name=AC%2FDC", service.RequestUris.Single().AbsoluteUri);
        }


        [TestMethod]
        public void AppId_IsOptional_AndAllowsShorterPauses()
        {
            var service = Service();

            Assert.StartsWith("LyricsFinder v", service.Headers["User-Agent"]);
            Assert.IsFalse(service.Headers.ContainsKey("Lrclib-App-Id"));
            Assert.AreEqual(700, service.RealPause);

            service.AppId = " my-id ";

            Assert.AreEqual("my-id", service.Headers["Lrclib-App-Id"]);
            Assert.AreEqual(350, service.RealPause);
            Assert.AreEqual(" my-id ", ((LrclibService)service.Clone()).AppId, "The search clone must use it too");
        }


        [TestMethod]
        public async Task WrongAppId_StopsTheService()
        {
            var service = new SimulatedLrclibService(() => throw new HttpStatusException("Test", HttpStatusCode.Unauthorized)) { AppId = "wrong" };

            var ex = await Assert.ThrowsExactlyAsync<LyricServiceBaseException>(() => SearchAsync(service, Item()));

            Assert.Contains("Lrclib-App-Id", ex.Message);
            Assert.IsFalse(service.IsActive);
        }


        [TestMethod]
        public async Task TooManyRequests_IsTriedAgain_AndEveryRequestIsCounted()
        {
            var count = 0;
            var json = JsonConvert.SerializeObject(new[] { Record(1, "Lyric") });
            var service = new SimulatedLrclibService(() => (++count == 1)
                ? throw new HttpStatusException("Test", HttpStatusException.TooManyRequests, TimeSpan.Zero)
                : json);

            CollectionAssert.AreEqual(new[] { "Lyric" }, await SearchAsync(service, Item()));
            Assert.AreEqual(2, service.RequestCountTotal);
            Assert.IsTrue(service.IsActive);
        }


        [TestMethod]
        public async Task TooManyRequests_StopsTheService_WhenItGoesOn()
        {
            var service = new SimulatedLrclibService(() => throw new HttpStatusException("Test", HttpStatusException.TooManyRequests, TimeSpan.Zero));

            await Assert.ThrowsExactlyAsync<LyricsQuotaExceededException>(() => SearchAsync(service, Item()));

            Assert.AreEqual(3, service.RequestCountTotal);
            Assert.IsFalse(service.IsActive);
        }

    }

}
