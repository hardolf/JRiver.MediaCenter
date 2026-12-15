// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// The rules for artist names and album titles when they are looked up on a price site: what is left out of a
    /// search, when two names are the same, and which albums are discs of one set.
    /// </summary>
    /// <remarks>
    /// For searching and comparing only: what is shown is always the user's own tags.
    /// </remarks>
    internal static class AlbumNames
    {

        private const RegexOptions _options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        /// <summary>A disc of a set at the end of a title: <c>(CD 1)</c>, <c>(Disc 2)</c>, <c>(LP 1)</c>, <c>(MC 3)</c>.</summary>
        private static readonly Regex _disc = new Regex(@"\s*(?<disc>\((?:CD|Disc|Disk|LP|MC)\s*(?<number>\d{1,3})\))\s*$", _options);

        /// <summary>An edition at the end of a title: <c>(Deluxe)</c>, <c>(2009 Deluxe Edition)</c>, <c>(Single)</c>, <c>- Remastered</c>, <c>- Bonus CD</c>.</summary>
        private static readonly Regex _edition = new Regex(
            @"\s*\((?:\d{4}\s+)?(?:Deluxe|Single|Remastered|Remaster|Bonus CD|(?:Deluxe|Expanded|Special|Remastered)\s+Edition)\)\s*$"
            + @"|\s+-\s+(?:\d{4}\s+)?(?:Deluxe|Remastered|Remaster|Bonus CD|(?:Deluxe|Expanded|Special|Remastered)\s+Edition)\s*$", _options);

        /// <summary>The words for "and" that Discogs may write as <c>&amp;</c>, in the languages of most albums.</summary>
        private static readonly Regex _and = new Regex(@"&|(?<![\p{L}\p{N}.'])(?:and|og|och|und|et)(?![\p{L}\p{N}.'])", _options);

        /// <summary>The space inside initials: <c>B. B. King</c>.</summary>
        private static readonly Regex _initials = new Regex(@"(?<=(?<!\p{L})\p{L}\.)\s+(?=\p{L}\.)", _options);

        private static readonly HashSet<string> _compilationArtists = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "(Multiple Artists)", "Multiple Artists", "Various Artists", "Various", "VA",
        };


        /// <summary>
        /// Tells whether an album artist stands for several, as on a compilation.
        /// </summary>
        /// <param name="artist">The album artist, such as Media Center's own <c>(Multiple Artists)</c>.</param>
        /// <returns><c>true</c> if it does.</returns>
        public static bool IsCompilation(string artist) => _compilationArtists.Contains((artist ?? string.Empty).Trim());


        /// <summary>
        /// Splits the disc off an album title.
        /// </summary>
        /// <param name="title">The title, such as <c>Long Road Out Of Eden (CD 1)</c>.</param>
        /// <param name="disc">The disc as written, such as <c>(CD 1)</c>; empty if the title names none.</param>
        /// <param name="number">The disc number; 0 if the title names none.</param>
        /// <returns>The title without the disc.</returns>
        public static string SplitDisc(string title, out string disc, out int number)
        {
            var text = (title ?? string.Empty).Trim();
            var match = _disc.Match(text);

            disc = string.Empty;
            number = 0;

            if (!match.Success || (match.Index == 0))
                return text;

            disc = match.Groups["disc"].Value;
            number = int.Parse(match.Groups["number"].Value, CultureInfo.InvariantCulture);

            return text.Substring(0, match.Index);
        }


        /// <summary>
        /// Gets the title an album is looked up by: without the disc, and without an edition such as
        /// <c>(Deluxe Edition)</c> or <c>- Remastered</c>.
        /// </summary>
        /// <param name="title">The title.</param>
        /// <returns>The title to look up; never empty unless the title is.</returns>
        public static string LookupTitle(string title)
        {
            var ret = SplitDisc(title, out _, out _);

            while (true)
            {
                var next = _edition.Replace(ret, string.Empty);

                if ((next.Length == 0) || (next == ret))
                    return ret;

                ret = next;
            }
        }


        /// <summary>
        /// Gets a name as it is sent to a search: without the words for "and", since a search wants every word and the
        /// site may have written <c>&amp;</c>, and with initials together, as in <c>B.B. King</c>.
        /// </summary>
        /// <param name="name">The artist or title.</param>
        /// <param name="joinInitials">Whether to write initials together; a search tells <c>B.B.</c> from <c>B. B.</c>, and
        /// the site has some artists the one way and some the other.</param>
        /// <returns>The text to search for.</returns>
        public static string SearchText(string name, bool joinInitials = true)
        {
            var text = Spaced(joinInitials ? _initials.Replace(name ?? string.Empty, string.Empty) : name ?? string.Empty);
            var ret = Spaced(_and.Replace(text, " "));

            return ret.Any(char.IsLetterOrDigit) ? ret : text;
        }


        /// <summary>
        /// Normalizes a name for comparison: lower case, letters and digits only and without accents, single spaces,
        /// "and" for <c>&amp;</c> and its translations, and no leading "the".
        /// </summary>
        /// <param name="name">The artist or title.</param>
        /// <returns>The normalized name; two names are the same if these are.</returns>
        public static string Normalize(string name)
        {
            var ret = new StringBuilder();

            foreach (var c in _and.Replace(name ?? string.Empty, " and ").Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    ret.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
            }

            var text = Spaced(ret.ToString());

            return text.StartsWith("the ", StringComparison.Ordinal) ? text.Substring(4) : text;
        }


        /// <summary>
        /// Finds the albums that are discs of one set: the same artist, title and media, differing in the disc only.
        /// Such a set is one album to a price site, so it is looked up, priced and counted once, at its first disc.
        /// </summary>
        /// <param name="albums">The albums.</param>
        /// <returns>The key of each disc but the first of its set (see <see cref="AlbumRow.PriceKey"/>), and the first disc.</returns>
        public static IReadOnlyDictionary<string, AlbumRow> LaterDiscs(IEnumerable<AlbumRow> albums)
        {
            var ret = new Dictionary<string, AlbumRow>(AlbumRow.KeyComparer);
            var discs = albums
                .Select(a => (Album: a, Title: SplitDisc(a.Album, out _, out var number), Number: number))
                .Where(a => a.Number > 0)
                .GroupBy(a => string.Join(AlbumRow.KeySeparator.ToString(), a.Album.Artist, a.Title, a.Album.Media), StringComparer.OrdinalIgnoreCase);

            foreach (var set in discs)
            {
                var first = set.OrderBy(a => a.Number).First().Album;

                // Without the Media column, two copies of a disc share its key, and so do titles differing only in case
                foreach (var disc in set.Where(a => !AlbumRow.KeyComparer.Equals(a.Album.PriceKey, first.PriceKey)))
                    ret[disc.Album.PriceKey] = first;
            }

            return ret;
        }


        private static string Spaced(string text) => string.Join(" ", text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));

    }

}
