// Authors: Bent, with Claude Opus 5.5 (Anthropic)

namespace MediaCenter.McWs
{

    /// <summary>
    /// The complete JRiver MediaCenter REST Web service (MCWS): read, playback control and write.
    /// </summary>
    public interface IMcRestService : IMcReadService, IMcControlService, IMcWriteService
    {
    }

}
