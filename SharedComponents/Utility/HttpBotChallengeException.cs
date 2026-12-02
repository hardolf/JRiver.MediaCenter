// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Net;
using System.Net.Http;


namespace MediaCenter.SharedComponents
{

    /// <summary>
    /// Thrown when a web service answers a request with a bot protection challenge instead of the response,
    /// e.g. an AWS WAF or Cloudflare JavaScript challenge, which an <see cref="HttpClient"/> cannot answer.
    /// </summary>
    /// <remarks>
    /// A challenge often comes with a success status such as 202, so without this exception it would pass as an
    /// empty, valid response.
    /// </remarks>
    public class HttpBotChallengeException : HttpRequestException
    {

        /// <summary>
        /// Gets the name of the bot protection that sent the challenge.
        /// </summary>
        /// <value>
        /// "AWS WAF", "Cloudflare" or "unidentified".
        /// </value>
        public string Protection { get; }

        /// <summary>
        /// Gets the HTTP status code of the challenge response.
        /// </summary>
        public HttpStatusCode StatusCode { get; }


        /// <summary>
        /// Initializes a new instance of the <see cref="HttpBotChallengeException"/> class.
        /// </summary>
        public HttpBotChallengeException()
        {
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="HttpBotChallengeException"/> class.
        /// </summary>
        /// <param name="message">The message.</param>
        public HttpBotChallengeException(string message)
            : base(message)
        {
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="HttpBotChallengeException"/> class.
        /// </summary>
        /// <param name="message">The message.</param>
        /// <param name="innerException">The inner exception.</param>
        public HttpBotChallengeException(string message, Exception innerException)
            : base(message, innerException)
        {
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="HttpBotChallengeException"/> class.
        /// </summary>
        /// <param name="message">The message.</param>
        /// <param name="statusCode">The HTTP status code of the challenge response.</param>
        /// <param name="protection">The name of the bot protection that sent the challenge.</param>
        public HttpBotChallengeException(string message, HttpStatusCode statusCode, string protection)
            : base(message)
        {
            StatusCode = statusCode;
            Protection = protection;
        }

    }

}
