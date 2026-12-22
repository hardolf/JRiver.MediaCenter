// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System.Net;

using ExcelDna.Integration;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// Runs when Excel loads and unloads the add-in.
    /// </summary>
    public sealed class AddIn : IExcelAddIn
    {

        /// <summary>
        /// Turns on TLS 1.2 for the price sites. Excel is no .NET application, so the CLR in it keeps the legacy
        /// default of SSL 3 and TLS 1.0, which Discogs and most sites refuse. Added to what is on, as
        /// the setting is shared by every add-in in the Excel process.
        /// Also names MCReporting in the calls to Media Center, as the price sites already do.
        /// </summary>
        public void AutoOpen()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            SharedComponents.Utility.DefaultUserAgent = DiscogsClient.UserAgent;
        }


        /// <summary>
        /// Nothing to undo.
        /// </summary>
        public void AutoClose()
        {
        }

    }

}
