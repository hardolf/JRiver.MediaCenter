// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// Prices one album on one site; <see cref="DiscogsPriceFetcher"/> is the first.
    /// </summary>
    internal interface IAlbumPricer
    {

        /// <summary>Gets the site name, such as <c>Discogs</c>.</summary>
        string Site { get; }

        /// <summary>
        /// Prices one album.
        /// </summary>
        /// <param name="album">The album.</param>
        /// <param name="known">The album's match from an earlier run; <c>null</c> if there is none.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The match and the prices.</returns>
        /// <exception cref="InvalidOperationException">The site refused a call; that site should stop, the others go on.</exception>
        Task<AlbumPriceResult> FetchAsync(AlbumRow album, PriceMatch known, CancellationToken cancellationToken);

    }


    /// <summary>
    /// A site will take no more calls for a while, such as Tradera when the day's calls are used. The site stops, without
    /// failing; the next run continues.
    /// </summary>
    [Serializable]
    internal sealed class SiteLimitException : Exception
    {

        /// <summary>Initializes a new instance of the <see cref="SiteLimitException"/> class.</summary>
        public SiteLimitException()
        {
        }


        /// <summary>Initializes a new instance of the <see cref="SiteLimitException"/> class.</summary>
        /// <param name="message">What the user is told, such as <c>Tradera's limit of calls a day is reached; the next Get Prices continues.</c></param>
        public SiteLimitException(string message)
            : base(message)
        {
        }


        /// <summary>Initializes a new instance of the <see cref="SiteLimitException"/> class.</summary>
        /// <param name="message">What the user is told.</param>
        /// <param name="innerException">The cause.</param>
        public SiteLimitException(string message, Exception innerException)
            : base(message, innerException)
        {
        }


        private SiteLimitException(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context)
            : base(info, context)
        {
        }

    }


    /// <summary>
    /// The state of a <see cref="PriceJob"/>, or of one site in it.
    /// </summary>
    internal enum PriceJobState
    {

        /// <summary>Not started yet.</summary>
        NotStarted,

        /// <summary>Fetching prices.</summary>
        Running,

        /// <summary>Paused between two albums, waiting for <see cref="PriceJob.Resume"/>; the job only, not a site.</summary>
        Paused,

        /// <summary>Done with every album.</summary>
        Finished,

        /// <summary>Stopped by the user; the next run continues with the albums not done.</summary>
        Stopped,

        /// <summary>Stopped by an error, such as Discogs refusing the token. A job has failed if any of its sites has.</summary>
        Failed,

    }


    /// <summary>
    /// The progress of one site in a <see cref="PriceJob"/>.
    /// </summary>
    internal sealed class SitePriceProgress
    {

        /// <summary>Gets or sets the site, such as <c>Discogs</c>.</summary>
        public string Site { get; set; }

        /// <summary>Gets or sets the state: <see cref="PriceJobState.Running"/> until the site has ended.</summary>
        public PriceJobState State { get; set; }

        /// <summary>Gets or sets the albums done, priced or not.</summary>
        public int Done { get; set; }

        /// <summary>Gets or sets the albums in all.</summary>
        public int Total { get; set; }

        /// <summary>Gets the progress, such as <c>Discogs 304 / 963 (31 %)</c>, and how the site ended once it has.</summary>
        public string Text
        {
            get
            {
                var text = PriceJobProgress.Format(Site, Done, Total);

                switch (State)
                {
                    case PriceJobState.Finished: return text + " - done";
                    case PriceJobState.Stopped: return text + " - stopped";
                    case PriceJobState.Failed: return text + " - failed";
                    default: return text;
                }
            }
        }


        internal SitePriceProgress Copy()
            => new SitePriceProgress { Site = Site, State = State, Done = Done, Total = Total };

    }


    /// <summary>
    /// What a <see cref="PriceJob"/> reports after each album and on every change of state.
    /// </summary>
    internal sealed class PriceJobProgress
    {

        /// <summary>The <see cref="Site"/> of a job with several sites.</summary>
        public const string AllSites = "All";

        /// <summary>Gets or sets the state.</summary>
        public PriceJobState State { get; set; }

        /// <summary>Gets or sets the site, such as <c>Discogs</c>; <see cref="AllSites"/> if there are several.</summary>
        public string Site { get; set; }

        /// <summary>Gets or sets the albums done, priced or not, on every site.</summary>
        public int Done { get; set; }

        /// <summary>Gets or sets the albums in all, on every site.</summary>
        public int Total { get; set; }

        /// <summary>Gets or sets the progress of each site, in the order of the sites.</summary>
        public IReadOnlyList<SitePriceProgress> Sites { get; set; } = Array.Empty<SitePriceProgress>();

        /// <summary>Gets or sets the message when the job has ended: when it started and ended, how long it was paused and took, and a
        /// summary or the error per site; empty while it runs.</summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>Gets the share of the whole job done, from 0 to 1: one site done of three fills a third.</summary>
        public double Fraction => (Total == 0) ? 0 : (double)Done / Total;

        /// <summary>Gets the progress as shown on the button, such as <c>Discogs 312 / 850 (36 %)</c>, or
        /// <c>All 312 / 1,700 (18 %)</c> for several sites.</summary>
        public string Text
        {
            get
            {
                var text = Format(Site, Done, Total);

                return (State == PriceJobState.Paused) ? "Paused - " + text : text;
            }
        }


        internal static string Format(string site, int done, int total)
            => string.Format(CultureInfo.CurrentCulture, "{0} {1:N0} / {2:N0} ({3} %)", site, done, total, (total == 0) ? 0 : done * 100 / total);

    }


    /// <summary>
    /// Fetches prices for every album from one or more sites, in the background. The sites run at the same time,
    /// each one album at a time and on its own rate limit, so none waits for the others.
    /// </summary>
    /// <remarks>
    /// <para>The exchange rates are fetched once, first, for every site. Then each site takes the albums it never looked
    /// up first, then the ones it checked longest ago, so a stopped run is continued by the next one. Each album's result
    /// is saved at once, so nothing done is lost.</para>
    /// <para>The discs of a set are one album to a site: the first is priced, and the others count as it does.
    /// Matches and prices of albums that no longer exist are deleted.</para>
    /// <para>Pause, resume and stop act on every site. Pause and stop take effect between two albums, and the job is
    /// paused once every site still running waits; a stop also cancels the calls in progress, and those albums are left
    /// as they were. A site that fails stops alone; the others go on, and the job ends as failed.</para>
    /// </remarks>
    internal sealed class PriceJob
    {

        private readonly IReadOnlyList<SiteRun> _runs;
        private readonly IReadOnlyList<AlbumRow> _albums;
        private readonly ReportDatabase _db;
        private readonly Func<CancellationToken, Task<IReadOnlyList<ExchangeRate>>> _fetchRates;
        private readonly int? _priceMaxAgeHours;
        private readonly Action<PriceJobProgress> _report;
        private readonly Func<DateTime> _utcNow;
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private readonly object _lock = new object();

        // Guarded by _lock
        private readonly PriceJobProgress _progress;
        private TaskCompletionSource<bool> _resume;
        private int _running;
        private int _waiting;
        private DateTime? _pausedSinceUtc;
        private TimeSpan _paused;

        private DateTime _startedUtc;


        /// <summary>
        /// Initializes a new instance of the <see cref="PriceJob"/> class with one site.
        /// </summary>
        /// <param name="pricer">The site's pricer.</param>
        /// <param name="albums">The albums.</param>
        /// <param name="db">The database the matches and prices are kept in.</param>
        /// <param name="fetchRates">Fetches the exchange rates; <c>null</c> to keep the stored ones.</param>
        /// <param name="priceMaxAgeHours">The age in hours after which prices are deleted; <c>null</c> to keep them.</param>
        /// <param name="report">Gets the progress; called on the job's threads, one call at a time or not, and must not throw.</param>
        /// <param name="utcNow">The clock; <c>null</c> for <see cref="DateTime.UtcNow"/>.</param>
        /// <exception cref="ArgumentNullException">pricer, albums, db or report</exception>
        public PriceJob(IAlbumPricer pricer, IReadOnlyList<AlbumRow> albums, ReportDatabase db,
            Func<CancellationToken, Task<IReadOnlyList<ExchangeRate>>> fetchRates, int? priceMaxAgeHours,
            Action<PriceJobProgress> report, Func<DateTime> utcNow = null)
            : this(new[] { pricer ?? throw new ArgumentNullException(nameof(pricer)) }, albums, db, fetchRates, priceMaxAgeHours, report, utcNow)
        {
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="PriceJob"/> class.
        /// </summary>
        /// <param name="pricers">Each site's pricer, in the order the sites are shown.</param>
        /// <param name="albums">The albums.</param>
        /// <param name="db">The database the matches and prices are kept in.</param>
        /// <param name="fetchRates">Fetches the exchange rates; <c>null</c> to keep the stored ones.</param>
        /// <param name="priceMaxAgeHours">The age in hours after which prices are deleted; <c>null</c> to keep them.</param>
        /// <param name="report">Gets the progress; called on the job's threads, one call at a time or not, and must not throw.</param>
        /// <param name="utcNow">The clock; <c>null</c> for <see cref="DateTime.UtcNow"/>.</param>
        /// <exception cref="ArgumentNullException">pricers, albums, db or report</exception>
        /// <exception cref="ArgumentException">pricers is empty, holds <c>null</c>, or names a site twice.</exception>
        public PriceJob(IReadOnlyList<IAlbumPricer> pricers, IReadOnlyList<AlbumRow> albums, ReportDatabase db,
            Func<CancellationToken, Task<IReadOnlyList<ExchangeRate>>> fetchRates, int? priceMaxAgeHours,
            Action<PriceJobProgress> report, Func<DateTime> utcNow = null)
        {
            if (pricers is null) throw new ArgumentNullException(nameof(pricers));

            if ((pricers.Count == 0) || pricers.Any(p => p is null))
                throw new ArgumentException("There must be one pricer or more, none of them null.", nameof(pricers));

            if (pricers.Select(p => p.Site).Distinct(StringComparer.OrdinalIgnoreCase).Count() != pricers.Count)
                throw new ArgumentException("Each site must have one pricer only.", nameof(pricers));

            _albums = albums ?? throw new ArgumentNullException(nameof(albums));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _fetchRates = fetchRates;
            _priceMaxAgeHours = priceMaxAgeHours;
            _report = report ?? throw new ArgumentNullException(nameof(report));
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _runs = pricers.Select(p => new SiteRun(p, albums.Count)).ToList();
            _progress = new PriceJobProgress
            {
                State = PriceJobState.NotStarted,
                Site = (pricers.Count == 1) ? pricers[0].Site : PriceJobProgress.AllSites,
                Total = albums.Count * pricers.Count,
            };
        }


        /// <summary>Gets the latest progress.</summary>
        public PriceJobProgress Progress
        {
            get
            {
                lock (_lock)
                    return Copy();
            }
        }


        /// <summary>Gets whether the job has not ended: not started yet, running or paused.</summary>
        public bool IsActive
        {
            get
            {
                var state = Progress.State;

                return (state == PriceJobState.NotStarted) || (state == PriceJobState.Running) || (state == PriceJobState.Paused);
            }
        }


        /// <summary>
        /// Runs the job to its end.
        /// </summary>
        /// <returns>The final progress; its <see cref="PriceJobProgress.Message"/> says how it ended. Never throws.</returns>
        public async Task<PriceJobProgress> RunAsync()
        {
            var token = _stop.Token;
            var notes = new List<string>();

            _startedUtc = _utcNow();

            try
            {
                lock (_lock)
                {
                    _progress.State = PriceJobState.Running;

                    foreach (var run in _runs)
                        run.Progress.State = PriceJobState.Running;
                }

                ReportProgress();

                if (_priceMaxAgeHours.HasValue)
                    _db.DeletePriceQuotes(_utcNow().AddHours(-_priceMaxAgeHours.Value));

                await UpdateRatesAsync(notes, token).ConfigureAwait(false);

                var laterDiscs = AlbumNames.LaterDiscs(_albums);
                var sets = _albums
                    .GroupBy(a => (laterDiscs.TryGetValue(a.PriceKey, out var first) ? first : a).PriceKey, AlbumRow.KeyComparer)
                    .Select(g => (Album: g.First(a => AlbumRow.KeyComparer.Equals(a.PriceKey, g.Key)), Count: g.Count()))
                    .ToList();

                lock (_lock)
                    _running = _runs.Count;

                await Task.WhenAll(_runs.Select(r => RunSiteAsync(r, sets, token))).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // Stopped before the sites started; they have their own catch
            }
            catch (Exception ex)
            {
                var site = (_runs.Count == 1) ? _runs[0].Pricer.Site + ": " : string.Empty;

                return End(PriceJobState.Failed, site + ex.GetBaseException().Message);
            }

            var state = token.IsCancellationRequested ? PriceJobState.Stopped
                : _runs.Any(r => r.Error != null) ? PriceJobState.Failed
                : PriceJobState.Finished;

            return End(state, Summary(notes, state == PriceJobState.Stopped));
        }


        /// <summary>
        /// Pauses the job after the albums in progress.
        /// </summary>
        public void Pause()
        {
            lock (_lock)
            {
                if ((_progress.State != PriceJobState.Running) || (_resume != null))
                    return;

                _resume = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            }
        }


        /// <summary>
        /// Resumes a paused job.
        /// </summary>
        public void Resume()
        {
            TaskCompletionSource<bool> resume;

            lock (_lock)
            {
                resume = _resume;
                _resume = null;
            }

            resume?.TrySetResult(true);
        }


        /// <summary>
        /// Stops the job, paused or not; the albums in progress are left as they were.
        /// </summary>
        public void Stop()
        {
            _stop.Cancel();
        }


        private bool IsPauseRequested
        {
            get
            {
                lock (_lock)
                    return _resume != null;
            }
        }


        /// <summary>
        /// Runs one site to its end. Never throws: how it ended is in its <see cref="SiteRun.Progress"/> and <see cref="SiteRun.Error"/>.
        /// </summary>
        private async Task RunSiteAsync(SiteRun run, IReadOnlyList<(AlbumRow Album, int Count)> sets, CancellationToken token)
        {
            var site = run.Pricer.Site;
            var state = PriceJobState.Finished;

            try
            {
                _db.DeleteOtherPriceResults(site, sets.Select(s => s.Album.PriceKey));

                var known = _db.LoadPriceMatches(site);
                var order = sets
                    .Select((s, i) => (s.Album, s.Count, Index: i, Known: known.TryGetValue(s.Album.PriceKey, out var m) ? m : null))
                    .OrderBy(a => a.Known is null ? 0 : 1)
                    .ThenBy(a => a.Known?.CheckedUtc ?? DateTime.MinValue)
                    .ThenBy(a => a.Index)
                    .ToList();

                foreach (var item in order)
                {
                    await WaitWhilePausedAsync(token).ConfigureAwait(false);

                    var result = await run.Pricer.FetchAsync(item.Album, item.Known, token).ConfigureAwait(false);

                    _db.SavePriceResult(result);
                    run.Counts.Add(result, item.Count);

                    lock (_lock)
                    {
                        run.Progress.Done += item.Count;
                        _progress.Done += item.Count;
                    }

                    // A pause asked for during this album is reported once every site waits
                    if (!IsPauseRequested)
                        ReportProgress();
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                state = PriceJobState.Stopped;
            }
            catch (SiteLimitException ex)
            {
                // The others go on, and the job does not fail
                state = PriceJobState.Stopped;
                run.Limit = ex.Message;
            }
            catch (Exception ex)
            {
                state = PriceJobState.Failed;
                run.Error = ex.GetBaseException().Message;
            }

            bool paused;

            lock (_lock)
            {
                run.Progress.State = state;
                _running--;
                paused = EnterPauseIfAllWait();
            }

            // With several sites the others go on, so the site's end is news; a stop ends them all, and the job reports that
            if (paused || ((_runs.Count > 1) && ((state != PriceJobState.Stopped) || (run.Limit != null))))
                ReportProgress();
        }


        private async Task UpdateRatesAsync(List<string> notes, CancellationToken token)
        {
            if (_fetchRates is null)
                return;

            try
            {
                _db.SaveExchangeRates(await _fetchRates(token).ConfigureAwait(false));
            }
            catch (Exception ex) when (!(ex is OperationCanceledException) || !token.IsCancellationRequested)
            {
                // Old rates are better than no prices; Master Data shows their date
                notes.Add($"Exchange rates not updated: {ex.GetBaseException().Message}");
            }
        }


        /// <summary>
        /// Waits before a site's next album while a pause is asked for. The job is paused, and its pause timed, from when
        /// every site still running waits until the first goes on.
        /// </summary>
        private async Task WaitWhilePausedAsync(CancellationToken token)
        {
            TaskCompletionSource<bool> resume;
            bool paused;
            bool resumed = false;

            lock (_lock)
            {
                resume = _resume;

                if (resume is null)
                    return;

                _waiting++;
                paused = EnterPauseIfAllWait();
            }

            if (paused)
                ReportProgress();

            try
            {
                using (token.Register(() => resume.TrySetCanceled()))
                    await resume.Task.ConfigureAwait(false);
            }
            finally
            {
                // Also when stopped while paused
                lock (_lock)
                {
                    _waiting--;

                    if (_pausedSinceUtc.HasValue)
                    {
                        _paused += _utcNow() - _pausedSinceUtc.Value;
                        _pausedSinceUtc = null;
                        _progress.State = PriceJobState.Running;
                        resumed = true;
                    }
                }
            }

            token.ThrowIfCancellationRequested();

            if (resumed)
                ReportProgress();
        }


        /// <summary>
        /// Pauses the job if a pause is asked for and every site still running waits. Called under the lock.
        /// </summary>
        /// <returns>Whether the job was paused now, and so is to be reported.</returns>
        private bool EnterPauseIfAllWait()
        {
            if ((_resume is null) || _pausedSinceUtc.HasValue || (_waiting == 0) || (_waiting < _running))
                return false;

            _pausedSinceUtc = _utcNow();
            _progress.State = PriceJobState.Paused;

            return true;
        }


        /// <summary>
        /// Gets the closing message below the times: a line per site, then the notes.
        /// </summary>
        private string Summary(IEnumerable<string> notes, bool stopped)
        {
            // One site keeps everything on one line, as before there were several
            var separator = (_runs.Count == 1) ? " " : "\n";
            var parts = new List<string> { string.Join("\n", _runs.Select(SiteSummary)) };

            parts.AddRange(notes);

            if (stopped)
                parts.Add("Stopped; the next Get Prices continues.");

            return string.Join(separator, parts);
        }


        private string SiteSummary(SiteRun run)
        {
            var site = run.Pricer.Site;

            if (run.Error != null)
                return $"{site}: {run.Error}";

            var counts = run.Counts;
            var ret = string.Format(CultureInfo.CurrentCulture, "{0}: {1:N0} of {2:N0} albums priced, {3:N0} not found, {4:N0} without a price",
                site, counts.Priced, _albums.Count, counts.NotFound, counts.Unpriced);

            if (counts.NotPriced > 0)
                ret += string.Format(CultureInfo.CurrentCulture, ", {0:N0} not priced (media without a {1} {2})", counts.NotPriced, site,
                    (site == TraderaPriceFetcher.Site) ? "category" : "format");

            if (counts.Excluded > 0)
                ret += string.Format(CultureInfo.CurrentCulture, ", {0:N0} excluded", counts.Excluded);

            ret += ".";

            return (run.Limit is null) ? ret : ret + " " + run.Limit;
        }


        /// <summary>
        /// One site of the job: its pricer, its progress and how its albums came out.
        /// </summary>
        private sealed class SiteRun
        {

            public SiteRun(IAlbumPricer pricer, int total)
            {
                Pricer = pricer;
                Progress = new SitePriceProgress { Site = pricer.Site, State = PriceJobState.NotStarted, Total = total };
            }


            public IAlbumPricer Pricer { get; }

            /// <summary>Gets the progress; guarded by the job's lock.</summary>
            public SitePriceProgress Progress { get; }

            /// <summary>Gets the counts; used by the site's own loop only, and read when every site has ended.</summary>
            public Counts Counts { get; } = new Counts();

            /// <summary>Gets or sets the error the site failed with; <c>null</c> if it did not.</summary>
            public string Error { get; set; }

            /// <summary>Gets or sets why the site stopped on a limit of its own, see <see cref="SiteLimitException"/>; <c>null</c> if it did not.</summary>
            public string Limit { get; set; }

        }


        /// <summary>
        /// How the albums done came out.
        /// </summary>
        private sealed class Counts
        {

            /// <summary>Gets the albums with a price.</summary>
            public int Priced { get; private set; }

            /// <summary>Gets the albums not found on the site.</summary>
            public int NotFound { get; private set; }

            /// <summary>Gets the albums the site does not price, such as downloads.</summary>
            public int NotPriced { get; private set; }

            /// <summary>Gets the albums the user has excluded.</summary>
            public int Excluded { get; private set; }

            /// <summary>Gets the other albums without a price.</summary>
            public int Unpriced { get; private set; }


            /// <summary>Counts a result for an album, or for every disc of a set.</summary>
            public void Add(AlbumPriceResult result, int albums)
            {
                if (result.Quotes.Count > 0)
                    Priced += albums;
                else if (result.Match.Issue == "no match")
                    NotFound += albums;
                else if (result.Match.Issue == PriceMatch.Excluded)
                    Excluded += albums;
                else if (PriceMatch.IsNotPriced(result.Match.Issue))
                    NotPriced += albums;
                else
                    Unpriced += albums;
            }

        }


        private void ReportProgress()
        {
            PriceJobProgress copy;

            lock (_lock)
                copy = Copy();

            _report(copy);
        }


        private PriceJobProgress End(PriceJobState state, string message)
        {
            PriceJobProgress copy;
            TimeSpan paused;

            lock (_lock)
                paused = _paused;

            message = Times(_startedUtc, _utcNow(), paused) + "\n\n" + message;

            lock (_lock)
            {
                _progress.State = state;
                _progress.Message = message;
                _resume = null;

                // The sites never started, as the job failed or was stopped before them
                foreach (var run in _runs.Where(r => (r.Progress.State == PriceJobState.NotStarted) || (r.Progress.State == PriceJobState.Running)))
                    run.Progress.State = state;

                copy = Copy();
            }

            _report(copy);

            return copy;
        }


        /// <summary>
        /// Gets the lines telling when the job started and ended, in local time, and how long it was paused,
        /// and how long it took, pauses included. In whole minutes, the total being the difference between the two times shown.
        /// </summary>
        internal static string Times(DateTime startedUtc, DateTime endedUtc, TimeSpan paused)
        {
            var total = endedUtc.Ticks / TimeSpan.TicksPerMinute - startedUtc.Ticks / TimeSpan.TicksPerMinute;
            var pause = paused.Ticks / TimeSpan.TicksPerMinute;

            return string.Format(CultureInfo.CurrentCulture, "Started: {0:d} {0:HH:mm}\nEnded: {1:d} {1:HH:mm}\nPause duration: {2}:{3:00}\nTotal duration: {4}:{5:00}",
                startedUtc.ToLocalTime(), endedUtc.ToLocalTime(), pause / 60, pause % 60, total / 60, total % 60);
        }


        /// <summary>Copies the progress; called under the lock.</summary>
        private PriceJobProgress Copy()
            => new PriceJobProgress
            {
                State = _progress.State,
                Site = _progress.Site,
                Done = _progress.Done,
                Total = _progress.Total,
                Message = _progress.Message,
                Sites = _runs.Select(r => r.Progress.Copy()).ToList(),
            };

    }

}
