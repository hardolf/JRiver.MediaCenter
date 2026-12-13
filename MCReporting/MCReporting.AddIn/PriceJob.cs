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
        /// <exception cref="InvalidOperationException">The site refused a call; the whole job should stop.</exception>
        Task<AlbumPriceResult> FetchAsync(AlbumRow album, PriceMatch known, CancellationToken cancellationToken);

    }


    /// <summary>
    /// The state of a <see cref="PriceJob"/>.
    /// </summary>
    internal enum PriceJobState
    {

        /// <summary>Not started yet.</summary>
        NotStarted,

        /// <summary>Fetching prices.</summary>
        Running,

        /// <summary>Paused between two albums, waiting for <see cref="PriceJob.Resume"/>.</summary>
        Paused,

        /// <summary>Done with every album.</summary>
        Finished,

        /// <summary>Stopped by the user; the next run continues with the albums not done.</summary>
        Stopped,

        /// <summary>Stopped by an error, such as Discogs refusing the token.</summary>
        Failed,

    }


    /// <summary>
    /// What a <see cref="PriceJob"/> reports after each album and on every change of state.
    /// </summary>
    internal sealed class PriceJobProgress
    {

        /// <summary>Gets or sets the state.</summary>
        public PriceJobState State { get; set; }

        /// <summary>Gets or sets the site, such as <c>Discogs</c>.</summary>
        public string Site { get; set; }

        /// <summary>Gets or sets the albums done, priced or not.</summary>
        public int Done { get; set; }

        /// <summary>Gets or sets the albums in all.</summary>
        public int Total { get; set; }

        /// <summary>Gets or sets the message when the job has ended: a summary, or the error; empty while it runs.</summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>Gets the share done, from 0 to 1.</summary>
        public double Fraction => (Total == 0) ? 0 : (double)Done / Total;

        /// <summary>Gets the progress as shown on the button, such as <c>Discogs 312 / 850 (36 %)</c>.</summary>
        public string Text
        {
            get
            {
                var text = string.Format(CultureInfo.CurrentCulture, "{0} {1:N0} / {2:N0} ({3} %)",
                    Site, Done, Total, (Total == 0) ? 0 : Done * 100 / Total);

                return (State == PriceJobState.Paused) ? "Paused - " + text : text;
            }
        }

    }


    /// <summary>
    /// Fetches prices for every album from one site, in the background, one album at a time.
    /// </summary>
    /// <remarks>
    /// <para>Albums never looked up go first, then the ones checked longest ago, so a stopped run is continued by the
    /// next one. Each album's result is saved at once, so nothing done is lost.</para>
    /// <para>Pause and stop take effect between two albums; a stop also cancels the calls in progress, and that
    /// album is left as it was.</para>
    /// </remarks>
    internal sealed class PriceJob
    {

        private readonly IAlbumPricer _pricer;
        private readonly IReadOnlyList<AlbumRow> _albums;
        private readonly ReportDatabase _db;
        private readonly Func<CancellationToken, Task<IReadOnlyList<ExchangeRate>>> _fetchRates;
        private readonly int? _priceMaxAgeHours;
        private readonly Action<PriceJobProgress> _report;
        private readonly Func<DateTime> _utcNow;
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private readonly object _lock = new object();

        private TaskCompletionSource<bool> _resume;
        private PriceJobProgress _progress;


        /// <summary>
        /// Initializes a new instance of the <see cref="PriceJob"/> class.
        /// </summary>
        /// <param name="pricer">The site's pricer.</param>
        /// <param name="albums">The albums.</param>
        /// <param name="db">The database the matches and prices are kept in.</param>
        /// <param name="fetchRates">Fetches the exchange rates; <c>null</c> to keep the stored ones.</param>
        /// <param name="priceMaxAgeHours">The age in hours after which prices are deleted; <c>null</c> to keep them.</param>
        /// <param name="report">Gets the progress; called on the job's thread, and must not throw.</param>
        /// <param name="utcNow">The clock; <c>null</c> for <see cref="DateTime.UtcNow"/>.</param>
        /// <exception cref="ArgumentNullException">pricer, albums, db or report</exception>
        public PriceJob(IAlbumPricer pricer, IReadOnlyList<AlbumRow> albums, ReportDatabase db,
            Func<CancellationToken, Task<IReadOnlyList<ExchangeRate>>> fetchRates, int? priceMaxAgeHours,
            Action<PriceJobProgress> report, Func<DateTime> utcNow = null)
        {
            _pricer = pricer ?? throw new ArgumentNullException(nameof(pricer));
            _albums = albums ?? throw new ArgumentNullException(nameof(albums));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _fetchRates = fetchRates;
            _priceMaxAgeHours = priceMaxAgeHours;
            _report = report ?? throw new ArgumentNullException(nameof(report));
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _progress = new PriceJobProgress { State = PriceJobState.NotStarted, Site = pricer.Site, Total = albums.Count };
        }


        /// <summary>Gets the latest progress.</summary>
        public PriceJobProgress Progress
        {
            get
            {
                lock (_lock)
                    return Copy(_progress);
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
            int priced = 0, notFound = 0, unpriced = 0;

            try
            {
                Report(PriceJobState.Running, 0);

                if (_priceMaxAgeHours.HasValue)
                    _db.DeletePriceQuotes(_utcNow().AddHours(-_priceMaxAgeHours.Value));

                await UpdateRatesAsync(notes, token).ConfigureAwait(false);

                var known = _db.LoadPriceMatches(_pricer.Site);
                var order = _albums
                    .Select((a, i) => (Album: a, Index: i, Known: known.TryGetValue(a.PriceKey, out var m) ? m : null))
                    .OrderBy(a => a.Known is null ? 0 : 1)
                    .ThenBy(a => a.Known?.CheckedUtc ?? DateTime.MinValue)
                    .ThenBy(a => a.Index)
                    .ToList();

                for (var i = 0; i < order.Count; i++)
                {
                    await WaitWhilePausedAsync(i, token).ConfigureAwait(false);

                    var result = await _pricer.FetchAsync(order[i].Album, order[i].Known, token).ConfigureAwait(false);

                    _db.SavePriceResult(result);

                    if (result.Quotes.Count > 0)
                        priced++;
                    else if (result.Match.Issue == "no match")
                        notFound++;
                    else
                        unpriced++;

                    // A pause asked for during this album is reported by the wait before the next one
                    if (!IsPauseRequested)
                        Report(PriceJobState.Running, i + 1);
                    else
                        SetDone(i + 1);
                }

                return End(PriceJobState.Finished, Summary(priced, notFound, unpriced, notes));
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return End(PriceJobState.Stopped, Summary(priced, notFound, unpriced, notes) + " Stopped; the next Get Prices continues.");
            }
            catch (Exception ex)
            {
                return End(PriceJobState.Failed, $"{_pricer.Site}: {ex.GetBaseException().Message}");
            }
        }


        /// <summary>
        /// Pauses the job after the album in progress.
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
        /// Stops the job, paused or not; the album in progress is left as it was.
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


        private async Task WaitWhilePausedAsync(int done, CancellationToken token)
        {
            TaskCompletionSource<bool> resume;

            lock (_lock)
                resume = _resume;

            if (resume is null)
                return;

            Report(PriceJobState.Paused, done);

            using (token.Register(() => resume.TrySetCanceled()))
                await resume.Task.ConfigureAwait(false);

            token.ThrowIfCancellationRequested();
            Report(PriceJobState.Running, done);
        }


        private string Summary(int priced, int notFound, int unpriced, IEnumerable<string> notes)
        {
            var ret = string.Format(CultureInfo.CurrentCulture, "{0}: {1:N0} of {2:N0} albums priced, {3:N0} not found, {4:N0} without a price.",
                _pricer.Site, priced, _albums.Count, notFound, unpriced);

            return string.Join(" ", new[] { ret }.Concat(notes));
        }


        private void Report(PriceJobState state, int done)
        {
            PriceJobProgress copy;

            lock (_lock)
            {
                _progress.State = state;
                _progress.Done = done;
                copy = Copy(_progress);
            }

            _report(copy);
        }


        private void SetDone(int done)
        {
            lock (_lock)
                _progress.Done = done;
        }


        private PriceJobProgress End(PriceJobState state, string message)
        {
            PriceJobProgress copy;

            lock (_lock)
            {
                _progress.State = state;
                _progress.Message = message;
                _resume = null;
                copy = Copy(_progress);
            }

            _report(copy);

            return copy;
        }


        private static PriceJobProgress Copy(PriceJobProgress p)
            => new PriceJobProgress { State = p.State, Site = p.Site, Done = p.Done, Total = p.Total, Message = p.Message };

    }

}
