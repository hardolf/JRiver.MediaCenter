// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using MediaCenter.McWs;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// Reads the audio files from MediaCenter, with their media and borrowed state where the settings give them a source. Read-only.
    /// </summary>
    internal sealed class McLibraryReader
    {

        internal const string KeyField = "Key";
        internal const string AlbumArtistField = "Album Artist (auto)";
        internal const string AlbumField = "Album";
        internal const string YearField = "Date (year)";
        internal const string FolderField = "Filename (path)";
        internal const string AudioQuery = "[Media Type]=[Audio]";

        private static readonly string[] _trackFields = { KeyField, AlbumArtistField, AlbumField, YearField, FolderField };
        private static readonly string[] _keyOnly = { KeyField };

        private readonly IMcReadService _mc;
        private readonly ReportSettings _settings;


        /// <summary>
        /// Initializes a new instance of the <see cref="McLibraryReader"/> class.
        /// </summary>
        /// <param name="mc">The MediaCenter read service, already initialized with the connection settings.</param>
        /// <param name="settings">The settings.</param>
        /// <exception cref="ArgumentNullException">mc or settings</exception>
        public McLibraryReader(IMcReadService mc, ReportSettings settings)
        {
            _mc = mc ?? throw new ArgumentNullException(nameof(mc));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }


        /// <summary>
        /// Connects, checks the access key, and authenticates.
        /// </summary>
        /// <exception cref="InvalidOperationException">MediaCenter is not reachable, is another server, or rejects the login.</exception>
        public async Task ConnectAsync()
        {
            var alive = await _mc.GetAliveAsync().ConfigureAwait(false);

            if ((alive is null) || !alive.IsOk)
                throw new InvalidOperationException($"JRiver Media Center did not answer at {_settings.McWsUrl}.");

            if (!string.Equals(alive.AccessKey, _settings.McWsAccessKey, StringComparison.Ordinal))
                throw new InvalidOperationException($"The Media Center at {_settings.McWsUrl} has another access key than [McWs] AccessKey in MCReporting.ini.");

            var auth = await _mc.GetAuthenticationAsync().ConfigureAwait(false);

            if ((auth is null) || !auth.IsOk)
                throw new InvalidOperationException("Media Center rejected the user name or password in MCReporting.ini.");
        }


        /// <summary>
        /// Reads every audio file with its folder, and with its media and borrowed state where the settings give them
        /// a source. Call <see cref="ConnectAsync"/> first.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The tracks, in no particular order.</returns>
        /// <exception cref="InvalidOperationException">
        /// A column has two sources, or a playlist group, playlist or field named in the settings does not exist.
        /// </exception>
        public async Task<IReadOnlyList<TrackInfo>> ReadTracksAsync(CancellationToken cancellationToken)
        {
            _settings.CheckColumnSources();

            // Field names first, so a misspelt one stops the refresh instead of silently emptying its column
            var fieldNames = await ResolveFieldNamesAsync(cancellationToken).ConfigureAwait(false);
            var sourceField = fieldNames.TryGetValue(_settings.SourceField, out var f1) ? f1 : null;
            var borrowedField = fieldNames.TryGetValue(_settings.BorrowedField, out var f2) ? f2 : null;

            Dictionary<int, SortedSet<string>> playlistMedia = null;
            HashSet<int> borrowedKeys = null;

            if ((_settings.SourcePlaylistGroup.Length > 0) || (_settings.BorrowedPlaylist.Length > 0))
            {
                var playlists = await _mc.GetPlayListsAsync().ConfigureAwait(false);

                if ((playlists is null) || !playlists.IsOk)
                    throw new InvalidOperationException("Media Center did not return its playlists.");

                var all = playlists.PlayLists.Values.ToList();

                if (_settings.SourcePlaylistGroup.Length > 0)
                    playlistMedia = await ReadPlaylistMediaAsync(all, cancellationToken).ConfigureAwait(false);

                if (_settings.BorrowedPlaylist.Length > 0)
                {
                    var borrowed = all.FirstOrDefault(p => string.Equals(p.Path, _settings.BorrowedPlaylist, StringComparison.OrdinalIgnoreCase))
                        ?? throw new InvalidOperationException($"Media Center has no playlist \"{_settings.BorrowedPlaylist}\" ([Playlists] BorrowedPlaylist in MCReporting.ini).");

                    borrowedKeys = new HashSet<int>(await ReadKeysAsync(borrowed, cancellationToken).ConfigureAwait(false));
                }
            }

            var fields = _trackFields.Concat(new[] { sourceField, borrowedField }.Where(n => n != null)).ToList();
            var files = await _mc.SearchFieldsAsync(AudioQuery, fields, cancellationToken).ConfigureAwait(false);
            var ret = new List<TrackInfo>(files.Count);

            foreach (var file in files)
            {
                if (!TryGetKey(file, out var key))
                    continue;

                var track = new TrackInfo
                {
                    Id = key,
                    AlbumArtist = Get(file, AlbumArtistField),
                    Album = Get(file, AlbumField),
                    Year = Get(file, YearField),
                    Folder = Get(file, FolderField),
                };

                if (playlistMedia != null)
                    track.Media = playlistMedia.TryGetValue(key, out var names) ? string.Join(" + ", names) : AlbumBuilder.None;
                else if (sourceField != null)
                    track.Media = MediaFromField(Get(file, sourceField));

                if (borrowedKeys != null)
                    track.Borrowed = borrowedKeys.Contains(key);
                else if (borrowedField != null)
                    track.Borrowed = IsBorrowedValue(Get(file, borrowedField));

                ret.Add(track);
            }

            return ret;
        }


        /// <summary>
        /// Gets the media of a field value: list values joined with <c>" + "</c>, or <see cref="AlbumBuilder.None"/> if empty.
        /// </summary>
        /// <param name="value">The field value; a list field separates its values with semicolons.</param>
        /// <returns>The media.</returns>
        internal static string MediaFromField(string value)
        {
            var names = new SortedSet<string>(
                (value ?? string.Empty).Split(';').Select(v => v.Trim()).Where(v => v.Length > 0),
                StringComparer.CurrentCultureIgnoreCase);

            return (names.Count == 0) ? AlbumBuilder.None : string.Join(" + ", names);
        }


        /// <summary>
        /// Gets a value indicating whether a borrowed-field value means borrowed: anything but empty and <c>0</c>.
        /// </summary>
        /// <param name="value">The field value.</param>
        /// <returns><c>true</c> if borrowed.</returns>
        internal static bool IsBorrowedValue(string value)
        {
            var trimmed = (value ?? string.Empty).Trim();

            return (trimmed.Length > 0) && (trimmed != "0");
        }


        /// <summary>
        /// Maps each field name in the settings to MediaCenter's own name for it. The settings may use the name or
        /// the display name, in any case.
        /// </summary>
        private async Task<Dictionary<string, string>> ResolveFieldNamesAsync(CancellationToken cancellationToken)
        {
            var ret = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var wanted = new[] { (_settings.SourceField, "SourceField"), (_settings.BorrowedField, "BorrowedField") }
                .Where(w => w.Item1.Length > 0)
                .ToList();

            if (wanted.Count == 0)
                return ret;

            var defined = await _mc.GetLibraryFieldsAsync(cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException("Media Center did not return its fields.");

            foreach (var (name, key) in wanted)
            {
                var match = defined.FirstOrDefault(d => string.Equals(Get(d, "Name"), name, StringComparison.OrdinalIgnoreCase))
                    ?? defined.FirstOrDefault(d => string.Equals(Get(d, "DisplayName"), name, StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidOperationException($"Media Center has no field \"{name}\" ([Fields] {key} in MCReporting.ini).");

                ret[name] = Get(match, "Name");
            }

            return ret;
        }


        /// <summary>
        /// Reads the media of each file from the direct children of the source playlist group.
        /// </summary>
        private async Task<Dictionary<int, SortedSet<string>>> ReadPlaylistMediaAsync(IReadOnlyList<McPlayListType> all, CancellationToken cancellationToken)
        {
            var sourcePrefix = _settings.SourcePlaylistGroup + @"\";
            var sources = all
                .Where(p => p.Path.StartsWith(sourcePrefix, StringComparison.OrdinalIgnoreCase)
                    && (p.Path.IndexOf('\\', sourcePrefix.Length) < 0)) // Direct children only
                .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            if (sources.Count == 0)
                throw new InvalidOperationException($"Media Center has no playlists under \"{_settings.SourcePlaylistGroup}\" ([Playlists] SourcePlaylistGroup in MCReporting.ini).");

            // Media per file key; a file in several source playlists gets them all, so the conflict is visible
            var ret = new Dictionary<int, SortedSet<string>>();

            foreach (var source in sources)
            {
                foreach (var key in await ReadKeysAsync(source, cancellationToken).ConfigureAwait(false))
                {
                    if (!ret.TryGetValue(key, out var names))
                        ret.Add(key, names = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase));

                    names.Add(source.Name);
                }
            }

            return ret;
        }


        private async Task<IEnumerable<int>> ReadKeysAsync(McPlayListType playlist, CancellationToken cancellationToken)
        {
            var id = int.Parse(playlist.Id, NumberStyles.Integer, CultureInfo.InvariantCulture);
            var files = await _mc.GetPlaylistFieldsAsync(id, _keyOnly, cancellationToken).ConfigureAwait(false);

            return files.Select(f => TryGetKey(f, out var key) ? key : -1).Where(k => k >= 0).ToList();
        }


        private static string Get(IReadOnlyDictionary<string, string> file, string field)
        {
            return file.TryGetValue(field, out var value) ? (value ?? string.Empty).Trim() : string.Empty;
        }


        private static bool TryGetKey(IReadOnlyDictionary<string, string> file, out int key)
        {
            key = -1;

            return file.TryGetValue(KeyField, out var value)
                && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out key);
        }

    }

}
