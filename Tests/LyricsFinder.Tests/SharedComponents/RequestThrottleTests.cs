// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

using MediaCenter.SharedComponents;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.LyricsFinder.Tests.SharedComponents
{

    /// <summary>
    /// Unit tests of <see cref="RequestThrottle"/>.
    /// </summary>
    [TestClass]
    public class RequestThrottleTests
    {

        private static Func<Task<int>> Failing(HttpStatusCode statusCode, TimeSpan? retryAfter, Action onRequest)
        {
            return () =>
            {
                onRequest();

                throw new HttpStatusException("Test", statusCode, retryAfter);
            };
        }


        [TestMethod]
        public async Task Requests_RunOneAtATime()
        {
            var throttle = new RequestThrottle();
            var running = 0;
            var maxRunning = 0;

            await Task.WhenAll(Enumerable.Range(0, 5).Select(i => throttle.RunAsync(async () =>
            {
                maxRunning = Math.Max(maxRunning, Interlocked.Increment(ref running));
                await Task.Delay(20);

                return Interlocked.Decrement(ref running);
            }, 0)));

            Assert.AreEqual(1, maxRunning);
        }


        [TestMethod]
        public async Task Pause_IsKeptBetweenRequests_ButNotBeforeTheFirst()
        {
            var throttle = new RequestThrottle();
            var clock = Stopwatch.StartNew();

            await throttle.RunAsync(() => Task.FromResult(1), 5000);
            Assert.IsLessThan(4000L, clock.ElapsedMilliseconds, "No pause before the first request");

            clock.Restart();
            await throttle.RunAsync(() => Task.FromResult(1), 300);
            Assert.IsGreaterThan(200L, clock.ElapsedMilliseconds);
        }


        [TestMethod]
        public async Task RetryAfter_IsHonoured()
        {
            var throttle = new RequestThrottle();
            var count = 0;
            var clock = Stopwatch.StartNew();

            var ret = await throttle.RunAsync(() => (++count == 1)
                ? throw new HttpStatusException("Test", HttpStatusException.TooManyRequests, TimeSpan.FromMilliseconds(300))
                : Task.FromResult(42), 0);

            Assert.AreEqual(42, ret);
            Assert.AreEqual(2, count);
            Assert.IsGreaterThan(250L, clock.ElapsedMilliseconds);
        }


        [TestMethod]
        public async Task Request_IsGivenUp_AfterTheLastAttempt()
        {
            var throttle = new RequestThrottle(maxAttempts: 2);
            var count = 0;

            await Assert.ThrowsExactlyAsync<HttpStatusException>(() => throttle.RunAsync(
                Failing(HttpStatusCode.ServiceUnavailable, TimeSpan.Zero, () => count++), 0));

            Assert.AreEqual(2, count);
        }


        [TestMethod]
        public async Task LongRetryAfter_FailsAtOnce_AndNoMoreRequestsAreSent()
        {
            var throttle = new RequestThrottle(maxRetryAfterSeconds: 1);
            var count = 0;
            var request = Failing(HttpStatusException.TooManyRequests, TimeSpan.FromHours(1), () => count++);

            await Assert.ThrowsExactlyAsync<HttpStatusException>(() => throttle.RunAsync(request, 0));
            await Assert.ThrowsExactlyAsync<HttpStatusException>(() => throttle.RunAsync(request, 0));

            Assert.AreEqual(1, count);
        }


        [TestMethod]
        [DataRow(HttpStatusCode.NotFound)]
        [DataRow(HttpStatusCode.ServiceUnavailable)]
        public async Task OtherFailures_AreNotTriedAgain(HttpStatusCode statusCode)
        {
            var throttle = new RequestThrottle();
            var count = 0;

            await Assert.ThrowsExactlyAsync<HttpStatusException>(() => throttle.RunAsync(Failing(statusCode, null, () => count++), 0));

            Assert.AreEqual(1, count);
            Assert.AreEqual(42, await throttle.RunAsync(() => Task.FromResult(42), 0), "A failure must not block the next request");
        }


        [TestMethod]
        public async Task Statistics_CountRequestsAndWaits()
        {
            var throttle = new RequestThrottle();
            var before = throttle.GetStatistics();
            var count = 0;

            await throttle.RunAsync(() => (++count == 1)
                ? throw new HttpStatusException("Test", HttpStatusException.TooManyRequests, TimeSpan.FromMilliseconds(100))
                : Task.FromResult(42), 0);

            var statistics = throttle.GetStatistics().Since(before);

            Assert.AreEqual(2, statistics.RequestCount);
            Assert.AreEqual(1, statistics.WaitCount);
            Assert.IsGreaterThan(50.0, statistics.WaitTime.TotalMilliseconds);
            Assert.AreEqual(0, before.RequestCount, "An earlier reading does not change");
        }


        [TestMethod]
        public async Task Waiting_CanBeCanceled()
        {
            var throttle = new RequestThrottle();

            await throttle.RunAsync(() => Task.FromResult(1), 0);

            using (var source = new CancellationTokenSource(50))
            {
                await Assert.ThrowsAsync<OperationCanceledException>(() => throttle.RunAsync(() => Task.FromResult(1), 30000, source.Token));
            }

            Assert.AreEqual(42, await throttle.RunAsync(() => Task.FromResult(42), 0));
        }

    }

}
