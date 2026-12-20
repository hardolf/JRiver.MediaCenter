// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// One currency's exchange rate against the euro.
    /// </summary>
    internal sealed class ExchangeRate
    {

        /// <summary>Gets or sets the ID: the currency code.</summary>
        public string Id { get; set; }

        /// <summary>Gets or sets the currency name, such as <c>Euro</c>.</summary>
        public string Name { get; set; }

        /// <summary>Gets or sets the units of the currency per euro, such as 7.4756 for DKK; 1 for EUR.</summary>
        public decimal PerEuro { get; set; }

        /// <summary>Gets or sets the date the rate is for, as <c>yyyy-MM-dd</c>; not the fetch date.</summary>
        public string RateDate { get; set; }

        /// <summary>Gets or sets when the rate was fetched, UTC.</summary>
        public DateTime FetchedUtc { get; set; }

        /// <summary>Gets or sets where the rate came from, such as <c>European Central Bank</c>.</summary>
        public string Source { get; set; }

    }


    /// <summary>
    /// The European Central Bank's daily reference rates, with the euro as the base.
    /// </summary>
    /// <remarks>
    /// The rates are published on TARGET banking days around 16:00 CET; on other days the latest rates are given, with
    /// their own date. No key is needed.
    /// </remarks>
    internal sealed class EcbRates : IDisposable
    {

        /// <summary>The address of the rates.</summary>
        public const string Url = "https://www.ecb.europa.eu/stats/eurofxref/eurofxref-daily.xml";

        /// <summary>The source, as shown on <c>Master Data</c>.</summary>
        public const string Source = "European Central Bank";

        /// <summary>The base currency of the rates.</summary>
        public const string Euro = "EUR";

        private readonly HttpClient _http;
        private readonly Func<DateTime> _utcNow;


        /// <summary>
        /// Initializes a new instance of the <see cref="EcbRates"/> class.
        /// </summary>
        /// <param name="handler">The HTTP handler; <c>null</c> for the default. Tests pass a fake.</param>
        /// <param name="utcNow">The clock; <c>null</c> for <see cref="DateTime.UtcNow"/>.</param>
        public EcbRates(HttpMessageHandler handler = null, Func<DateTime> utcNow = null)
        {
            _http = (handler is null) ? new HttpClient() : new HttpClient(handler);
            _http.Timeout = TimeSpan.FromSeconds(30);
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }


        /// <summary>
        /// Fetches the latest rates.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The rates, EUR itself included at 1.</returns>
        /// <exception cref="InvalidOperationException">The rates could not be fetched or read.</exception>
        public async Task<IReadOnlyList<ExchangeRate>> FetchAsync(CancellationToken cancellationToken)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, Url))
            {
                request.Headers.TryAddWithoutValidation("User-Agent", DiscogsClient.UserAgent);

                using (var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode)
                        throw new InvalidOperationException($"The {Source} answered HTTP {(int)response.StatusCode} for the exchange rates.");

                    var xml = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                    return Parse(xml, _utcNow());
                }
            }
        }


        /// <summary>
        /// Reads the rates from the European Central Bank's XML: a <c>Cube</c> with a <c>time</c>, holding a <c>Cube</c>
        /// with a <c>currency</c> and a <c>rate</c> per currency.
        /// </summary>
        /// <param name="xml">The XML.</param>
        /// <param name="fetchedUtc">The fetch time, UTC.</param>
        /// <returns>The rates, EUR itself included at 1; a currency without a usable rate is left out.</returns>
        /// <exception cref="InvalidOperationException">The XML holds no rates.</exception>
        internal static IReadOnlyList<ExchangeRate> Parse(string xml, DateTime fetchedUtc)
        {
            XDocument doc;

            try
            {
                doc = XDocument.Parse((xml ?? string.Empty).TrimStart('\uFEFF'));
            }
            catch (XmlException ex)
            {
                throw new InvalidOperationException($"The exchange rates from the {Source} could not be read: {ex.Message}", ex);
            }

            var daily = doc.Descendants().FirstOrDefault(e => (e.Name.LocalName == "Cube") && (e.Attribute("time") != null));
            var date = (string)daily?.Attribute("time") ?? string.Empty;

            if ((daily is null) || !DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                throw new InvalidOperationException($"The exchange rates from the {Source} hold no dated rates.");

            ExchangeRate Rate(string code, decimal perEuro)
                => new ExchangeRate { Id = code, Name = CurrencyNames.Name(code), PerEuro = perEuro, RateDate = date, FetchedUtc = fetchedUtc, Source = Source };

            var ret = new List<ExchangeRate> { Rate(Euro, 1m) };

            foreach (var currency in daily.Elements().Where(e => e.Name.LocalName == "Cube"))
            {
                var code = ((string)currency.Attribute("currency") ?? string.Empty).Trim().ToUpperInvariant();

                if ((code.Length != 3) || (code == Euro)
                    || !decimal.TryParse((string)currency.Attribute("rate"), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var perEuro)
                    || (perEuro <= 0))
                    continue;

                ret.Add(Rate(code, perEuro));
            }

            if (ret.Count == 1)
                throw new InvalidOperationException($"The exchange rates from the {Source} hold no rates.");

            return ret;
        }


        /// <inheritdoc/>
        public void Dispose()
        {
            _http.Dispose();
        }

    }


    /// <summary>
    /// Converts prices to the home currency, through the euro.
    /// </summary>
    internal sealed class HomeCurrency
    {

        /// <summary>
        /// Initializes a new instance of the <see cref="HomeCurrency"/> class.
        /// </summary>
        /// <param name="rates">The exchange rates by currency code; empty if none are fetched yet.</param>
        /// <param name="wanted">The home currency the settings ask for, such as <c>DKK</c>.</param>
        /// <param name="origin">Where <paramref name="wanted"/> comes from, such as <c>Windows region</c>.</param>
        /// <exception cref="ArgumentNullException">rates</exception>
        public HomeCurrency(IReadOnlyDictionary<string, ExchangeRate> rates, string wanted, string origin)
        {
            Rates = rates ?? throw new ArgumentNullException(nameof(rates));
            Wanted = (wanted ?? string.Empty).Trim().ToUpperInvariant();
            Origin = origin ?? string.Empty;

            if ((Rates.Count == 0) || Rates.ContainsKey(Wanted))
                Code = Wanted;
            else
            {
                var from = (Origin == ReportSettings.HomeCurrencyFromIni) ? "set in MCReporting.ini" : "the currency of your Windows region";

                Code = EcbRates.Euro;
                Note = $"{Wanted} ({from}) has no exchange rate from the {EcbRates.Source}, so the prices are shown in {Code}.";
            }
        }


        /// <summary>Gets the exchange rates by currency code.</summary>
        public IReadOnlyDictionary<string, ExchangeRate> Rates { get; }

        /// <summary>Gets the home currency the settings ask for.</summary>
        public string Wanted { get; }

        /// <summary>Gets where <see cref="Wanted"/> comes from, such as <c>Windows region</c>.</summary>
        public string Origin { get; }

        /// <summary>Gets the currency the prices are shown in: <see cref="Wanted"/>, or EUR if it has no rate.</summary>
        public string Code { get; }

        /// <summary>Gets why <see cref="Code"/> is not <see cref="Wanted"/>, for the user; empty if it is.</summary>
        public string Note { get; } = string.Empty;

        /// <summary>The mark after <see cref="Code"/> in the headings when it is not <see cref="Wanted"/>.</summary>
        public const string Mark = " *";

        /// <summary>Gets the code as the headings show it: <see cref="Code"/>, marked with <see cref="Mark"/> if it is not
        /// <see cref="Wanted"/>, such as <c>EUR *</c>.</summary>
        public string Heading => (Note.Length > 0) ? Code + Mark : Code;


        /// <summary>
        /// Gets the home currency's units per one unit of a currency.
        /// </summary>
        /// <param name="currency">The currency code.</param>
        /// <returns>The rate; <c>null</c> if either currency has no rate.</returns>
        public decimal? PerUnit(string currency)
        {
            if (string.IsNullOrWhiteSpace(currency)
                || !Rates.TryGetValue(currency.Trim().ToUpperInvariant(), out var from) || (from.PerEuro <= 0)
                || !Rates.TryGetValue(Code, out var to))
                return null;

            return to.PerEuro / from.PerEuro;
        }


        /// <summary>
        /// Converts a price to the home currency, rounded to two decimals.
        /// </summary>
        /// <param name="value">The price.</param>
        /// <param name="currency">The price's currency code.</param>
        /// <returns>The price in the home currency; <c>null</c> if there is no rate for either currency.</returns>
        public decimal? Convert(decimal value, string currency)
        {
            if (!string.IsNullOrWhiteSpace(currency) && string.Equals(currency.Trim(), Code, StringComparison.OrdinalIgnoreCase))
                return (Rates.Count == 0) ? (decimal?)null : value;

            var rate = PerUnit(currency);

            return rate.HasValue ? Math.Round(value * rate.Value, 2, MidpointRounding.AwayFromZero) : (decimal?)null;
        }

    }


    /// <summary>
    /// The English names of the currencies, from the regions .NET knows.
    /// </summary>
    internal static class CurrencyNames
    {

        private static readonly Lazy<IReadOnlyDictionary<string, string>> _names = new Lazy<IReadOnlyDictionary<string, string>>(Load);


        /// <summary>Gets every currency code .NET knows, with its English name.</summary>
        public static IReadOnlyDictionary<string, string> All => _names.Value;


        /// <summary>
        /// Gets a currency's English name, such as <c>Danish Krone</c>.
        /// </summary>
        /// <param name="code">The currency code.</param>
        /// <returns>The name; empty if unknown.</returns>
        public static string Name(string code)
            => All.TryGetValue((code ?? string.Empty).Trim(), out var ret) ? ret : string.Empty;


        /// <summary>
        /// Tells whether a code is a currency .NET knows.
        /// </summary>
        /// <param name="code">The currency code.</param>
        /// <returns><c>true</c> if it is.</returns>
        public static bool IsKnown(string code) => All.ContainsKey((code ?? string.Empty).Trim());


        private static IReadOnlyDictionary<string, string> Load()
        {
            var ret = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [EcbRates.Euro] = "Euro" };

            foreach (var culture in CultureInfo.GetCultures(CultureTypes.SpecificCultures))
            {
                RegionInfo region;

                try
                {
                    region = new RegionInfo(culture.Name);
                }
                catch (ArgumentException)
                {
                    continue; // A culture without a region of its own
                }

                var code = region.ISOCurrencySymbol;

                if ((code?.Length == 3) && !ret.ContainsKey(code))
                    ret[code] = region.CurrencyEnglishName;
            }

            return ret;
        }

    }

}
