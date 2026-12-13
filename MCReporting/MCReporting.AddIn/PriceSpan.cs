// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// Formats the <c>Price Span [DKK]</c> column of the <c>Albums</c> sheet.
    /// </summary>
    internal static class PriceSpan
    {

        /// <summary>
        /// Formats prices as a span in whole kroner: one price as it is, several as <c>lowest - highest</c>.
        /// </summary>
        /// <param name="prices">The prices in DKK, from every site; may be empty.</param>
        /// <param name="culture">The culture for the thousands separator; <c>null</c> for the current culture.</param>
        /// <returns>The span, or an empty string if there are no prices.</returns>
        /// <exception cref="ArgumentNullException">prices</exception>
        public static string Format(IEnumerable<decimal> prices, CultureInfo culture = null)
        {
            if (prices is null) throw new ArgumentNullException(nameof(prices));

            var rounded = prices.Select(p => Math.Round(p, 0, MidpointRounding.AwayFromZero)).ToList();

            if (rounded.Count == 0)
                return string.Empty;

            var format = culture ?? CultureInfo.CurrentCulture;
            var low = rounded.Min();
            var high = rounded.Max();

            return (low == high)
                ? low.ToString("N0", format)
                : low.ToString("N0", format) + " - " + high.ToString("N0", format);
        }

    }

}
