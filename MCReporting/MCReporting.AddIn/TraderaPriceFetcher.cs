// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// Prices one album on Tradera, from what it sold for in the last 120 days: the low, median and high price.
    /// </summary>
    /// <remarks>
    /// <para>Tradera's search of sold items takes every word of the artist and the title, in the media's category and
    /// its subcategories, which are by genre. A compilation is searched for by its title alone.</para>
    /// <para>Used items are priced, as an owner's copy is; new ones only when nothing else sold. Low and high are the
    /// quartiles, so a sealed first pressing or a bundle does not stretch the span; with fewer than four sales they are
    /// the lowest and the highest price.</para>
    /// <para>Each run searches again, one call per album, so a sale Tradera has dropped, such as a cancelled one, drops
    /// out here too. Tradera's terms let the prices be stored and shown as long as they come from its API and say so;
    /// the single sales are not shown, and so need no links of their own.</para>
    /// </remarks>
    internal sealed class TraderaPriceFetcher : IAlbumPricer
    {

        /// <summary>The site name, as shown on the sheets.</summary>
        public const string Site = "Tradera";

        /// <summary>The site's address.</summary>
        public const string SiteUrl = "https://www.tradera.com";

        /// <summary>The days of sales searched: Tradera's most.</summary>
        public const int Days = TraderaClient.MaxDays;

        /// <summary>The ID of the low price among the quotes; <see cref="MedianId"/> and <see cref="HighId"/> follow it.</summary>
        public const int LowId = 1;

        /// <summary>The ID of the median price among the quotes.</summary>
        public const int MedianId = 2;

        /// <summary>The ID of the high price among the quotes.</summary>
        public const int HighId = 3;

        /// <summary>The labels of the low, median and high price, in that order.</summary>
        public static readonly IReadOnlyList<string> Labels = new[] { "low", "median", "high" };

        /// <summary>The shortest and longest search Tradera takes.</summary>
        private const int _minQuery = 3, _maxQuery = 100;

        /// <summary>Media Center's title for an album it could not identify.</summary>
        private const string _unknownAlbum = "Unknown Album";

        /// <summary>A part in brackets, such as <c>(Remastered)</c> or <c>[Deluxe Edition]</c>, which sellers seldom write.</summary>
        private static readonly Regex _brackets = new Regex(@"\([^)]*\)|\[[^\]]*\]", RegexOptions.CultureInvariant);

        private readonly TraderaClient _client;
        private readonly ReportSettings _settings;
        private readonly bool _useMedia;
        private readonly Func<DateTime> _utcNow;


        /// <summary>
        /// Initializes a new instance of the <see cref="TraderaPriceFetcher"/> class.
        /// </summary>
        /// <param name="client">The Tradera client.</param>
        /// <param name="settings">The settings.</param>
        /// <param name="useMedia">Whether the albums have a Media column, which then decides the category.</param>
        /// <param name="utcNow">The clock; <c>null</c> for <see cref="DateTime.UtcNow"/>.</param>
        /// <exception cref="ArgumentNullException">client or settings</exception>
        public TraderaPriceFetcher(TraderaClient client, ReportSettings settings, bool useMedia, Func<DateTime> utcNow = null)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _useMedia = useMedia;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }


        /// <inheritdoc/>
        string IAlbumPricer.Site => Site;


        /// <summary>
        /// Prices one album.
        /// </summary>
        /// <param name="album">The album.</param>
        /// <param name="known">Not used: every run searches again.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The match and the low, median and high price; the match's <see cref="PriceMatch.Issue"/> says why there are none.</returns>
        /// <exception cref="ArgumentNullException">album</exception>
        /// <exception cref="InvalidOperationException">Tradera refused a call.</exception>
        /// <exception cref="SiteLimitException">Tradera's calls for the day are used.</exception>
        public async Task<AlbumPriceResult> FetchAsync(AlbumRow album, PriceMatch known, CancellationToken cancellationToken)
        {
            if (album is null) throw new ArgumentNullException(nameof(album));

            var now = _utcNow();
            var match = new PriceMatch
            {
                Id = PriceMatch.CreateId(Site, album.PriceKey),
                Site = Site,
                AlbumKey = album.PriceKey,
                CheckedUtc = now,
                Note = string.Empty,
                Url = string.Empty,
            };
            var result = new AlbumPriceResult { Match = match };

            if ((album.Artist == AlbumBuilder.None) || (album.Album == AlbumBuilder.None))
                return WithIssue(result, "artist or album missing");

            var categoryId = ReportSettings.TraderaMusicCategory;

            if (_useMedia)
            {
                if (album.Media.Contains(" + "))
                    return WithIssue(result, "more than one media");

                if (!_settings.TraderaCategories.TryGetValue(album.Media, out categoryId))
                    return WithIssue(result, $"{PriceMatch.NotPricedPrefix}media \"{album.Media}\" has no Tradera category");
            }

            var title = AlbumNames.LookupTitle(album.Album);

            if (title.Equals(_unknownAlbum, StringComparison.OrdinalIgnoreCase))
                return WithIssue(result, "album title unknown");

            var isCompilation = AlbumNames.IsCompilation(album.Artist);
            var query = Query(isCompilation ? null : album.Artist, title);

            match.Format = categoryId.ToString(CultureInfo.InvariantCulture);
            match.Selection = query;

            if (query.Length < _minQuery)
                return WithIssue(result, "title too short to search for");

            match.Url = SearchUrl(query);

            if (isCompilation)
                match.Note = "compilation, matched on title";

            // A few minutes inside Tradera's limit, for the clocks and the time the call takes
            var soldFromUtc = now.AddDays(-Days).AddMinutes(5);
            var sold = await _client.GetSoldItemsAsync(query, categoryId, soldFromUtc, cancellationToken).ConfigureAwait(false);

            // Sellers seldom write all of a long title: once more with fewer words, which may find another album, so noted
            var shorter = ((sold.Count == 0) && _settings.TraderaSearchFewerWords) ? ShortQuery(isCompilation ? null : album.Artist, title) : string.Empty;

            if ((shorter.Length >= _minQuery) && (shorter != query))
            {
                sold = await _client.GetSoldItemsAsync(shorter, categoryId, soldFromUtc, cancellationToken).ConfigureAwait(false);

                // So many sales are the artist's albums at large, such as "Greatest Hits", not this one
                if (sold.Count > ShortQueryMaxSold)
                    sold = Array.Empty<TraderaSoldItem>();

                if (sold.Count > 0)
                {
                    match.Selection = shorter;
                    match.Url = SearchUrl(shorter);
                    match.Note = string.Join("; ", new[] { match.Note, FewerWords }.Where(n => n.Length > 0));
                }
            }

            var used = sold.Where(s => !string.Equals(s.Condition, "New", StringComparison.OrdinalIgnoreCase)).ToList();
            var priced = (used.Count > 0) ? used : sold.ToList();

            match.SoldCount = priced.Count;

            if (priced.Count == 0)
            {
                match.Issue = "no match";
                match.ReleaseIds = new List<int>();
                match.ReleaseLabels = new List<string>();

                return result;
            }

            if (used.Count == 0)
                match.Note = string.Join("; ", new[] { match.Note, "new items only" }.Where(n => n.Length > 0));

            var (low, median, high) = Spread(priced.Select(s => s.SoldPrice).ToList());
            var currency = priced[0].Currency;

            match.Issue = string.Empty;
            match.ReleaseIds = new List<int> { LowId, MedianId, HighId };
            match.ReleaseLabels = Labels.ToList();
            result.Quotes = new[] { (LowId, low), (MedianId, median), (HighId, high) }
                .Select(p => new PriceQuote
                {
                    Site = Site,
                    AlbumKey = match.AlbumKey,
                    ReleaseId = p.Item1,
                    Condition = (used.Count > 0) ? "Used" : "New",
                    Value = Math.Round(p.Item2, 2),
                    Currency = currency,
                    FetchedUtc = now,
                })
                .ToList();

            return result;
        }


        /// <summary>
        /// Gets the search for an album: the words of the artist and the title, without a leading <c>The</c> of the artist,
        /// the parts in brackets, and signs; at most 100 characters, cut between words.
        /// </summary>
        /// <param name="artist">The artist; <c>null</c> for a compilation, searched for by its title alone.</param>
        /// <param name="title">The album title, as <see cref="AlbumNames.LookupTitle"/> gives it.</param>
        /// <returns>The words, separated by spaces; may be shorter than Tradera's least.</returns>
        internal static string Query(string artist, string title)
        {
            // Tradera wants every word in the item's title, and sellers write "&" for "and", or leave small words out
            var all = Words(StripThe(artist)).Concat(Words(title)).ToList();
            var words = all.Where(w => !_smallWords.Contains(w)).ToList();

            if (words.Count == 0)
                words = all;
            var ret = new StringBuilder();

            foreach (var word in words)
            {
                if (ret.Length + ((ret.Length > 0) ? 1 : 0) + word.Length > _maxQuery)
                    break;

                if (ret.Length > 0)
                    ret.Append(' ');

                ret.Append(word);
            }

            return ret.ToString();
        }


        /// <summary>
        /// Gets the second search for an album the first did not find, if that had more than
        /// <see cref="ShortQueryAfter"/> words: the artist and the first <see cref="ShortTitleWords"/> words of the title
        /// that are neither small words nor numbers.
        /// </summary>
        /// <param name="artist">The artist; <c>null</c> for a compilation.</param>
        /// <param name="title">The album title, as <see cref="AlbumNames.LookupTitle"/> gives it.</param>
        /// <returns>The words; empty if there is no shorter search to make.</returns>
        internal static string ShortQuery(string artist, string title)
        {
            if (Query(artist, title).Split(' ').Length <= ShortQueryAfter)
                return string.Empty;

            var titleWords = Words(title)
                .Where(w => !_smallWords.Contains(w) && !w.All(char.IsDigit))
                .Take(ShortTitleWords)
                .ToList();

            return (titleWords.Count == 0) ? string.Empty : Query(artist, string.Join(" ", titleWords));
        }


        /// <summary>The note on an album found by <see cref="ShortQuery"/>, which may be another album.</summary>
        public const string FewerWords = "matched on fewer words";

        /// <summary>The words a search may have before an album it does not find is searched for again, with fewer.</summary>
        public const int ShortQueryAfter = 3;

        /// <summary>The words of the title in the second search.</summary>
        public const int ShortTitleWords = 2;

        /// <summary>The most sales the second search may find; more are taken as other albums, and the album as not found.
        /// The first live run found 1-27 sales for the albums it hit, and 75 and 431 for those it most likely did not.</summary>
        public const int ShortQueryMaxSold = 50;

        /// <summary>Words left out of every search: articles, prepositions and conjunctions in English and the Nordic
        /// and other common languages of album titles, and the n of Rock 'n' Roll.</summary>
        private static readonly HashSet<string> _smallWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "a", "an", "the", "of", "and", "in", "on", "at", "to", "for", "with", "from", "by", "is", "my", "your",
            "och", "og", "i", "på", "pa", "en", "ett", "et", "af", "av", "til", "till", "med", "fra", "från",
            "der", "die", "das", "und", "le", "la", "les", "de", "du", "des", "el", "los", "il", "n",
        };


        private static readonly Regex _possessive = new Regex(@"(?<=\w)['\u2019`\u00B4]s\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);


        private static string StripThe(string artist)
        {
            var text = (artist ?? string.Empty).Trim();

            return text.StartsWith("The ", StringComparison.OrdinalIgnoreCase) ? text.Substring(4) : text;
        }


        private static IEnumerable<string> Words(string text)
        {
            // Pepper's is Pepper, not Pepper and a word s, which no item's title has
            var plain = new string(_possessive.Replace(_brackets.Replace(text ?? string.Empty, " "), string.Empty)
                .Select(c => char.IsLetterOrDigit(c) ? c : ' ')
                .ToArray());

            return plain.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        }


        /// <summary>
        /// Gets the low, median and high price: the quartiles from four prices on, else the lowest and the highest.
        /// </summary>
        /// <param name="prices">The prices; at least one.</param>
        internal static (decimal Low, decimal Median, decimal High) Spread(IReadOnlyList<decimal> prices)
        {
            var sorted = prices.OrderBy(p => p).ToList();

            if (sorted.Count < 4)
                return (sorted[0], Quantile(sorted, 0.5m), sorted[sorted.Count - 1]);

            return (Quantile(sorted, 0.25m), Quantile(sorted, 0.5m), Quantile(sorted, 0.75m));
        }


        /// <summary>Gets a quantile of sorted prices, interpolated between the two nearest.</summary>
        private static decimal Quantile(IReadOnlyList<decimal> sorted, decimal q)
        {
            var pos = (sorted.Count - 1) * q;
            var below = (int)Math.Floor(pos);
            var above = Math.Min(below + 1, sorted.Count - 1);

            return sorted[below] + (sorted[above] - sorted[below]) * (pos - below);
        }


        /// <summary>
        /// Gets the address of a search on tradera.com, opened from a price cell.
        /// </summary>
        internal static string SearchUrl(string query) => SiteUrl + "/search?q=" + Uri.EscapeDataString(query);


        private static AlbumPriceResult WithIssue(AlbumPriceResult result, string issue)
        {
            result.Match.Issue = issue;
            result.Match.ReleaseIds = new List<int>();
            result.Match.ReleaseLabels = new List<string>();

            return result;
        }

    }

}
