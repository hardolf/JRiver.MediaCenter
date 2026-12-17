// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Net;
using System.Net.Http;


namespace MediaCenter.SharedComponents
{

    /// <summary>
    /// The exception that is thrown when a service answers with an HTTP status code that is not a success.
    /// </summary>
    /// <remarks>
    /// An <see cref="HttpRequestException"/> has no status code in .NET Framework.
    /// </remarks>
    [Serializable]
    public class HttpStatusException : HttpRequestException
    {

        /// <summary>
        /// The HTTP status code 429, which <see cref="HttpStatusCode"/> does not have in .NET Framework.
        /// </summary>
        public const HttpStatusCode TooManyRequests = (HttpStatusCode)429;


        /// <summary>
        /// Gets a value indicating whether the service asks the client to wait and then try again.
        /// </summary>
        /// <value>
        ///   <c>true</c> for status 429, and for status 503 with a Retry-After header; otherwise, <c>false</c>.
        /// </value>
        public bool IsRetryRequested => (StatusCode == TooManyRequests)
            || ((StatusCode == HttpStatusCode.ServiceUnavailable) && RetryAfter.HasValue);

        /// <summary>
        /// Gets the time to wait before the next request.
        /// </summary>
        /// <value>
        /// The time from the Retry-After header; <c>null</c> if the response had none.
        /// </value>
        public TimeSpan? RetryAfter { get; }

        /// <summary>
        /// Gets the HTTP status code of the response.
        /// </summary>
        public HttpStatusCode StatusCode { get; }


        /// <summary>
        /// Initializes a new instance of the <see cref="HttpStatusException"/> class.
        /// </summary>
        public HttpStatusException()
        {
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="HttpStatusException"/> class.
        /// </summary>
        /// <param name="message">The message.</param>
        public HttpStatusException(string message)
            : base(message)
        {
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="HttpStatusException"/> class.
        /// </summary>
        /// <param name="message">The message.</param>
        /// <param name="innerException">The inner exception.</param>
        public HttpStatusException(string message, Exception innerException)
            : base(message, innerException)
        {
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="HttpStatusException"/> class.
        /// </summary>
        /// <param name="message">The message.</param>
        /// <param name="statusCode">The HTTP status code of the response.</param>
        /// <param name="retryAfter">The time from the Retry-After header, or <c>null</c>.</param>
        /// <param name="innerException">The inner exception.</param>
        public HttpStatusException(string message, HttpStatusCode statusCode, TimeSpan? retryAfter = null, Exception innerException = null)
            : base(message, innerException)
        {
            StatusCode = statusCode;
            RetryAfter = retryAfter;
        }

    }

}
