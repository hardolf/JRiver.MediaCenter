// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.IO;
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

        /// <summary>The column headings of the <c>Albums</c> table, in order.</summary>
        public static readonly IReadOnlyList<string> AlbumColumns = new[] { "Artist", "Album", "Year", "Media", "Borrowed", "Issues" };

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
        /// Gets the <c>Albums</c> table rows from the database, without the heading row.
        /// </summary>
        /// <returns>A rows x <see cref="AlbumColumns"/> array, or <c>null</c> if there is no database or it holds no albums.</returns>
        public object[,] GetAlbumTable()
        {
            var db = new ReportDatabase(_files.DatabasePath);
            var rows = AlbumBuilder.Build(db.LoadTracks(), GetColumns(db.GetRefreshInfo()));

            if (rows.Count == 0)
                return null;

            var ret = new object[rows.Count, AlbumColumns.Count];

            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];

                ret[i, 0] = row.Artist;
                ret[i, 1] = row.Album;
                ret[i, 2] = row.Year;
                ret[i, 3] = row.Media;
                ret[i, 4] = row.Borrowed ? BorrowedMark : string.Empty;
                ret[i, 5] = row.Issues;
            }

            return ret;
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
