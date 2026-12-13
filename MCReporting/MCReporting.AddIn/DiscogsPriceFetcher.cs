// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// Prices one album on Discogs: finds it once, picks the releases to price, and fetches their price suggestions.
    /// </summary>
    /// <remarks>
    /// <para>A rough price of the common pressings is the aim, not of collectors' first pressings. So the album is
    /// looked up by artist, title and format, and up to <see cref="ReportSettings.DiscogsMaxReleases"/> releases
    /// are priced: the ones most Discogs users own, from the countries and years the settings give the format.</para>
    /// <para>A match with releases is reused on later runs, so those cost one call per release only; if the countries,
    /// years or number of releases change, the releases are picked again without a new search. An album that was
    /// not found is looked up again each time.</para>
    /// </remarks>
    internal sealed class DiscogsPriceFetcher : IAlbumPricer
    {

        /// <summary>The site name, as shown on the sheets.</summary>
        public const string Site = "Discogs";

        private readonly DiscogsClient _client;
        private readonly ReportSettings _settings;
        private readonly bool _useMedia;
        private readonly Func<DateTime> _utcNow;


        /// <summary>
        /// Initializes a new instance of the <see cref="DiscogsPriceFetcher"/> class.
        /// </summary>
        /// <param name="client">The Discogs client.</param>
        /// <param name="settings">The settings.</param>
        /// <param name="useMedia">Whether the albums have a Media column, which then decides the Discogs format.</param>
        /// <param name="utcNow">The clock; <c>null</c> for <see cref="DateTime.UtcNow"/>.</param>
        /// <exception cref="ArgumentNullException">client or settings</exception>
        public DiscogsPriceFetcher(DiscogsClient client, ReportSettings settings, bool useMedia, Func<DateTime> utcNow = null)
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
        /// <param name="known">The album's match from an earlier run; <c>null</c> if there is none.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The match and the prices; the match's <see cref="PriceMatch.Issue"/> says why there are none.</returns>
        /// <exception cref="ArgumentNullException">album</exception>
        /// <exception cref="InvalidOperationException">Discogs refused a call; the whole job should stop.</exception>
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
            };
            var result = new AlbumPriceResult { Match = match };

            if ((album.Artist == AlbumBuilder.None) || (album.Album == AlbumBuilder.None))
                return WithIssue(result, "artist or album missing");

            DiscogsFormat format = null;

            if (_useMedia)
            {
                if (album.Media.Contains(" + "))
                    return WithIssue(result, "more than one media");

                if (!_settings.DiscogsFormats.TryGetValue(album.Media, out format))
                    return WithIssue(result, $"no Discogs format for media \"{album.Media}\"");
            }

            var formatName = format?.Format;
            var countries = _settings.GetReleaseCountries(formatName);
            var years = _settings.GetReleaseYears(formatName);

            match.Format = format?.ToString() ?? string.Empty;
            match.Selection = CreateSelection(_settings, formatName);

            var sameFormat = (known != null) && string.Equals(known.Format ?? string.Empty, match.Format, StringComparison.OrdinalIgnoreCase);

            if (sameFormat && (known.ReleaseIds?.Count > 0) && (!known.MasterId.HasValue || (known.Selection == match.Selection)))
            {
                // Found and picked before, by the same settings; a release without a master has nothing to pick
                match.MasterId = known.MasterId;
                match.ReleaseIds = known.ReleaseIds.ToList();
                match.ReleaseLabels = known.ReleaseLabels?.ToList() ?? new List<string>();
                match.Url = known.Url;
                match.Note = known.Note;
            }
            else
            {
                if (sameFormat && known.MasterId.HasValue)
                {
                    // Found before, but picked by other settings: pick again, without searching
                    match.MasterId = known.MasterId;
                    match.Url = known.Url;
                }
                else
                {
                    var hit = await _client.SearchAsync(DiscogsArtist(album.Artist), album.Album, formatName, format?.Kind, cancellationToken).ConfigureAwait(false);

                    if (hit is null)
                        return WithIssue(result, "no match");

                    match.MasterId = hit.MasterId;
                    match.Url = CreateUrl(hit.MasterId, hit.ReleaseId, formatName);

                    if (hit.ReleaseId.HasValue)
                        match.ReleaseIds = new List<int> { hit.ReleaseId.Value };
                }

                if (match.MasterId.HasValue)
                {
                    var perCountry = new List<IReadOnlyList<DiscogsVersion>>();

                    foreach (var country in countries)
                        perCountry.Add(await _client.GetVersionsAsync(match.MasterId.Value, formatName, country, cancellationToken).ConfigureAwait(false));

                    var chosen = SelectVersions(perCountry, format, years, IsSpecial, out var note);

                    match.ReleaseIds = PickReleases(chosen, _settings.DiscogsMaxReleases).ToList();

                    var labels = chosen.SelectMany(c => c).GroupBy(v => v.Id).ToDictionary(g => g.Key, g => Label(g.First()));

                    match.ReleaseLabels = match.ReleaseIds.Select(id => labels.TryGetValue(id, out var label) ? label : string.Empty).ToList();
                    match.Note = note;
                }

                if (match.ReleaseIds.Count == 0)
                    return WithIssue(result, $"no {string.Join("/", countries)} release");
            }

            var condition = _settings.PriceCondition;
            var quotes = new List<PriceQuote>();

            foreach (var releaseId in match.ReleaseIds)
            {
                var suggestions = await _client.GetPriceSuggestionsAsync(releaseId, cancellationToken).ConfigureAwait(false);

                if (suggestions.TryGetValue(condition.Name, out var price) && (price.Value > 0))
                {
                    quotes.Add(new PriceQuote
                    {
                        Site = Site,
                        AlbumKey = match.AlbumKey,
                        ReleaseId = releaseId,
                        Condition = condition.Code,
                        Value = Math.Round(price.Value, 2),
                        Currency = price.Currency,
                        FetchedUtc = _utcNow(),
                    });
                }
            }

            result.Quotes = quotes;

            if (quotes.Count == 0)
                match.Issue = $"no {condition.Code} price suggestion";

            return result;
        }


        /// <summary>
        /// Keeps each country's versions of the kind and years asked for, most owned first, leaving out special
        /// releases such as collectors' items and limited editions. If no country has one, the special releases are
        /// let go, then the years, and then the kind, and the note says so for the years and the kind.
        /// </summary>
        /// <param name="perCountry">Each country's versions, in the order of preference.</param>
        /// <param name="format">The format, whose kind is asked for; <c>null</c> for any.</param>
        /// <param name="years">The years asked for; <c>null</c> for any.</param>
        /// <param name="isSpecial">Tells a special release; <c>null</c> for none.</param>
        /// <param name="note">How the versions were kept when not as asked; empty if as asked.</param>
        /// <returns>Each country's versions kept, in the same order.</returns>
        internal static IReadOnlyList<IReadOnlyList<DiscogsVersion>> SelectVersions(IReadOnlyList<IReadOnlyList<DiscogsVersion>> perCountry,
            DiscogsFormat format, YearRange years, Func<DiscogsVersion, bool> isSpecial, out string note)
        {
            isSpecial = isSpecial ?? (v => false);

            IReadOnlyList<IReadOnlyList<DiscogsVersion>> Keep(Func<DiscogsVersion, bool> keep)
                => perCountry.Select(c => (IReadOnlyList<DiscogsVersion>)c.Where(keep).OrderByDescending(v => v.Owners).ToList()).ToList();

            bool IsKind(DiscogsVersion v) => (format is null) || format.HasKind(v.Descriptions);

            bool InYears(DiscogsVersion v) => (years is null) || years.Contains(v.Year);

            var ret = Keep(v => IsKind(v) && InYears(v) && !isSpecial(v));
            note = string.Empty;

            if (ret.Any(c => c.Count > 0) || perCountry.All(c => c.Count == 0))
                return ret;

            ret = Keep(v => IsKind(v) && InYears(v));

            if (ret.Any(c => c.Count > 0))
                return ret;

            ret = Keep(IsKind);

            if (ret.Any(c => c.Count > 0))
            {
                note = $"no release from {years}, used others";
                return ret;
            }

            note = $"no {format.Kind} release, used others";

            return Keep(v => true);
        }


        /// <summary>
        /// Tells whether a release is special, as the settings ask: a collectors' item, or of a kind left out.
        /// </summary>
        private bool IsSpecial(DiscogsVersion version)
        {
            return (_settings.DiscogsSkipCollectorsItems && version.IsCollectorsItem)
                || version.Descriptions.Any(d => _settings.DiscogsSkipKinds.Contains(d, StringComparer.OrdinalIgnoreCase));
        }


        /// <summary>
        /// Gets the settings the releases of a format are picked by, as stored in <see cref="PriceMatch.Selection"/>.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="format">The Discogs format; <c>null</c> or empty for any.</param>
        /// <returns>The settings as one string, such as <c>US,Denmark,UK|1965-1982|3|collectors,Limited Edition</c>.</returns>
        internal static string CreateSelection(ReportSettings settings, string format)
        {
            var skip = (settings.DiscogsSkipCollectorsItems ? new[] { "collectors" } : Array.Empty<string>()).Concat(settings.DiscogsSkipKinds);

            return string.Join(",", settings.GetReleaseCountries(format))
                + "|" + (settings.GetReleaseYears(format)?.ToString() ?? string.Empty)
                + "|" + settings.DiscogsMaxReleases.ToString(CultureInfo.InvariantCulture)
                + "|" + string.Join(",", skip);
        }


        /// <summary>
        /// Picks the releases to price: first one from each country in order, then more from the same countries in
        /// order until there are <paramref name="max"/>, so a country without releases is made up by the others.
        /// </summary>
        /// <param name="perCountry">Each country's versions, most owned first, in the order of preference.</param>
        /// <param name="max">The most releases.</param>
        /// <returns>The release IDs, without repeats.</returns>
        internal static IReadOnlyList<int> PickReleases(IReadOnlyList<IReadOnlyList<DiscogsVersion>> perCountry, int max)
        {
            var ret = new List<int>();
            var depth = perCountry.Count == 0 ? 0 : perCountry.Max(c => c.Count);

            for (var i = 0; (i < depth) && (ret.Count < max); i++)
            {
                foreach (var versions in perCountry)
                {
                    if ((i < versions.Count) && !ret.Contains(versions[i].Id))
                        ret.Add(versions[i].Id);

                    if (ret.Count == max)
                        break;
                }
            }

            return ret;
        }


        /// <summary>
        /// Gets the address of the album on Discogs: the marketplace for every version of the master in the format,
        /// or the release page of a release without a master.
        /// </summary>
        /// <param name="masterId">The master ID, if any.</param>
        /// <param name="releaseId">The release ID of a release without a master, if any.</param>
        /// <param name="format">The Discogs format; <c>null</c> or empty for any.</param>
        /// <returns>The address; empty if there is neither ID.</returns>
        internal static string CreateUrl(int? masterId, int? releaseId, string format)
        {
            if (masterId.HasValue)
            {
                var url = "https://www.discogs.com/shop/list?master=" + masterId.Value.ToString(CultureInfo.InvariantCulture);

                return string.IsNullOrEmpty(format) ? url : url + "&formatName=" + Uri.EscapeDataString(format);
            }

            return releaseId.HasValue
                ? "https://www.discogs.com/release/" + releaseId.Value.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
        }


        /// <summary>
        /// Gets the artist as Discogs names it: compilations are by <c>Various</c>.
        /// </summary>
        /// <param name="artist">The album artist from Media Center.</param>
        /// <returns>The artist to search for.</returns>
        internal static string DiscogsArtist(string artist)
        {
            var value = (artist ?? string.Empty).Trim();

            return (value.Equals("Various Artists", StringComparison.OrdinalIgnoreCase) || value.Equals("VA", StringComparison.OrdinalIgnoreCase))
                ? "Various"
                : value;
        }


        /// <summary>
        /// Gets a release's short description, such as <c>US 1973</c>.
        /// </summary>
        internal static string Label(DiscogsVersion version)
            => string.Join(" ", new[] { version.Country, version.Year?.ToString(CultureInfo.InvariantCulture) }.Where(t => !string.IsNullOrEmpty(t)));


        private static AlbumPriceResult WithIssue(AlbumPriceResult result, string issue)
        {
            result.Match.Issue = issue;
            result.Match.ReleaseIds = new List<int>();
            result.Match.ReleaseLabels = new List<string>();
            result.Match.Note = string.Empty;

            return result;
        }

    }

}
