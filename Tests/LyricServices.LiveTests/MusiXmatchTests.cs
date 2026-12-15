using System;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MediaCenter.LyricsFinder.Model;
using MediaCenter.LyricsFinder.Model.LyricServices;
using MediaCenter.McWs;

namespace MediaCenter.LyricsFinder.LiveTests
{

    [TestClass]
    public class MusiXmatchTests
    {

        private McMplItem _item;
        private MusiXmatchService _service;


        [TestCleanup]
        public void Cleanup()
        {
        }


        [TestInitialize]
        public void Init()
        {
            _item = new McMplItem
            {
                Artist = "Dire Straits",
                Name = "Sultans of Swing"
            };

            _service = (MusiXmatchService)LyricsFinderDataType.GetLyricService<MusiXmatchService>();
        }


        [TestMethod]
        public async Task MusiXmatchTestMethod01()
        {
            using (var cancellationTokenSource = new CancellationTokenSource())
            {
                var resultService = await _service.ProcessAsync(_item, cancellationTokenSource.Token).ConfigureAwait(false);

                Assert.IsNotNull(resultService);
                Assert.IsNotEmpty(resultService.FoundLyricList);
                Assert.IsNotNull(resultService.FoundLyricList[0]);
                Assert.IsNotNull(resultService.FoundLyricList[0].LyricText);
                Assert.AreNotEqual(0, resultService.FoundLyricList[0].LyricText.Trim().Length);
                Assert.Contains("MUSIXMATCH", resultService.FoundLyricList[0].LyricCreditText.ToUpperInvariant()); 
            }
        }

    }

}
