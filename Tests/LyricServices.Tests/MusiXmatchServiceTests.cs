// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using MediaCenter.LyricsFinder.Model;
using MediaCenter.LyricsFinder.Model.LyricServices;
using MediaCenter.McWs;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.LyricsFinder.ServiceTests
{

    /// <summary>
    /// Unit tests of <see cref="MusiXmatchService"/> with a simulated Musixmatch.
    /// </summary>
    [TestClass]
    public class MusiXmatchServiceTests
    {

        /// <summary>
        /// The service with the network replaced by fixed answers, and without the pause between the requests.
        /// </summary>
        private sealed class SimulatedMusiXmatchService : MusiXmatchService
        {

            private readonly int _searchStatus;
            private readonly int _lyricStatus;
            private readonly string _tracks;

            public int SearchCount { get; private set; }

            public int LyricCount { get; private set; }

            public System.Collections.Generic.List<string> SearchQueries { get; } = new System.Collections.Generic.List<string>();

            protected override int MinimumPauseMilliSeconds => 0;


            public SimulatedMusiXmatchService(int searchStatus, int lyricStatus, params (string Artist, string Title, int HasLyrics)[] tracks)
            {
                if (tracks.Length == 0)
                    tracks = new[] { ("Artist", "Title", 1) };

                _tracks = string.Join(",", tracks.Select((t, i) => $"{{\"track\":{{\"track_id\":{i},\"commontrack_id\":{i},"
                    + $"\"artist_name\":\"{t.Artist}\",\"track_name\":\"{t.Title}\",\"has_lyrics\":{t.HasLyrics}}}}}"));
                _searchStatus = searchStatus;
                _lyricStatus = lyricStatus;
                Credit.ServiceName = "Musixmatch";
                Credit.ServiceUrl = new Uri("https://musixmatch.invalid/ws/1.1");
                Token = "test";
                IsActive = true;
                LyricsFinderData = new LyricsFinderDataType();
                LyricsFinderData.MainData.DelayMilliSecondsBetweenSearches = 0;
            }


            protected override Task<string> SendHttpGetAsync(Uri requestUri, CancellationToken cancellationToken)
            {
                var isSearch = requestUri.AbsolutePath.EndsWith("/track.search", StringComparison.Ordinal);
                var status = isSearch ? _searchStatus : _lyricStatus;

                if (isSearch)
                {
                    SearchCount++;
                    SearchQueries.Add(requestUri.Query);
                }
                else
                    LyricCount++;

                // On failure the body is an empty array
                var body = (status != 200) ? "[]"
                    : isSearch ? "{\"track_list\":[" + _tracks + "]}"
                    : "{\"lyrics\":{\"lyrics_body\":\"" + (requestUri.Query.EndsWith("commontrack_id=0", StringComparison.Ordinal) ? "The lyric" : "Lyric " + requestUri.Query.Split('=').Last()) + "\"}}";

                return Task.FromResult($"{{\"message\":{{\"header\":{{\"status_code\":{status}}},\"body\":{body}}}}}");
            }

        }


        private static Task<AbstractLyricService> SearchAsync(MusiXmatchService service, bool isGetAll = false)
        {
            return service.ProcessAsync(new McMplItem { Artist = "Artist", Album = "Album", Name = "Title" }, CancellationToken.None, isGetAll);
        }


        [TestMethod]
        public async Task AutomaticSearch_OnlyGetsTheLyricOfTheRightTrack()
        {
            var service = new SimulatedMusiXmatchService(200, 200, ("Artist", "Other title", 1), ("Artist", "Title", 0), ("Other", "Title", 1), ("Artist", "Title (Live)", 1));
            var result = await SearchAsync(service);

            Assert.AreEqual("Lyric 3", result.FoundLyricList.Single().LyricText);
            Assert.AreEqual(1, service.SearchCount);
            Assert.AreEqual(1, service.LyricCount, "The other requests are saved");
        }


        [TestMethod]
        public async Task ManualSearch_ShowsOtherArtistsLast()
        {
            var service = new SimulatedMusiXmatchService(200, 200, ("Artist", "Other title", 1), ("Other", "Title", 1), ("Artist", "Title", 1));
            var result = await SearchAsync(service, isGetAll: true);

            CollectionAssert.AreEqual(new[] { "Lyric 2", "Lyric 1" }, result.FoundLyricList.Select(l => l.LyricText).ToArray());
            CollectionAssert.AreEqual(new[] { false, true }, result.FoundLyricList.Select(l => l.IsOtherArtist).ToArray());
            Assert.AreEqual(2, service.SearchCount);
        }


        [TestMethod]
        public async Task Search_AsksOnlyForTracksWithLyrics_AndFewerByOtherArtists()
        {
            // Musixmatch counts each returned track against the daily limit
            var service = new SimulatedMusiXmatchService(200, 200, ("Artist", "Title", 1));
            await SearchAsync(service, isGetAll: true);

            Assert.HasCount(2, service.SearchQueries);
            Assert.IsTrue(service.SearchQueries.All(q => q.Contains("f_has_lyrics=1")), "Both searches");
            Assert.Contains("page_size=10", service.SearchQueries[0], "The search by the artist asks for the max. lyrics per service");
            Assert.Contains("page_size=5", service.SearchQueries[1]);
        }


        [TestMethod]
        [DataRow(3, 3, 3)]
        [DataRow(20, 20, 5)]
        public async Task ManualSearch_AsksForAtMostMaxLyrics(int maxLyrics, int artistPage, int titlePage)
        {
            var service = new SimulatedMusiXmatchService(200, 200, ("Artist", "Title", 1), ("Artist", "Title", 1), ("Artist", "Title", 1), ("Artist", "Title", 1));

            service.LyricsFinderData.MainData.MaxLyricsPerService = maxLyrics;
            await SearchAsync(service, isGetAll: true);

            Assert.Contains($"page_size={artistPage}", service.SearchQueries[0]);
            Assert.Contains($"page_size={titlePage}", service.SearchQueries[1]);
            Assert.IsTrue(service.LyricCount <= maxLyrics, $"{service.LyricCount} lyric requests");
        }


        [TestMethod]
        public async Task AutomaticSearch_KeepsTheDefaultPage()
        {
            var service = new SimulatedMusiXmatchService(200, 200, ("Artist", "Title", 1));

            await SearchAsync(service);

            Assert.DoesNotContain("page_size", service.SearchQueries.Single());
        }


        [TestMethod]
        public async Task Lyric_IsFound()
        {
            var result = await SearchAsync(new SimulatedMusiXmatchService(200, 200));

            Assert.AreEqual("The lyric", result.FoundLyricList.Single().LyricText);
        }


        [TestMethod]
        [DataRow(404, 200)]
        [DataRow(200, 404)]
        public async Task Status404_IsNotFound(int searchStatus, int lyricStatus)
        {
            var result = await SearchAsync(new SimulatedMusiXmatchService(searchStatus, lyricStatus));

            Assert.AreEqual(LyricsResultEnum.NotFound, result.LyricResult);
            Assert.IsTrue(result.IsActive);
        }


        [TestMethod]
        [DataRow(401, 200)]
        [DataRow(402, 200)]
        [DataRow(403, 200)]
        [DataRow(429, 200)]
        [DataRow(200, 401)]
        [DataRow(200, 402)]
        [DataRow(200, 429)]
        public async Task Rejection_StopsTheService_InBothRequests(int searchStatus, int lyricStatus)
        {
            var service = new SimulatedMusiXmatchService(searchStatus, lyricStatus);

            await Assert.ThrowsExactlyAsync<LyricsQuotaExceededException>(() => SearchAsync(service));
            Assert.IsFalse(service.IsActive);
        }


        [TestMethod]
        [DataRow(403)]
        [DataRow(500)]
        public async Task OtherLyricFailure_DoesNotStopTheService(int lyricStatus)
        {
            var service = new SimulatedMusiXmatchService(200, lyricStatus);

            await Assert.ThrowsExactlyAsync<LyricServiceBaseException>(() => SearchAsync(service));
            Assert.IsTrue(service.IsActive);
        }

    }

}
