// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using MediaCenter.McWs;


namespace MediaCenter.MCReporting.Tests
{

    /// <summary>
    /// An in-memory MediaCenter. Responses are built from MCWS-shaped XML, so they parse as the real ones do.
    /// </summary>
    internal sealed class FakeMcReadService : IMcReadService
    {

        private readonly List<(int Id, string Path)> _playlists = new List<(int, string)>();
        private readonly Dictionary<int, List<int>> _playlistKeys = new Dictionary<int, List<int>>();


        public string AccessKey { get; set; } = "ABC123";

        public bool AuthenticationOk { get; set; } = true;

        public List<Dictionary<string, string>> AudioFiles { get; } = new List<Dictionary<string, string>>();

        public List<string> SearchQueries { get; } = new List<string>();

        public List<List<string>> SearchFields { get; } = new List<List<string>>();

        public int PlaylistListRequests { get; private set; }

        /// <summary>The library's field definitions, as (Name, DisplayName). Starts with the standard ones MCReporting uses.</summary>
        public List<(string Name, string DisplayName)> LibraryFields { get; } = new List<(string, string)>
        {
            ("Album", "Album"),
            ("Media Sub Type", "Media Sub Type"),
            ("Filename (path)", "Filename (path)"),
        };


        public FakeMcReadService AddPlaylist(int id, string path, params int[] keys)
        {
            _playlists.Add((id, path));
            _playlistKeys[id] = keys.ToList();

            return this;
        }


        public FakeMcReadService AddFile(int key, string albumArtist, string album, string year, string folder = null)
        {
            var file = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Key"] = key.ToString() };

            if (albumArtist != null) file["Album Artist (auto)"] = albumArtist;
            if (album != null) file["Album"] = album;
            if (year != null) file["Date (year)"] = year;
            if (folder != null) file["Filename (path)"] = folder;

            AudioFiles.Add(file);

            return this;
        }


        public FakeMcReadService SetField(int key, string field, string value)
        {
            AudioFiles.Single(f => f["Key"] == key.ToString())[field] = value;

            return this;
        }


        public Task<McAliveResponse> GetAliveAsync()
            => Task.FromResult(new McAliveResponse($"<Response Status=\"OK\"><Item Name=\"AccessKey\">{SecurityElement.Escape(AccessKey)}</Item></Response>"));

        public Task<McAuthenticationResponse> GetAuthenticationAsync()
            => Task.FromResult(new McAuthenticationResponse(AuthenticationOk
                ? "<Response Status=\"OK\"><Item Name=\"Token\">t</Item></Response>"
                : "<Response Status=\"Failure\"></Response>"));

        public async Task<McPlayListsResponse> GetPlayListsAsync()
        {
            PlaylistListRequests++;

            var sb = new StringBuilder("<Response Status=\"OK\">");

            foreach (var (id, path) in _playlists)
            {
                var name = path.Substring(path.LastIndexOf('\\') + 1);

                sb.Append($"<Item><Field Name=\"ID\">{id}</Field><Field Name=\"Name\">{SecurityElement.Escape(name)}</Field>"
                    + $"<Field Name=\"Path\">{SecurityElement.Escape(path)}</Field><Field Name=\"Type\">Playlist</Field></Item>");
            }

            sb.Append("</Response>");

            return await McPlayListsResponse.CreateMcPlayListsResponseAsync(sb.ToString());
        }

        public Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> GetPlaylistFieldsAsync(int playlistId, IEnumerable<string> fields, CancellationToken cancellationToken)
        {
            IReadOnlyList<IReadOnlyDictionary<string, string>> ret = _playlistKeys[playlistId]
                .Select(k => (IReadOnlyDictionary<string, string>)new Dictionary<string, string> { ["Key"] = k.ToString() })
                .ToList();

            return Task.FromResult(ret);
        }

        public Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> SearchFieldsAsync(string query, IEnumerable<string> fields, CancellationToken cancellationToken)
        {
            SearchQueries.Add(query);
            SearchFields.Add(fields.ToList());

            // Like MCWS: only the fields asked for, and only those with a value
            var wanted = new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
            IReadOnlyList<IReadOnlyDictionary<string, string>> ret = AudioFiles
                .Select(f => (IReadOnlyDictionary<string, string>)f
                    .Where(kv => wanted.Contains(kv.Key) && !string.IsNullOrEmpty(kv.Value))
                    .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase))
                .ToList();

            return Task.FromResult(ret);
        }

        public Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> GetLibraryFieldsAsync(CancellationToken cancellationToken)
        {
            IReadOnlyList<IReadOnlyDictionary<string, string>> ret = LibraryFields
                .Select(f => (IReadOnlyDictionary<string, string>)new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Name"] = f.Name,
                    ["DisplayName"] = f.DisplayName,
                })
                .ToList();

            return Task.FromResult(ret);
        }


        // Not used by MCReporting
        public Task<McGetImageResponse> GetImageAsync(int key) => throw new NotSupportedException();
        public Task<McMplResponse> GetInfoAsync(string fileKey, bool includeCalculated = false) => throw new NotSupportedException();
        public Task<McMplResponse> GetPlaylistFilesAsync(int id, string name = "") => throw new NotSupportedException();
        public Task<McResponse> GetPlayListsForItemAsync(int key) => throw new NotSupportedException();
        public Task<McMplResponse> GetPlayNowListAsync() => throw new NotSupportedException();
        public Task<McInfoResponse> InfoAsync() => throw new NotSupportedException();

    }

}
