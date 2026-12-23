// Authors: Claude Opus 5.5 (Anthropic)
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using MediaCenter.LyricsFinder.Model;
using MediaCenter.LyricsFinder.Model.LyricServices;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.LyricsFinder.ServiceTests
{

    /// <summary>
    /// Unit tests of how <see cref="LyricsFinderDataType"/> treats saved lyric services without a loaded type.
    /// </summary>
    [TestClass]
    [DoNotParallelize] // The known types are static
    public class LyricsFinderDataTypeTests
    {

        private string _directory;
        private string _path;


        [TestInitialize]
        public void Initialize()
        {
            _directory = Path.Combine(Path.GetTempPath(), "LyricsFinderTests-" + Guid.NewGuid().ToString("N"));
            _path = Path.Combine(_directory, "LyricsFinder.xml");
            Directory.CreateDirectory(_directory);
        }


        [TestCleanup]
        public void Cleanup()
        {
            LyricsFinderDataType.XmlKnownTypes.Clear();
            Directory.Delete(_directory, true);
        }


        private static void SetKnownTypes(params Type[] serviceTypes)
        {
            LyricsFinderDataType.XmlKnownTypes.Clear();
            LyricsFinderDataType.XmlKnownTypes.AddRange(new[] { typeof(LyricsFinderDataType), typeof(AbstractLyricService), typeof(CreditType) });
            LyricsFinderDataType.XmlKnownTypes.AddRange(serviceTypes);
        }


        /// <summary>
        /// Writes a data file with Musixmatch first and CajunLyrics last.
        /// </summary>
        private async Task WriteDataFileAsync()
        {
            SetKnownTypes(typeof(MusiXmatchService), typeof(CajunLyricsService));

            var data = new LyricsFinderDataType(_path);

            data.LyricServices.Add(new MusiXmatchService { Token = "secret", Comment = "Line 1\r\nLine 2" });
            data.LyricServices.Add(new CajunLyricsService());

            await data.SaveAsync();
        }


        private async Task ChangeAndSaveAsync(int delay)
        {
            var data = LyricsFinderDataType.Load(_path);

            data.MainData.DelayMilliSecondsBetweenSearches = delay;

            await data.SaveAsync();
        }


        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task MissingService_KeepsItsSettings(bool isOtherServiceFound)
        {
            await WriteDataFileAsync();

            if (isOtherServiceFound)
                SetKnownTypes(typeof(CajunLyricsService));
            else
                SetKnownTypes();

            Assert.Contains(nameof(MusiXmatchService), LyricsFinderDataType.Load(_path).UnavailableLyricServiceTypes);
            Assert.IsEmpty(LyricsFinderDataType.Load(_path).RemovedLyricServiceTypes);

            // Two starts without the DLL
            await ChangeAndSaveAsync(1234);
            await ChangeAndSaveAsync(2345);

            SetKnownTypes(typeof(MusiXmatchService), typeof(CajunLyricsService));

            var data = LyricsFinderDataType.Load(_path);
            var service = data.LyricServices.First() as MusiXmatchService;

            Assert.HasCount(2, data.LyricServices);
            Assert.IsNotNull(service, "The service has its old position");
            Assert.AreEqual("secret", service.Token);
            Assert.AreEqual("Line 1\r\nLine 2", service.Comment);
            Assert.AreEqual(2345, data.MainData.DelayMilliSecondsBetweenSearches);
        }


        [TestMethod]
        [DataRow(null, 10)]
        [DataRow(25, 25)]
        [DataRow(0, 10)]
        [DataRow(101, 10)]
        public void MaxLyricsPerService_IsTheDefault_WhenMissingOrOutOfRange(int? saved, int expected)
        {
            var element = (saved == null) ? string.Empty : $"<MaxLyricsPerService>{saved}</MaxLyricsPerService>";
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(MainDataType));

            using (var reader = new StringReader($"<MainDataType>{element}</MainDataType>"))
            {
                var mainData = (MainDataType)serializer.Deserialize(reader);

                Assert.AreEqual(expected, mainData.MaxLyricsPerService);
            }
        }


        [TestMethod]
        public async Task RemovedQuotaElements_OfAnOlderVersion_AreSkipped()
        {
            SetKnownTypes(typeof(Stands4Service));

            var data = new LyricsFinderDataType(_path);

            data.LyricServices.Add(new Stands4Service { Token = "secret", UserId = "user" });
            await data.SaveAsync();

            // As 1.4.1 wrote them
            var xml = File.ReadAllText(_path);
            var old = "<Token>secret</Token><DailyQuota>100</DailyQuota>"
                + "<QuotaResetTime><DateTime>2026-12-22T04:00:00</DateTime><TimeZoneId>Eastern Standard Time</TimeZoneId></QuotaResetTime>";

            Assert.Contains("<Token>secret</Token>", xml);
            File.WriteAllText(_path, xml.Replace("<Token>secret</Token>", old));

            var service = LyricsFinderDataType.Load(_path).LyricServices.Single() as Stands4Service;

            Assert.IsNotNull(service);
            Assert.AreEqual("secret", service.Token);
            Assert.AreEqual("user", service.UserId);
        }


        [TestMethod]
        public async Task RetiredService_IsRemoved()
        {
            await WriteDataFileAsync();
            File.WriteAllText(_path, File.ReadAllText(_path).Replace(nameof(MusiXmatchService), "ChartLyricsService"));
            SetKnownTypes(typeof(CajunLyricsService));

            var data = LyricsFinderDataType.Load(_path);

            Assert.Contains("ChartLyricsService", data.RemovedLyricServiceTypes);
            Assert.IsEmpty(data.UnavailableLyricServiceTypes);

            await ChangeAndSaveAsync(1234);

            Assert.DoesNotContain("ChartLyricsService", File.ReadAllText(_path));
        }

    }

}
