// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;


namespace MediaCenter.SharedComponents
{

    /// <summary>
    /// Runs the requests to one service one at a time, with a pause between them, and waits when the service asks for it.
    /// </summary>
    /// <remarks>
    /// <para>Use one instance per service, shared by everything that calls the service.</para>
    /// <para>A request that fails with <see cref="HttpStatusException.IsRetryRequested"/> is tried again after the
    /// time in Retry-After, plus 10-30% so that many clients do not return at the same moment. The other requests
    /// wait too, as they would meet the same answer.</para>
    /// </remarks>
    public sealed class RequestThrottle
    {

        private static readonly TimeSpan _defaultRetryAfter = TimeSpan.FromSeconds(10);

        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

        // Both are read and written only while the gate is held
        private TimeSpan _blockedUntil = TimeSpan.Zero;
        private TimeSpan? _lastRequestEnd;

        // Replaced by a new instance at every change, so it can be read at any time
        private volatile RequestStatistics _statistics = new RequestStatistics(0, TimeSpan.Zero, 0, TimeSpan.Zero);


        /// <summary>
        /// Gets the maximum number of times one request is sent.
        /// </summary>
        public int MaxAttempts { get; }

        /// <summary>
        /// Gets the longest time to wait for a service that asks for it. If it asks for more, the request fails at once.
        /// </summary>
        public TimeSpan MaxRetryAfter { get; }


        /// <summary>
        /// Initializes a new instance of the <see cref="RequestThrottle"/> class.
        /// </summary>
        /// <param name="maxAttempts">The maximum number of times one request is sent.</param>
        /// <param name="maxRetryAfterSeconds">The longest time in seconds to wait for a service that asks for it.</param>
        public RequestThrottle(int maxAttempts = 3, int maxRetryAfterSeconds = 60)
        {
            MaxAttempts = Math.Max(1, maxAttempts);
            MaxRetryAfter = TimeSpan.FromSeconds(maxRetryAfterSeconds);
        }


        /// <summary>
        /// Runs the request when it is its turn.
        /// </summary>
        /// <typeparam name="T">The type of the result.</typeparam>
        /// <param name="request">The function sending the request. It may be called more than once.</param>
        /// <param name="pauseMilliSeconds">The pause in milliseconds since the previous request ended.</param>
        /// <param name="cancellationToken">The cancellation token. It also ends the waiting.</param>
        /// <returns>The result of the request.</returns>
        /// <exception cref="ArgumentNullException">request</exception>
        /// <exception cref="HttpStatusException">The service still asks us to wait after the last attempt, or for longer than <see cref="MaxRetryAfter"/>.</exception>
        /// <exception cref="OperationCanceledException">The <c>cancellationToken</c> was canceled.</exception>
        public async Task<T> RunAsync<T>(Func<Task<T>> request, int pauseMilliSeconds, CancellationToken cancellationToken = default)
        {
            if (request is null) throw new ArgumentNullException(nameof(request));

            var pause = TimeSpan.FromMilliseconds(Math.Max(0, pauseMilliSeconds));

            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                for (var attempt = 1; ; attempt++)
                {
                    await WaitForTurnAsync(pause, cancellationToken).ConfigureAwait(false);

                    var begin = _clock.Elapsed;
                    var isWaitAsked = false;

                    try
                    {
                        return await request().ConfigureAwait(false);
                    }
                    catch (HttpStatusException ex) when (ex.IsRetryRequested)
                    {
                        isWaitAsked = true;

                        var retryAfter = ex.RetryAfter ?? _defaultRetryAfter;

                        // GetRandomizedDelay gives 50-150% of its argument, so this adds 10-30%
                        var jitter = AsyncUtility.GetRandomizedDelay((int)Math.Min(retryAfter.TotalMilliseconds * 0.2, int.MaxValue / 2));

                        _blockedUntil = _clock.Elapsed + retryAfter + TimeSpan.FromMilliseconds(jitter);

                        if ((attempt >= MaxAttempts) || (retryAfter > MaxRetryAfter))
                            throw;
                    }
                    finally
                    {
                        _lastRequestEnd = _clock.Elapsed;
                        AddStatistics(1, _lastRequestEnd.Value - begin, isWaitAsked ? 1 : 0, TimeSpan.Zero);
                    }
                }
            }
            finally
            {
                _gate.Release();
            }
        }


        /// <summary>
        /// Gets the statistics since this instance was created.
        /// </summary>
        /// <returns>The statistics until now. They do not change later.</returns>
        public RequestStatistics GetStatistics() => _statistics;


        /// <summary>
        /// Adds to the statistics. Only called while the gate is held.
        /// </summary>
        private void AddStatistics(int requestCount, TimeSpan requestTime, int waitCount, TimeSpan waitTime)
        {
            var old = _statistics;

            _statistics = new RequestStatistics(old.RequestCount + requestCount, old.RequestTime + requestTime,
                old.WaitCount + waitCount, old.WaitTime + waitTime);
        }


        /// <summary>
        /// Waits until the next request may be sent.
        /// </summary>
        /// <param name="pause">The pause since the previous request ended.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <exception cref="HttpStatusException">An earlier answer asked us to wait for longer than <see cref="MaxRetryAfter"/>.</exception>
        private async Task WaitForTurnAsync(TimeSpan pause, CancellationToken cancellationToken)
        {
            var now = _clock.Elapsed;
            var blocked = _blockedUntil - now;

            // The added random time is at most 30%
            if (blocked.TotalMilliseconds > MaxRetryAfter.TotalMilliseconds * 1.3)
                throw new HttpStatusException($"The service has asked us to wait another {blocked.TotalSeconds:0} seconds, so no request was sent.",
                    HttpStatusException.TooManyRequests, blocked);

            var wait = _lastRequestEnd.HasValue ? (_lastRequestEnd.Value + pause - now) : TimeSpan.Zero;

            if (blocked > wait)
                wait = blocked;

            if (wait > TimeSpan.Zero)
            {
                try
                {
                    await Task.Delay(wait, cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    if (blocked > TimeSpan.Zero)
                        AddStatistics(0, TimeSpan.Zero, 0, _clock.Elapsed - now); // Also when the waiting is canceled
                }
            }
            else
                cancellationToken.ThrowIfCancellationRequested();
        }

    }

}
