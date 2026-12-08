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
    /// Reads the audio files and their media and borrowed state from MediaCenter. Read-only.
    /// </summary>
    internal sealed class McLibraryReader
    {

        internal const string KeyField = "Key";
        internal const string AlbumArtistField = "Album Artist (auto)";
        internal const string AlbumField = "Album";
        internal const string YearField = "Date (year)";
        internal const string AudioQuery = "[Media Type]=[Audio]";

        private static readonly string[] _trackFields = { KeyField, AlbumArtistField, AlbumField, YearField };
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
        /// Reads every audio file with its media and borrowed state. Call <see cref="ConnectAsync"/> first.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The tracks, in no particular order.</returns>
        /// <exception cref="InvalidOperationException">The source group or the borrowed playlist does not exist.</exception>
        public async Task<IReadOnlyList<TrackInfo>> ReadTracksAsync(CancellationToken cancellationToken)
        {
            var playlists = await _mc.GetPlayListsAsync().ConfigureAwait(false);

            if ((playlists is null) || !playlists.IsOk)
                throw new InvalidOperationException("Media Center did not return its playlists.");

            var all = playlists.PlayLists.Values.ToList();
            var sourcePrefix = _settings.SourceGroup + @"\";
            var sources = all
                .Where(p => p.Path.StartsWith(sourcePrefix, StringComparison.OrdinalIgnoreCase)
                    && (p.Path.IndexOf('\\', sourcePrefix.Length) < 0)) // Direct children only
                .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            var borrowed = all.FirstOrDefault(p => string.Equals(p.Path, _settings.BorrowedPlaylist, StringComparison.OrdinalIgnoreCase));

            if (sources.Count == 0)
                throw new InvalidOperationException($"Media Center has no playlists under \"{_settings.SourceGroup}\" ([Playlists] SourceGroup in MCReporting.ini).");

            if (borrowed is null)
                throw new InvalidOperationException($"Media Center has no playlist \"{_settings.BorrowedPlaylist}\" ([Playlists] Borrowed in MCReporting.ini).");

            // Media per file key; a file in several source playlists gets them all, so the conflict is visible
            var media = new Dictionary<int, SortedSet<string>>();

            foreach (var source in sources)
            {
                foreach (var key in await ReadKeysAsync(source, cancellationToken).ConfigureAwait(false))
                {
                    if (!media.TryGetValue(key, out var names))
                        media.Add(key, names = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase));

                    names.Add(source.Name);
                }
            }

            var borrowedKeys = new HashSet<int>(await ReadKeysAsync(borrowed, cancellationToken).ConfigureAwait(false));
            var files = await _mc.SearchFieldsAsync(AudioQuery, _trackFields, cancellationToken).ConfigureAwait(false);
            var ret = new List<TrackInfo>(files.Count);

            foreach (var file in files)
            {
                if (!TryGetKey(file, out var key))
                    continue;

                ret.Add(new TrackInfo
                {
                    Id = key,
                    AlbumArtist = Get(file, AlbumArtistField),
                    Album = Get(file, AlbumField),
                    Year = Get(file, YearField),
                    Media = media.TryGetValue(key, out var names) ? string.Join(" + ", names) : AlbumBuilder.None,
                    Borrowed = borrowedKeys.Contains(key),
                });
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
