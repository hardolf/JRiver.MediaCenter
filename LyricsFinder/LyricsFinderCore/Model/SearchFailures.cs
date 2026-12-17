// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System.Collections.Generic;
using System.Runtime.InteropServices;

using MediaCenter.LyricsFinder.Model.LyricServices;


namespace MediaCenter.LyricsFinder.Model
{

    /// <summary>
    /// Keeps track of the failing lyric services during one automatic search of many items.
    /// </summary>
    /// <remarks>
    /// <para>A service that fails <see cref="MaxFailuresInARow"/> times in a row, e.g. because the network is down, is left
    /// out of the rest of that search. It is not suspended, so the next search tries it again.</para>
    /// <para>A service that suspends itself, e.g. on an exceeded quota, is handled by <see cref="LyricSearch"/>; see
    /// <see cref="AbstractLyricService.SuspendedReason"/>.</para>
    /// </remarks>
    [ComVisible(false)]
    public sealed class SearchFailures
    {

        /// <summary>
        /// The number of failures in a row that leaves a service out of the rest of the search.
        /// </summary>
        public const int MaxFailuresInARow = 3;

        private readonly Dictionary<AbstractLyricService, int> _failuresInARow = new Dictionary<AbstractLyricService, int>();
        private readonly Dictionary<AbstractLyricService, string> _leftOut = new Dictionary<AbstractLyricService, string>();
        private readonly object _lock = new object();


        /// <summary>
        /// Gets the total number of failures.
        /// </summary>
        public int FailureCount { get; private set; }

        /// <summary>
        /// Gets the services that are left out of the rest of the search, with the text of their last error.
        /// </summary>
        public IReadOnlyDictionary<AbstractLyricService, string> LeftOutServices
        {
            get
            {
                lock (_lock)
                    return new Dictionary<AbstractLyricService, string>(_leftOut);
            }
        }


        /// <summary>
        /// Determines whether the service is left out of the rest of the search.
        /// </summary>
        /// <param name="service">The service, not a search clone of it.</param>
        /// <returns><c>true</c> if the service is left out; otherwise, <c>false</c>.</returns>
        public bool IsLeftOut(AbstractLyricService service)
        {
            lock (_lock)
                return _leftOut.ContainsKey(service);
        }


        /// <summary>
        /// Adds a failure of the service.
        /// </summary>
        /// <param name="service">The service, not a search clone of it.</param>
        /// <param name="errorText">The text of the error.</param>
        internal void AddFailure(AbstractLyricService service, string errorText)
        {
            lock (_lock)
            {
                _failuresInARow.TryGetValue(service, out var count);
                _failuresInARow[service] = ++count;
                FailureCount++;

                if (count >= MaxFailuresInARow)
                    _leftOut[service] = errorText;
            }
        }


        /// <summary>
        /// Adds an answer from the service, which ends its row of failures.
        /// </summary>
        /// <param name="service">The service, not a search clone of it.</param>
        internal void AddAnswer(AbstractLyricService service)
        {
            lock (_lock)
                _failuresInARow[service] = 0;
        }

    }

}
