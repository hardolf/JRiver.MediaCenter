// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;


namespace MediaCenter.McWs
{

    /// <summary>
    /// The read-only part of the JRiver MediaCenter REST Web service (MCWS).
    /// </summary>
    /// <remarks>
    /// <para>No method here changes anything in MediaCenter: no tag writes, no playback control.
    /// Code that must never modify MediaCenter should depend on this interface only.</para>
    /// <para><see cref="McRestServiceClient.Init"/> must be called before any method is used.</para>
    /// </remarks>
    public interface IMcReadService
    {

        /// <summary>
        /// Checks that the MC server is alive. This must be the first command to the MediaCenter Web Service.
        /// </summary>
        /// <returns><see cref="McAliveResponse"/> object.</returns>
        Task<McAliveResponse> GetAliveAsync();

        /// <summary>
        /// Gets authentication from the MC server. This must be the second command to the MediaCenter Web Service.
        /// </summary>
        /// <returns><see cref="McAuthenticationResponse"/> object.</returns>
        Task<McAuthenticationResponse> GetAuthenticationAsync();

        /// <summary>
        /// Gets the thumbnail image of an item from the MC server.
        /// </summary>
        /// <param name="key">The file key.</param>
        /// <returns><see cref="McGetImageResponse"/> object.</returns>
        Task<McGetImageResponse> GetImageAsync(int key);

        /// <summary>
        /// Gets the field values of an item.
        /// </summary>
        /// <param name="fileKey">The file key.</param>
        /// <param name="includeCalculated">If set to <c>true</c> include calculated fields; else do not.</param>
        /// <returns><see cref="McMplResponse"/> object.</returns>
        Task<McMplResponse> GetInfoAsync(string fileKey, bool includeCalculated = false);

        /// <summary>
        /// Gets the files of a playlist from the MC server.
        /// </summary>
        /// <param name="id">The playlist ID.</param>
        /// <param name="name">The playlist name, optional.</param>
        /// <returns><see cref="McMplResponse"/> object.</returns>
        Task<McMplResponse> GetPlaylistFilesAsync(int id, string name = "");

        /// <summary>
        /// Gets the named fields of every file in a playlist, as raw strings, without cover images.
        /// </summary>
        /// <remarks>
        /// Use this rather than <see cref="GetPlaylistFilesAsync"/> for large playlists. Calculated fields such as
        /// <c>Album Artist (auto)</c> are only delivered when named. A field without a value is left out.
        /// </remarks>
        /// <param name="playlistId">The playlist ID.</param>
        /// <param name="fields">The MediaCenter field names, e.g. <c>Key</c>, <c>Album</c>, <c>Date (year)</c>.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>One case-insensitive field dictionary per file, in playlist order.</returns>
        Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> GetPlaylistFieldsAsync(int playlistId, IEnumerable<string> fields, CancellationToken cancellationToken);

        /// <summary>
        /// Searches the library and gets the named fields of every matching file, as raw strings, without cover images.
        /// </summary>
        /// <param name="query">The MediaCenter search, e.g. <c>[Media Type]=[Audio]</c>.</param>
        /// <param name="fields">The MediaCenter field names, e.g. <c>Key</c>, <c>Album</c>, <c>Date (year)</c>.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>One case-insensitive field dictionary per file.</returns>
        Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> SearchFieldsAsync(string query, IEnumerable<string> fields, CancellationToken cancellationToken);

        /// <summary>
        /// Gets the definitions of every field in the library, standard and user-defined.
        /// </summary>
        /// <remarks>
        /// Use it to check that a field name exists before asking for its values: a search or playlist request for an
        /// unknown field just leaves it out, as it does for a field without a value.
        /// </remarks>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>
        /// One case-insensitive attribute dictionary per field: <c>Name</c>, <c>DisplayName</c>, <c>DataType</c>,
        /// <c>EditType</c> and <c>Type</c>.
        /// </returns>
        Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> GetLibraryFieldsAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Gets the list of playlists from the MC server.
        /// </summary>
        /// <returns><see cref="McPlayListsResponse"/> object.</returns>
        Task<McPlayListsResponse> GetPlayListsAsync();

        /// <summary>
        /// Gets the playlists that a single item belongs to.
        /// </summary>
        /// <param name="key">The file key.</param>
        /// <returns><see cref="McResponse"/> object.</returns>
        Task<McResponse> GetPlayListsForItemAsync(int key);

        /// <summary>
        /// Gets the current "Playing Now" list from the MC server.
        /// </summary>
        /// <returns><see cref="McMplResponse"/> object.</returns>
        Task<McMplResponse> GetPlayNowListAsync();

        /// <summary>
        /// Gets the playback info.
        /// </summary>
        /// <returns><see cref="McInfoResponse"/> object.</returns>
        Task<McInfoResponse> InfoAsync();

    }

}
