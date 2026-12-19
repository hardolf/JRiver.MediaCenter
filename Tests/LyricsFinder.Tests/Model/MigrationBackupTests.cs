// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.IO;
using System.Threading.Tasks;

using MediaCenter.LyricsFinder.Model;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.LyricsFinder.Tests.Model
{

    /// <summary>
    /// Unit tests of the versioned migration backup in <see cref="LyricsFinderDataType"/>.
    /// </summary>
    /// <remarks>
    /// <para>These tests are hermetic: they work in a temporary folder of their own, never with the user's data file.</para>
    /// <para>1.4.0 kept one unversioned <c>LyricsFinder.pre-migration.xml</c>, so a later version that migrates the data
    /// again would find it and take no backup of its own.</para>
    /// </remarks>
    [TestClass]
    public class MigrationBackupTests
    {

        private string _folder;
        private LyricsFinderDataType _data;


        [TestInitialize]
        public void Initialize()
        {
            _folder = Path.Combine(Path.GetTempPath(), "LyricsFinder.Tests." + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);

            _data = new LyricsFinderDataType(Path.Combine(_folder, "LyricsFinder.xml"));
            File.WriteAllText(_data.DataFilePath, "current");
        }


        [TestCleanup]
        public void Cleanup()
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, true);
        }


        private string PathOf(string fileName) => Path.Combine(_folder, fileName);


        [TestMethod]
        public void MigrationBackupFilePath_IsNamedAfterTheRunningVersion()
        {
            var version = typeof(LyricsFinderDataType).Assembly.GetName().Version;

            Assert.AreEqual(PathOf($"LyricsFinder.pre-{version.Major}.{version.Minor}.{version.Build}.xml"), _data.MigrationBackupFilePath);
        }


        [TestMethod]
        public void GetVersionedBackupFilePath_UsesMajorMinorAndBuildOnly()
        {
            Assert.AreEqual(PathOf("LyricsFinder.pre-1.4.0.xml"), _data.GetVersionedBackupFilePath(new Version(1, 4, 0, 7)));
            Assert.AreEqual(PathOf("LyricsFinder.pre-2.0.0.xml"), _data.GetVersionedBackupFilePath(new Version(2, 0)));
        }


        [TestMethod]
        public async Task EnsureMigrationBackupAsync_WithNoBackup_CopiesTheDataFile()
        {
            Assert.IsTrue(await _data.EnsureMigrationBackupAsync());

            Assert.AreEqual("current", File.ReadAllText(_data.MigrationBackupFilePath));
        }


        [TestMethod]
        public async Task EnsureMigrationBackupAsync_WithABackupOfThisVersion_KeepsIt()
        {
            File.WriteAllText(_data.MigrationBackupFilePath, "first start");

            Assert.IsTrue(await _data.EnsureMigrationBackupAsync());

            Assert.AreEqual("first start", File.ReadAllText(_data.MigrationBackupFilePath));
        }


        [TestMethod]
        public async Task EnsureMigrationBackupAsync_WithOnlyAnOlderBackup_TakesItsOwn()
        {
            var olderPath = PathOf("LyricsFinder.pre-1.4.0.xml");

            File.WriteAllText(olderPath, "as 1.4.0 found it");

            Assert.IsTrue(await _data.EnsureMigrationBackupAsync());

            Assert.AreEqual("as 1.4.0 found it", File.ReadAllText(olderPath));
            Assert.AreEqual("current", File.ReadAllText(_data.MigrationBackupFilePath));
        }


        [TestMethod]
        public async Task RenameLegacyMigrationBackupAsync_WithALegacyBackup_RenamesItTo140()
        {
            File.WriteAllText(_data.LegacyMigrationBackupFilePath, "legacy");

            Assert.IsTrue(await _data.RenameLegacyMigrationBackupAsync());

            Assert.IsFalse(File.Exists(_data.LegacyMigrationBackupFilePath));
            Assert.AreEqual("legacy", File.ReadAllText(PathOf("LyricsFinder.pre-1.4.0.xml")));
        }


        [TestMethod]
        public async Task RenameLegacyMigrationBackupAsync_WhenTheTargetExists_TouchesNeither()
        {
            var targetPath = PathOf("LyricsFinder.pre-1.4.0.xml");

            File.WriteAllText(_data.LegacyMigrationBackupFilePath, "legacy");
            File.WriteAllText(targetPath, "target");

            Assert.IsFalse(await _data.RenameLegacyMigrationBackupAsync());

            Assert.AreEqual("legacy", File.ReadAllText(_data.LegacyMigrationBackupFilePath));
            Assert.AreEqual("target", File.ReadAllText(targetPath));
        }


        [TestMethod]
        public async Task RenameLegacyMigrationBackupAsync_WithNoLegacyBackup_DoesNothing()
        {
            Assert.IsFalse(await _data.RenameLegacyMigrationBackupAsync());

            Assert.HasCount(1, Directory.GetFiles(_folder));
        }

    }

}
