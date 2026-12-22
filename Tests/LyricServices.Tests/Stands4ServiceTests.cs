// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

using MediaCenter.LyricsFinder.Model;
using MediaCenter.LyricsFinder.Model.LyricServices;
using MediaCenter.McWs;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.LyricsFinder.ServiceTests
{

    /// <summary>
    /// Unit tests of the song selection in <see cref="Stands4Service"/> with a simulated STANDS4.
    /// </summary>
    [TestClass]
    public class Stands4ServiceTests
    {

        /// <summary>
        /// The service with the network replaced by fixed songs, and without the pause between the requests.
        /// </summary>
        private sealed class SimulatedStands4Service : Stands4Service
        {

            private readonly (string Artist, string Album, string Song)[] _songs;

            protected override int MinimumPauseMilliSeconds => 0;

            public IReadOnlyDictionary<string, string> Headers => RequestHeaders;

            public static string Outcome(Exception exception, CancellationToken cancellationToken) => GetRequestOutcome(exception, cancellationToken);


            public SimulatedStands4Service(bool isStrict, params (string Artist, string Album, string Song)[] songs)
            {
                _songs = songs;
                Credit.ServiceName = "STANDS4";
                Credit.ServiceUrl = new Uri("https://stands4.invalid/lyrics.php");
                Token = UserId = "test";
                DailyQuota = 100;
                IsActive = true;
                LyricsFinderData = new LyricsFinderDataType();
                LyricsFinderData.MainData.DelayMilliSecondsBetweenSearches = 0;
                LyricsFinderData.MainData.StrictSearchOnly = isStrict;
            }


            protected override Task<string> SendHttpGetAsync(Uri requestUri, CancellationToken cancellationToken)
            {
                if (requestUri.AbsolutePath.StartsWith("/song/", StringComparison.Ordinal))
                    return Task.FromResult($"<html><pre id=\"lyric-body-text\">Lyric {requestUri.Segments.Last()}</pre></html>");

                return Task.FromResult(new XElement("results", _songs.Select((s, i) => new XElement("result", new XElement("song", s.Song),
                    new XElement("song-link", $"https://stands4.invalid/song/{i}"), new XElement("artist", s.Artist), new XElement("album", s.Album)))).ToString());
            }

        }


        private static async Task<List<string>> SearchAsync(bool isGetAll, bool isStrict)
        {
            var service = new SimulatedStands4Service(isStrict, ("Other", "Album", "Title"), ("Artist", "Other album", "Title"),
                ("Artist", "Album", "Other title"), ("Artist", "Album", "Title"));
            var result = await service.ProcessAsync(new McMplItem { Artist = "Artist", Album = "Album", Name = "Title" }, CancellationToken.None, isGetAll);

            return result.FoundLyricList.Select(l => l.LyricText).ToList();
        }


        [TestMethod]
        public async Task AutomaticSearch_PrefersTheAlbum()
        {
            CollectionAssert.AreEqual(new[] { "Lyric 3" }, await SearchAsync(false, false));
        }


        [TestMethod]
        public async Task ManualSearch_ShowsOtherArtistsLast_UnlessStrict()
        {
            CollectionAssert.AreEqual(new[] { "Lyric 3", "Lyric 1", "Lyric 0" }, await SearchAsync(true, false));
            CollectionAssert.AreEqual(new[] { "Lyric 3" }, await SearchAsync(true, true));
        }


        [TestMethod]
        public void RequestHeaders_NameLyricsFinder_WithoutAnOverride()
        {
            var service = new SimulatedStands4Service(false);

            Assert.AreEqual(AbstractLyricService.UserAgent, service.Headers["User-Agent"]);
            Assert.StartsWith("LyricsFinder v", AbstractLyricService.UserAgent);
            Assert.DoesNotContain("Trident", AbstractLyricService.UserAgent);
        }


        [TestMethod]
        public void GetRequestOutcome_TellsHowTheRequestEnded()
        {
            using (var canceled = new CancellationTokenSource())
            {
                canceled.Cancel();

                Assert.AreEqual("canceled", SimulatedStands4Service.Outcome(new OperationCanceledException(), canceled.Token));
            }

            Assert.AreEqual("HTTP 403", SimulatedStands4Service.Outcome(
                new SharedComponents.HttpStatusException("x", System.Net.HttpStatusCode.Forbidden), CancellationToken.None));
            Assert.AreEqual("met a bot challenge, HTTP 202", SimulatedStands4Service.Outcome(
                new SharedComponents.HttpBotChallengeException("x", System.Net.HttpStatusCode.Accepted, "AWS WAF"), CancellationToken.None));
            Assert.AreEqual("timed out", SimulatedStands4Service.Outcome(
                new System.Net.Http.HttpRequestException("x", new OperationCanceledException()), CancellationToken.None));
            Assert.AreEqual("failed (IOException)", SimulatedStands4Service.Outcome(new System.IO.IOException(), CancellationToken.None));
        }

    }

}
