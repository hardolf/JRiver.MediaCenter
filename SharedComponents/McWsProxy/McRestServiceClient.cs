// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;


namespace MediaCenter.McWs
{

    /// <summary>
    /// The only public access to the JRiver MediaCenter REST Web service (MCWS), through <see cref="IMcRestService"/>.
    /// </summary>
    /// <remarks>
    /// <para>Every call is forwarded to the internal static <c>McRestService</c>, so all instances share
    /// its connection settings and token. Call <see cref="Init"/> first.</para>
    /// <para>Hand out the instance as <see cref="IMcReadService"/> where MediaCenter must not be changed.</para>
    /// </remarks>
    public class McRestServiceClient : IMcRestService
    {

        /// <summary>
        /// Sets the MediaCenter MCWS connection parameters, shared by all instances.
        /// </summary>
        /// <remarks>
        /// Deliberately not part of any interface: only the owner of the connection sets it up,
        /// the code it hands an interface to does not.
        /// </remarks>
        /// <param name="accessKey">The MediaCenter MCWS access key.</param>
        /// <param name="url">The MediaCenter MCWS URL.</param>
        /// <param name="userName">Name of the MediaCenter MCWS user.</param>
        /// <param name="password">The MediaCenter MCWS password.</param>
        /// <exception cref="System.ArgumentNullException">A parameter is <c>null</c>, empty or white space.</exception>
        public void Init(string accessKey, string url, string userName, string password) => McRestService.Init(accessKey, url, userName, password);

        /// <inheritdoc/>
        public Task<McAliveResponse> GetAliveAsync() => McRestService.GetAliveAsync();

        /// <inheritdoc/>
        public Task<McAuthenticationResponse> GetAuthenticationAsync() => McRestService.GetAuthenticationAsync();

        /// <inheritdoc/>
        public Task<McGetImageResponse> GetImageAsync(int key) => McRestService.GetImageAsync(key);

        /// <inheritdoc/>
        public Task<McMplResponse> GetInfoAsync(string fileKey, bool includeCalculated = false) => McRestService.GetInfoAsync(fileKey, includeCalculated);

        /// <inheritdoc/>
        public Task<McMplResponse> GetPlaylistFilesAsync(int id, string name = "") => McRestService.GetPlaylistFilesAsync(id, name);

        /// <inheritdoc/>
        public Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> GetPlaylistFieldsAsync(int playlistId, IEnumerable<string> fields, CancellationToken cancellationToken)
            => McRestService.GetPlaylistFieldsAsync(playlistId, fields, cancellationToken);

        /// <inheritdoc/>
        public Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> GetLibraryFieldsAsync(CancellationToken cancellationToken)
            => McRestService.GetLibraryFieldsAsync(cancellationToken);

        /// <inheritdoc/>
        public Task<McPlayListsResponse> GetPlayListsAsync() => McRestService.GetPlayListsAsync();

        /// <inheritdoc/>
        public Task<McResponse> GetPlayListsForItemAsync(int key) => McRestService.GetPlayListsForItemAsync(key);

        /// <inheritdoc/>
        public Task<McMplResponse> GetPlayNowListAsync() => McRestService.GetPlayNowListAsync();

        /// <inheritdoc/>
        public Task<McInfoResponse> InfoAsync() => McRestService.InfoAsync();

        /// <inheritdoc/>
        public Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> SearchFieldsAsync(string query, IEnumerable<string> fields, CancellationToken cancellationToken)
            => McRestService.SearchFieldsAsync(query, fields, cancellationToken);

        /// <inheritdoc/>
        public Task<McResponse> PlayByIndexAsync(int index) => McRestService.PlayByIndexAsync(index);

        /// <inheritdoc/>
        public Task<McResponse> PlayByKeyAsync(int key) => McRestService.PlayByKeyAsync(key);

        /// <inheritdoc/>
        public Task<McResponse> PlayPauseAsync() => McRestService.PlayPauseAsync();

        /// <inheritdoc/>
        public Task<McResponse> PlayPlaylistAsync(int id) => McRestService.PlayPlaylistAsync(id);

        /// <inheritdoc/>
        public Task<McResponse> PlayStopAsync() => McRestService.PlayStopAsync();

        /// <inheritdoc/>
        public Task<McResponse> PositionAsync(int? position = null, int? relative = null) => McRestService.PositionAsync(position, relative);

        /// <inheritdoc/>
        public Task<McSetInfoResponse> SetInfoAsync(int key, string field, string value) => McRestService.SetInfoAsync(key, field, value);

    }

}
