// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;


namespace MediaCenter.LyricsFinder.Model.LyricServices
{

    /// <summary>
    /// The lyric page a service is fetching during a manual search, e.g. "STANDS4 page 5 of 18".
    /// </summary>
    [ComVisible(false)]
    public sealed class LyricPageProgress
    {

        /// <summary>
        /// Gets the name of the service.
        /// </summary>
        public string ServiceName { get; }

        /// <summary>
        /// Gets the number of the page being fetched, from 1.
        /// </summary>
        public int Page { get; }

        /// <summary>
        /// Gets the number of pages the service will fetch.
        /// </summary>
        public int PageCount { get; }

        /// <summary>
        /// Gets a value indicating whether the service has fetched its last page.
        /// </summary>
        public bool IsDone { get; }


        /// <summary>
        /// Initializes a new instance of the <see cref="LyricPageProgress"/> class.
        /// </summary>
        /// <param name="serviceName">Name of the service.</param>
        /// <param name="page">The number of the page being fetched, from 1; or, when done, the last page fetched.</param>
        /// <param name="pageCount">The number of pages the service will fetch.</param>
        /// <param name="isDone">if set to <c>true</c> the service has fetched its last page.</param>
        public LyricPageProgress(string serviceName, int page, int pageCount, bool isDone = false)
        {
            ServiceName = serviceName;
            Page = page;
            PageCount = pageCount;
            IsDone = isDone;
        }


        /// <summary>
        /// Gets the progress text of the services, one line each, in the order they first reported. Each service ends with
        /// "..." while it is searching, and with "." when it is done.
        /// </summary>
        /// <param name="progresses">The latest progress of each service.</param>
        /// <returns>E.g. "STANDS4 page 5 of 18..." and "Musixmatch page 5 of 5." on two lines; "Searching..." if none.</returns>
        /// <exception cref="ArgumentNullException">progresses</exception>
        public static string Text(IEnumerable<LyricPageProgress> progresses)
        {
            if (progresses == null) throw new ArgumentNullException(nameof(progresses));

            var parts = progresses.Select(p => $"{p.ServiceName} page {p.Page} of {p.PageCount}{(p.IsDone ? "." : "...")}").ToList();

            return (parts.Count == 0) ? "Searching..." : string.Join(Environment.NewLine, parts);
        }

    }

}
