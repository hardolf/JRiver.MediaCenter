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
    /// Unit tests of <see cref="LyricsOvhService"/> with a simulated lyrics.ovh.
    /// </summary>
    [TestClass]
    public class LyricsOvhServiceTests
    {

        /// <summary>
        /// The service with the network replaced by fixed answers, and without the pause between the requests.
        /// </summary>
        private sealed class SimulatedLyricsOvhService : LyricsOvhService
        {

            private readonly Func<string> _answer;

            public List<Uri> RequestUris { get; } = new List<Uri>();

            public IReadOnlyDictionary<string, string> Headers => RequestHeaders;

            public int RealPause => base.MinimumPauseMilliSeconds;

            protected override int MinimumPauseMilliSeconds => 0;


            public SimulatedLyricsOvhService(Func<string> answer)
            {
                _answer = answer;
                Credit.ServiceName = "lyrics.ovh";
                Credit.ServiceUrl = new Uri("https://lyrics.invalid/v1");
                LyricsFinderData = new LyricsFinderDataType();
                LyricsFinderData.MainData.DelayMilliSecondsBetweenSearches = 0;
            }


            protected override Task<string> SendHttpGetAsync(Uri requestUri, CancellationToken cancellationToken)
            {
                RequestUris.Add(requestUri);

                return Task.FromResult(_answer());
            }

        }


        private static SimulatedLyricsOvhService Service(string lyric)
        {
            var json = JsonConvert.SerializeObject(new { lyrics = lyric });

            return new SimulatedLyricsOvhService(() => json);
        }


        private static McMplItem Item(string title = "Sultans of Swing", string artist = "Dire Straits")
        {
            return new McMplItem { Artist = artist, Album = "Album", Name = title };
        }


        private static async Task<List<string>> SearchAsync(LyricsOvhService service, McMplItem item, bool isGetAll)
        {
            var result = await service.ProcessAsync(item, CancellationToken.None, isGetAll);

            return result.FoundLyricList.Select(l => l.LyricText).ToList();
        }


        [TestMethod]
        public async Task ManualSearch_FindsTheLyric()
        {
            var service = Service("Line 1\nLine 2");

            CollectionAssert.AreEqual(new[] { "Line 1\r\nLine 2" }, await SearchAsync(service, Item(), isGetAll: true));
            Assert.AreEqual(LyricsResultEnum.Found, service.LyricResult);
            Assert.HasCount(1, service.RequestUris);
        }


        [TestMethod]
        public async Task SearchAll_SendsNoRequest()
        {
            var service = Service("Lyric");

            Assert.IsEmpty(await SearchAsync(service, Item(), isGetAll: false));
            Assert.AreEqual(LyricsResultEnum.NotFound, service.LyricResult);
            Assert.IsEmpty(service.RequestUris, "The answer does not tell which song it is, so nobody would check it");
        }


        [TestMethod]
        [DataRow("", "Sultans of Swing")]
        [DataRow("Dire Straits", "")]
        public async Task MissingArtistOrTitle_SendsNoRequest(string artist, string title)
        {
            var service = Service("Lyric");

            Assert.IsEmpty(await SearchAsync(service, Item(title, artist), isGetAll: true));
            Assert.IsEmpty(service.RequestUris);
        }


        [TestMethod]
        public async Task Request_IsEncoded_WithoutTheRecordingNote()
        {
            var service = Service("Lyric");

            await SearchAsync(service, Item("You & Me (Live)", "AC/DC"), isGetAll: true);

            Assert.AreEqual("https://lyrics.invalid/v1/AC%2FDC/You%20%26%20Me", service.RequestUris.Single().AbsoluteUri);
        }


        [TestMethod]
        public async Task NotFound_IsNotAFailure()
        {
            var service = new SimulatedLyricsOvhService(() => throw new HttpStatusException("Test", HttpStatusCode.NotFound));

            Assert.IsEmpty(await SearchAsync(service, Item(), isGetAll: true));
            Assert.AreEqual(LyricsResultEnum.NotFound, service.LyricResult);
            Assert.IsTrue(service.IsActive);
        }


        [TestMethod]
        public async Task OtherHttpError_IsACommunicationFailure()
        {
            var service = new SimulatedLyricsOvhService(() => throw new HttpStatusException("Test", HttpStatusCode.InternalServerError));

            await Assert.ThrowsExactlyAsync<LyricServiceCommunicationException>(() => SearchAsync(service, Item(), isGetAll: true));
        }


        [TestMethod]
        public async Task EmptyLyric_IsNotFound()
        {
            var service = Service("");

            Assert.IsEmpty(await SearchAsync(service, Item(), isGetAll: true));
            Assert.AreEqual(LyricsResultEnum.NotFound, service.LyricResult);
        }


        [TestMethod]
        [DataRow("Pink Floyd -- Another Brick In The Wall (Part I)\n\nDaddy's gone", "Daddy's gone")]
        [DataRow("Paroles de la chanson Waterloo par ABBA\r\nMy, my", "My, my")]
        [DataRow("My, my\nat Waterloo", "My, my\nat Waterloo")]
        [DataRow("Verse -- with a dash\nLine 2", "Verse -- with a dash\nLine 2")]
        [DataRow("Line 1\nArtist -- Title\nLine 3", "Line 1\nArtist -- Title\nLine 3")]
        [DataRow(null, null)]
        public void Heading_IsRemoved(string lyric, string expected)
        {
            Assert.AreEqual(expected, LyricsOvhService.RemoveHeading(lyric));
        }


        [TestMethod]
        public void UserAgent_NamesLyricsFinder_AndThePauseIsOneSecond()
        {
            var service = Service("Lyric");

            Assert.StartsWith("LyricsFinder v", service.Headers["User-Agent"]);
            Assert.AreEqual(1000, service.RealPause);
        }


        [TestMethod]
        public void NewService_IsActive()
        {
            Assert.IsTrue(new LyricsOvhService().IsActive);
        }

    }

}
