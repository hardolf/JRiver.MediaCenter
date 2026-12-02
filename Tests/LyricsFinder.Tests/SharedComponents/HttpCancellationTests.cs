// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using MediaCenter.SharedComponents;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.LyricsFinder.Tests.SharedComponents
{

    /// <summary>
    /// Unit tests of the HTTP routines in <see cref="Utility"/> and the delay in <see cref="AsyncUtility"/>.
    /// </summary>
    /// <remarks>
    /// <para>These tests are hermetic: the only network traffic is to a server on the loopback interface in the test itself.</para>
    /// <para>They cover sections 5.3 and 5.7 of the architecture report.</para>
    /// </remarks>
    [TestClass]
    public class HttpCancellationTests
    {

        private const int _maxCancelMilliSeconds = 5000;


        /// <summary>
        /// Minimal HTTP server on the loopback interface.
        /// </summary>
        private sealed class LoopbackServer : IDisposable
        {

            private readonly CancellationTokenSource _hangSource = new CancellationTokenSource();
            private readonly TcpListener _listener = new TcpListener(IPAddress.Loopback, 0);
            private readonly Func<string, byte[]> _respond;


            /// <summary>
            /// Initializes a new instance of the <see cref="LoopbackServer"/> class.
            /// </summary>
            /// <param name="respond">Gets the response from the request headers. If it returns null, the request is never answered.</param>
            public LoopbackServer(Func<string, byte[]> respond)
            {
                _respond = respond;
                _listener.Start();
                _ = AcceptLoopAsync();
            }


            /// <summary>
            /// Gets the server URI.
            /// </summary>
            public Uri Uri => new Uri($"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/");


            private async Task AcceptLoopAsync()
            {
                try
                {
                    while (true)
                    {
                        var client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);

                        _ = ServeAsync(client);
                    }
                }
                catch (ObjectDisposedException) { /* The server was stopped */ }
                catch (SocketException) { /* The server was stopped */ }
            }


            private async Task ServeAsync(TcpClient client)
            {
                using (client)
                {
                    try
                    {
                        var stream = client.GetStream();
                        var buffer = new byte[8192];
                        var headers = new StringBuilder();

                        while (!headers.ToString().Contains("\r\n\r\n"))
                        {
                            var count = await stream.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false);

                            if (count == 0) return;

                            headers.Append(Encoding.ASCII.GetString(buffer, 0, count));
                        }

                        var response = _respond(headers.ToString());

                        if (response == null)
                            await Task.Delay(Timeout.Infinite, _hangSource.Token).ConfigureAwait(false);
                        else
                            await stream.WriteAsync(response, 0, response.Length).ConfigureAwait(false);
                    }
                    catch (IOException) { /* The client went away */ }
                    catch (OperationCanceledException) { /* The server was stopped */ }
                }
            }


            /// <inheritdoc/>
            public void Dispose()
            {
                _hangSource.Cancel();
                _listener.Stop();
                _hangSource.Dispose();
            }

        }


        /// <summary>
        /// Creates an HTTP response.
        /// </summary>
        /// <param name="statusLine">The status code and text.</param>
        /// <param name="body">The body.</param>
        /// <param name="extraHeader">An extra header line, including its line end.</param>
        /// <returns>The response bytes.</returns>
        private static byte[] HttpResponse(string statusLine, byte[] body = null, string extraHeader = "")
        {
            var content = body ?? Array.Empty<byte>();
            var head = Encoding.ASCII.GetBytes($"HTTP/1.1 {statusLine}\r\nContent-Length: {content.Length}\r\nConnection: close\r\n{extraHeader}\r\n");

            return head.Concat(content).ToArray();
        }


        /// <summary>
        /// Gets the exception thrown by the task.
        /// </summary>
        /// <param name="task">The task.</param>
        /// <returns>The exception; null if the task did not throw.</returns>
        private static async Task<Exception> ExceptionFrom(Func<Task> task)
        {
            try
            {
                await task();
            }
            catch (Exception ex)
            {
                return ex;
            }

            return null;
        }


        [TestMethod]
        public async Task HttpGetStringAsync_Success_ReturnsBody()
        {
            using (var server = new LoopbackServer(_ => HttpResponse("200 OK", Encoding.UTF8.GetBytes("hello"))))
            {
                var ret = await server.Uri.HttpGetStringAsync();

                Assert.AreEqual("hello", ret);
            }
        }


        // A bot protection challenge (section 9.7 of the architecture report) must not pass as an empty, valid
        // response. An empty 202 used to be returned as an empty string; it is now reported as a challenge.
        [TestMethod]
        public async Task HttpGetStringAsync_202WithEmptyBody_ThrowsBotChallenge()
        {
            using (var server = new LoopbackServer(_ => HttpResponse("202 Accepted")))
            {
                var ex = await ExceptionFrom(() => server.Uri.HttpGetStringAsync());

                Assert.IsInstanceOfType(ex, typeof(HttpBotChallengeException));
                Assert.AreEqual(HttpStatusCode.Accepted, ((HttpBotChallengeException)ex).StatusCode);
                Assert.AreEqual("unidentified", ((HttpBotChallengeException)ex).Protection);
            }
        }


        [TestMethod]
        public async Task HttpGetStringAsync_AwsWafChallenge_ThrowsBotChallenge()
        {
            var body = Encoding.UTF8.GetBytes("<html>In order to continue, we need to verify that you're not a robot.</html>");

            using (var server = new LoopbackServer(_ => HttpResponse("202 Accepted", body, "x-amzn-waf-action: challenge\r\n")))
            {
                var ex = await ExceptionFrom(() => server.Uri.HttpGetStringAsync());

                Assert.IsInstanceOfType(ex, typeof(HttpBotChallengeException));
                Assert.AreEqual("AWS WAF", ((HttpBotChallengeException)ex).Protection);
            }
        }


        [TestMethod]
        public async Task HttpGetStringAsync_CloudflareChallenge_ThrowsBotChallenge()
        {
            // Cloudflare sends its challenge with an error status, which must not end up as a plain HTTP error
            var body = Encoding.UTF8.GetBytes("<html>Just a moment...</html>");

            using (var server = new LoopbackServer(_ => HttpResponse("403 Forbidden", body, "cf-mitigated: challenge\r\n")))
            {
                var ex = await ExceptionFrom(() => server.Uri.HttpGetStringAsync());

                Assert.IsInstanceOfType(ex, typeof(HttpBotChallengeException));
                Assert.AreEqual(HttpStatusCode.Forbidden, ((HttpBotChallengeException)ex).StatusCode);
                Assert.AreEqual("Cloudflare", ((HttpBotChallengeException)ex).Protection);
            }
        }


        [TestMethod]
        public async Task HttpGetStringAsync_202WithContent_ReturnsBody()
        {
            // Without a challenge header, a 202 with content may be a valid response
            using (var server = new LoopbackServer(_ => HttpResponse("202 Accepted", Encoding.UTF8.GetBytes("queued"))))
            {
                var ret = await server.Uri.HttpGetStringAsync();

                Assert.AreEqual("queued", ret);
            }
        }


        [TestMethod]
        public async Task HttpGetStringAsync_ErrorStatus_ThrowsWithStatusCodeInMessage()
        {
            // The lyric services look for the status code in the exception message
            using (var server = new LoopbackServer(_ => HttpResponse("404 Not Found")))
            {
                var ex = await ExceptionFrom(() => server.Uri.HttpGetStringAsync());

                Assert.IsInstanceOfType(ex, typeof(HttpRequestException));
                StringAssert.Contains(ex.Message, "404");
                StringAssert.Contains(ex.InnerException.Message, "404");
            }
        }


        [TestMethod]
        public async Task HttpGetStringAsync_Canceled_ThrowsOperationCanceledPromptly()
        {
            using (var server = new LoopbackServer(_ => null))
            using (var source = new CancellationTokenSource(100))
            {
                var watch = Stopwatch.StartNew();
                var ex = await ExceptionFrom(() => server.Uri.HttpGetStringAsync(cancellationToken: source.Token));

                Assert.IsInstanceOfType(ex, typeof(OperationCanceledException));
                Assert.IsTrue(watch.ElapsedMilliseconds < _maxCancelMilliSeconds, $"Took {watch.ElapsedMilliseconds} ms.");
            }
        }


        [TestMethod]
        public async Task HttpGetStringAsync_Timeout_ThrowsHttpRequestExceptionNotCanceled()
        {
            using (var server = new LoopbackServer(_ => null))
            {
                var ex = await ExceptionFrom(() => server.Uri.HttpGetStringAsync(timeoutMilliSeconds: 100));

                Assert.IsInstanceOfType(ex, typeof(HttpRequestException));
                StringAssert.Contains(ex.Message, "timed out");
            }
        }


        [TestMethod]
        public async Task HttpGetStringAsync_TimeoutAboveOldOverflowLimit_IsAccepted()
        {
            // new TimeSpan(ms * 10000) used to overflow above approximately 214 seconds
            using (var server = new LoopbackServer(_ => HttpResponse("200 OK", Encoding.UTF8.GetBytes("ok"))))
            {
                var ret = await server.Uri.HttpGetStringAsync(timeoutMilliSeconds: 300000);

                Assert.AreEqual("ok", ret);
            }
        }


        [TestMethod]
        public async Task HttpGetStringAsync_ConcurrentCredentialedCalls_AllSucceed()
        {
            // The client used to be disposed and recreated on each credentialed call
            byte[] Respond(string headers) => headers.Contains("Authorization: Basic")
                ? HttpResponse("200 OK", Encoding.UTF8.GetBytes("ok"))
                : HttpResponse("401 Unauthorized", null, "WWW-Authenticate: Basic Realm=\"Test\"\r\n");

            using (var server = new LoopbackServer(Respond))
            {
                var tasks = new List<Task<string>>();

                for (var i = 0; i < 20; i++)
                {
                    tasks.Add(server.Uri.HttpGetStringAsync("user", (i % 2 == 0) ? "password1" : "password2"));
                }

                var results = await Task.WhenAll(tasks);

                Assert.IsTrue(results.All(r => r == "ok"));
            }
        }


        [TestMethod]
        public async Task HttpGetImageAsync_Success_ReturnsUsableBitmap()
        {
            byte[] png;

            using (var bitmap = new Bitmap(3, 2))
            using (var stream = new MemoryStream())
            {
                bitmap.SetPixel(1, 1, Color.Red);
                bitmap.Save(stream, ImageFormat.Png);
                png = stream.ToArray();
            }

            using (var server = new LoopbackServer(_ => HttpResponse("200 OK", png)))
            using (var ret = await server.Uri.HttpGetImageAsync())
            {
                Assert.AreEqual(3, ret.Width);
                Assert.AreEqual(Color.Red.ToArgb(), ret.GetPixel(1, 1).ToArgb());
            }
        }


        [TestMethod]
        public async Task RandomizedDelayAsync_Canceled_ThrowsOperationCanceledPromptly()
        {
            using (var source = new CancellationTokenSource(100))
            {
                var watch = Stopwatch.StartNew();
                var ex = await ExceptionFrom(() => AsyncUtility.RandomizedDelayAsync(60000, source.Token));

                Assert.IsInstanceOfType(ex, typeof(OperationCanceledException));
                Assert.IsTrue(watch.ElapsedMilliseconds < _maxCancelMilliSeconds, $"Took {watch.ElapsedMilliseconds} ms.");
            }
        }

    }

}
