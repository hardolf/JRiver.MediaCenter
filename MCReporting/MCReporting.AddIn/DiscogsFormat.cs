// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// A Discogs format with an optional kind: <c>Vinyl/LP</c>, <c>Vinyl/7"</c>, <c>CD</c>.
    /// </summary>
    /// <remarks>
    /// The format is what Discogs filters on (<c>Vinyl</c>, <c>CD</c>, <c>Cassette</c>). The kind is one of Discogs'
    /// format descriptions (<c>LP</c>, <c>7"</c>, <c>Album</c>), so an LP is never priced as a single, or the other
    /// way round.
    /// </remarks>
    internal sealed class DiscogsFormat
    {

        /// <summary>
        /// Initializes a new instance of the <see cref="DiscogsFormat"/> class.
        /// </summary>
        /// <param name="format">The Discogs format, such as <c>Vinyl</c>.</param>
        /// <param name="kind">The format description required, such as <c>LP</c>; <c>null</c> or empty for any.</param>
        /// <exception cref="ArgumentException">format is empty.</exception>
        public DiscogsFormat(string format, string kind = null)
        {
            if (string.IsNullOrWhiteSpace(format)) throw new ArgumentException("The format is empty.", nameof(format));

            Format = format.Trim();
            Kind = (kind ?? string.Empty).Trim();
        }


        /// <summary>Gets the Discogs format, such as <c>Vinyl</c>.</summary>
        public string Format { get; }

        /// <summary>Gets the format description required, such as <c>LP</c>; empty for any.</summary>
        public string Kind { get; }


        /// <summary>
        /// Parses <c>Format</c> or <c>Format/Kind</c>.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="format">The format; <c>null</c> if the text is not one.</param>
        /// <returns><c>true</c> if the text is a format.</returns>
        public static bool TryParse(string text, out DiscogsFormat format)
        {
            format = null;

            var value = (text ?? string.Empty).Trim();
            var pos = value.IndexOf('/');
            var name = (pos < 0) ? value : value.Substring(0, pos).Trim();
            var kind = (pos < 0) ? string.Empty : value.Substring(pos + 1).Trim();

            if ((name.Length == 0) || ((pos >= 0) && (kind.Length == 0)))
                return false;

            format = new DiscogsFormat(name, kind);

            return true;
        }


        /// <summary>
        /// Tells whether Discogs' format descriptions of a release or search hit include the kind.
        /// </summary>
        /// <param name="descriptions">The descriptions, such as <c>LP</c>, <c>Album</c>, <c>Stereo</c>.</param>
        /// <returns><c>true</c> if they do, or no kind is required.</returns>
        public bool HasKind(IEnumerable<string> descriptions)
        {
            return (Kind.Length == 0)
                || (descriptions ?? Enumerable.Empty<string>()).Any(d => string.Equals((d ?? string.Empty).Trim(), Kind, StringComparison.OrdinalIgnoreCase));
        }


        /// <inheritdoc/>
        public override string ToString() => (Kind.Length == 0) ? Format : Format + "/" + Kind;

    }


    /// <summary>
    /// A range of release years, open at either end: <c>1965-1982</c>, <c>1982-</c>, <c>-1982</c>, <c>1975</c>.
    /// </summary>
    internal sealed class YearRange
    {

        /// <summary>
        /// Initializes a new instance of the <see cref="YearRange"/> class.
        /// </summary>
        /// <param name="from">The first year; <c>null</c> for no limit.</param>
        /// <param name="to">The last year; <c>null</c> for no limit, which is up to this year.</param>
        public YearRange(int? from, int? to)
        {
            From = from;
            To = to;
        }


        /// <summary>Gets the first year; <c>null</c> for no limit.</summary>
        public int? From { get; }

        /// <summary>Gets the last year; <c>null</c> for no limit.</summary>
        public int? To { get; }

        /// <summary>Gets whether the range has no limit at either end.</summary>
        public bool IsAny => !From.HasValue && !To.HasValue;


        /// <summary>
        /// Tells whether a release year is in the range. An unknown year is in a range without limits only.
        /// </summary>
        /// <param name="year">The year; <c>null</c> if unknown.</param>
        /// <returns><c>true</c> if it is.</returns>
        public bool Contains(int? year)
        {
            if (IsAny)
                return true;

            return year.HasValue && (!From.HasValue || (year.Value >= From.Value)) && (!To.HasValue || (year.Value <= To.Value));
        }


        /// <summary>
        /// Parses <c>1965-1982</c>, <c>1982-</c>, <c>-1982</c>, <c>1975</c>, or <c>-</c> for any year.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="range">The range; <c>null</c> if the text is not one.</param>
        /// <returns><c>true</c> if the text is a range.</returns>
        public static bool TryParse(string text, out YearRange range)
        {
            range = null;

            var value = (text ?? string.Empty).Trim();

            if (value.Length == 0)
                return false;

            var pos = value.IndexOf('-');
            var fromText = (pos < 0) ? value : value.Substring(0, pos).Trim();
            var toText = (pos < 0) ? value : value.Substring(pos + 1).Trim();

            if (!Year(fromText, out var from) || !Year(toText, out var to))
                return false;

            if (from.HasValue && to.HasValue && (from.Value > to.Value))
                return false;

            range = new YearRange(from, to);

            return true;
        }


        /// <summary>
        /// Reads the year Discogs gives a release: <c>1973</c>, <c>1973-03-01</c>, or empty or <c>0</c> when unknown.
        /// </summary>
        /// <param name="released">The release date as Discogs gives it.</param>
        /// <returns>The year; <c>null</c> if unknown.</returns>
        public static int? ReleaseYear(string released)
        {
            var value = (released ?? string.Empty).Trim();

            return (value.Length >= 4)
                && int.TryParse(value.Substring(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var year)
                && (year > 0)
                ? year
                : (int?)null;
        }


        /// <inheritdoc/>
        public override string ToString()
        {
            if (From.HasValue && To.HasValue && (From.Value == To.Value))
                return From.Value.ToString(CultureInfo.InvariantCulture);

            return From?.ToString(CultureInfo.InvariantCulture) + "-" + To?.ToString(CultureInfo.InvariantCulture);
        }


        private static bool Year(string text, out int? year)
        {
            year = null;

            if (text.Length == 0)
                return true;

            if ((text.Length == 4) && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && (value >= 1800))
            {
                year = value;
                return true;
            }

            return false;
        }

    }

}
