// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Threading;
using System.Threading.Tasks;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// Spaces the calls to one price site evenly, so no more than a set number are made per minute.
    /// </summary>
    /// <remarks>
    /// <para>The site may count other programs using the same token too, so <see cref="Report"/> takes the number of
    /// calls the site says are left, and the limiter backs off when it runs low. <see cref="BackOff"/> handles an
    /// HTTP 429 (too many requests).</para>
    /// <para>Not thread-safe: one price job uses one limiter, one call at a time.</para>
    /// </remarks>
    internal sealed class RateLimiter
    {

        /// <summary>Calls left in the site's window at or below which the limiter backs off.</summary>
        public const int LowRemaining = 2;

        /// <summary>How long to back off when the site reports few calls left.</summary>
        public static readonly TimeSpan LowRemainingPause = TimeSpan.FromSeconds(10);

        private readonly Func<DateTime> _utcNow;
        private readonly Func<TimeSpan, CancellationToken, Task> _delay;
        private DateTime _nextUtc = DateTime.MinValue;


        /// <summary>
        /// Initializes a new instance of the <see cref="RateLimiter"/> class.
        /// </summary>
        /// <param name="callsPerMinute">The most calls per minute; at least 1.</param>
        /// <param name="utcNow">The clock; <c>null</c> for <see cref="DateTime.UtcNow"/>.</param>
        /// <param name="delay">The wait; <c>null</c> for <see cref="Task.Delay(TimeSpan, CancellationToken)"/>.</param>
        /// <exception cref="ArgumentOutOfRangeException">callsPerMinute</exception>
        public RateLimiter(int callsPerMinute, Func<DateTime> utcNow = null, Func<TimeSpan, CancellationToken, Task> delay = null)
        {
            if (callsPerMinute < 1) throw new ArgumentOutOfRangeException(nameof(callsPerMinute), callsPerMinute, "At least one call per minute.");

            Interval = TimeSpan.FromTicks(TimeSpan.FromMinutes(1).Ticks / callsPerMinute);
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _delay = delay ?? Task.Delay;
        }


        /// <summary>Gets the time between two calls.</summary>
        public TimeSpan Interval { get; }


        /// <summary>
        /// Waits until the next call may be made, and reserves that slot.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>A task that completes when the call may be made.</returns>
        public async Task WaitAsync(CancellationToken cancellationToken)
        {
            var now = _utcNow();
            var slot = (_nextUtc > now) ? _nextUtc : now;

            _nextUtc = slot + Interval;

            if (slot > now)
                await _delay(slot - now, cancellationToken).ConfigureAwait(false);
        }


        /// <summary>
        /// Takes the number of calls the site says are left in its window, and backs off when it is low.
        /// </summary>
        /// <param name="remaining">The calls left, or <c>null</c> if the site did not say.</param>
        public void Report(int? remaining)
        {
            if (remaining.HasValue && (remaining.Value <= LowRemaining))
                Postpone(LowRemainingPause);
        }


        /// <summary>
        /// Backs off after the site refused a call for being too frequent.
        /// </summary>
        /// <param name="pause">How long to wait before the next call.</param>
        public void BackOff(TimeSpan pause)
        {
            Postpone(pause);
        }


        private void Postpone(TimeSpan pause)
        {
            var earliest = _utcNow() + pause;

            if (_nextUtc < earliest)
                _nextUtc = earliest;
        }

    }

}
