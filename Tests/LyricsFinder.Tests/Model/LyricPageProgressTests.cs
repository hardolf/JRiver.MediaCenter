// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using MediaCenter.LyricsFinder.Model.LyricServices;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.LyricsFinder.Tests.Model
{

    /// <summary>
    /// Unit tests of <see cref="LyricPageProgress"/> and of the page progress that
    /// <c>AbstractLyricService.ExtractMatchingLyricTextsAsync</c> reports during a manual search.
    /// </summary>
    [TestClass]
    public class LyricPageProgressTests
    {

        // Records the reports at once; Progress<T> would post them to a thread pool thread later
        private sealed class RecordingProgress : IProgress<LyricPageProgress>
        {
            public List<LyricPageProgress> Reports { get; } = new List<LyricPageProgress>();

            public void Report(LyricPageProgress value) => Reports.Add(value);
        }


        // Fetches no page: every page is empty, so the search goes through all of them
        private sealed class PageService : AbstractLyricService
        {
            public List<Uri> Fetched { get; } = new List<Uri>();

            public Task ExtractAsync(IEnumerable<(Uri Uri, bool IsArtistMatch)> songs, bool isGetAll)
                => ExtractMatchingLyricTextsAsync(songs, CancellationToken.None, isGetAll);

            protected override Task<string> ExtractOneLyricTextAsync(Uri uri, CancellationToken cancellationToken)
            {
                Fetched.Add(uri);

                return Task.FromResult(string.Empty);
            }
        }


        private static IEnumerable<(Uri, bool)> Songs(int count)
            => Enumerable.Range(1, count).Select(i => (new Uri($"https://example.com/lyric/{i}"), true));


        [TestMethod]
        public void Text_ShowsEachServiceInItsOrder_SearchingWithDotsAndDoneWithAPeriod()
        {
            var text = LyricPageProgress.Text(new[] { new LyricPageProgress("STANDS4", 5, 18), new LyricPageProgress("Musixmatch", 5, 5, isDone: true) });

            Assert.AreEqual("STANDS4 page 5 of 18..." + Environment.NewLine + "Musixmatch page 5 of 5.", text);
        }


        [TestMethod]
        public void Text_WithoutPages_IsSearching()
        {
            Assert.AreEqual("Searching...", LyricPageProgress.Text(Array.Empty<LyricPageProgress>()));
        }


        [TestMethod]
        public async Task ExtractMatchingLyricTexts_ReportsEachPageBeforeItIsFetched_ThenDone()
        {
            var progress = new RecordingProgress();
            var service = new PageService { PageProgress = progress };

            service.Credit.ServiceName = "STANDS4";

            await service.ExtractAsync(Songs(3), isGetAll: true);

            Assert.HasCount(3, service.Fetched);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 3 }, progress.Reports.Select(r => r.Page).ToList());
            CollectionAssert.AreEqual(new[] { false, false, false, true }, progress.Reports.Select(r => r.IsDone).ToList());
            Assert.IsTrue(progress.Reports.All(r => (r.PageCount == 3) && (r.ServiceName == "STANDS4")));
        }


        [TestMethod]
        public async Task ExtractMatchingLyricTexts_WithoutPages_ReportsNothing()
        {
            var progress = new RecordingProgress();
            var service = new PageService { PageProgress = progress };

            await service.ExtractAsync(Songs(0), isGetAll: true);

            Assert.IsEmpty(progress.Reports);
        }


        [TestMethod]
        public async Task ExtractMatchingLyricTexts_WithoutProgress_StillFetchesThePages()
        {
            var service = new PageService();

            await service.ExtractAsync(Songs(2), isGetAll: true);

            Assert.HasCount(2, service.Fetched);
        }

    }

}
