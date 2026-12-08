// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System.Threading.Tasks;


namespace MediaCenter.McWs
{

    /// <summary>
    /// The playback control part of the JRiver MediaCenter REST Web service (MCWS).
    /// </summary>
    /// <remarks>
    /// <para>These calls change what MediaCenter is playing, never the data it keeps.
    /// Changes to persisted data, the Playing Now list included, belong in <see cref="IMcWriteService"/>.</para>
    /// <para><see cref="McRestServiceClient.Init"/> must be called before any method is used.</para>
    /// </remarks>
    public interface IMcControlService
    {

        /// <summary>
        /// Plays the item in the Playing Now list by the index.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <returns><see cref="McResponse"/> object.</returns>
        Task<McResponse> PlayByIndexAsync(int index);

        /// <summary>
        /// Plays the item by the file key.
        /// </summary>
        /// <param name="key">The file key.</param>
        /// <returns><see cref="McResponse"/> object.</returns>
        Task<McResponse> PlayByKeyAsync(int key);

        /// <summary>
        /// Pauses the playing.
        /// </summary>
        /// <returns><see cref="McResponse"/> object.</returns>
        Task<McResponse> PlayPauseAsync();

        /// <summary>
        /// Plays the playlist with the specified ID.
        /// </summary>
        /// <param name="id">The playlist ID.</param>
        /// <returns><see cref="McResponse"/> object.</returns>
        Task<McResponse> PlayPlaylistAsync(int id);

        /// <summary>
        /// Stops the playing.
        /// </summary>
        /// <returns><see cref="McResponse"/> object.</returns>
        Task<McResponse> PlayStopAsync();

        /// <summary>
        /// Gets or sets the playback position.
        /// </summary>
        /// <param name="position">The new position, or <c>null</c> to leave it.</param>
        /// <param name="relative">The relative move, or <c>null</c> for none.</param>
        /// <returns><see cref="McResponse"/> object.</returns>
        /// <remarks>Kept here rather than in <see cref="IMcReadService"/> because it can move the playback.</remarks>
        Task<McResponse> PositionAsync(int? position = null, int? relative = null);

    }

}
