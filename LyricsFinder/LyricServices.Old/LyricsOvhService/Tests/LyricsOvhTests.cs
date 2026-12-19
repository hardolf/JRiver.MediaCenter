// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System.Threading;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MediaCenter.LyricsFinder.Model;
using MediaCenter.LyricsFinder.Model.LyricServices;
using MediaCenter.McWs;

namespace MediaCenter.LyricsFinder.LiveTests
{

    /// <summary>
    /// Live tests of <see cref="LyricsOvhService"/>.
    /// </summary>
    /// <remarks>
    /// lyrics.ovh needs no key, so the service is set up from its own configuration file and not from the user's data
    /// file. It is only used in a manual search, so every test searches with isGetAll. A lookup that finds nothing
    /// takes about 5 seconds.
    /// </remarks>
    [TestClass]
    public class LyricsOvhTests
    {

        private LyricsOvhService _service;


        [TestInitialize]
        public async Task Init()
        {
            _service = new LyricsOvhService { LyricsFinderData = new LyricsFinderDataType() };

            await _service.RefreshServiceSettingsAsync();
        }


        [TestMethod]
        public async Task ManualSearch_FindsOneLyric()
        {
            var item = new McMplItem { Artist = "ABBA", Name = "Waterloo" };
            var result = await _service.ProcessAsync(item, CancellationToken.None, isGetAll: true);

            Assert.HasCount(1, result.FoundLyricList);
            Assert.Contains("Waterloo", result.FoundLyricList[0].LyricText);
            Assert.Contains("lyrics.ovh", result.FoundLyricList[0].LyricCreditText);
        }


        [TestMethod]
        public async Task UnknownTrack_IsNotFound()
        {
            var item = new McMplItem { Artist = "No Such Artist Qwxz", Name = "No Such Title Qwxz" };
            var result = await _service.ProcessAsync(item, CancellationToken.None, isGetAll: true);

            Assert.IsEmpty(result.FoundLyricList);
            Assert.AreEqual(LyricsResultEnum.NotFound, result.LyricResult);
        }

    }

}
