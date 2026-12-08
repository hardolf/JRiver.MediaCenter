// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.MCReporting.Tests
{

    /// <summary>
    /// Tests of <see cref="McLibraryReader"/> against <see cref="FakeMcReadService"/>.
    /// </summary>
    [TestClass]
    public class McLibraryReaderTests
    {

        private static ReportSettings Settings()
            => ReportSettings.FromIni(IniFile.Parse(SettingsTests.CompleteIni), out _);


        private static FakeMcReadService Library()
        {
            return new FakeMcReadService()
                .AddPlaylist(10, @"Organization\Source\CD", 1, 2)
                .AddPlaylist(11, @"Organization\Source\Vinyl", 3)
                .AddPlaylist(12, @"Organization\Source\Video")                // Empty: never becomes a media
                .AddPlaylist(13, @"Organization\Source\Old\CD", 4)            // Not a direct child: ignored
                .AddPlaylist(20, @"Organization\Situation\Borrowed", 2)
                .AddFile(1, "Artist", "Album", "1975")
                .AddFile(2, "Artist", "Album", "1975")
                .AddFile(3, "Artist", "Album", "1975")
                .AddFile(4, "Other", "Loose", null);
        }


        [TestMethod]
        public async Task ReadTracks_AssignsMediaAndBorrowed_FromPlaylists()
        {
            var mc = Library();
            var reader = new McLibraryReader(mc, Settings());

            await reader.ConnectAsync();

            var tracks = (await reader.ReadTracksAsync(CancellationToken.None)).ToDictionary(t => t.Id);

            Assert.AreEqual("CD", tracks[1].Media);
            Assert.AreEqual("Vinyl", tracks[3].Media);
            Assert.AreEqual(AlbumBuilder.None, tracks[4].Media, "A file in no direct child of the source group has no media.");
            Assert.IsTrue(tracks[2].Borrowed);
            Assert.IsFalse(tracks[1].Borrowed);
            Assert.AreEqual(string.Empty, tracks[4].Year);
            CollectionAssert.AreEqual(new[] { McLibraryReader.AudioQuery }, mc.SearchQueries);
        }


        [TestMethod]
        public async Task ReadTracks_FileInTwoSources_GetsBoth()
        {
            var mc = Library().AddPlaylist(14, @"Organization\Source\Internet", 1);
            var reader = new McLibraryReader(mc, Settings());

            var tracks = (await reader.ReadTracksAsync(CancellationToken.None)).ToDictionary(t => t.Id);

            Assert.AreEqual("CD + Internet", tracks[1].Media);
        }


        [TestMethod]
        public async Task Connect_WrongAccessKey_Throws()
        {
            var mc = Library();

            mc.AccessKey = "OTHER";

            var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => new McLibraryReader(mc, Settings()).ConnectAsync());

            StringAssert.Contains(ex.Message, "access key");
        }


        [TestMethod]
        public async Task Connect_LoginRejected_Throws()
        {
            var mc = Library();

            mc.AuthenticationOk = false;

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => new McLibraryReader(mc, Settings()).ConnectAsync());
        }


        [TestMethod]
        public async Task ReadTracks_NoBorrowedPlaylist_ThrowsNamingTheSetting()
        {
            var mc = new FakeMcReadService().AddPlaylist(10, @"Organization\Source\CD", 1);

            var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => new McLibraryReader(mc, Settings()).ReadTracksAsync(CancellationToken.None));

            StringAssert.Contains(ex.Message, "[Playlists] Borrowed");
        }

    }

}
