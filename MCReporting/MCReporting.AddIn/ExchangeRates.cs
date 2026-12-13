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
    /// One currency's exchange rate in Danish kroner.
    /// </summary>
    internal sealed class ExchangeRate
    {

        /// <summary>Gets or sets the ID: the currency code.</summary>
        public string Id { get; set; }

        /// <summary>Gets or sets the currency name, such as <c>Euro</c>.</summary>
        public string Name { get; set; }

        /// <summary>Gets or sets the kroner per one unit of the currency, such as 7.4751 for EUR.</summary>
        public decimal DkkPerUnit { get; set; }

        /// <summary>Gets or sets the date the rate is for, as <c>yyyy-MM-dd</c>; not the fetch date.</summary>
        public string RateDate { get; set; }

        /// <summary>Gets or sets when the rate was fetched, UTC.</summary>
        public DateTime FetchedUtc { get; set; }

    }


    /// <summary>
    /// Danmarks Nationalbank's daily exchange rates, with Danish kroner as the base.
    /// </summary>
    /// <remarks>
    /// The XML quotes each rate per 100 units of the currency, which is stored per 1 unit. The rates are published on
    /// banking days around 16:00; on other days the latest rates are given, with their own date. No key is needed.
    /// </remarks>
    internal sealed class NationalbankRates : IDisposable
    {

        /// <summary>The address of the rates in English.</summary>
        public const string Url = "https://www.nationalbanken.dk/api/currencyratesxml?lang=en";

        /// <summary>The source, as shown on <c>Master Data</c>.</summary>
        public const string Source = "Danmarks Nationalbank";

        private readonly HttpClient _http;
        private readonly Func<DateTime> _utcNow;


        /// <summary>
        /// Initializes a new instance of the <see cref="NationalbankRates"/> class.
        /// </summary>
        /// <param name="handler">The HTTP handler; <c>null</c> for the default. Tests pass a fake.</param>
        /// <param name="utcNow">The clock; <c>null</c> for <see cref="DateTime.UtcNow"/>.</param>
        public NationalbankRates(HttpMessageHandler handler = null, Func<DateTime> utcNow = null)
        {
            _http = (handler is null) ? new HttpClient() : new HttpClient(handler);
            _http.Timeout = TimeSpan.FromSeconds(30);
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
        }


        /// <summary>
        /// Fetches the latest rates.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The rates, DKK itself included at 1.</returns>
        /// <exception cref="InvalidOperationException">The rates could not be fetched or read.</exception>
        public async Task<IReadOnlyList<ExchangeRate>> FetchAsync(CancellationToken cancellationToken)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, Url))
            {
                request.Headers.TryAddWithoutValidation("User-Agent", DiscogsClient.UserAgent);

                using (var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode)
                        throw new InvalidOperationException($"{Source} answered HTTP {(int)response.StatusCode} for the exchange rates.");

                    var xml = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                    return Parse(xml, _utcNow());
                }
            }
        }


        /// <summary>
        /// Reads the rates from Danmarks Nationalbank's XML.
        /// </summary>
        /// <param name="xml">The XML.</param>
        /// <param name="fetchedUtc">The fetch time, UTC.</param>
        /// <returns>The rates, DKK itself included at 1; a currency without a usable rate is left out.</returns>
        /// <exception cref="InvalidOperationException">The XML holds no rates.</exception>
        internal static IReadOnlyList<ExchangeRate> Parse(string xml, DateTime fetchedUtc)
        {
            XDocument doc;

            try
            {
                doc = XDocument.Parse((xml ?? string.Empty).TrimStart('﻿'));
            }
            catch (XmlException ex)
            {
                throw new InvalidOperationException($"The exchange rates from {Source} could not be read: {ex.Message}", ex);
            }

            var daily = doc.Descendants("dailyrates").FirstOrDefault();
            var date = (string)daily?.Attribute("id") ?? string.Empty;

            if ((daily is null) || !DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                throw new InvalidOperationException($"The exchange rates from {Source} hold no dated rates.");

            var ret = new List<ExchangeRate>
            {
                new ExchangeRate { Id = "DKK", Name = "Danish kroner", DkkPerUnit = 1m, RateDate = date, FetchedUtc = fetchedUtc },
            };

            foreach (var currency in daily.Elements("currency"))
            {
                var code = ((string)currency.Attribute("code") ?? string.Empty).Trim().ToUpperInvariant();

                if ((code.Length != 3) || (code == "DKK")
                    || !decimal.TryParse((string)currency.Attribute("rate"), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var per100)
                    || (per100 <= 0))
                    continue;

                ret.Add(new ExchangeRate
                {
                    Id = code,
                    Name = ((string)currency.Attribute("desc") ?? string.Empty).Trim(),
                    DkkPerUnit = per100 / 100m,
                    RateDate = date,
                    FetchedUtc = fetchedUtc,
                });
            }

            if (ret.Count == 1)
                throw new InvalidOperationException($"The exchange rates from {Source} hold no rates.");

            return ret;
        }


        /// <summary>
        /// Converts a price to Danish kroner, rounded to whole øre.
        /// </summary>
        /// <param name="value">The price.</param>
        /// <param name="currency">The price's currency code.</param>
        /// <param name="rates">The rates by currency code.</param>
        /// <returns>The price in kroner; <c>null</c> if there is no rate for the currency.</returns>
        public static decimal? ToDkk(decimal value, string currency, IReadOnlyDictionary<string, ExchangeRate> rates)
        {
            if ((rates is null) || string.IsNullOrWhiteSpace(currency) || !rates.TryGetValue(currency.Trim().ToUpperInvariant(), out var rate))
                return null;

            return Math.Round(value * rate.DkkPerUnit, 2, MidpointRounding.AwayFromZero);
        }


        /// <inheritdoc/>
        public void Dispose()
        {
            _http.Dispose();
        }

    }

}
