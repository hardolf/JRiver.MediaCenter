// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using MediaCenter.McWs;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// What the workbook can ask for: settings check, refresh (MediaCenter to database), and the sheet data (database to sheets).
    /// </summary>
    internal sealed class ReportService
    {

        /// <summary>The column headings of the <c>Albums</c> table, in order. The workbook adds the home currency to
        /// <c>Price Span</c>, such as <c>Price Span [DKK]</c>.</summary>
        public static readonly IReadOnlyList<string> AlbumColumns = new[] { "Artist", "Album", "Year", "Media", "Borrowed", "Price Span", "Issues" };

        /// <summary>The text in the <c>Borrowed</c> column of a borrowed album.</summary>
        public const string BorrowedMark = "✓";

        private readonly ReportFiles _files;
        private readonly Func<ReportSettings, IMcReadService> _mcFactory;


        /// <summary>
        /// Initializes a new instance of the <see cref="ReportService"/> class.
        /// </summary>
        /// <param name="files">The file locations.</param>
        /// <param name="mcFactory">Creates a MediaCenter read service initialized with the given settings.</param>
        /// <exception cref="ArgumentNullException">files or mcFactory</exception>
        public ReportService(ReportFiles files, Func<ReportSettings, IMcReadService> mcFactory)
        {
            _files = files ?? throw new ArgumentNullException(nameof(files));
            _mcFactory = mcFactory ?? throw new ArgumentNullException(nameof(mcFactory));
        }


        /// <summary>
        /// Gets the service for the default locations and the real MediaCenter.
        /// </summary>
        public static ReportService Default { get; } = new ReportService(ReportFiles.Default, CreateMcReadService);


        /// <summary>
        /// Checks the settings file, creating it from the template on first start.
        /// </summary>
        /// <param name="settings">The settings, when the result is <see cref="SettingsState.Ok"/>; otherwise <c>null</c>.</param>
        /// <param name="missingKeys">The required keys that are missing, when the result is <see cref="SettingsState.Incomplete"/>.</param>
        /// <returns>The state of the settings file.</returns>
        public SettingsState CheckSettings(out ReportSettings settings, out IReadOnlyList<string> missingKeys)
        {
            settings = null;
            missingKeys = Array.Empty<string>();

            if (_files.EnsureIniExists())
                return SettingsState.Created;

            var loaded = ReportSettings.FromIni(IniFile.Parse(File.ReadAllText(_files.IniPath)), out missingKeys);

            if (missingKeys.Count > 0)
                return SettingsState.Incomplete;

            settings = loaded;

            return SettingsState.Ok;
        }


        /// <summary>
        /// Reads MediaCenter into the database.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The number of tracks and albums read.</returns>
        /// <exception cref="InvalidOperationException">The settings are incomplete, or MediaCenter could not be read.</exception>
        public async Task<(int Tracks, int Albums)> RefreshAsync(CancellationToken cancellationToken)
        {
            if (CheckSettings(out var settings, out _) != SettingsState.Ok)
                throw new InvalidOperationException($"MCReporting.ini is not filled in: {_files.IniPath}");

            // Before connecting: a contradiction in the file needs no Media Center to be found
            settings.CheckColumnSources();

            var reader = new McLibraryReader(_mcFactory(settings), settings);

            await reader.ConnectAsync().ConfigureAwait(false);

            var tracks = await reader.ReadTracksAsync(cancellationToken).ConfigureAwait(false);
            var columns = settings.Columns;

            new ReportDatabase(_files.DatabasePath).ReplaceTracks(tracks, DateTime.UtcNow, columns, settings.ColumnSourcesKey);

            return (tracks.Count, AlbumBuilder.Build(tracks, columns).Count);
        }


        /// <summary>
        /// Creates the job that fetches prices for every album in the database.
        /// </summary>
        /// <param name="report">Gets the job's progress; must not throw.</param>
        /// <param name="handler">The HTTP handler for every site; <c>null</c> for the default. Tests pass a fake.</param>
        /// <returns>The job, not started, and what to dispose when it has ended.</returns>
        /// <exception cref="InvalidOperationException">
        /// The settings are incomplete or wrong, no price site is set up, or there are no albums yet.
        /// </exception>
        public (PriceJob Job, IDisposable Resources) CreatePriceJob(Action<PriceJobProgress> report, System.Net.Http.HttpMessageHandler handler = null)
        {
            if (CheckSettings(out var settings, out _) != SettingsState.Ok)
                throw new InvalidOperationException($"MCReporting.ini is not filled in: {_files.IniPath}");

            if (settings.PriceSettingErrors.Count > 0)
                throw new InvalidOperationException($"Fix these settings in {_files.IniPath}:{Environment.NewLine}{Environment.NewLine}"
                    + string.Join(Environment.NewLine, settings.PriceSettingErrors));

            var hasDiscogs = !string.IsNullOrWhiteSpace(settings.DiscogsToken);

            if (!hasDiscogs && !settings.HasTradera)
                throw new InvalidOperationException($"No price site is set up. Fill in [Discogs] Token, or [Tradera] AppId and AppKey, in {_files.IniPath}.");

            var db = new ReportDatabase(_files.DatabasePath);
            var columns = GetColumns(db.GetRefreshInfo());
            var albums = AlbumBuilder.Build(db.LoadTracks(), columns);

            if (albums.Count == 0)
                throw new InvalidOperationException("There are no albums yet. Click Refresh Data first.");

            var useMedia = (columns & OptionalColumns.Media) != 0;
            var pricers = new List<IAlbumPricer>();
            var resources = new List<IDisposable>();

            // In the order of their columns
            if (hasDiscogs)
            {
                var client = new DiscogsClient(settings.DiscogsToken, new RateLimiter(settings.DiscogsCallsPerMinute), handler);

                resources.Add(client);
                pricers.Add(new DiscogsPriceFetcher(client, settings, useMedia));
            }

            if (settings.HasTradera)
            {
                var client = new TraderaClient(settings.TraderaAppId, settings.TraderaAppKey, new RateLimiter(settings.TraderaCallsPerMinute), handler);

                resources.Add(client);
                pricers.Add(new TraderaPriceFetcher(client, settings, useMedia));
            }

            var rates = new EcbRates(handler);
            var job = new PriceJob(pricers, albums, db, rates.FetchAsync, settings.PriceMaxAgeHours, report);

            resources.Add(rates);

            return (job, new Disposables(resources.ToArray()));
        }


        /// <summary>
        /// Gets the <c>Albums</c> table rows from the database, without the heading row.
        /// </summary>
        /// <returns>A rows x <see cref="AlbumColumns"/> array, or <c>null</c> if there is no database or it holds no albums.</returns>
        public object[,] GetAlbumTable()
        {
            var prices = LoadPrices().Albums;

            if (prices.Count == 0)
                return null;

            var ret = new object[prices.Count, AlbumColumns.Count];

            for (var i = 0; i < prices.Count; i++)
            {
                var row = prices[i].Album;

                ret[i, 0] = row.Artist;
                ret[i, 1] = row.Album;
                ret[i, 2] = row.Year;
                ret[i, 3] = row.Media;
                ret[i, 4] = row.Borrowed ? BorrowedMark : string.Empty;
                ret[i, 5] = prices[i].Span;
                ret[i, 6] = row.Issues;
            }

            return ret;
        }


        /// <summary>
        /// Gets the collection value line for the heading row of <c>Albums</c>, <c>Summary</c> and <c>Prices</c>.
        /// </summary>
        /// <returns>The line, such as <c>Collection value: 42.300 - 118.700 DKK (812 of 850 albums priced ...)</c>;
        /// empty if there are no albums.</returns>
        public string GetPriceTotals()
        {
            var (albums, settings, home) = LoadPrices();

            return (albums.Count == 0) ? string.Empty : PriceReport.ValueLine(albums, settings.PriceCondition, home);
        }


        /// <summary>
        /// Gets the rows of the <c>Prices</c> table, see <see cref="PriceReport.Table"/>.
        /// </summary>
        /// <returns>A rows x columns array, or <c>null</c> if there are no albums.</returns>
        public object[,] GetPriceTable()
        {
            var (albums, settings, _) = LoadPrices();
            var rows = PriceReport.Table(albums, null, ShownSites(albums, settings));

            return (rows.Count == 0) ? null : ToTable(rows, rows[0].Length);
        }


        /// <summary>
        /// Gets the site headings of the <c>Prices</c> table, see <see cref="PriceReport.Headings"/>.
        /// </summary>
        /// <returns>A sites x 3 array of site, currency and the note of the site's heading.</returns>
        public object[,] GetPriceHeadings()
        {
            var (albums, settings, _) = LoadPrices();

            return ToTable(PriceReport.Headings(albums, ShownSites(albums, settings), site => PriceReport.SiteNote(site, albums, settings)), 3);
        }


        /// <summary>
        /// Gets the sites shown on the sheets, see <see cref="PriceReport.Shown"/>.
        /// </summary>
        private static IReadOnlyList<string> ShownSites(IReadOnlyList<AlbumPrices> albums, ReportSettings settings)
            => PriceReport.Shown(albums, site => (site == TraderaPriceFetcher.Site) ? settings.HasTradera : !string.IsNullOrWhiteSpace(settings.DiscogsToken));


        /// <summary>
        /// Gets the value of each media for <c>Summary</c>.
        /// </summary>
        /// <returns>A rows x 2 array of media and price span, the last row the total with an empty media; or
        /// <c>null</c> if there are no albums.</returns>
        public object[,] GetPriceSpansByMedia()
        {
            var albums = LoadPrices().Albums;

            if (albums.Count == 0)
                return null;

            // The sites name the columns, whether set up or not: the sheet matches them by heading
            var sites = PriceReport.Sites;
            var rows = new List<object[]> { new object[] { "Media" }.Concat(sites).ToArray() };

            // Albums without the Media column have an empty media: they are the total row
            rows.AddRange(PriceReport.SpansByMedia(albums, sites)
                .Where(s => s.Media.Length > 0)
                .Select(s => new object[] { s.Media }.Concat(s.Spans).ToArray()));
            rows.Add(new object[] { string.Empty }.Concat(PriceReport.SiteSpans(albums, sites)).ToArray());

            return ToTable(rows, 1 + sites.Count);
        }


        /// <summary>
        /// Gets one table of the <c>Master Data</c> sheet.
        /// </summary>
        /// <param name="table"><c>Settings</c>, <c>Currencies</c>, <c>Sources</c>, <c>PriceIssues</c>, <c>Conditions</c> or <c>Notice</c>.</param>
        /// <returns>The rows, without headings; <c>null</c> if the table has none.</returns>
        /// <exception cref="ArgumentException">The table is unknown.</exception>
        public object[,] GetMasterData(string table)
        {
            var (albums, settings, home) = LoadPrices();
            List<object[]> rows;

            switch ((table ?? string.Empty).Trim().ToUpperInvariant())
            {
                case "SETTINGS":
                    rows = MasterData.Settings(settings, home);
                    break;

                case "CURRENCIES":
                    rows = MasterData.Currencies(albums, home);
                    break;

                case "SOURCES":
                    rows = MasterData.Sources(albums, settings, ShownSites(albums, settings));
                    break;

                case "PRICEISSUES":
                    rows = MasterData.PriceIssues(albums);
                    break;

                case "CONDITIONS":
                    rows = MasterData.Conditions(settings);
                    break;

                case "NOTICE":
                    rows = MasterData.Notice();
                    break;

                default:
                    throw new ArgumentException($"There is no Master Data table \"{table}\".", nameof(table));
            }

            return (rows.Count == 0) ? null : ToTable(rows, rows[0].Length);
        }


        /// <summary>
        /// Gets the optional columns that the last refresh had no source for, so the workbook can hide them.
        /// </summary>
        /// <returns>The headings of the unused optional columns; empty if there has been no refresh.</returns>
        public IReadOnlyList<string> GetUnusedColumns()
        {
            var info = new ReportDatabase(_files.DatabasePath).GetRefreshInfo();
            var ret = new List<string>();

            if (info is null)
                return ret;

            var columns = GetColumns(info);

            if ((columns & OptionalColumns.Media) == 0)
                ret.Add("Media");

            if ((columns & OptionalColumns.Borrowed) == 0)
                ret.Add("Borrowed");

            return ret;
        }


        /// <summary>
        /// Gets a value indicating whether the column sources in the settings file differ from those of the last refresh.
        /// </summary>
        /// <returns>
        /// <c>true</c> if they differ; <c>false</c> if they are the same, or there is nothing to compare: no refresh,
        /// a database from before they were recorded, or no settings file.
        /// </returns>
        public bool ColumnSourcesChanged()
        {
            var stored = new ReportDatabase(_files.DatabasePath).GetRefreshInfo()?.ColumnSourcesKey;

            if ((stored is null) || !File.Exists(_files.IniPath))
                return false;

            var current = ReportSettings.FromIni(IniFile.Parse(File.ReadAllText(_files.IniPath)), out _).ColumnSourcesKey;

            return !string.Equals(stored, current, StringComparison.Ordinal);
        }


        /// <summary>
        /// Gets the owner's name from the settings file.
        /// </summary>
        /// <returns>The name, or an empty string if the file or the name is missing.</returns>
        public string GetOwnerName()
        {
            if (!File.Exists(_files.IniPath))
                return string.Empty;

            return ReportSettings.FromIni(IniFile.Parse(File.ReadAllText(_files.IniPath)), out _).OwnerName;
        }


        /// <summary>
        /// Gets the report's title from the settings file.
        /// </summary>
        /// <returns>The title, or an empty string if the file or the title is missing; the workbook then uses its default.</returns>
        public string GetOwnerTitle()
        {
            if (!File.Exists(_files.IniPath))
                return string.Empty;

            return ReportSettings.FromIni(IniFile.Parse(File.ReadAllText(_files.IniPath)), out _).OwnerTitle;
        }


        /// <summary>
        /// Gets the time of the last refresh.
        /// </summary>
        /// <returns>The local refresh time, or <c>null</c> if there has been none.</returns>
        public DateTime? GetRefreshedLocal()
        {
            return new ReportDatabase(_files.DatabasePath).GetRefreshedUtc()?.ToLocalTime();
        }


        /// <summary>
        /// Gets the settings file path.
        /// </summary>
        public string IniPath => _files.IniPath;


        /// <summary>
        /// Gets the currency the prices are shown in, for the headings: <c>[Prices] HomeCurrency</c>, else the one of Windows'
        /// region, or EUR if the exchange rates have none for it.
        /// </summary>
        /// <returns>The currency code, such as <c>DKK</c>, marked <c>EUR *</c> if EUR is used in place of the one asked for.</returns>
        public string GetHomeCurrency()
        {
            return LoadPrices().Home.Heading;
        }


        /// <summary>
        /// Gets why the prices are not shown in the home currency asked for, for a note on the headings.
        /// </summary>
        /// <returns>The reason, such as <c>ARS (...) has no exchange rate ...</c>; empty if they are.</returns>
        public string GetHomeCurrencyNote()
        {
            return LoadPrices().Home.Note;
        }


        /// <summary>
        /// Loads the albums with their prices, the settings and the home currency with the exchange rates. The settings
        /// file is only read: without one, the defaults are used.
        /// </summary>
        private (IReadOnlyList<AlbumPrices> Albums, ReportSettings Settings, HomeCurrency Home) LoadPrices()
        {
            var db = new ReportDatabase(_files.DatabasePath);
            var settings = ReportSettings.FromIni(IniFile.Parse(File.Exists(_files.IniPath) ? File.ReadAllText(_files.IniPath) : string.Empty), out _);
            var albums = AlbumBuilder.Build(db.LoadTracks(), GetColumns(db.GetRefreshInfo()));
            var home = new HomeCurrency(db.LoadExchangeRates(), settings.HomeCurrency, settings.HomeCurrencyOrigin);
            var matches = PriceReport.Sites.ToDictionary(s => s, s => db.LoadPriceMatches(s), StringComparer.Ordinal);

            return (PriceReport.Build(albums, matches, db.LoadPriceQuotes(), home), settings, home);
        }


        private static object[,] ToTable(IReadOnlyList<object[]> rows, int columns)
        {
            var ret = new object[rows.Count, columns];

            for (var r = 0; r < rows.Count; r++)
                for (var c = 0; c < columns; c++)
                    ret[r, c] = (c < rows[r].Length) ? rows[r][c] ?? string.Empty : string.Empty;

            return ret;
        }


        private static OptionalColumns GetColumns(ReportDatabase.RefreshInfo info)
        {
            // A database from before the columns became optional always had both
            return info?.Columns ?? OptionalColumns.All;
        }


        private static IMcReadService CreateMcReadService(ReportSettings settings)
        {
            var client = new McRestServiceClient();

            client.Init(settings.McWsAccessKey, settings.McWsUrl, settings.McWsUsername, settings.McWsPassword);

            return client; // Handed on as read-only: MCReporting never changes anything in MediaCenter
        }

    }


    /// <summary>
    /// Disposes several objects as one.
    /// </summary>
    internal sealed class Disposables : IDisposable
    {

        private readonly IDisposable[] _items;


        /// <summary>
        /// Initializes a new instance of the <see cref="Disposables"/> class.
        /// </summary>
        /// <param name="items">The objects, disposed in order.</param>
        public Disposables(params IDisposable[] items)
        {
            _items = items ?? Array.Empty<IDisposable>();
        }


        /// <inheritdoc/>
        public void Dispose()
        {
            foreach (var item in _items)
                item?.Dispose();
        }

    }


    /// <summary>
    /// The state of the settings file.
    /// </summary>
    internal enum SettingsState
    {

        /// <summary>All required keys have values.</summary>
        Ok,

        /// <summary>The file did not exist and was created from the template now.</summary>
        Created,

        /// <summary>The file exists, but required keys are missing or empty.</summary>
        Incomplete,

    }

}
