// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;

using MediaCenter.LyricsFinder.Model.Helpers;
using MediaCenter.SharedComponents;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.LyricsFinder.Tests.Model
{

    /// <summary>
    /// Unit tests of <see cref="ConnectionProblem"/>.
    /// </summary>
    /// <remarks>
    /// The exceptions are built as <c>Utility.HttpGetAsync</c> and the .NET Framework HTTP stack nest them, so the tests
    /// need no network.
    /// </remarks>
    [TestClass]
    public class ConnectionProblemTests
    {

        private const string Url = "http://localhost:52198/MCWS/v1";


        // As in the log of 2026-12-19: HttpRequestException > HttpRequestException > WebException > SocketException
        private static Exception Wrapped(Exception innermost)
        {
            var sending = new HttpRequestException("An error occurred while sending the request.", innermost);

            return new HttpRequestException("The call to the service failed.", sending);
        }


        [TestMethod]
        [DataRow(SocketError.ConnectionRefused)]
        [DataRow(SocketError.HostNotFound)]
        [DataRow(SocketError.TimedOut)]
        public void Unreachable_TellsToCheckTheUrlAndMediaNetwork(SocketError error)
        {
            var socket = new SocketException((int)error);
            var web = new WebException("Unable to connect to the remote server", socket, WebExceptionStatus.ConnectFailure, null);

            var message = ConnectionProblem.GetUserMessage(Wrapped(web), Url);

            Assert.IsNotNull(message);
            Assert.Contains(Url, message);
            Assert.Contains("Media Network", message);
        }


        [TestMethod]
        public void UnknownHost_IsUnreachable()
        {
            var web = new WebException("The remote name could not be resolved", WebExceptionStatus.NameResolutionFailure);

            Assert.Contains(Url, ConnectionProblem.GetUserMessage(Wrapped(web), Url));
        }


        [TestMethod]
        public void Unauthorized_TellsToCheckTheUserNameAndPassword()
        {
            var ex = new HttpStatusException("The call to the service failed.", HttpStatusCode.Unauthorized);

            var message = ConnectionProblem.GetUserMessage(ex, Url);

            Assert.IsNotNull(message);
            Assert.Contains("user name or password", message);
        }


        [TestMethod]
        [DataRow(HttpStatusCode.InternalServerError)]
        [DataRow(HttpStatusCode.NotFound)]
        public void OtherStatus_NeedsTheTechnicalReport(HttpStatusCode status)
        {
            Assert.IsNull(ConnectionProblem.GetUserMessage(new HttpStatusException("Test", status), Url));
        }


        [TestMethod]
        public void OtherFailures_NeedTheTechnicalReport()
        {
            Assert.IsNull(ConnectionProblem.GetUserMessage(new InvalidOperationException("Something else"), Url));
            Assert.IsNull(ConnectionProblem.GetUserMessage(Wrapped(new SocketException((int)SocketError.AccessDenied)), Url));
            Assert.IsNull(ConnectionProblem.GetUserMessage(null, Url));
        }

    }

}
