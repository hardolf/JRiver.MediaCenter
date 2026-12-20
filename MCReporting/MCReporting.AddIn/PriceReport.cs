// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// One album's prices on one site.
    /// </summary>
    internal sealed class SitePrices
    {

        /// <summary>Gets or sets the site, such as <c>Discogs</c>.</summary>
        public string Site { get; set; }

        /// <summary>Gets or sets the prices, in the site's currency.</summary>
        public IReadOnlyList<PriceQuote> Quotes { get; set; } = Array.Empty<PriceQuote>();

        /// <summary>Gets or sets the prices in the home currency, for the quotes whose currency has a rate.</summary>
        public IReadOnlyList<decimal> Home { get; set; } = Array.Empty<decimal>();

        /// <summary>Gets or sets the address of the album on the site; empty if not found.</summary>
        public string Url { get; set; } = string.Empty;

        /// <summary>Gets or sets the issue, such as <c>no match</c>; empty if none.</summary>
        public string Issue { get; set; } = string.Empty;

        /// <summary>Gets or sets why the site does not price such an album, such as <c>media "Internet" has no Discogs
        /// format</c>; empty if it does. Never an issue.</summary>
        public string NotPriced { get; set; } = string.Empty;

        /// <summary>Gets or sets the prices of the first disc, if the album is a later disc of a set, which is priced as
        /// one; otherwise <c>null</c>.</summary>
        public SitePrices FirstDisc { get; set; }

        /// <summary>Gets or sets the text in place of the prices of a later disc of a set, such as <c>see (CD 1)</c>.</summary>
        public string See { get; set; } = string.Empty;

        /// <summary>Gets the prices that tell how the album came out: those of the first disc for a later disc of a set.</summary>
        public SitePrices Source => FirstDisc ?? this;

        /// <summary>Gets or sets the note on how the releases were picked, such as
        /// <c>no release from 1965-1982, used others</c>; empty if none. Never an issue.</summary>
        public string Note { get; set; } = string.Empty;

        /// <summary>Gets or sets how many sales the prices are worked out from, on a site that prices by sales such as
        /// Tradera; <c>null</c> on the others.</summary>
        public int? SoldCount { get; set; }

        /// <summary>Gets or sets the short description of each priced release, such as <c>US 1973</c>.</summary>
        public IReadOnlyDictionary<int, string> ReleaseLabels { get; set; } = new Dictionary<int, string>();

    }


    /// <summary>
    /// One album with its prices on every site.
    /// </summary>
    internal sealed class AlbumPrices
    {

        /// <summary>Gets or sets the album.</summary>
        public AlbumRow Album { get; set; }

        /// <summary>Gets or sets the prices per site, in the order of the sites; a site without a match is left out.</summary>
        public IReadOnlyList<SitePrices> Sites { get; set; } = Array.Empty<SitePrices>();

        /// <summary>Gets the album's prices in the home currency on every site; none for a later disc of a set, whose price
        /// is the first disc's, so that a sum counts the set once.</summary>
        public IEnumerable<decimal> Home => Sites.SelectMany(s => s.Home);

        /// <summary>Gets whether the album has a price in the home currency, for a later disc of a set the first disc's.</summary>
        public bool IsPriced => Sites.Any(s => s.Source.Home.Count > 0);

        /// <summary>Gets the price span in whole units of the home currency, such as <c>240 - 985</c>, or <c>see (CD 1)</c> for a later disc
        /// of a set; empty if none.</summary>
        public string Span => Sites.Select(s => s.See).FirstOrDefault(s => s.Length > 0) ?? PriceSpan.Format(Home);

    }


    /// <summary>
    /// Puts the albums, the stored matches and prices, and the exchange rates together for the sheets.
    /// </summary>
    internal static class PriceReport
    {

        /// <summary>The sites, in the order of their columns.</summary>
        public static readonly IReadOnlyList<string> Sites = new[] { DiscogsPriceFetcher.Site, TraderaPriceFetcher.Site };


        /// <summary>
        /// Gets the sites shown on the sheets: the first always, as the sheets are laid out for it, and every other one
        /// that is set up or has prices.
        /// </summary>
        /// <param name="albums">The albums.</param>
        /// <param name="isSetUp">Tells whether a site is set up; <c>null</c> for none.</param>
        /// <returns>The sites, in <see cref="Sites"/> order.</returns>
        public static IReadOnlyList<string> Shown(IEnumerable<AlbumPrices> albums, Func<string, bool> isSetUp = null)
        {
            var withMatches = new HashSet<string>(albums.SelectMany(a => a.Sites).Select(s => s.Site), StringComparer.Ordinal);

            return Sites.Where((site, i) => (i == 0) || withMatches.Contains(site) || (isSetUp?.Invoke(site) == true)).ToList();
        }


        /// <summary>
        /// Joins each album with its matches and prices. The later discs of a set refer to the first one.
        /// </summary>
        /// <param name="albums">The albums.</param>
        /// <param name="matches">Each site's matches by album key.</param>
        /// <param name="quotes">Every price.</param>
        /// <param name="home">The home currency, with the exchange rates.</param>
        /// <returns>The albums in the same order.</returns>
        public static IReadOnlyList<AlbumPrices> Build(IEnumerable<AlbumRow> albums, IReadOnlyDictionary<string, IReadOnlyDictionary<string, PriceMatch>> matches,
            IEnumerable<PriceQuote> quotes, HomeCurrency home)
        {
            var bySiteAndAlbum = quotes.ToLookup(q => PriceMatch.CreateId(q.Site, q.AlbumKey), AlbumRow.KeyComparer);
            var rows = albums.ToList();
            var laterDiscs = AlbumNames.LaterDiscs(rows);

            SitePrices Join(string site, AlbumRow album)
            {
                if (laterDiscs.TryGetValue(album.PriceKey, out var first))
                {
                    var firstPrices = Join(site, first);

                    if (firstPrices is null)
                        return null;

                    AlbumNames.SplitDisc(first.Album, out var disc, out _);

                    return new SitePrices
                    {
                        Site = site,
                        Url = firstPrices.Url,
                        NotPriced = firstPrices.NotPriced,
                        FirstDisc = firstPrices,
                        See = (firstPrices.NotPriced.Length > 0) ? string.Empty : "see " + disc,
                    };
                }

                if (!matches.TryGetValue(site, out var siteMatches) || !siteMatches.TryGetValue(album.PriceKey, out var match))
                    return null;

                var siteQuotes = bySiteAndAlbum[PriceMatch.CreateId(site, album.PriceKey)].ToList();
                var issue = match.Issue ?? string.Empty;
                var isNotPriced = PriceMatch.IsNotPriced(issue);

                return new SitePrices
                {
                    Site = site,
                    Quotes = siteQuotes,
                    Home = siteQuotes
                        .Select(q => home.Convert(q.Value, q.Currency))
                        .Where(v => v.HasValue)
                        .Select(v => v.Value)
                        .ToList(),
                    Url = match.Url ?? string.Empty,
                    Issue = isNotPriced ? string.Empty : issue,
                    NotPriced = isNotPriced ? issue.Substring(PriceMatch.NotPricedPrefix.Length) : string.Empty,
                    Note = match.Note ?? string.Empty,
                    SoldCount = match.SoldCount,
                    ReleaseLabels = match.ReleaseIds
                        .Select((id, i) => (Id: id, Label: (match.ReleaseLabels != null) && (i < match.ReleaseLabels.Count) ? match.ReleaseLabels[i] : string.Empty))
                        .GroupBy(r => r.Id)
                        .ToDictionary(g => g.Key, g => g.First().Label ?? string.Empty),
                };
            }

            return rows
                .Select(album => new AlbumPrices
                {
                    Album = album,
                    Sites = Sites.Select(site => Join(site, album)).Where(s => s != null).ToList(),
                })
                .ToList();
        }


        /// <summary>The most characters of an Excel hyperlink's ScreenTip.</summary>
        public const int MaxScreenTip = 255;

        /// <summary>Gets the currency of a site's column heading when no price tells it: SEK on Tradera, else EUR.</summary>
        public static string DefaultCurrency(string site) => (site == TraderaPriceFetcher.Site) ? "SEK" : "EUR";

        /// <summary>The columns of the <c>Prices</c> table per site: the span in the site's currency and in the home
        /// currency, then the address and the ScreenTip of their hyperlinks, which are not shown as columns.</summary>
        public const int ColumnsPerSite = 4;


        /// <summary>
        /// Gets the rows of the <c>Prices</c> table: <c>Artist</c>, <c>Album</c>, <c>Year</c>, <c>Media</c>; per site
        /// in <see cref="Sites"/> order the span in the site's currency, the span in the home currency, the address and the
        /// ScreenTip (see <see cref="ColumnsPerSite"/>), which without an address is given only if the site does not price
        /// such an album; then <c>Notes</c>, such as
        /// <c>Discogs: no release from 1965-1982, used others</c>, and <c>Issues</c>, such as <c>Discogs: no match</c>.
        /// </summary>
        /// <param name="albums">The albums.</param>
        /// <param name="culture">The culture of the numbers and dates; <c>null</c> for the current culture.</param>
        /// <returns>One row per album.</returns>
        /// <param name="sites">The sites shown; <c>null</c> for <see cref="Shown"/>.</param>
        public static IReadOnlyList<object[]> Table(IEnumerable<AlbumPrices> albums, CultureInfo culture = null, IReadOnlyList<string> sites = null)
        {
            culture = culture ?? CultureInfo.CurrentCulture;

            var list = albums.ToList();

            sites = sites ?? Shown(list);

            return list.Select(a =>
            {
                var row = new List<object> { a.Album.Artist, a.Album.Album, a.Album.Year, a.Album.Media };
                var notes = new List<string>();
                var issues = new List<string>();

                foreach (var site in sites)
                {
                    var prices = a.Sites.FirstOrDefault(s => s.Site == site);

                    if (prices is null)
                    {
                        row.AddRange(new object[] { string.Empty, string.Empty, string.Empty, string.Empty });
                        continue;
                    }

                    row.Add((prices.See.Length > 0) ? prices.See : PriceSpan.Format(prices.Quotes.Select(q => q.Value), culture));
                    row.Add((prices.See.Length > 0) ? prices.See : PriceSpan.Format(prices.Home, culture));
                    row.Add(prices.Url);
                    row.Add(((prices.Url.Length > 0) || (prices.NotPriced.Length > 0)) ? ScreenTip(prices, culture) : string.Empty);

                    if (prices.Note.Length > 0)
                        notes.Add(site + ": " + prices.Note);

                    if (prices.Issue.Length > 0)
                        issues.Add(site + ": " + prices.Issue);
                }

                row.Add(string.Join("; ", notes));
                row.Add(string.Join("; ", issues));

                return row.ToArray();
            }).ToList();
        }


        /// <summary>
        /// Gets the headings of the site columns of the <c>Prices</c> table: each site and its currency.
        /// </summary>
        /// <param name="albums">The albums.</param>
        /// <param name="sites">The sites shown; <c>null</c> for <see cref="Shown"/>.</param>
        /// <param name="notes">The note of each site's heading, see <see cref="SiteNote"/>; <c>null</c> for none.</param>
        /// <returns>One row per site shown: the site, its currency code, such as <c>EUR</c>, and the note of its heading.</returns>
        public static IReadOnlyList<object[]> Headings(IEnumerable<AlbumPrices> albums, IReadOnlyList<string> sites = null, Func<string, string> notes = null)
        {
            var list = albums.ToList();
            var quotes = list.SelectMany(a => a.Sites).SelectMany(s => s.Quotes.Select(q => (s.Site, q.Currency))).ToList();

            return (sites ?? Shown(list))
                .Select(site => new object[]
                {
                    site,
                    quotes.Where(q => q.Site == site).Select(q => q.Currency).FirstOrDefault(c => !string.IsNullOrEmpty(c)) ?? DefaultCurrency(site),
                    notes?.Invoke(site) ?? string.Empty,
                })
                .ToList();
        }


        /// <summary>
        /// Gets the note of a site's heading on <c>Prices</c>: how many albums it priced, and what its prices are.
        /// It starts with the site and a colon, which tells the workbook that the note is MCReporting's own.
        /// </summary>
        /// <param name="site">The site.</param>
        /// <param name="albums">The albums.</param>
        /// <param name="settings">The settings.</param>
        /// <param name="culture">The culture of the numbers; <c>null</c> for the current culture.</param>
        /// <returns>The note, such as <c>Discogs: 812 of 908 albums priced. Price suggestions for VG+, ...</c>.</returns>
        public static string SiteNote(string site, IReadOnlyCollection<AlbumPrices> albums, ReportSettings settings, CultureInfo culture = null)
        {
            culture = culture ?? CultureInfo.CurrentCulture;

            var isTradera = site == TraderaPriceFetcher.Site;
            var isSetUp = isTradera ? settings.HasTradera : !string.IsNullOrWhiteSpace(settings.DiscogsToken);
            var priced = albums.Count(a => a.Sites.Any(s => (s.Site == site) && (s.Source.Home.Count > 0)));
            var what = isTradera
                ? $"What used copies sold for in the last {TraderaPriceFetcher.Days} days: the low and high quartile and the median, in SEK. Prices from Tradera."
                : string.Format(culture, "Price suggestions for {0}, of up to {1} releases per album.", settings.PriceCondition.Code, settings.DiscogsMaxReleases);
            var ret = string.Format(culture, "{0}: {1:N0} of {2:N0} albums priced. {3}", site, priced, albums.Count, what);

            if (!isSetUp)
                ret += isTradera
                    ? " Not set up: fill in [Tradera] AppId and AppKey in MCReporting.ini."
                    : " Not set up: fill in [Discogs] Token in MCReporting.ini.";

            return ret;
        }


        /// <summary>
        /// Gets the ScreenTip of an album's price cells on one site: when the prices were fetched, and each release's
        /// price; or why there is none. A later disc of a set has the first disc's.
        /// </summary>
        internal static string ScreenTip(SitePrices prices, CultureInfo culture)
        {
            prices = prices.Source;

            if (prices.NotPriced.Length > 0)
                return "Not priced: " + prices.NotPriced;

            if (prices.Quotes.Count == 0)
                return (prices.Issue.Length > 0) ? "No price: " + prices.Issue : string.Empty;

            var fetched = prices.Quotes.Min(q => q.FetchedUtc);
            var local = (fetched.Kind == DateTimeKind.Local) ? fetched : DateTime.SpecifyKind(fetched, DateTimeKind.Utc).ToLocalTime();
            var lines = new List<string> { "Fetched " + local.ToString("g", culture) };

            if (prices.Site == TraderaPriceFetcher.Site)
            {
                lines.Add(string.Format(culture, "{0:N0} sold in the last {1} days", prices.SoldCount ?? 0, TraderaPriceFetcher.Days));

                foreach (var q in prices.Quotes.OrderBy(q => q.ReleaseId))
                {
                    var label = prices.ReleaseLabels.TryGetValue(q.ReleaseId, out var l) && (l.Length > 0) ? l : "Price";

                    lines.Add(string.Format(culture, "{0}: {1:N0} {2}", label, q.Value, q.Currency));
                }

                lines.Add("Prices from Tradera");

                return string.Join("\n", lines);
            }

            foreach (var q in prices.Quotes)
            {
                var label = prices.ReleaseLabels.TryGetValue(q.ReleaseId, out var l) && (l.Length > 0) ? l : "Release";

                lines.Add(string.Format(culture, "{0} ({1}): {2:N2} {3}", label, q.ReleaseId, q.Value, q.Currency));
            }

            var ret = string.Join("\n", lines);

            return (ret.Length <= MaxScreenTip) ? ret : ret.Substring(0, MaxScreenTip);
        }


        /// <summary>
        /// Sums the albums' lowest and highest prices in the home currency, once for a set of discs, and for an album that has
        /// more rows because its name is written in different case.
        /// </summary>
        /// <param name="albums">The albums.</param>
        /// <returns>The sums, and the number of albums priced, every disc of a priced set among them, and in all.</returns>
        public static (decimal Low, decimal High, int Priced, int Total) Sum(IReadOnlyCollection<AlbumPrices> albums)
        {
            var valued = albums
                .Where(a => a.Home.Any())
                .GroupBy(a => a.Album.PriceKey, AlbumRow.KeyComparer)
                .SelectMany(g => g.Where(a => a.Album.PriceKey == g.Key)) // Two copies have the same key, and both count
                .ToList();

            return (valued.Sum(a => a.Home.Min()), valued.Sum(a => a.Home.Max()), albums.Count(a => a.IsPriced), albums.Count);
        }


        /// <summary>
        /// Gets the collection value line, such as
        /// <c>Collection value: 42.300 - 118.700 DKK (812 of 850 albums priced on Discogs, VG+; exchange rates of 11-12-2026)</c>.
        /// </summary>
        /// <param name="albums">The albums.</param>
        /// <param name="condition">The condition priced.</param>
        /// <param name="home">The home currency, with the exchange rates.</param>
        /// <param name="culture">The culture of the numbers and the date; <c>null</c> for the current culture.</param>
        /// <returns>The line; it says so when there are no prices yet.</returns>
        public static string ValueLine(IReadOnlyCollection<AlbumPrices> albums, DiscogsCondition condition, HomeCurrency home,
            CultureInfo culture = null)
        {
            culture = culture ?? CultureInfo.CurrentCulture;

            var sites = albums.SelectMany(a => a.Sites).Where(s => s.Quotes.Count > 0).Select(s => s.Site).Distinct().ToList();

            if (sites.Count == 0)
                return "Collection value: no prices yet. Click Get Prices.";

            var (low, high, priced, total) = Sum(albums);

            if (priced == 0)
                return "Collection value: no exchange rates yet. Click Get Prices.";

            var currencies = albums.SelectMany(a => a.Sites).SelectMany(s => s.Quotes).Select(q => q.Currency).Distinct(StringComparer.OrdinalIgnoreCase);
            var rateDate = currencies
                .Concat(new[] { home.Code })
                .Select(c => home.Rates.TryGetValue(c, out var r) ? r.RateDate : null)
                .Where(d => !string.IsNullOrEmpty(d))
                .Max();
            var dateText = DateTime.TryParseExact(rateDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                ? "; exchange rates of " + date.ToString("d", culture)
                : string.Empty;

            // With several sites, what each priced is in the note of its heading on Prices
            var on = (sites.Count > 1) ? string.Empty
                : (sites[0] == DiscogsPriceFetcher.Site) ? $" on {sites[0]}, {condition?.Code}"
                : " on " + sites[0];
            var line = string.Format(culture, "Collection value: {0} {1} ({2:N0} of {3:N0} albums priced{4}{5})",
                PriceSpan.Format(new[] { low, high }, culture), home.Heading, priced, total, on, dateText);

            return (home.Note.Length > 0) ? line + HomeCurrency.Mark + " " + home.Note : line;
        }


        /// <summary>
        /// Gets the value of each media on each site, summed like <see cref="ValueLine"/> but for one site at a time, as
        /// the sites price different albums.
        /// </summary>
        /// <param name="albums">The albums.</param>
        /// <param name="sites">The sites, in the order of the spans.</param>
        /// <param name="culture">The culture of the numbers; <c>null</c> for the current culture.</param>
        /// <returns>Each media and its span on each site, such as <c>LP</c> and <c>31.000 - 92.400</c>; an empty span where
        /// the site priced none.</returns>
        public static IReadOnlyList<(string Media, IReadOnlyList<string> Spans)> SpansByMedia(IEnumerable<AlbumPrices> albums,
            IReadOnlyList<string> sites, CultureInfo culture = null)
        {
            return albums
                .GroupBy(a => a.Album.Media ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
                .Select(g => (g.Key, SiteSpans(g.ToList(), sites, culture)))
                .ToList();
        }


        /// <summary>
        /// Gets the value of the albums on each site, summed like <see cref="ValueLine"/> but for one site at a time.
        /// </summary>
        /// <param name="albums">The albums.</param>
        /// <param name="sites">The sites, in the order of the spans.</param>
        /// <param name="culture">The culture of the numbers; <c>null</c> for the current culture.</param>
        /// <returns>The span on each site, such as <c>31.000 - 92.400</c>; empty where the site priced none.</returns>
        public static IReadOnlyList<string> SiteSpans(IReadOnlyCollection<AlbumPrices> albums, IReadOnlyList<string> sites,
            CultureInfo culture = null)
        {
            return sites
                .Select(site =>
                {
                    var onSite = albums
                        .Select(a => new AlbumPrices { Album = a.Album, Sites = a.Sites.Where(s => s.Site == site).ToList() })
                        .ToList();
                    var (low, high, priced, _) = Sum(onSite);

                    return (priced == 0) ? string.Empty : PriceSpan.Format(new[] { low, high }, culture);
                })
                .ToList();
        }

    }

}
