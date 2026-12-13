// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;


namespace MediaCenter.MCReporting.Tests
{

    /// <summary>
    /// An HTTP handler that answers from a list of routes instead of the network, and records every request.
    /// </summary>
    internal sealed class FakeHttpHandler : HttpMessageHandler
    {

        private readonly List<(Func<Uri, bool> Matches, Func<HttpResponseMessage> Respond)> _routes
            = new List<(Func<Uri, bool>, Func<HttpResponseMessage>)>();


        /// <summary>Gets the requests made, in order, with their headers.</summary>
        public List<HttpRequestMessage> Requests { get; } = new List<HttpRequestMessage>();


        /// <summary>
        /// Answers requests whose path and query contain the text. The first matching route wins.
        /// </summary>
        public FakeHttpHandler On(string pathAndQueryPart, string json, HttpStatusCode status = HttpStatusCode.OK, int? remaining = null)
        {
            _routes.Add((u => Uri.UnescapeDataString(u.PathAndQuery).Contains(pathAndQueryPart), () => Response(status, json, remaining)));

            return this;
        }


        /// <summary>
        /// Answers the next requests matching the text with the given responses in turn, then with the last one.
        /// </summary>
        public FakeHttpHandler OnSequence(string pathAndQueryPart, params Func<HttpResponseMessage>[] responses)
        {
            var count = 0;

            _routes.Add((u => Uri.UnescapeDataString(u.PathAndQuery).Contains(pathAndQueryPart), () => responses[Math.Min(count++, responses.Length - 1)]()));

            return this;
        }


        /// <summary>Creates a response.</summary>
        public static HttpResponseMessage Response(HttpStatusCode status, string json, int? remaining = null)
        {
            var ret = new HttpResponseMessage(status) { Content = new StringContent(json ?? string.Empty, Encoding.UTF8, "application/json") };

            if (remaining.HasValue)
                ret.Headers.TryAddWithoutValidation("X-Discogs-Ratelimit-Remaining", remaining.Value.ToString());

            return ret;
        }


        /// <summary>Gets the decoded path and query of every request.</summary>
        public IReadOnlyList<string> Paths => Requests.Select(r => Uri.UnescapeDataString(r.RequestUri.PathAndQuery)).ToList();


        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);

            var route = _routes.FirstOrDefault(r => r.Matches(request.RequestUri));

            return Task.FromResult(route.Respond is null
                ? Response(HttpStatusCode.NotFound, "{\"message\": \"The requested resource was not found.\"}")
                : route.Respond());
        }

    }

}
