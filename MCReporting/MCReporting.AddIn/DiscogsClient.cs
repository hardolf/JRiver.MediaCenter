// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

using LiteDB;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// What a Discogs database search found: a master, or a release that belongs to no master.
    /// </summary>
    internal sealed class DiscogsSearchHit
    {

        /// <summary>Gets or sets the master ID; <c>null</c> for a release without a master.</summary>
        public int? MasterId { get; set; }

        /// <summary>Gets or sets the release ID of a release without a master; <c>null</c> for a master.</summary>
        public int? ReleaseId { get; set; }

        /// <summary>Gets or sets Discogs' title, "Artist - Title".</summary>
        public string Title { get; set; }

    }


    /// <summary>
    /// One version (release) of a Discogs master.
    /// </summary>
    internal sealed class DiscogsVersion
    {

        /// <summary>Gets or sets the release ID.</summary>
        public int Id { get; set; }

        /// <summary>Gets or sets the country, as Discogs names it: <c>Denmark</c>, <c>Europe</c>, <c>UK</c>.</summary>
        public string Country { get; set; }

        /// <summary>Gets or sets the release year or date as Discogs gives it; may be empty.</summary>
        public string Released { get; set; }

        /// <summary>Gets the release year; <c>null</c> if unknown.</summary>
        public int? Year => YearRange.ReleaseYear(Released);

        /// <summary>Gets or sets Discogs' format descriptions, such as <c>LP</c>, <c>Album</c>, <c>Stereo</c>.</summary>
        public IReadOnlyList<string> Descriptions { get; set; } = Array.Empty<string>();

        /// <summary>Gets or sets how many Discogs users have the release in their collection.</summary>
        public long Owners { get; set; }

        /// <summary>Gets or sets how many Discogs users have the release in their wantlist.</summary>
        public long Wanted { get; set; }

        /// <summary>
        /// Gets whether the release is a collectors' item: more Discogs users want it than own it.
        /// </summary>
        public bool IsCollectorsItem => Wanted > Owners;

    }


    /// <summary>
    /// One price suggestion.
    /// </summary>
    internal sealed class DiscogsPrice
    {

        /// <summary>Gets or sets the value.</summary>
        public decimal Value { get; set; }

        /// <summary>Gets or sets the currency code: the user's selling currency.</summary>
        public string Currency { get; set; }

    }


    /// <summary>
    /// The few Discogs API calls MCReporting needs, read-only, with the user's personal access token.
    /// </summary>
    /// <remarks>
    /// <para>Every call waits for the <see cref="RateLimiter"/>, reports the <c>X-Discogs-Ratelimit-Remaining</c>
    /// header back to it, and retries after HTTP 429 or a server error.</para>
    /// <para>The token is sent in the <c>Authorization</c> header only, never in a URL, so it cannot end up in an
    /// error message.</para>
    /// </remarks>
    internal sealed class DiscogsClient : IDisposable
    {

        /// <summary>The API base address.</summary>
        public const string BaseUrl = "https://api.discogs.com/";

        /// <summary>How many times a refused call is tried in all.</summary>
        public const int MaxAttempts = 3;

        /// <summary>The pause after HTTP 429: a whole rate-limit window.</summary>
        public static readonly TimeSpan TooManyRequestsPause = TimeSpan.FromMinutes(1);

        /// <summary>The pause after a server error.</summary>
        public static readonly TimeSpan ServerErrorPause = TimeSpan.FromSeconds(10);

        /// <summary>The most versions read per country: one page, Discogs' largest.</summary>
        public const int MaxVersions = 100;

        private const string _remainingHeader = "X-Discogs-Ratelimit-Remaining";

        private static readonly HashSet<string> _oddDescriptions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Promo", "Unofficial Release", "Test Pressing" };

        private static readonly Regex _artistNumber = new Regex(@"\s*\(\d+\)\s*$", RegexOptions.CultureInvariant);

        private readonly HttpClient _http;
        private readonly RateLimiter _limiter;
        private readonly string _token;


        /// <summary>
        /// Initializes a new instance of the <see cref="DiscogsClient"/> class.
        /// </summary>
        /// <param name="token">The personal access token.</param>
        /// <param name="limiter">The rate limiter for Discogs.</param>
        /// <param name="handler">The HTTP handler; <c>null</c> for the default. Tests pass a fake.</param>
        /// <exception cref="ArgumentException">token is empty.</exception>
        /// <exception cref="ArgumentNullException">limiter</exception>
        public DiscogsClient(string token, RateLimiter limiter, HttpMessageHandler handler = null)
        {
            if (string.IsNullOrWhiteSpace(token)) throw new ArgumentException("The Discogs token is empty.", nameof(token));

            _token = token.Trim();
            _limiter = limiter ?? throw new ArgumentNullException(nameof(limiter));
            _http = (handler is null) ? new HttpClient() : new HttpClient(handler);
            _http.BaseAddress = new Uri(BaseUrl);
            _http.Timeout = TimeSpan.FromSeconds(30);
        }


        /// <summary>
        /// Gets the User-Agent sent with every call. Discogs requires one that identifies the application.
        /// </summary>
        public static string UserAgent { get; } = "MCReporting/"
            + typeof(DiscogsClient).Assembly.GetName().Version.ToString(3)
            + " +https://github.com/hardolf/JRiver.MediaCenter-MCReporting";


        /// <summary>
        /// Searches for an album: first as a master, then as a release without a master.
        /// </summary>
        /// <param name="artist">The artist, as Discogs names it (<c>Various</c> for compilations).</param>
        /// <param name="title">The album title.</param>
        /// <param name="format">The Discogs format, such as <c>Vinyl</c>; <c>null</c> or empty for any.</param>
        /// <param name="kind">The format description preferred, such as <c>LP</c>; <c>null</c> or empty for any.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The best hit, see <see cref="BestHit"/>, or <c>null</c> if there is none.</returns>
        public async Task<DiscogsSearchHit> SearchAsync(string artist, string title, string format, string kind, CancellationToken cancellationToken)
        {
            var master = await SearchFirstAsync("master", artist, title, format, kind, cancellationToken).ConfigureAwait(false);

            if (master != null)
                return new DiscogsSearchHit { MasterId = Int(master["id"]), Title = Text(master["title"]) };

            var release = await SearchFirstAsync("release", artist, title, format, kind, cancellationToken).ConfigureAwait(false);

            if (release is null)
                return null;

            // A release found this way may still belong to a master the master search missed
            var masterId = Int(release["master_id"]);

            return (masterId > 0)
                ? new DiscogsSearchHit { MasterId = masterId, Title = Text(release["title"]) }
                : new DiscogsSearchHit { ReleaseId = Int(release["id"]), Title = Text(release["title"]) };
        }


        /// <summary>
        /// Gets the versions of a master from one country, in one call: up to <see cref="MaxVersions"/>, the most
        /// owned first.
        /// </summary>
        /// <param name="masterId">The master ID.</param>
        /// <param name="format">The Discogs format; <c>null</c> or empty for any.</param>
        /// <param name="country">The country, as Discogs names it.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The versions; empty if there are none, or the master does not exist.</returns>
        public async Task<IReadOnlyList<DiscogsVersion>> GetVersionsAsync(int masterId, string format, string country, CancellationToken cancellationToken)
        {
            var query = Query(
                ("format", format),
                ("country", country),
                ("per_page", MaxVersions.ToString(CultureInfo.InvariantCulture)));
            var doc = await GetAsync($"masters/{masterId.ToString(CultureInfo.InvariantCulture)}/versions{query}", cancellationToken).ConfigureAwait(false);

            if ((doc is null) || !doc.IsDocument || !doc["versions"].IsArray)
                return Array.Empty<DiscogsVersion>();

            return doc["versions"].AsArray
                .Where(v => v.IsDocument)
                .Select(v => new DiscogsVersion
                {
                    Id = Int(v["id"]),
                    Country = Text(v["country"]),
                    Released = Text(v["released"]),
                    Descriptions = Text(v["format"]).Split(',').Select(d => d.Trim()).Where(d => d.Length > 0).ToList(),
                    Owners = Number(v["stats"], "community", "in_collection"),
                    Wanted = Number(v["stats"], "community", "in_wantlist"),
                })
                .Where(v => v.Id > 0)
                .OrderByDescending(v => v.Owners)
                .ToList();
        }


        /// <summary>
        /// Gets the price suggestions of a release, one per condition. Requires the user's seller settings to be
        /// filled in; the prices are in the user's selling currency.
        /// </summary>
        /// <param name="releaseId">The release ID.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The suggestions by Discogs' condition name; empty if Discogs has none.</returns>
        public async Task<IReadOnlyDictionary<string, DiscogsPrice>> GetPriceSuggestionsAsync(int releaseId, CancellationToken cancellationToken)
        {
            var doc = await GetAsync($"marketplace/price_suggestions/{releaseId.ToString(CultureInfo.InvariantCulture)}", cancellationToken).ConfigureAwait(false);
            var ret = new Dictionary<string, DiscogsPrice>(StringComparer.OrdinalIgnoreCase);

            if ((doc is null) || !doc.IsDocument)
                return ret;

            foreach (var item in doc.AsDocument)
            {
                if (!item.Value.IsDocument || !item.Value["value"].IsNumber)
                    continue;

                ret[item.Key] = new DiscogsPrice
                {
                    Value = Convert.ToDecimal(item.Value["value"].AsDouble, CultureInfo.InvariantCulture),
                    Currency = Text(item.Value["currency"]),
                };
            }

            return ret;
        }


        /// <inheritdoc/>
        public void Dispose()
        {
            _http.Dispose();
        }


        private async Task<BsonValue> SearchFirstAsync(string type, string artist, string title, string format, string kind, CancellationToken cancellationToken)
        {
            var query = Query(
                ("type", type),
                ("artist", artist),
                ("release_title", title),
                ("format", format),
                ("per_page", "10"));
            var doc = await GetAsync("database/search" + query, cancellationToken).ConfigureAwait(false);

            if ((doc is null) || !doc.IsDocument || !doc["results"].IsArray)
                return null;

            return BestHit(doc["results"].AsArray.Where(r => r.IsDocument && (Int(r["id"]) > 0)).ToList(), artist, title, kind);
        }


        /// <summary>
        /// Picks the best search hit. Discogs ranks by relevance, which can put a promo EP named "Dark Side Of The Moon"
        /// before the album "The Dark Side Of The Moon"; so a hit whose artist and title both match comes first, then
        /// one whose title matches. Among equals, one of the kind wanted (an LP, not a 7") comes first, then one that
        /// is no promo or unofficial release, then the one most Discogs users own.
        /// </summary>
        /// <param name="hits">The search results.</param>
        /// <param name="artist">The artist searched for.</param>
        /// <param name="title">The title searched for.</param>
        /// <param name="kind">The format description preferred, such as <c>LP</c>; <c>null</c> or empty for any.</param>
        /// <returns>The best hit, or <c>null</c> if there are none.</returns>
        internal static BsonValue BestHit(IReadOnlyList<BsonValue> hits, string artist, string title, string kind = null)
        {
            var wanted = string.IsNullOrWhiteSpace(kind) ? null : new DiscogsFormat("Any", kind);

            var wantedArtist = Normalize(artist);
            var wantedTitle = Normalize(title);

            int Score(BsonValue hit)
            {
                // Discogs' title is "Artist - Title"; the artist may carry a number such as "(2)" to tell namesakes apart
                var text = Text(hit["title"]);
                var pos = text.IndexOf(" - ", StringComparison.Ordinal);
                var hitArtist = (pos < 0) ? string.Empty : Normalize(_artistNumber.Replace(text.Substring(0, pos), string.Empty));
                var hitTitle = Normalize((pos < 0) ? text : text.Substring(pos + 3));

                return ((hitTitle == wantedTitle) ? 2 : 0) + (((hitTitle == wantedTitle) && (hitArtist == wantedArtist)) ? 1 : 0);
            }

            IReadOnlyList<string> Formats(BsonValue hit) => hit["format"].IsArray ? hit["format"].AsArray.Select(Text).ToList() : (IReadOnlyList<string>)Array.Empty<string>();

            bool IsKind(BsonValue hit) => (wanted is null) || wanted.HasKind(Formats(hit));

            bool IsOdd(BsonValue hit) => Formats(hit).Any(f => _oddDescriptions.Contains(f));

            return hits
                .Select((h, i) => (Hit: h, Index: i))
                .OrderByDescending(h => Score(h.Hit))
                .ThenByDescending(h => IsKind(h.Hit))
                .ThenBy(h => IsOdd(h.Hit))
                .ThenByDescending(h => Number(h.Hit, "community", "have"))
                .ThenBy(h => h.Index)
                .Select(h => h.Hit)
                .FirstOrDefault();
        }


        /// <summary>
        /// Normalizes a name for comparison: lower case, letters and digits only, single spaces, no leading "the".
        /// </summary>
        internal static string Normalize(string name)
        {
            var chars = (name ?? string.Empty).ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray();
            var ret = string.Join(" ", new string(chars).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));

            return ret.StartsWith("the ", StringComparison.Ordinal) ? ret.Substring(4) : ret;
        }


        /// <summary>
        /// Gets a resource, waiting for the rate limiter and retrying after HTTP 429 or a server error.
        /// </summary>
        /// <returns>The parsed JSON, or <c>null</c> for HTTP 404.</returns>
        /// <exception cref="InvalidOperationException">Discogs refused the call, or kept failing.</exception>
        private async Task<BsonValue> GetAsync(string relativeUrl, CancellationToken cancellationToken)
        {
            for (var attempt = 1; ; attempt++)
            {
                await _limiter.WaitAsync(cancellationToken).ConfigureAwait(false);

                using (var request = new HttpRequestMessage(HttpMethod.Get, relativeUrl))
                {
                    request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
                    request.Headers.TryAddWithoutValidation("Authorization", "Discogs token=" + _token);
                    request.Headers.TryAddWithoutValidation("Accept", "application/json");

                    using (var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false))
                    {
                        _limiter.Report(Remaining(response));

                        var body = (response.Content is null) ? string.Empty : await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        var status = (int)response.StatusCode;

                        if (response.IsSuccessStatusCode)
                            return string.IsNullOrWhiteSpace(body) ? new BsonDocument() : JsonSerializer.Deserialize(body);

                        if (response.StatusCode == HttpStatusCode.NotFound)
                            return null;

                        var retry = (status == 429) || (status >= 500);

                        if (retry && (attempt < MaxAttempts))
                        {
                            _limiter.BackOff((status == 429) ? TooManyRequestsPause : ServerErrorPause);
                            continue;
                        }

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

                if (doc.IsDocument)
                    message = Text(doc["message"]);
            }
            catch (LiteException)
            {
                // Not JSON: the status says enough
            }

            var hint = (status == 401) ? " Check [Discogs] Token in MCReporting.ini."
                : (status == 403) ? " Price suggestions need your Discogs seller settings filled in."
                : string.Empty;

            return $"Discogs answered HTTP {status}{((message.Length > 0) ? ": " + message : ".")}{hint}";
        }


        private static int? Remaining(HttpResponseMessage response)
        {
            if (response.Headers.TryGetValues(_remainingHeader, out var values)
                && int.TryParse(values.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var remaining))
                return remaining;

            return null;
        }


        private static string Query(params (string Key, string Value)[] parameters)
        {
            var parts = parameters
                .Where(p => !string.IsNullOrWhiteSpace(p.Value))
                .Select(p => p.Key + "=" + Uri.EscapeDataString(p.Value.Trim()))
                .ToList();

            return (parts.Count == 0) ? string.Empty : "?" + string.Join("&", parts);
        }


        private static long Number(BsonValue value, string document, string key)
        {
            var inner = (value != null) && value.IsDocument ? value[document] : BsonValue.Null;

            return inner.IsDocument && inner[key].IsNumber ? inner[key].AsInt64 : 0;
        }


        private static int Int(BsonValue value)
        {
            return value.IsNumber ? Convert.ToInt32(value.AsInt64) : 0;
        }


        private static string Text(BsonValue value)
        {
            return value.IsString ? value.AsString : (value.IsNull ? string.Empty : value.ToString());
        }

    }

}
