// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;


namespace MediaCenter.SharedComponents
{

    /// <summary>
    /// The number of requests to a service and the time spent on them, see <see cref="RequestThrottle.GetStatistics"/>.
    /// </summary>
    public sealed class RequestStatistics
    {

        /// <summary>
        /// Gets the number of requests sent, including the repeated ones.
        /// </summary>
        public int RequestCount { get; }

        /// <summary>
        /// Gets the total time from sending the requests to getting their answers.
        /// </summary>
        public TimeSpan RequestTime { get; }

        /// <summary>
        /// Gets the number of times the service asked us to wait.
        /// </summary>
        public int WaitCount { get; }

        /// <summary>
        /// Gets the total time we have waited because the service asked for it.
        /// </summary>
        public TimeSpan WaitTime { get; }


        /// <summary>
        /// Initializes a new instance of the <see cref="RequestStatistics"/> class.
        /// </summary>
        /// <param name="requestCount">The number of requests sent.</param>
        /// <param name="requestTime">The total time of the requests.</param>
        /// <param name="waitCount">The number of times the service asked us to wait.</param>
        /// <param name="waitTime">The total time we have waited for that reason.</param>
        public RequestStatistics(int requestCount, TimeSpan requestTime, int waitCount, TimeSpan waitTime)
        {
            RequestCount = requestCount;
            RequestTime = requestTime;
            WaitCount = waitCount;
            WaitTime = waitTime;
        }


        /// <summary>
        /// Gets the statistics for the time since an earlier reading.
        /// </summary>
        /// <param name="earlier">The earlier statistics of the same service.</param>
        /// <returns>The difference.</returns>
        /// <exception cref="ArgumentNullException">earlier</exception>
        public RequestStatistics Since(RequestStatistics earlier)
        {
            if (earlier is null) throw new ArgumentNullException(nameof(earlier));

            return new RequestStatistics(RequestCount - earlier.RequestCount, RequestTime - earlier.RequestTime,
                WaitCount - earlier.WaitCount, WaitTime - earlier.WaitTime);
        }

    }

}
