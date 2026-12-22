// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using MediaCenter.LyricsFinder.Model;
using MediaCenter.LyricsFinder.Model.LyricServices;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.LyricsFinder.Tests.Model
{

    /// <summary>
    /// Unit tests of <see cref="LyricSearch.UnusableServicesText"/>, the check before every search.
    /// </summary>
    [TestClass]
    public class LyricSearchTests
    {

        private sealed class TestService : AbstractLyricService
        {
            public string Missing { get; set; }

            public override string MissingSettingText => Missing;
        }


        private static TestService Service(string name, bool isActive = true, string missing = null, string suspendedReason = null)
        {
            var service = new TestService { IsImplemented = true, IsActive = isActive, Missing = missing, SuspendedReason = suspendedReason };

            service.Credit.ServiceName = name;

            return service;
        }


        private static LyricsFinderDataType Data(params AbstractLyricService[] services)
        {
            var data = new LyricsFinderDataType();

            data.LyricServices.AddRange(services);

            return data;
        }


        [TestMethod]
        public void OneUsableService_AllowsTheSearch()
        {
            var data = Data(Service("LRCLIB"), Service("STANDS4", missing: "the token is missing"), Service("Musixmatch", isActive: false));

            Assert.IsNull(LyricSearch.UnusableServicesText(data));
        }


        [TestMethod]
        public void NoActiveService_SaysSo()
        {
            var text = LyricSearch.UnusableServicesText(Data(Service("LRCLIB", isActive: false)));

            Assert.IsNotNull(text);
            Assert.Contains("No lyric service is active.", text);
            Assert.Contains("Tools > Lyric Services", text);
        }


        [TestMethod]
        public void ActiveServicesLackingASetting_AreNamedWithWhatIsMissing()
        {
            var text = LyricSearch.UnusableServicesText(Data(Service("STANDS4", missing: "the token is missing"), Service("LRCLIB", isActive: false)));

            Assert.IsNotNull(text);
            Assert.Contains("- STANDS4: the token is missing", text);
            Assert.DoesNotContain("LRCLIB", text);
            Assert.Contains("Tools > Lyric Services", text);
        }


        [TestMethod]
        public void SuspendedServices_AreNamedWithTheReason()
        {
            var text = LyricSearch.UnusableServicesText(Data(Service("Musixmatch", suspendedReason: "Daily limit reached.")));

            Assert.IsNotNull(text);
            Assert.Contains("- Musixmatch: suspended for this session: Daily limit reached.", text);
        }

    }

}
