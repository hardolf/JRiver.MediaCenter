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


        public FakeMcReadService AddPlaylist(int id, string path, params int[] keys)
        {
            _playlists.Add((id, path));
            _playlistKeys[id] = keys.ToList();

            return this;
        }


        public FakeMcReadService AddFile(int key, string albumArtist, string album, string year)
        {
            var file = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Key"] = key.ToString() };

            if (albumArtist != null) file["Album Artist (auto)"] = albumArtist;
            if (album != null) file["Album"] = album;
            if (year != null) file["Date (year)"] = year;

            AudioFiles.Add(file);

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

            IReadOnlyList<IReadOnlyDictionary<string, string>> ret = AudioFiles.Cast<IReadOnlyDictionary<string, string>>().ToList();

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
