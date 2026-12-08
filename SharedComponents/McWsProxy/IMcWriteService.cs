// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System.Threading.Tasks;


namespace MediaCenter.McWs
{

    /// <summary>
    /// The part of the JRiver MediaCenter REST Web service (MCWS) that changes the data MediaCenter keeps,
    /// for example writing lyrics back to a file's tags.
    /// </summary>
    /// <remarks>
    /// <para>Anything persisted by MediaCenter belongs here, including the Playing Now list, which survives
    /// a restart of MediaCenter. A future <c>AddToPlayingNow</c> goes here, not in <see cref="IMcControlService"/>.</para>
    /// <para><see cref="McRestServiceClient.Init"/> must be called before any method is used.</para>
    /// </remarks>
    public interface IMcWriteService
    {

        /// <summary>
        /// Sets a field value of an item in MediaCenter.
        /// </summary>
        /// <param name="key">The file key.</param>
        /// <param name="field">The field name.</param>
        /// <param name="value">The value.</param>
        /// <returns><see cref="McSetInfoResponse"/> object.</returns>
        Task<McSetInfoResponse> SetInfoAsync(int key, string field, string value);

    }

}
