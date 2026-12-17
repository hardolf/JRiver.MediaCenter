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
    /// Live tests of <see cref="LrclibService"/>.
    /// </summary>
    /// <remarks>
    /// LRCLIB needs no key, so the service is set up from its own configuration file and not from the user's data file.
    /// </remarks>
    [TestClass]
    public class LrclibTests
    {

        private LrclibService _service;


        [TestInitialize]
        public async Task Init()
        {
            _service = new LrclibService { LyricsFinderData = new LyricsFinderDataType() };

            await _service.RefreshServiceSettingsAsync();
        }


        [TestMethod]
        public async Task AutomaticSearch_FindsOneLyric()
        {
            var item = new McMplItem { Artist = "Dire Straits", Name = "Sultans of Swing", Album = "Dire Straits", Duration = "344,5" };
            var result = await _service.ProcessAsync(item, CancellationToken.None);

            Assert.HasCount(1, result.FoundLyricList);
            Assert.AreNotEqual(0, result.FoundLyricList[0].LyricText.Trim().Length);
            Assert.Contains("LRCLIB", result.FoundLyricList[0].LyricCreditText);
        }


        [TestMethod]
        public async Task ManualSearch_FindsLyrics()
        {
            var item = new McMplItem { Artist = "ABBA", Name = "Dancing Queen" };
            var result = await _service.ProcessAsync(item, CancellationToken.None, isGetAll: true);

            Assert.IsNotEmpty(result.FoundLyricList);
        }


        [TestMethod]
        public async Task InstrumentalTrack_IsNotFound()
        {
            var item = new McMplItem { Artist = "Miles Davis", Name = "So What", Album = "Kind of Blue", Duration = "562" };
            var result = await _service.ProcessAsync(item, CancellationToken.None);

            Assert.IsEmpty(result.FoundLyricList);
            Assert.AreEqual(LyricsResultEnum.NotFound, result.LyricResult);
        }


        [TestMethod]
        public async Task UnknownTrack_IsNotFound()
        {
            var item = new McMplItem { Artist = "No Such Artist Qwxz", Name = "No Such Title Qwxz" };
            var result = await _service.ProcessAsync(item, CancellationToken.None);

            Assert.IsEmpty(result.FoundLyricList);
            Assert.AreEqual(LyricsResultEnum.NotFound, result.LyricResult);
        }

    }

}
