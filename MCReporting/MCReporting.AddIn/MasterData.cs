// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// The tables of the <c>Master Data</c> sheet, as rows without headings. Values are text or numbers (double), as
    /// Excel takes them.
    /// </summary>
    internal static class MasterData
    {

        /// <summary>The notice Discogs' API terms ask for.</summary>
        public const string DiscogsNotice = "This application uses Discogs' API but is not affiliated with, sponsored or endorsed by Discogs. 'Discogs' is a trademark of Zink Media, LLC.";

        /// <summary>That the amounts are no valuation.</summary>
        public const string ValueNotice = "The prices and the collection value are Discogs' price suggestions for the condition below and what copies sold for on Tradera, not a valuation.";

        /// <summary>The notice Tradera's API licence asks for when its prices are shown.</summary>
        public const string TraderaNotice = "The Tradera prices come from Tradera's API: what items sold for on tradera.com in the last 120 days.";

        /// <summary>The site addresses, by site.</summary>
        public static readonly IReadOnlyDictionary<string, string> SiteUrls = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DiscogsPriceFetcher.Site] = "https://www.discogs.com",
            [TraderaPriceFetcher.Site] = TraderaPriceFetcher.SiteUrl,
        };


        /// <summary>
        /// Gets the price settings in effect, as <c>[Section] Key</c> and value; defaults included.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="home">The home currency in effect; <c>null</c> to show the one of the settings.</param>
        public static List<object[]> Settings(ReportSettings settings, HomeCurrency home = null)
        {
            var ret = new List<object[]>
            {
                Row("[Discogs] CallsPerMinute", settings.DiscogsCallsPerMinute),
                Row("[Discogs] Formats", string.Join(", ", settings.DiscogsFormats
                    .OrderBy(f => f.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(f => f.Key + ":" + f.Value))),
            };

            foreach (var format in settings.DiscogsFormatNames)
            {
                var suffix = (format.Length == 0) ? string.Empty : "." + format;

                var countries = settings.GetReleaseCountries(format);

                ret.Add(Row("[Discogs] Releases" + suffix, (countries.Count == 0) ? "any country" : string.Join(", ", countries)));
                ret.Add(Row("[Discogs] Years" + suffix, settings.GetReleaseYears(format)?.ToString() ?? "any year"));
            }

            ret.Add(Row("[Discogs] SkipCollectorsItems", settings.DiscogsSkipCollectorsItems ? "Yes" : "No"));
            ret.Add(Row("[Discogs] SkipKinds", (settings.DiscogsSkipKinds.Count == 0) ? "-" : string.Join(", ", settings.DiscogsSkipKinds)));
            ret.Add(Row("[Discogs] MaxReleases", settings.DiscogsMaxReleases));
            ret.Add(Row("[Discogs] Masters", PinnedText(settings.DiscogsMasters.Values.ToList())));
            ret.Add(Row("[Tradera] CallsPerMinute", settings.TraderaCallsPerMinute));
            ret.Add(Row("[Tradera] SearchFewerWords", settings.TraderaSearchFewerWords ? "1 (on)" : "0 (off)"));
            ret.Add(Row("[Tradera] Categories", string.Join(", ", settings.TraderaCategories
                .OrderBy(c => c.Key, StringComparer.OrdinalIgnoreCase)
                .Select(c => c.Key + ":" + c.Value.ToString(CultureInfo.InvariantCulture)))));
            ret.Add(Row("[Prices] Condition", settings.PriceCondition.Code));
            ret.Add(Row("[Prices] HomeCurrency", HomeCurrencyText(settings, home)));
            ret.Add(Row("[Prices] PriceMaxAgeHours", settings.PriceMaxAgeHours.HasValue ? (object)settings.PriceMaxAgeHours.Value : "prices kept"));

            return ret;
        }


        /// <summary>
        /// Gets the home currency and where it comes from, such as <c>DKK (Windows region)</c>, or why another is used,
        /// such as <c>EUR *: ARS (the currency of your Windows region) has no exchange rate ...</c>.
        /// </summary>
        private static string HomeCurrencyText(ReportSettings settings, HomeCurrency home)
        {
            if ((home != null) && (home.Note.Length > 0))
                return home.Heading + ": " + home.Note;

            return $"{settings.HomeCurrency} ({settings.HomeCurrencyOrigin})";
        }


        /// <summary>Gets how many albums are pinned, and excluded if any, such as <c>9 pinned, 1 excluded</c>.</summary>
        private static string PinnedText(IReadOnlyCollection<int> masters)
        {
            var excluded = masters.Count(m => m == ReportSettings.ExcludedMaster);
            var pinned = masters.Count - excluded;
            var ret = (pinned == 0) ? "none pinned" : pinned.ToString(CultureInfo.CurrentCulture) + " pinned";

            return (excluded == 0) ? ret : ret + ", " + excluded.ToString(CultureInfo.CurrentCulture) + " excluded";
        }


        /// <summary>
        /// Gets the currencies the prices are in: code, name, units of the home currency per unit, rate date and source.
        /// </summary>
        /// <param name="albums">The albums.</param>
        /// <param name="home">The home currency, with the exchange rates.</param>
        public static List<object[]> Currencies(IEnumerable<AlbumPrices> albums, HomeCurrency home)
        {
            return albums
                .SelectMany(a => a.Sites)
                .SelectMany(s => s.Quotes)
                .Select(q => (q.Currency ?? string.Empty).ToUpperInvariant())
                .Where(c => c.Length > 0)
                .Distinct()
                .OrderBy(c => c, StringComparer.Ordinal)
                .Select(c => home.Rates.TryGetValue(c, out var rate) && home.PerUnit(c).HasValue
                    ? Row(c, rate.Name, (double)Math.Round(home.PerUnit(c).Value, 6, MidpointRounding.AwayFromZero), DateText(rate.RateDate), rate.Source ?? EcbRates.Source)
                    : Row(c, CurrencyNames.Name(c), string.Empty, "no rate yet", EcbRates.Source))
                .ToList();
        }


        /// <summary>
        /// Gets the price sources: site, address, currency, condition, calls per minute, releases per album, albums
        /// priced, albums not found, and the last fetch, or <c>not set up</c>.
        /// </summary>
        /// <param name="albums">The albums.</param>
        /// <param name="settings">The settings.</param>
        /// <param name="sites">The sites shown; <c>null</c> for those with prices, see <see cref="PriceReport.Shown"/>.</param>
        public static List<object[]> Sources(IReadOnlyCollection<AlbumPrices> albums, ReportSettings settings, IReadOnlyList<string> sites = null)
        {
            return (sites ?? PriceReport.Shown(albums)).Select(site =>
            {
                var isTradera = site == TraderaPriceFetcher.Site;
                var isSetUp = isTradera ? settings.HasTradera : !string.IsNullOrWhiteSpace(settings.DiscogsToken);
                var prices = albums.SelectMany(a => a.Sites).Where(s => s.Site == site).ToList();
                var quotes = prices.SelectMany(s => s.Quotes).ToList();
                var currencies = string.Join(", ", quotes.Select(q => q.Currency).Distinct(StringComparer.OrdinalIgnoreCase));
                var last = quotes.Count == 0 ? (DateTime?)null : quotes.Max(q => q.FetchedUtc);

                return Row(
                    site,
                    SiteUrls.TryGetValue(site, out var url) ? url : string.Empty,
                    (currencies.Length > 0) ? currencies : PriceReport.DefaultCurrency(site),
                    isTradera ? $"any; sold in the last {TraderaPriceFetcher.Days} days" : settings.PriceCondition.Name,
                    isTradera ? settings.TraderaCallsPerMinute : settings.DiscogsCallsPerMinute,
                    isTradera ? (object)"-" : settings.DiscogsMaxReleases,
                    prices.Count(s => s.Source.Quotes.Count > 0),
                    prices.Count(s => s.Source.Issue.StartsWith("no match", StringComparison.Ordinal)),
                    !isSetUp ? "not set up" : last.HasValue ? ToLocal(last.Value).ToString("g", CultureInfo.CurrentCulture) : "never");
            }).ToList();
        }


        /// <summary>
        /// Gets the causes of missing prices, and the notes on how releases were picked: cause, site, type
        /// (<c>Issue</c>, <c>Not priced</c> or <c>Note</c>), albums, and albums per media, such as
        /// <c>CD 112, Vinyl 57</c>. The most common first within each type. Every disc of a set counts.
        /// </summary>
        public static List<object[]> PriceIssues(IEnumerable<AlbumPrices> albums)
        {
            var types = new[] { "Issue", "Not priced", "Note" };

            IEnumerable<(string Type, string Text)> Texts(SitePrices prices)
            {
                if (prices.Issue.Length > 0)
                    yield return (types[0], prices.Issue);

                if (prices.NotPriced.Length > 0)
                    yield return (types[1], prices.NotPriced);

                // Those that tell a title or a year are one cause
                foreach (var note in DiscogsPriceFetcher.Notes(prices.Note))
                {
                    var kind = new[] { DiscogsPriceFetcher.TitleDiffers, DiscogsPriceFetcher.OtherYear }
                        .FirstOrDefault(k => note.StartsWith(k, StringComparison.Ordinal));

                    yield return (types[2], kind?.TrimEnd(':', ' ') ?? note);
                }
            }

            return albums
                .SelectMany(a => a.Sites.SelectMany(s => Texts(s.Source).Select(t => (s.Site, t.Type, t.Text, Media: a.Album.Media ?? string.Empty))))
                .GroupBy(t => (t.Site, t.Type, t.Text))
                .OrderBy(g => PriceReport.Sites.ToList().IndexOf(g.Key.Site))
                .ThenBy(g => Array.IndexOf(types, g.Key.Type))
                .ThenByDescending(g => g.Count())
                .ThenBy(g => g.Key.Text, StringComparer.Ordinal)
                .Select(g => Row(g.Key.Text, g.Key.Site, g.Key.Type, g.Count(), string.Join(", ", g
                    .Where(t => t.Media.Length > 0)
                    .GroupBy(t => t.Media, StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(m => m.Count())
                    .ThenBy(m => m.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(m => $"{m.Key} {m.Count()}"))))
                .ToList();
        }


        /// <summary>
        /// Gets Discogs' condition scale: code, name, and a mark at the one used. Tradera's prices are for any condition.
        /// </summary>
        public static List<object[]> Conditions(ReportSettings settings)
        {
            return DiscogsCondition.All
                .Select(c => Row(c.Code, c.Name, ReferenceEquals(c, settings.PriceCondition) ? ReportService.BorrowedMark : string.Empty))
                .ToList();
        }


        /// <summary>
        /// Gets the notices, one per row.
        /// </summary>
        public static List<object[]> Notice()
        {
            return new List<object[]>
            {
                Row(DiscogsNotice),
                Row(TraderaNotice),
                Row(ValueNotice),
                Row($"Exchange rates: {EcbRates.Source}, {EcbRates.Url}"),
            };
        }


        private static object[] Row(params object[] values) => values;


        private static string DateText(string isoDate)
        {
            return DateTime.TryParseExact(isoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                ? date.ToString("d", CultureInfo.CurrentCulture)
                : isoDate ?? string.Empty;
        }


        private static DateTime ToLocal(DateTime value)
            => (value.Kind == DateTimeKind.Local) ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc).ToLocalTime();

    }

}
