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
    /// Unit tests of <see cref="CajunLyricsService"/> with a simulated CajunLyrics.
    /// </summary>
    [TestClass]
    public class CajunLyricsServiceTests
    {

        /// <summary>
        /// The service with the network replaced by fixed songs, and without the pause between the requests.
        /// Every search answers with all the songs, as loosely as the real service.
        /// </summary>
        private sealed class SimulatedCajunLyricsService : CajunLyricsService
        {

            private readonly (string Artist, string Title)[] _songs;

            public int SearchCount { get; private set; }

            protected override int MinimumPauseMilliSeconds => 0;


            public SimulatedCajunLyricsService(bool isStrict, params (string Artist, string Title)[] songs)
            {
                _songs = songs;
                Credit.ServiceName = "CajunLyrics";
                Credit.ServiceUrl = new Uri("https://cajunlyrics.invalid");
                IsActive = true;
                LyricsFinderData = new LyricsFinderDataType();
                LyricsFinderData.MainData.DelayMilliSecondsBetweenSearches = 0;
                LyricsFinderData.MainData.StrictSearchOnly = isStrict;
            }


            protected override Task<string> SendHttpGetAsync(Uri requestUri, CancellationToken cancellationToken)
            {
                XNamespace ns = "http://api.cajunlyrics.com/";
                XElement ret;

                if (requestUri.AbsolutePath.EndsWith("/LyricSearchList.php", StringComparison.Ordinal))
                {
                    SearchCount++;
                    ret = new XElement(ns + "SearchLyricResultArray", _songs.Select((s, i) => new XElement(ns + "SearchLyricsResult",
                        new XElement(ns + "Id", i), new XElement(ns + "Artist", s.Artist), new XElement(ns + "Title", s.Title))));
                }
                else
                {
                    var song = _songs[int.Parse(requestUri.Query.Split('=').Last())];

                    ret = new XElement(ns + "GetLyricResult", new XElement(ns + "Lyric", $"{song.Artist}: {song.Title}"));
                }

                return Task.FromResult(ret.ToString());
            }

        }


        private static async Task<List<string>> SearchAsync(CajunLyricsService service, string artist, string title, bool isGetAll = false)
        {
            var result = await service.ProcessAsync(new McMplItem { Artist = artist, Name = title }, CancellationToken.None, isGetAll);

            return result.FoundLyricList.Select(l => l.LyricText).ToList();
        }


        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task LooseGuesses_AreNotTaken(bool isGetAll)
        {
            var service = new SimulatedCajunLyricsService(false, ("Hank Williams Jr.", "Big Mamou (Includes spoken dialogue)"), ("Taylor Swift", "Mary's Song"));

            Assert.IsEmpty(await SearchAsync(service, "The Mamas And The Papas", "Cass Elliot Dialogue", isGetAll));
        }


        [TestMethod]
        public async Task AutomaticSearch_RequiresTheArtist_InOneSearch()
        {
            var service = new SimulatedCajunLyricsService(false, ("Lee Benoit", "Jolie Blonde"));

            Assert.IsEmpty(await SearchAsync(service, "Vin Bruce", "Jolie Blonde"));
            Assert.AreEqual(1, service.SearchCount);
        }


        [TestMethod]
        public async Task AutomaticSearch_TakesTheRightSong_NotTheFirst()
        {
            var service = new SimulatedCajunLyricsService(false, ("Jesse Legé", "Jolie Blonde"), ("Vin Bruce", "Hé, Jolie !"), ("Vin Bruce", "Jolie Blonde"));

            CollectionAssert.AreEqual(new[] { "Vin Bruce: Jolie Blonde" }, await SearchAsync(service, "Vin Bruce", "Jolie blonde"));
        }


        [TestMethod]
        public async Task ItemWithoutArtist_OnlyNeedsTheTitle()
        {
            var service = new SimulatedCajunLyricsService(false, ("Charivari", "Jolie Bassette "));

            CollectionAssert.AreEqual(new[] { "Charivari: Jolie Bassette" }, (await SearchAsync(service, null, "Jolie Bassette")).Select(t => t.Trim()).ToArray());
        }


        [TestMethod]
        public async Task ManualSearch_ShowsOtherArtistsLast_UnlessStrict()
        {
            var songs = new[] { ("Lee Benoit", "Jolie Blonde"), ("Vin Bruce", "Jolie Blonde"), ("Feufollet", "Jolie Fille") };

            CollectionAssert.AreEqual(new[] { "Vin Bruce: Jolie Blonde", "Lee Benoit: Jolie Blonde" },
                await SearchAsync(new SimulatedCajunLyricsService(false, songs), "Vin Bruce", "Jolie Blonde", true));
            CollectionAssert.AreEqual(new[] { "Vin Bruce: Jolie Blonde" },
                await SearchAsync(new SimulatedCajunLyricsService(true, songs), "Vin Bruce", "Jolie Blonde", true));
        }


        [TestMethod]
        public async Task ManualSearch_FetchesAtMostMaxLyrics_TheRightArtistFirst()
        {
            var service = new SimulatedCajunLyricsService(false, ("Lee Benoit", "Jolie Blonde"), ("Jesse Legé", "Jolie Blonde"), ("Vin Bruce", "Jolie Blonde"));

            service.LyricsFinderData.MainData.MaxLyricsPerService = 2;

            CollectionAssert.AreEqual(new[] { "Vin Bruce: Jolie Blonde", "Lee Benoit: Jolie Blonde" },
                await SearchAsync(service, "Vin Bruce", "Jolie Blonde", true));
        }

    }

}
