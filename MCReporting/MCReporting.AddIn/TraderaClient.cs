// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

using LiteDB;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// One item sold on Tradera.
    /// </summary>
    internal sealed class TraderaSoldItem
    {

        /// <summary>Gets or sets the item ID.</summary>
        public long ItemId { get; set; }

        /// <summary>Gets or sets the title, as the seller wrote it.</summary>
        public string Title { get; set; }

        /// <summary>Gets or sets the final price, without shipping.</summary>
        public decimal SoldPrice { get; set; }

        /// <summary>Gets or sets the currency code: always <c>SEK</c>.</summary>
        public string Currency { get; set; }

        /// <summary>Gets or sets the condition as the seller stated it: <c>New</c> or <c>Used</c>; empty if not stated.</summary>
        public string Condition { get; set; }

        /// <summary>Gets or sets the address of the item on Tradera.</summary>
        public string Url { get; set; }

    }


    /// <summary>
    /// The Tradera API call MCReporting needs, read-only, with the user's own application ID and key: the items sold.
    /// </summary>
    /// <remarks>
    /// <para>REST API v4. Every call waits for the <see cref="RateLimiter"/> and retries after a server error. HTTP 429 is
    /// retried after a minute, as the limit per minute may be what was hit; if it persists, the day's calls are used, and
    /// <see cref="SiteLimitException"/> is thrown.</para>
    /// <para>The key is sent in a header only, never in a URL, so it cannot end up in an error message.</para>
    /// </remarks>
    internal sealed class TraderaClient : IDisposable
    {

        /// <summary>The API base address.</summary>
        public const string BaseUrl = "https://api.tradera.com/v4/";

        /// <summary>How many times a refused call is tried in all.</summary>
        public const int MaxAttempts = 3;

        /// <summary>The most days of sales one search may cover, Tradera's limit.</summary>
        public const int MaxDays = 120;

        /// <summary>The most pages read for one album: up to 500 sales each.</summary>
        public const int MaxPages = 4;

        /// <summary>The pause after HTTP 429: a whole minute.</summary>
        public static readonly TimeSpan TooManyRequestsPause = TimeSpan.FromMinutes(1);

        /// <summary>The pause after a server error.</summary>
        public static readonly TimeSpan ServerErrorPause = TimeSpan.FromSeconds(10);

        private readonly HttpClient _http;
        private readonly RateLimiter _limiter;
        private readonly int _appId;
        private readonly string _appKey;


        /// <summary>
        /// Initializes a new instance of the <see cref="TraderaClient"/> class.
        /// </summary>
        /// <param name="appId">The application ID.</param>
        /// <param name="appKey">The application key.</param>
        /// <param name="limiter">The rate limiter for Tradera.</param>
        /// <param name="handler">The HTTP handler; <c>null</c> for the default. Tests pass a fake.</param>
        /// <exception cref="ArgumentException">appId is not positive, or appKey is empty.</exception>
        /// <exception cref="ArgumentNullException">limiter</exception>
        public TraderaClient(int appId, string appKey, RateLimiter limiter, HttpMessageHandler handler = null)
        {
            if (appId <= 0) throw new ArgumentException("The Tradera application ID must be positive.", nameof(appId));
            if (string.IsNullOrWhiteSpace(appKey)) throw new ArgumentException("The Tradera application key is empty.", nameof(appKey));

            _appId = appId;
            _appKey = appKey.Trim();
            _limiter = limiter ?? throw new ArgumentNullException(nameof(limiter));
            _http = (handler is null) ? new HttpClient() : new HttpClient(handler);
            _http.BaseAddress = new Uri(BaseUrl);
            _http.Timeout = TimeSpan.FromSeconds(30);
        }


        /// <summary>
        /// Gets the items sold whose titles hold every word of a search, in a category and its subcategories.
        /// </summary>
        /// <param name="query">The words, 3 to 100 characters.</param>
        /// <param name="categoryId">The category.</param>
        /// <param name="soldFromUtc">The start of the sales, UTC; at most <see cref="MaxDays"/> before now, to the second.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The items, oldest sale first; at most <see cref="MaxPages"/> pages.</returns>
        /// <exception cref="InvalidOperationException">Tradera refused the call, or kept failing.</exception>
        /// <exception cref="SiteLimitException">Tradera's calls for the day are used.</exception>
        public async Task<IReadOnlyList<TraderaSoldItem>> GetSoldItemsAsync(string query, int categoryId, DateTime soldFromUtc, CancellationToken cancellationToken)
        {
            var ret = new List<TraderaSoldItem>();
            string cursor = null;

            for (var page = 0; page < MaxPages; page++)
            {
                var url = "pricing/sold-items"
                    + "?query=" + Uri.EscapeDataString(query)
                    + "&categoryId=" + categoryId.ToString(CultureInfo.InvariantCulture)
                    // A time with its offset: a date alone is midnight Swedish time, more than 120 days ago by the hours of today
                    + "&soldFrom=" + Uri.EscapeDataString(soldFromUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'+00:00'", CultureInfo.InvariantCulture))
                    + ((cursor is null) ? string.Empty : "&cursor=" + Uri.EscapeDataString(cursor));
                var doc = await GetAsync(url, cancellationToken).ConfigureAwait(false);

                if ((doc is null) || !doc.IsDocument)
                    break;

                if (doc["items"].IsArray)
                    ret.AddRange(doc["items"].AsArray.Where(i => i.IsDocument).Select(ToItem).Where(i => i.SoldPrice > 0));

                cursor = Text(doc["nextCursor"]);

                if (cursor.Length == 0)
                    break;
            }

            return ret;
        }


        /// <inheritdoc/>
        public void Dispose()
        {
            _http.Dispose();
        }


        private static TraderaSoldItem ToItem(BsonValue item)
        {
            return new TraderaSoldItem
            {
                ItemId = item["itemId"].IsNumber ? item["itemId"].AsInt64 : 0,
                Title = Text(item["title"]),
                SoldPrice = item["soldPrice"].IsNumber ? Convert.ToDecimal(item["soldPrice"].AsDouble, CultureInfo.InvariantCulture) : 0m,
                Currency = (Text(item["currency"]).Length > 0) ? Text(item["currency"]) : "SEK",
                Condition = Text(item["condition"]),
                Url = Text(item["url"]),
            };
        }


        /// <summary>
        /// Gets a resource, waiting for the rate limiter and retrying after HTTP 429 or a server error.
        /// </summary>
        /// <returns>The parsed JSON, or <c>null</c> for HTTP 404.</returns>
        private async Task<BsonValue> GetAsync(string relativeUrl, CancellationToken cancellationToken)
        {
            for (var attempt = 1; ; attempt++)
            {
                await _limiter.WaitAsync(cancellationToken).ConfigureAwait(false);

                using (var request = new HttpRequestMessage(HttpMethod.Get, relativeUrl))
                {
                    request.Headers.TryAddWithoutValidation("User-Agent", DiscogsClient.UserAgent);
                    request.Headers.TryAddWithoutValidation("X-App-Id", _appId.ToString(CultureInfo.InvariantCulture));
                    request.Headers.TryAddWithoutValidation("X-App-Key", _appKey);
                    request.Headers.TryAddWithoutValidation("Accept", "application/json");

                    using (var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false))
                    {
                        var body = (response.Content is null) ? string.Empty : await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        var status = (int)response.StatusCode;

                        if (response.IsSuccessStatusCode)
                            return string.IsNullOrWhiteSpace(body) ? new BsonDocument() : JsonSerializer.Deserialize(body);

                        if (status == 404)
                            return null;

                        var retry = (status == 429) || (status >= 500);

                        if (retry && (attempt < MaxAttempts))
                        {
                            _limiter.BackOff((status == 429) ? TooManyRequestsPause : ServerErrorPause);
                            continue;
                        }

                        if (status == 429)
                            throw new SiteLimitException("Tradera's limit of calls a day is reached; the next Get Prices continues.");

                        throw new InvalidOperationException(Explain(status, body));
                    }
                }
            }
        }


        private static string Explain(int status, string body)
        {
            var message = string.Empty;

            try
            {
                var doc = JsonSerializer.Deserialize(body);

                // Such as {"error":{"code":"PeriodValidationError","message":"..."}}, or a problem's title
                var error = (doc.IsDocument && doc["error"].IsDocument) ? doc["error"] : doc;

                if (error.IsDocument)
                    message = new[] { "message", "detail", "title" }.Select(k => Text(error[k])).FirstOrDefault(t => t.Length > 0) ?? string.Empty;
            }
            catch (LiteException)
            {
                // Not JSON: the status says enough
            }

            var hint = ((status == 401) || (status == 403)) ? " Check [Tradera] AppId and AppKey in MCReporting.ini." : string.Empty;

            // Tradera's message may end without a full stop, such as "Unauthorized"
            message = message.Trim();

            if ((message.Length > 0) && !".!?".Contains(message[message.Length - 1]))
                message += ".";

            return $"Tradera answered HTTP {status}{((message.Length > 0) ? ": " + message : ".")}{hint}";
        }


        private static string Text(BsonValue value)
        {
            return value.IsString ? value.AsString : (value.IsNull ? string.Empty : value.ToString());
        }

    }

}
