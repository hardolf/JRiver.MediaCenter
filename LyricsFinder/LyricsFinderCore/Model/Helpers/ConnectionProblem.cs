// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder.Model.Helpers
{

    /// <summary>
    /// Recognizes the connection failures that the user can correct, so they get a short message instead of the
    /// technical error report.
    /// </summary>
    [ComVisible(false)]
    public static class ConnectionProblem
    {

        /// <summary>
        /// Gets a short message for a connection failure that the user can correct in the options or in Media Center.
        /// </summary>
        /// <param name="exception">The exception from connecting to the Media Center.</param>
        /// <param name="url">The MCWS URL from the options.</param>
        /// <returns>
        /// The message when the Media Center cannot be reached or does not accept the user name or password;
        /// <c>null</c> for any other failure, which needs the technical error report.
        /// </returns>
        public static string GetUserMessage(Exception exception, string url)
        {
            if (exception == null) return null;

            var chain = new[] { exception }.Concat(exception.InnerExceptionChain()).ToList();

            if (chain.OfType<HttpStatusException>().Any(e => e.StatusCode == HttpStatusCode.Unauthorized))
                return "Media Center did not accept the user name or password." + Constants.DoubleNewLine
                    + "Check the Authentication Username and Password in Tools > Options. They must be the same as in Media Center "
                    + "(Tools > Options > Media Network > Authentication).";

            if (chain.Any(IsUnreachable))
                return $"LyricsFinder cannot reach the Media Center at \"{url}\"." + Constants.DoubleNewLine
                    + "Check the MCWS URL in Tools > Options, and that Media Network is enabled in Media Center "
                    + "(Tools > Options > Media Network).";

            return null;
        }


        /// <summary>
        /// Determines whether the exception tells that nothing answered at the address.
        /// </summary>
        private static bool IsUnreachable(Exception exception)
        {
            switch (exception)
            {
                case SocketException socketException:
                    switch (socketException.SocketErrorCode)
                    {
                        case SocketError.ConnectionRefused:
                        case SocketError.HostNotFound:
                        case SocketError.HostUnreachable:
                        case SocketError.NetworkUnreachable:
                        case SocketError.NoData:
                        case SocketError.TimedOut:
                            return true;

                        default:
                            return false;
                    }

                case WebException webException:
                    return (webException.Status == WebExceptionStatus.ConnectFailure)
                        || (webException.Status == WebExceptionStatus.NameResolutionFailure);

                default:
                    return false;
            }
        }

    }

}
