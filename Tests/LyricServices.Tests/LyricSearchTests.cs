// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using MediaCenter.LyricsFinder.Model;
using MediaCenter.LyricsFinder.Model.LyricServices;
using MediaCenter.McWs;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.LyricsFinder.ServiceTests
{

    /// <summary>
    /// Unit tests of <see cref="LyricSearch"/> with simulated lyric services.
    /// </summary>
    [TestClass]
    public class LyricSearchTests
    {

        /// <summary>
        /// A lyric service that does what the test tells it to. The search clones share the behavior and the call count.
        /// </summary>
        private sealed class SimulatedService : AbstractLyricService
        {

            private sealed class SharedState
            {
                public int Calls;
                public int Canceled;
            }

            private readonly Func<SimulatedService, CancellationToken, Task<string>> _answer;
            private readonly SharedState _state;

            public int Calls => _state.Calls;

            public int Canceled => _state.Canceled;

            public string MissingSetting { get; set; }

            public override string MissingSettingText => MissingSetting;


            public SimulatedService(string name, Func<SimulatedService, CancellationToken, Task<string>> answer)
            {
                _answer = answer;
                _state = new SharedState();
                Credit.ServiceName = name;
                IsActive = true;
                IsImplemented = true;
            }


            private SimulatedService(SimulatedService source)
                : base(source)
            {
                _answer = source._answer;
                _state = source._state;
            }


            public override ILyricService Clone() => new SimulatedService(this);


            public override async Task<AbstractLyricService> ProcessAsync(McMplItem mcItem, CancellationToken cancellationToken, bool isGetAll = false)
            {
                await base.ProcessAsync(mcItem, cancellationToken, isGetAll);

                Interlocked.Increment(ref _state.Calls);

                try
                {
                    await AddFoundLyric(await _answer(this, cancellationToken), null);
                }
                catch (OperationCanceledException)
                {
                    Interlocked.Increment(ref _state.Canceled);
                    throw;
                }

                return this;
            }

        }


        /// <summary>
        /// The LyricsFinder data without a data file.
        /// </summary>
        private sealed class UnsavedData : LyricsFinderDataType
        {
            public override Task SaveAsync() => Task.CompletedTask;
        }


        private readonly List<Exception> _exceptions = new List<Exception>();


        private static SimulatedService Finding(string name) => new SimulatedService(name, (s, t) => Task.FromResult("Lyric from " + name));

        private static SimulatedService NotFinding(string name) => new SimulatedService(name, (s, t) => Task.FromResult<string>(null));

        private static SimulatedService Failing(string name) => new SimulatedService(name, (s, t) => throw new HttpRequestException("No network"));

        private static SimulatedService Waiting(string name) => new SimulatedService(name, async (s, t) =>
        {
            await Task.Delay(Timeout.Infinite, t);

            return null;
        });


        private static LyricsFinderDataType Data(bool isSerial, params AbstractLyricService[] services)
        {
            var ret = new UnsavedData();

            ret.MainData.SerialServiceRequestsDuringAutomaticSearch = isSerial;
            ret.LyricServices.AddRange(services);

            return ret;
        }


        private async Task<List<AbstractLyricService>> SearchAsync(LyricsFinderDataType data, SearchFailures failures = null, bool isGetAll = false)
        {
            var item = new McMplItem { Artist = "Artist", Album = "Album", Name = "Title" };

            return await LyricSearch.SearchAsync(data, item, _exceptions, CancellationToken.None, isGetAll, failures);
        }


        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task FailingService_DoesNotHideTheLyricFromAnother(bool isSerial)
        {
            var result = await SearchAsync(Data(isSerial, Failing("A"), Finding("B")));

            Assert.AreEqual(LyricsResultEnum.Found, LyricSearch.ItemResult(result, false));
        }


        [TestMethod]
        [Timeout(10000, CooperativeCancellation = false)]
        public async Task ParallelSearch_CancelsTheOthers_WhenALyricIsFound()
        {
            var waiting = Waiting("A");
            var failures = new SearchFailures();
            var result = await SearchAsync(Data(false, waiting, Finding("B")), failures);

            Assert.AreEqual(1, waiting.Canceled);
            Assert.AreEqual(LyricsResultEnum.Found, LyricSearch.ItemResult(result, false));
            Assert.AreEqual(LyricsResultEnum.Canceled, result[0].LyricResult);
            Assert.IsEmpty(_exceptions);
            Assert.AreEqual(0, failures.FailureCount, "A canceled service has not failed");
        }


        [TestMethod]
        public async Task SerialSearch_StopsAtTheFirstLyric()
        {
            var first = NotFinding("A");
            var second = Finding("B");
            var third = Finding("C");

            await SearchAsync(Data(true, first, second, third));

            Assert.AreEqual(1, first.Calls);
            Assert.AreEqual(1, second.Calls);
            Assert.AreEqual(0, third.Calls, "The request must be saved");
        }


        [TestMethod]
        public async Task ManualSearch_AsksAllServices_AlsoWhenSerial()
        {
            var result = await SearchAsync(Data(true, Finding("A"), Finding("B")), isGetAll: true);

            Assert.AreEqual(2, result.Count(s => s.LyricResult == LyricsResultEnum.Found));
        }


        [TestMethod]
        public async Task ItemResult_IsError_OnlyWhenNoServiceAnswered()
        {
            Assert.AreEqual(LyricsResultEnum.Error, LyricSearch.ItemResult(await SearchAsync(Data(false, Failing("A"), Failing("B"))), false));
            Assert.AreEqual(LyricsResultEnum.NotFound, LyricSearch.ItemResult(await SearchAsync(Data(false, Failing("A"), NotFinding("B"))), false));
            Assert.AreEqual(LyricsResultEnum.Canceled, LyricSearch.ItemResult(await SearchAsync(Data(false, NotFinding("A"))), true));
            Assert.AreEqual(LyricsResultEnum.NotProcessedYet, LyricSearch.ItemResult(await SearchAsync(Data(false)), false));
            Assert.HasCount(3, _exceptions);
        }


        [TestMethod]
        public async Task ThreeFailuresInARow_LeaveTheServiceOut_ButDoNotSuspendIt()
        {
            var failing = Failing("A");
            var data = Data(false, failing, NotFinding("B"));
            var failures = new SearchFailures();

            for (var i = 0; i < 5; i++)
                await SearchAsync(data, failures);

            Assert.AreEqual(3, failing.Calls);
            Assert.AreEqual("No network", failures.LeftOutServices[failing]);
            Assert.IsFalse(failing.IsSuspended);
            Assert.HasCount(2, LyricSearch.AvailableServices(data), "The next search tries it again");
        }


        [TestMethod]
        public async Task AnAnswer_EndsTheRowOfFailures()
        {
            var count = 0;
            var unstable = new SimulatedService("A", (s, t) => (++count % 3 == 0) ? Task.FromResult<string>(null) : throw new HttpRequestException("Test"));
            var data = Data(false, unstable);
            var failures = new SearchFailures();

            for (var i = 0; i < 9; i++)
                await SearchAsync(data, failures);

            Assert.AreEqual(9, unstable.Calls);
            Assert.AreEqual(6, failures.FailureCount);
            Assert.IsEmpty(failures.LeftOutServices);
        }


        [TestMethod]
        public async Task ServiceThatStopsItself_IsSuspendedAtOnce()
        {
            var rejected = new SimulatedService("A", (s, t) =>
            {
                s.IsActive = false;

                throw new LyricsQuotaExceededException("Quota used");
            });

            await SearchAsync(Data(false, rejected));

            Assert.IsTrue(rejected.IsSuspended);
            Assert.AreEqual("Quota used", rejected.SuspendedReason);
            Assert.IsTrue(rejected.IsActive, "The user's own choice is kept");
        }


        [TestMethod]
        public async Task ServiceWithAMissingSetting_IsSkipped()
        {
            var service = Finding("A");

            service.MissingSetting = "the API key is missing";

            Assert.IsEmpty(await SearchAsync(Data(false, service)));
            Assert.AreEqual(0, service.Calls);
        }

    }

}
