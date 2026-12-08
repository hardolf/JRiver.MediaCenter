// Authors: Bent, with Claude Opus 5.5 (Anthropic)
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
        public void Template_HasEveryRequiredKeyEmpty_AndDefaultPlaylists()
        {
            var settings = ReportSettings.FromIni(IniFile.Parse(ReportFiles.ReadTemplate()), out var missing);

            CollectionAssert.AreEqual(new[] { "[McWs] AccessKey", "[McWs] Username", "[McWs] Password" }, missing.ToArray(),
                "The template fills in the default Url only; every other required key must be left for the user.");
            Assert.AreEqual(ReportSettings.DefaultSourceGroup, settings.SourceGroup);
            Assert.AreEqual(ReportSettings.DefaultBorrowedPlaylist, settings.BorrowedPlaylist);
        }


        [TestMethod]
        public void Settings_Complete_HasNoMissingKeys_AndOptionalDefaults()
        {
            var settings = ReportSettings.FromIni(IniFile.Parse(CompleteIni), out var missing);

            Assert.AreEqual(0, missing.Count);
            Assert.AreEqual(string.Empty, settings.OwnerName);
            Assert.AreEqual(ReportSettings.DefaultSourceGroup, settings.SourceGroup);
        }


        [TestMethod]
        public void Settings_TrimsBackslashesFromPlaylistPaths()
        {
            var settings = ReportSettings.FromIni(IniFile.Parse(CompleteIni + "[Playlists]\nSourceGroup=\\My\\Source\\\n"), out _);

            Assert.AreEqual(@"My\Source", settings.SourceGroup);
        }


        internal const string CompleteIni = "[McWs]\nAccessKey=ABC123\nUrl=http://localhost:52199/MCWS/v1\nUsername=u\nPassword=p\n";

    }

}
