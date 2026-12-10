// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.MCReporting.Tests
{

    /// <summary>
    /// Tests of <see cref="IniFile"/> and <see cref="ReportSettings"/>.
    /// </summary>
    [TestClass]
    public class SettingsTests
    {

        [TestMethod]
        public void IniFile_ReadsSectionsAndKeys_CaseInsensitively()
        {
            var ini = IniFile.Parse("[McWs]\r\nUrl = http://localhost:52199/MCWS/v1 \r\n");

            Assert.AreEqual("http://localhost:52199/MCWS/v1", ini.Get("mcws", "URL"));
        }


        [TestMethod]
        public void IniFile_SkipsCommentsAndKeepsBackslashes()
        {
            var ini = IniFile.Parse("; comment\n# also comment\n[Playlists]\n;SourceGroup=wrong\nSourceGroup=A\\B\\C\n");

            Assert.AreEqual(@"A\B\C", ini.Get("Playlists", "SourceGroup"));
        }


        [TestMethod]
        public void IniFile_IgnoresKeysBeforeAnySection_AndReturnsEmptyForMissing()
        {
            var ini = IniFile.Parse("Orphan=1\n[Owner]\nName=\n");

            Assert.AreEqual(string.Empty, ini.Get("", "Orphan"));
            Assert.AreEqual(string.Empty, ini.Get("Owner", "Name"));
            Assert.AreEqual(string.Empty, ini.Get("Nope", "Nope"));
        }


        [TestMethod]
        public void IniFile_KeepsEqualsSignsInValues()
        {
            var ini = IniFile.Parse("[McWs]\nPassword=a=b=c\n");

            Assert.AreEqual("a=b=c", ini.Get("McWs", "Password"));
        }


        [TestMethod]
        public void Template_HasEveryRequiredKeyEmpty_AndNoColumnSources()
        {
            var settings = ReportSettings.FromIni(IniFile.Parse(ReportFiles.ReadTemplate()), out var missing);

            CollectionAssert.AreEqual(new[] { "[McWs] AccessKey", "[McWs] Username", "[McWs] Password" }, missing.ToArray(),
                "The template fills in the default Url only; every other required key must be left for the user.");
            Assert.AreEqual(string.Empty, settings.SourcePlaylistGroup);
            Assert.AreEqual(string.Empty, settings.BorrowedPlaylist);
            Assert.AreEqual(string.Empty, settings.SourceField);
            Assert.AreEqual(string.Empty, settings.BorrowedField);
            Assert.AreEqual(OptionalColumns.None, settings.Columns, "Media and Borrowed are the owner's own; the template must not assume them.");
        }


        [TestMethod]
        public void Settings_Complete_HasNoMissingKeys_AndNoOptionalColumns()
        {
            var settings = ReportSettings.FromIni(IniFile.Parse(CompleteIni), out var missing);

            Assert.AreEqual(0, missing.Count);
            Assert.AreEqual(string.Empty, settings.OwnerName);
            Assert.AreEqual(OptionalColumns.None, settings.Columns);
        }


        [TestMethod]
        public void Settings_TrimsBackslashesFromPlaylistPaths()
        {
            var settings = ReportSettings.FromIni(IniFile.Parse(CompleteIni + "[Playlists]\nSourcePlaylistGroup=\\My\\Source\\\n"), out _);

            Assert.AreEqual(@"My\Source", settings.SourcePlaylistGroup);
        }


        [TestMethod]
        public void Settings_EmptyOrCommentedOutSource_IsNotUsed()
        {
            var settings = ReportSettings.FromIni(IniFile.Parse(CompleteIni + "[Playlists]\n;SourcePlaylistGroup=A\nBorrowedPlaylist=\n"), out _);

            Assert.AreEqual(OptionalColumns.None, settings.Columns);
        }


        [TestMethod]
        public void Settings_PlaylistForOneColumnAndFieldForTheOther_IsFine()
        {
            var settings = ReportSettings.FromIni(IniFile.Parse(CompleteIni + "[Playlists]\nSourcePlaylistGroup=A\\B\n[Fields]\nBorrowedField=Borrowed\n"), out _);

            Assert.AreEqual(OptionalColumns.All, settings.Columns);
            settings.CheckColumnSources();
        }


        [TestMethod]
        public void Settings_PlaylistAndFieldForTheSameColumn_IsAnError()
        {
            var media = ReportSettings.FromIni(IniFile.Parse(CompleteIni + "[Playlists]\nSourcePlaylistGroup=A\n[Fields]\nSourceField=B\n"), out _);
            var borrowed = ReportSettings.FromIni(IniFile.Parse(CompleteIni + "[Playlists]\nBorrowedPlaylist=A\n[Fields]\nBorrowedField=B\n"), out _);

            StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(media.CheckColumnSources).Message, "[Fields] SourceField");
            StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(borrowed.CheckColumnSources).Message, "[Fields] BorrowedField");
        }


        [TestMethod]
        public void Settings_ColumnSourcesKey_ChangesWithASource_ButNotWithCase()
        {
            string Key(string ini) => ReportSettings.FromIni(IniFile.Parse(CompleteIni + ini), out _).ColumnSourcesKey;

            Assert.AreEqual(Key("[Fields]\nSourceField=Media\n"), Key("[Fields]\nSourceField=MEDIA\n"));
            Assert.AreNotEqual(Key("[Fields]\nSourceField=Media\n"), Key("[Fields]\nBorrowedField=Media\n"));
            Assert.AreNotEqual(Key(""), Key("[Playlists]\nBorrowedPlaylist=A\n"));
        }


        internal const string CompleteIni = "[McWs]\nAccessKey=ABC123\nUrl=http://localhost:52199/MCWS/v1\nUsername=u\nPassword=p\n";

        /// <summary>A complete file with playlists as the source of both Media and Borrowed.</summary>
        internal const string PlaylistIni = CompleteIni
            + "[Playlists]\nSourcePlaylistGroup=Organization\\Source\nBorrowedPlaylist=Organization\\Situation\\Borrowed\n";

    }

}
