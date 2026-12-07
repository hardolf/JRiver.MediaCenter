// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System.Threading.Tasks;


namespace MediaCenter.McWs
{

    /// <summary>
    /// Instance access to <see cref="McRestService"/> through <see cref="IMcRestService"/>.
    /// </summary>
    /// <remarks>
    /// <para>Every call is forwarded to the static <see cref="McRestService"/>, so all instances share
    /// its connection settings and token. Call <see cref="McRestService.Init"/> first.</para>
    /// <para>Hand out the instance as <see cref="IMcReadService"/> where MediaCenter must not be changed.</para>
    /// </remarks>
    public class McRestServiceClient : IMcRestService
    {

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
        public Task<McPlayListsResponse> GetPlayListsAsync() => McRestService.GetPlayListsAsync();

        /// <inheritdoc/>
        public Task<McResponse> GetPlayListsForItemAsync(int key) => McRestService.GetPlayListsForItemAsync(key);

        /// <inheritdoc/>
        public Task<McMplResponse> GetPlayNowListAsync() => McRestService.GetPlayNowListAsync();

        /// <inheritdoc/>
        public Task<McInfoResponse> InfoAsync() => McRestService.InfoAsync();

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
