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

        private static ReportSettings Settings(string ini = SettingsTests.PlaylistIni)
            => ReportSettings.FromIni(IniFile.Parse(ini), out _);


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

            StringAssert.Contains(ex.Message, "[Playlists] BorrowedPlaylist");
        }


        [TestMethod]
        public async Task ReadTracks_NoColumnSources_ReadsNoPlaylists_AndLeavesMediaAndBorrowedEmpty()
        {
            var mc = new FakeMcReadService()
                .AddFile(1, "Artist", "Album", "1975", @"D:\Music\Artist\Album\");

            var track = (await new McLibraryReader(mc, Settings(SettingsTests.CompleteIni)).ReadTracksAsync(CancellationToken.None)).Single();

            Assert.AreEqual(0, mc.PlaylistListRequests, "Without playlist settings no playlist may be needed - or exist.");
            Assert.AreEqual(string.Empty, track.Media);
            Assert.IsFalse(track.Borrowed);
            Assert.AreEqual(@"D:\Music\Artist\Album\", track.Folder);
            CollectionAssert.Contains(mc.SearchFields.Single(), McLibraryReader.FolderField);
        }


        [TestMethod]
        public async Task ReadTracks_FieldSources_TakeMediaAndBorrowedFromTheFields()
        {
            var mc = new FakeMcReadService()
                .AddFile(1, "A", "B", "1975").SetField(1, "Media Sub Type", "Vinyl")
                .AddFile(2, "A", "B", "1975").SetField(2, "Media Sub Type", "CD; Vinyl")
                .AddFile(3, "A", "B", "1975")
                .AddFile(4, "A", "B", "1975").SetField(4, "Loaned", "1")
                .AddFile(5, "A", "B", "1975").SetField(5, "Loaned", "0");

            mc.LibraryFields.Add(("Loaned", "Borrowed"));

            // The display name and another case work as well as the name
            var settings = Settings(SettingsTests.CompleteIni + "[Fields]\nSourceField=media sub type\nBorrowedField=Borrowed\n");
            var tracks = (await new McLibraryReader(mc, settings).ReadTracksAsync(CancellationToken.None)).ToDictionary(t => t.Id);

            Assert.AreEqual("Vinyl", tracks[1].Media);
            Assert.AreEqual("CD + Vinyl", tracks[2].Media);
            Assert.AreEqual(AlbumBuilder.None, tracks[3].Media);
            Assert.IsTrue(tracks[4].Borrowed);
            Assert.IsFalse(tracks[5].Borrowed);
            Assert.IsFalse(tracks[1].Borrowed);
            Assert.AreEqual(0, mc.PlaylistListRequests);
        }


        [TestMethod]
        public async Task ReadTracks_PlaylistForMedia_FieldForBorrowed()
        {
            var mc = Library().SetField(1, "Loaned", "yes");

            mc.LibraryFields.Add(("Loaned", "Loaned"));

            var settings = Settings(SettingsTests.CompleteIni + "[Playlists]\nSourcePlaylistGroup=Organization\\Source\n[Fields]\nBorrowedField=Loaned\n");
            var tracks = (await new McLibraryReader(mc, settings).ReadTracksAsync(CancellationToken.None)).ToDictionary(t => t.Id);

            Assert.AreEqual("CD", tracks[1].Media);
            Assert.IsTrue(tracks[1].Borrowed);
            Assert.IsFalse(tracks[2].Borrowed, "The borrowed playlist is not used when the field is the source.");
        }


        [TestMethod]
        public async Task ReadTracks_UnknownField_ThrowsNamingTheSetting()
        {
            var mc = Library();
            var settings = Settings(SettingsTests.CompleteIni + "[Fields]\nSourceField=Media Subtype\n");

            var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => new McLibraryReader(mc, settings).ReadTracksAsync(CancellationToken.None));

            StringAssert.Contains(ex.Message, "\"Media Subtype\"");
            StringAssert.Contains(ex.Message, "[Fields] SourceField");
        }


        [TestMethod]
        public async Task ReadTracks_MissingSourceGroup_ThrowsNamingTheSetting()
        {
            var mc = Library();
            var settings = Settings(SettingsTests.CompleteIni + "[Playlists]\nSourcePlaylistGroup=Organization\\Nothing\n");

            var ex = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => new McLibraryReader(mc, settings).ReadTracksAsync(CancellationToken.None));

            StringAssert.Contains(ex.Message, "[Playlists] SourcePlaylistGroup");
        }


        [TestMethod]
        public async Task ReadTracks_TwoSourcesForOneColumn_Throws()
        {
            var settings = Settings(SettingsTests.PlaylistIni + "[Fields]\nSourceField=Media Sub Type\n");

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => new McLibraryReader(Library(), settings).ReadTracksAsync(CancellationToken.None));
        }


        [TestMethod]
        public void IsBorrowedValue_EmptyAndZeroAreNo_AnythingElseIsYes()
        {
            Assert.IsFalse(McLibraryReader.IsBorrowedValue(null));
            Assert.IsFalse(McLibraryReader.IsBorrowedValue(" "));
            Assert.IsFalse(McLibraryReader.IsBorrowedValue("0"));
            Assert.IsTrue(McLibraryReader.IsBorrowedValue("1"));
            Assert.IsTrue(McLibraryReader.IsBorrowedValue("Peter"));
        }

    }

}
