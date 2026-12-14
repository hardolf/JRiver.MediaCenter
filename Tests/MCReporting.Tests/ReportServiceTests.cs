// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.MCReporting.Tests
{

    /// <summary>
    /// Tests of <see cref="ReportService"/> and <see cref="ReportDatabase"/> in a temporary folder.
    /// </summary>
    [TestClass]
    public class ReportServiceTests
    {

        private string _folder;


        [TestInitialize]
        public void Initialize()
        {
            _folder = Path.Combine(Path.GetTempPath(), "MCReporting.Tests." + Guid.NewGuid().ToString("N"));
        }


        [TestCleanup]
        public void Cleanup()
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, true);
        }


        private ReportService Service(FakeMcReadService mc = null)
            => new ReportService(new ReportFiles(_folder), _ => mc ?? new FakeMcReadService());


        [TestMethod]
        public void CheckSettings_FirstStart_CreatesTheIniFromTheTemplate()
        {
            var service = Service();

            Assert.AreEqual(SettingsState.Created, service.CheckSettings(out var settings, out _));
            Assert.IsNull(settings);
            Assert.AreEqual(ReportFiles.ReadTemplate(), File.ReadAllText(service.IniPath));
        }


        [TestMethod]
        public void CheckSettings_SecondStartUnfilled_IsIncomplete_AndNamesTheKeys()
        {
            var service = Service();

            service.CheckSettings(out _, out _);

            Assert.AreEqual(SettingsState.Incomplete, service.CheckSettings(out _, out var missing));
            CollectionAssert.Contains(missing.ToArray(), "[McWs] AccessKey");
        }


        [TestMethod]
        public void CheckSettings_Filled_IsOk()
        {
            var service = Service();

            Directory.CreateDirectory(_folder);
            File.WriteAllText(service.IniPath, SettingsTests.CompleteIni + "[Owner]\nTitle=Owner Title\nName=Owner Name\n");

            Assert.AreEqual(SettingsState.Ok, service.CheckSettings(out var settings, out _));
            Assert.AreEqual("Owner Name", settings.OwnerName);
            Assert.AreEqual("Owner Name", service.GetOwnerName());
            Assert.AreEqual("Owner Title", settings.OwnerTitle);
            Assert.AreEqual("Owner Title", service.GetOwnerTitle());
        }


        [TestMethod]
        public void GetOwnerTitle_NotSet_IsEmpty()
        {
            var service = Service();

            Assert.AreEqual(string.Empty, service.GetOwnerTitle(), "No settings file");

            Directory.CreateDirectory(_folder);
            File.WriteAllText(service.IniPath, SettingsTests.CompleteIni);

            Assert.AreEqual(string.Empty, service.GetOwnerTitle(), "The workbook uses its default title");
        }


        [TestMethod]
        public void GetAlbumTable_NoDatabase_ReturnsNull()
        {
            Assert.IsNull(Service().GetAlbumTable());
            Assert.IsNull(Service().GetRefreshedLocal());
        }


        [TestMethod]
        public async Task Refresh_ThenGetAlbumTable_ReturnsTheRows()
        {
            var mc = new FakeMcReadService()
                .AddPlaylist(10, @"Organization\Source\CD", 1, 2)
                .AddPlaylist(11, @"Organization\Source\Vinyl", 3)
                .AddPlaylist(20, @"Organization\Situation\Borrowed", 3)
                .AddFile(1, "Artist", "Album", "1975")
                .AddFile(2, "Artist", "Album", "1975")
                .AddFile(3, "Artist", "Album", "1975");
            var service = Service(mc);

            Directory.CreateDirectory(_folder);
            File.WriteAllText(service.IniPath, SettingsTests.PlaylistIni);

            var (tracks, albums) = await service.RefreshAsync(CancellationToken.None);
            var table = service.GetAlbumTable();

            Assert.AreEqual(3, tracks);
            Assert.AreEqual(2, albums);
            Assert.AreEqual(2, table.GetLength(0));
            Assert.AreEqual(ReportService.AlbumColumns.Count, table.GetLength(1));
            Assert.AreEqual("CD", table[0, 3]);
            Assert.AreEqual(string.Empty, table[0, 4]);
            Assert.AreEqual("Vinyl", table[1, 3]);
            Assert.AreEqual(ReportService.BorrowedMark, table[1, 4]);
            Assert.IsNotNull(service.GetRefreshedLocal());
        }


        [TestMethod]
        public async Task Refresh_ReplacesEarlierData()
        {
            var mc = new FakeMcReadService()
                .AddPlaylist(10, @"Organization\Source\CD", 1)
                .AddPlaylist(20, @"Organization\Situation\Borrowed")
                .AddFile(1, "Artist", "Album", "1975")
                .AddFile(2, "Other", "Album", "1975");
            var service = Service(mc);

            Directory.CreateDirectory(_folder);
            File.WriteAllText(service.IniPath, SettingsTests.PlaylistIni);

            await service.RefreshAsync(CancellationToken.None);
            mc.AudioFiles.RemoveAt(1);
            await service.RefreshAsync(CancellationToken.None);

            Assert.AreEqual(1, service.GetAlbumTable().GetLength(0));
        }


        [TestMethod]
        public async Task Refresh_IncompleteSettings_Throws()
        {
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Service().RefreshAsync(CancellationToken.None));
        }


        [TestMethod]
        public async Task Refresh_WithoutColumnSources_LeavesMediaAndBorrowedOut_AndSplitsCopiesByFolder()
        {
            var mc = new FakeMcReadService()
                .AddFile(1, "Artist", "Album", "1975", @"D:\Music\CD\Artist\Album\")
                .AddFile(2, "Artist", "Album", "1975", @"D:\Music\Vinyl\Artist\Album\");
            var service = Service(mc);

            Directory.CreateDirectory(_folder);
            File.WriteAllText(service.IniPath, SettingsTests.CompleteIni);

            var (_, albums) = await service.RefreshAsync(CancellationToken.None);
            var table = service.GetAlbumTable();

            Assert.AreEqual(2, albums, "Two copies of an album count as two, also without Media.");
            Assert.AreEqual(string.Empty, table[0, 3]);
            Assert.AreEqual(string.Empty, table[0, 4]);
            Assert.AreEqual(string.Empty, table[0, 5], "No price yet");
            Assert.AreEqual(string.Empty, table[0, 6]);
            CollectionAssert.AreEqual(new[] { "Media", "Borrowed" }, service.GetUnusedColumns().ToArray());
            Assert.IsFalse(service.ColumnSourcesChanged());
        }


        [TestMethod]
        public async Task ColumnSourcesChanged_AfterTheIniChanges_UntilTheNextRefresh()
        {
            var mc = new FakeMcReadService()
                .AddPlaylist(10, @"Organization\Source\CD", 1)
                .AddPlaylist(20, @"Organization\Situation\Borrowed")
                .AddFile(1, "Artist", "Album", "1975");
            var service = Service(mc);

            Directory.CreateDirectory(_folder);
            File.WriteAllText(service.IniPath, SettingsTests.PlaylistIni);
            await service.RefreshAsync(CancellationToken.None);

            Assert.AreEqual(0, service.GetUnusedColumns().Count);
            Assert.IsFalse(service.ColumnSourcesChanged());

            File.WriteAllText(service.IniPath, SettingsTests.CompleteIni);

            Assert.IsTrue(service.ColumnSourcesChanged());
            Assert.AreEqual(0, service.GetUnusedColumns().Count, "The columns follow the data until the next refresh.");

            await service.RefreshAsync(CancellationToken.None);

            Assert.IsFalse(service.ColumnSourcesChanged());
            Assert.AreEqual(2, service.GetUnusedColumns().Count);
        }


        [TestMethod]
        public void GetUnusedColumns_NoDatabase_IsEmpty()
        {
            Assert.AreEqual(0, Service().GetUnusedColumns().Count);
            Assert.IsFalse(Service().ColumnSourcesChanged());
        }

    }

}
