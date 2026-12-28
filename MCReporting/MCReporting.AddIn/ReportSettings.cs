// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// The optional columns of the <c>Albums</c> table. Each is shown only when the settings give it a source.
    /// </summary>
    [Flags]
    internal enum OptionalColumns
    {

        /// <summary>Neither optional column.</summary>
        None = 0,

        /// <summary>The <c>Media</c> column, from a playlist group or a field.</summary>
        Media = 1,

        /// <summary>The <c>Borrowed</c> column, from a playlist or a field.</summary>
        Borrowed = 2,

        /// <summary>Both optional columns.</summary>
        All = Media | Borrowed,

    }


    /// <summary>
    /// The settings read from <c>MCReporting.ini</c>.
    /// </summary>
    /// <remarks>
    /// Media and Borrowed are the owner's own organisation of the library, so they have no defaults: an empty or
    /// missing key means "not used". Each column takes its values from a playlist or from a field, never both.
    /// </remarks>
    internal sealed class ReportSettings
    {

        /// <summary>Gets the report's title, shown in Heading 1 and as the workbook's Title property. Optional:
        /// empty means the workbook's default title.</summary>
        public string OwnerTitle { get; private set; }

        /// <summary>Gets the owner's name, shown in Heading 2. Optional.</summary>
        public string OwnerName { get; private set; }

        /// <summary>Gets the MCWS access key, checked against the one MediaCenter reports.</summary>
        public string McWsAccessKey { get; private set; }

        /// <summary>Gets the MCWS URL.</summary>
        public string McWsUrl { get; private set; }

        /// <summary>Gets the MCWS user name.</summary>
        public string McWsUsername { get; private set; }

        /// <summary>Gets the MCWS password.</summary>
        public string McWsPassword { get; private set; }

        /// <summary>Gets the Discogs personal access token; empty if prices are not fetched from Discogs.</summary>
        public string DiscogsToken { get; private set; }

        /// <summary>Gets the most Discogs calls per minute; never above <see cref="DiscogsMaxCallsPerMinute"/>.</summary>
        public int DiscogsCallsPerMinute { get; private set; }

        /// <summary>
        /// Gets the Discogs format of each media name, case-insensitive: the defaults, overridden and extended by
        /// <c>[Discogs] Formats</c>. A media name without a format is not priced.
        /// </summary>
        public IReadOnlyDictionary<string, DiscogsFormat> DiscogsFormats { get; private set; }

        /// <summary>
        /// Gets the format descriptions of the special releases left out when there are others, such as
        /// <c>Limited Edition</c>; empty to leave none out.
        /// </summary>
        public IReadOnlyList<string> DiscogsSkipKinds { get; private set; }

        /// <summary>
        /// Gets whether collectors' items, wanted by more Discogs users than own them, are left out when there are others.
        /// </summary>
        public bool DiscogsSkipCollectorsItems { get; private set; }

        /// <summary>
        /// Gets the Discogs master of each album pinned by <c>[Discogs] Masters</c>, by <c>Artist / Album</c>,
        /// case-insensitive; see <see cref="GetDiscogsMaster"/>.
        /// </summary>
        public IReadOnlyDictionary<string, int> DiscogsMasters { get; private set; }

        /// <summary>Gets the most releases priced per album.</summary>
        public int DiscogsMaxReleases { get; private set; }

        /// <summary>Gets the Tradera application ID; 0 if prices are not fetched from Tradera.</summary>
        public int TraderaAppId { get; private set; }

        /// <summary>Gets the Tradera application key; empty if prices are not fetched from Tradera.</summary>
        public string TraderaAppKey { get; private set; }

        /// <summary>Gets whether Tradera is set up: an application ID and key.</summary>
        public bool HasTradera => (TraderaAppId > 0) && !string.IsNullOrEmpty(TraderaAppKey);

        /// <summary>Gets the most Tradera calls per minute; never above <see cref="TraderaMaxCallsPerMinute"/>.</summary>
        public int TraderaCallsPerMinute { get; private set; }

        /// <summary>Gets whether an album Tradera does not find is searched for once more, with fewer words
        /// (<c>[Tradera] SearchFewerWords=1</c>). Off by default: it costs some 30 % more calls, and most of what it finds
        /// is another album.</summary>
        public bool TraderaSearchFewerWords { get; private set; }

        /// <summary>
        /// Gets the Tradera category of each media name, case-insensitive: the defaults, overridden and extended by
        /// <c>[Tradera] Categories</c>. A media name without a category is not priced on Tradera.
        /// </summary>
        public IReadOnlyDictionary<string, int> TraderaCategories { get; private set; }

        /// <summary>Gets the Discogs condition the prices are for.</summary>
        public DiscogsCondition PriceCondition { get; private set; }

        /// <summary>Gets the age in hours after which a price is cleared; <c>null</c> keeps prices.</summary>
        public int? PriceMaxAgeHours { get; private set; }

        /// <summary>
        /// Gets the home currency the prices are converted to, such as <c>DKK</c>: <c>[Prices] HomeCurrency</c>, else the
        /// currency of Windows' region.
        /// </summary>
        public string HomeCurrency { get; private set; }

        /// <summary>Gets where <see cref="HomeCurrency"/> comes from: <see cref="HomeCurrencyFromIni"/> or <see cref="HomeCurrencyFromRegion"/>.</summary>
        public string HomeCurrencyOrigin { get; private set; }

        /// <summary>The <see cref="HomeCurrencyOrigin"/> of a currency set in <c>MCReporting.ini</c>.</summary>
        public const string HomeCurrencyFromIni = "MCReporting.ini";

        /// <summary>The <see cref="HomeCurrencyOrigin"/> of the currency of Windows' region.</summary>
        public const string HomeCurrencyFromRegion = "Windows region";

        /// <summary>Gets the settings problems found when reading the price keys, as messages; empty if none.</summary>
        public IReadOnlyList<string> PriceSettingErrors { get; private set; }

        /// <summary>Discogs' own limit for an authenticated client.</summary>
        public const int DiscogsMaxCallsPerMinute = 60;

        /// <summary>The default for <see cref="DiscogsCallsPerMinute"/>, safely below Discogs' limit.</summary>
        public const int DefaultDiscogsCallsPerMinute = 50;

        /// <summary>The default for <see cref="DiscogsMaxReleases"/>.</summary>
        public const int DefaultDiscogsMaxReleases = 3;

        /// <summary>The default for <see cref="DiscogsSkipKinds"/>: the special editions an owner rarely has.</summary>
        public static readonly IReadOnlyList<string> DefaultDiscogsSkipKinds = new[]
        {
            "Limited Edition", "Picture Disc", "Quadraphonic", "Promo", "Test Pressing", "White Label", "Misprint", "Mispress", "Unofficial Release",
        };

        /// <summary>Tradera's limit for the sold items it lists, per application.</summary>
        public const int TraderaMaxCallsPerMinute = 30;

        /// <summary>The default for <see cref="TraderaCallsPerMinute"/>, safely below Tradera's limit.</summary>
        public const int DefaultTraderaCallsPerMinute = 25;

        /// <summary>Tradera's category of all music, which takes in the albums without a Media column.</summary>
        public const int TraderaMusicCategory = 21;

        /// <summary>The default media names and their Tradera categories: Vinyl 2108, CD 2101 and Kassettband 2102, each with
        /// its subcategories, which are by genre.</summary>
        public static readonly IReadOnlyDictionary<string, int> DefaultTraderaCategories = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["CD"] = 2101,
            ["SACD"] = 2101,
            ["Vinyl"] = 2108,
            ["LP"] = 2108,
            ["Single"] = 2108,
            ["MC"] = 2102,
            ["Tape"] = 2102,
            ["Cassette"] = 2102,
        };

        /// <summary>The master ID in <c>[Discogs] Masters</c> of an album that is not to be priced.</summary>
        public const int ExcludedMaster = 0;

        /// <summary>The default media names and their Discogs formats.</summary>
        public static readonly IReadOnlyDictionary<string, DiscogsFormat> DefaultDiscogsFormats = new Dictionary<string, DiscogsFormat>(StringComparer.OrdinalIgnoreCase)
        {
            ["CD"] = new DiscogsFormat("CD"),
            ["SACD"] = new DiscogsFormat("SACD"),
            ["Vinyl"] = new DiscogsFormat("Vinyl"),
            ["LP"] = new DiscogsFormat("Vinyl", "LP"),
            ["Single"] = new DiscogsFormat("Vinyl", "7\""),
            ["MC"] = new DiscogsFormat("Cassette"),
            ["Tape"] = new DiscogsFormat("Cassette"),
            ["Cassette"] = new DiscogsFormat("Cassette"),
            ["78"] = new DiscogsFormat("Shellac"),
        };

        /// <summary>
        /// The value of <c>[Discogs] Releases</c> and <c>Years</c>, and of their <c>.&lt;Format&gt;</c> keys, that means
        /// any country or any year. There are no other defaults: which pressings an owner has is the owner's own, so the
        /// releases most owned on Discogs are priced, from any country and year, unless the settings say otherwise.
        /// </summary>
        public const string AnyValue = "-";

        private const string _albumSeparator = " / ";

        private IReadOnlyDictionary<string, IReadOnlyList<string>> _releaseCountries;
        private IReadOnlyDictionary<string, YearRange> _releaseYears;

        /// <summary>Gets the path of the playlist group whose child playlists name the media; empty if not used.</summary>
        public string SourcePlaylistGroup { get; private set; }

        /// <summary>Gets the path of the playlist of borrowed files; empty if not used.</summary>
        public string BorrowedPlaylist { get; private set; }

        /// <summary>Gets the name of the field that holds the media; empty if not used.</summary>
        public string SourceField { get; private set; }

        /// <summary>Gets the name of the field that marks borrowed files; empty if not used.</summary>
        public string BorrowedField { get; private set; }

        /// <summary>Gets the optional columns that have a source.</summary>
        public OptionalColumns Columns
            => ((SourcePlaylistGroup.Length > 0) || (SourceField.Length > 0) ? OptionalColumns.Media : OptionalColumns.None)
            | ((BorrowedPlaylist.Length > 0) || (BorrowedField.Length > 0) ? OptionalColumns.Borrowed : OptionalColumns.None);

        /// <summary>
        /// Gets the column sources as one string, stored with each refresh, so a later change of them can be noticed.
        /// </summary>
        public string ColumnSourcesKey
            => string.Join("|", SourcePlaylistGroup, BorrowedPlaylist, SourceField, BorrowedField).ToUpperInvariant();


        private ReportSettings()
        {
        }


        /// <summary>
        /// Reads the settings from a parsed INI file.
        /// </summary>
        /// <param name="ini">The parsed INI file.</param>
        /// <param name="missingKeys">The required keys that are missing or empty, as <c>[Section] Key</c>.</param>
        /// <returns>The settings; only usable when <paramref name="missingKeys"/> is empty.</returns>
        /// <exception cref="ArgumentNullException">ini</exception>
        public static ReportSettings FromIni(IniFile ini, out IReadOnlyList<string> missingKeys)
            => FromIni(ini, out missingKeys, RegionCurrency());


        /// <summary>
        /// Reads the settings from a parsed INI file, with a given currency for Windows' region. Tests pass one, so they do
        /// not depend on the region of the PC they run on.
        /// </summary>
        /// <param name="ini">The parsed INI file.</param>
        /// <param name="missingKeys">The required keys that are missing or empty, as <c>[Section] Key</c>.</param>
        /// <param name="regionCurrency">The currency of Windows' region, such as <c>DKK</c>.</param>
        /// <returns>The settings; only usable when <paramref name="missingKeys"/> is empty.</returns>
        /// <exception cref="ArgumentNullException">ini</exception>
        internal static ReportSettings FromIni(IniFile ini, out IReadOnlyList<string> missingKeys, string regionCurrency)
        {
            if (ini is null) throw new ArgumentNullException(nameof(ini));

            var missing = new List<string>();

            string Required(string section, string key)
            {
                var value = ini.Get(section, key);

                if (value.Length == 0)
                    missing.Add($"[{section}] {key}");

                return value;
            }

            string Optional(string section, string key)
            {
                return ini.Get(section, key);
            }

            var errors = new List<string>();

            int Number(string section, string key, int fallback, int min, int max)
            {
                var value = ini.Get(section, key);

                if (value.Length == 0)
                    return fallback;

                if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && (number >= min) && (number <= max))
                    return number;

                errors.Add($"[{section}] {key} must be a whole number from {min} to {max}, not \"{value}\".");

                return fallback;
            }

            var conditionText = ini.Get("Prices", "Condition");
            var condition = DiscogsCondition.VeryGoodPlus;

            if ((conditionText.Length > 0) && !DiscogsCondition.TryParse(conditionText, out condition))
            {
                errors.Add($"[Prices] Condition must be one of {string.Join(", ", DiscogsCondition.All.Select(c => c.Code))}, not \"{conditionText}\".");
                condition = DiscogsCondition.VeryGoodPlus;
            }

            var formats = new Dictionary<string, DiscogsFormat>(StringComparer.OrdinalIgnoreCase);

            foreach (var pair in DefaultDiscogsFormats)
                formats[pair.Key] = pair.Value;

            foreach (var item in ini.Get("Discogs", "Formats").Split(',').Select(i => i.Trim()).Where(i => i.Length > 0))
            {
                var pos = item.IndexOf(':');

                if ((pos <= 0) || !DiscogsFormat.TryParse(item.Substring(pos + 1), out var format))
                {
                    errors.Add($"[Discogs] Formats needs Media:Format or Media:Format/Kind pairs separated by commas, such as \"MC:Cassette\" or \"LP:Vinyl/LP\", not \"{item}\".");
                    continue;
                }

                formats[item.Substring(0, pos).Trim()] = format;
            }

            var masters = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in ini.GetAll("Discogs", "Masters").SelectMany(v => v.Split(';')).Select(i => i.Trim()).Where(i => i.Length > 0))
            {
                var pos = item.LastIndexOf(':');
                var name = (pos < 0) ? string.Empty : item.Substring(0, pos).Trim();

                if (!name.Contains(_albumSeparator) || !int.TryParse(item.Substring(pos + 1).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var master))
                {
                    errors.Add($"[Discogs] Masters needs Artist / Album: Master ID entries separated by semicolons, such as \"Enya / Watermark: 27697\", not \"{item}\".");
                    continue;
                }

                masters[name] = master;
            }

            // Releases and Years apply to formats without their own Releases.<Format> and Years.<Format>, and are
            // any country and any year when empty. A format key that is empty falls back to them; - is any.
            var formatNames = new[] { string.Empty }
                .Concat(formats.Values.Select(f => f.Format))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var releaseCountries = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
            {
                [string.Empty] = Array.Empty<string>(),
            };
            var releaseYears = new Dictionary<string, YearRange>(StringComparer.OrdinalIgnoreCase);

            foreach (var name in formatNames)
            {
                var countriesKey = (name.Length == 0) ? "Releases" : "Releases." + name;
                var countriesText = ini.Get("Discogs", countriesKey).Trim();

                if (countriesText == AnyValue)
                    releaseCountries[name] = Array.Empty<string>();
                else if (countriesText.Length > 0)
                {
                    releaseCountries[name] = countriesText
                        .Split(',')
                        .Select(c => c.Trim())
                        .Where(c => c.Length > 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }

                var yearsKey = (name.Length == 0) ? "Years" : "Years." + name;
                var yearsText = ini.Get("Discogs", yearsKey).Trim();

                if (yearsText.Length == 0)
                    continue;

                if (YearRange.TryParse(yearsText, out var years))
                    releaseYears[name] = years;
                else
                    errors.Add($"[Discogs] {yearsKey} must be years such as \"1965-1982\", \"1982-\" or \"-\" for any, not \"{yearsText}\".");
            }

            var skipKindsText = ini.Get("Discogs", "SkipKinds");
            var skipKinds = (skipKindsText.Length == 0) ? DefaultDiscogsSkipKinds
                : (skipKindsText == "-") ? Array.Empty<string>()
                : skipKindsText.Split(',').Select(k => k.Trim()).Where(k => k.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            var skipCollectorsText = ini.Get("Discogs", "SkipCollectorsItems");
            var skipCollectors = true;

            if (skipCollectorsText.Length > 0)
            {
                if (new[] { "yes", "true", "1" }.Contains(skipCollectorsText, StringComparer.OrdinalIgnoreCase))
                    skipCollectors = true;
                else if (new[] { "no", "false", "0" }.Contains(skipCollectorsText, StringComparer.OrdinalIgnoreCase))
                    skipCollectors = false;
                else
                    errors.Add($"[Discogs] SkipCollectorsItems must be Yes or No, not \"{skipCollectorsText}\".");
            }

            var categories = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var pair in DefaultTraderaCategories)
                categories[pair.Key] = pair.Value;

            foreach (var item in ini.Get("Tradera", "Categories").Split(',').Select(i => i.Trim()).Where(i => i.Length > 0))
            {
                var pos = item.IndexOf(':');
                var media = (pos <= 0) ? string.Empty : item.Substring(0, pos).Trim();
                var idText = (pos <= 0) ? string.Empty : item.Substring(pos + 1).Trim();

                if (media.Length == 0)
                    errors.Add($"[Tradera] Categories needs Media:Category ID pairs separated by commas, such as \"LP:2108\" or \"Record:2108\", not \"{item}\".");
                else if (idText == AnyValue)
                    categories.Remove(media);
                else if (int.TryParse(idText, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && (id > 0))
                    categories[media] = id;
                else
                    errors.Add($"[Tradera] Categories needs Media:Category ID pairs separated by commas, such as \"LP:2108\" or \"Record:2108\", not \"{item}\".");
            }

            var traderaAppIdText = ini.Get("Tradera", "AppId").Trim();
            var traderaAppKey = ini.Get("Tradera", "AppKey").Trim();
            var traderaAppId = 0;

            if ((traderaAppIdText.Length > 0) && (!int.TryParse(traderaAppIdText, NumberStyles.None, CultureInfo.InvariantCulture, out traderaAppId) || (traderaAppId <= 0)))
            {
                errors.Add($"[Tradera] AppId must be the whole number Tradera's Developer Center shows for your application, not \"{traderaAppIdText}\".");
                traderaAppId = 0;
            }
            else if ((traderaAppIdText.Length > 0) != (traderaAppKey.Length > 0))
                errors.Add("[Tradera] AppId and AppKey are needed both, or neither to skip Tradera.");

            var homeText = ini.Get("Prices", "HomeCurrency").Trim().ToUpperInvariant();
            var home = (regionCurrency ?? string.Empty).Trim().ToUpperInvariant();
            var homeOrigin = HomeCurrencyFromRegion;

            if ((homeText.Length > 0) && CurrencyNames.IsKnown(homeText))
            {
                home = homeText;
                homeOrigin = HomeCurrencyFromIni;
            }
            else if (homeText.Length > 0)
                errors.Add($"[Prices] HomeCurrency must be a currency code such as EUR, USD or GBP, not \"{homeText}\".");

            if (!CurrencyNames.IsKnown(home))
                home = EcbRates.Euro; // A region without a currency of its own, such as the world

            var maxAge = ini.Get("Prices", "PriceMaxAgeHours").Length > 0
                ? Number("Prices", "PriceMaxAgeHours", 0, 1, 100000)
                : (int?)null;

            var ret = new ReportSettings
            {
                OwnerTitle = Optional("Owner", "Title"),
                OwnerName = Optional("Owner", "Name"),
                McWsAccessKey = Required("McWs", "AccessKey"),
                McWsUrl = Required("McWs", "Url"),
                McWsUsername = Required("McWs", "Username"),
                McWsPassword = Required("McWs", "Password"),
                DiscogsToken = Optional("Discogs", "Token"),
                SourcePlaylistGroup = Optional("Playlists", "SourcePlaylistGroup").Trim('\\'),
                BorrowedPlaylist = Optional("Playlists", "BorrowedPlaylist").Trim('\\'),
                SourceField = Optional("Fields", "SourceField"),
                BorrowedField = Optional("Fields", "BorrowedField"),
                DiscogsCallsPerMinute = Number("Discogs", "CallsPerMinute", DefaultDiscogsCallsPerMinute, 1, DiscogsMaxCallsPerMinute),
                DiscogsFormats = formats,
                DiscogsMasters = masters,
                _releaseCountries = releaseCountries,
                _releaseYears = releaseYears,
                DiscogsSkipKinds = skipKinds,
                DiscogsSkipCollectorsItems = skipCollectors,
                DiscogsMaxReleases = Number("Discogs", "MaxReleases", DefaultDiscogsMaxReleases, 1, 10),
                TraderaAppId = traderaAppId,
                TraderaAppKey = (traderaAppId > 0) ? traderaAppKey : string.Empty,
                TraderaCallsPerMinute = Number("Tradera", "CallsPerMinute", DefaultTraderaCallsPerMinute, 1, TraderaMaxCallsPerMinute),
                TraderaSearchFewerWords = Number("Tradera", "SearchFewerWords", 0, 0, 1) == 1,
                TraderaCategories = categories,
                PriceCondition = condition,
                PriceMaxAgeHours = (maxAge > 0) ? maxAge : null,
                HomeCurrency = home,
                HomeCurrencyOrigin = homeOrigin,
                PriceSettingErrors = errors,
            };

            missingKeys = missing;

            return ret;
        }


        /// <summary>
        /// Gets the Discogs formats with countries or years of their own, sorted; the empty name, for the others, first.
        /// </summary>
        public IReadOnlyList<string> DiscogsFormatNames
            => new[] { string.Empty }
                .Concat(_releaseCountries.Keys.Concat(_releaseYears.Keys)
                    .Where(k => k.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
                .ToList();


        /// <summary>
        /// Gets the Discogs master an album is pinned to. A set's discs can be pinned as one, without <c>(CD 1)</c>.
        /// </summary>
        /// <param name="artist">The album artist, as in Media Center.</param>
        /// <param name="album">The album, as in Media Center.</param>
        /// <returns>The master ID, <see cref="ExcludedMaster"/> if the album is not to be priced; <c>null</c> if it is not pinned.</returns>
        public int? GetDiscogsMaster(string artist, string album)
        {
            foreach (var title in new[] { album, AlbumNames.SplitDisc(album, out _, out _) })
            {
                if (DiscogsMasters.TryGetValue(artist + _albumSeparator + title, out var ret))
                    return ret;
            }

            return null;
        }


        /// <summary>
        /// Gets the currency of Windows' region, such as <c>DKK</c>; empty if the region has none.
        /// </summary>
        private static string RegionCurrency()
        {
            try
            {
                return RegionInfo.CurrentRegion.ISOCurrencySymbol ?? string.Empty;
            }
            catch (ArgumentException)
            {
                return string.Empty;
            }
        }


        /// <summary>
        /// Gets the countries whose Discogs releases are priced for a format, in order of preference:
        /// <c>[Discogs] Releases.&lt;Format&gt;</c>, else <c>[Discogs] Releases</c>.
        /// </summary>
        /// <param name="format">The Discogs format, such as <c>Vinyl</c>; <c>null</c> or empty for any.</param>
        /// <returns>The countries, as Discogs names them; empty for any country.</returns>
        public IReadOnlyList<string> GetReleaseCountries(string format)
        {
            return _releaseCountries.TryGetValue(format ?? string.Empty, out var ret) ? ret : _releaseCountries[string.Empty];
        }


        /// <summary>
        /// Gets the release years priced for a format: <c>[Discogs] Years.&lt;Format&gt;</c>, else
        /// <c>[Discogs] Years</c>, else any year.
        /// </summary>
        /// <param name="format">The Discogs format, such as <c>Vinyl</c>; <c>null</c> or empty for any.</param>
        /// <returns>The years; <c>null</c> for any year.</returns>
        public YearRange GetReleaseYears(string format)
        {
            if (!_releaseYears.TryGetValue(format ?? string.Empty, out var ret))
                _releaseYears.TryGetValue(string.Empty, out ret);

            return ((ret is null) || ret.IsAny) ? null : ret;
        }


        /// <summary>
        /// Checks that no column has both a playlist and a field as its source.
        /// </summary>
        /// <exception cref="InvalidOperationException">A column has two sources.</exception>
        public void CheckColumnSources()
        {
            if ((SourcePlaylistGroup.Length > 0) && (SourceField.Length > 0))
                throw new InvalidOperationException("Set either [Playlists] SourcePlaylistGroup or [Fields] SourceField in MCReporting.ini, not both.");

            if ((BorrowedPlaylist.Length > 0) && (BorrowedField.Length > 0))
                throw new InvalidOperationException("Set either [Playlists] BorrowedPlaylist or [Fields] BorrowedField in MCReporting.ini, not both.");
        }

    }

}
