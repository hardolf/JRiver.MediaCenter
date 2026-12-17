// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

using MediaCenter.McWs;
using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder.Model.LyricServices
{

    /// <summary>
    /// Selects the LRCLIB records that fit a Media Center item.
    /// </summary>
    internal static class LrclibMatcher
    {

        // LRCLIB itself counts durations within 2 seconds as the same recording
        private const double _durationToleranceSeconds = 2;

        // A note about the recording, which does not change the lyric: "(Remastered 2011)", "[Live]" or " - 2011 Remaster".
        // Other additions, e.g. "(Part 2)", are part of the title.
        private const string _noteWords = @"\b(?:remaster(?:ed)?|live|mono|stereo|version|edit|mix|remix|feat|ft|featuring|explicit|bonus track)\b";

        private static readonly Regex _recordingNoteRegex = new Regex(
            $@"\s*\([^)]*{_noteWords}[^)]*\)|\s*\[[^\]]*{_noteWords}[^\]]*\]|\s+-\s+.*{_noteWords}.*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);


        /// <summary>
        /// Selects the records with different lyrics that fit the item, the best one first.
        /// </summary>
        /// <param name="records">The records from LRCLIB.</param>
        /// <param name="mcItem">The Media Center item.</param>
        /// <param name="isMatchRequired">if set to <c>true</c> only records with the item's artist and title are selected;
        /// else the other ones are selected too, after the matching ones.</param>
        /// <returns>The selected records.</returns>
        /// <remarks>
        /// LRCLIB has many records for a well-known song, one for each album it is on, mostly with the same lyric.
        /// </remarks>
        public static List<LrclibRecord> Select(IEnumerable<LrclibRecord> records, McMplItem mcItem, bool isMatchRequired)
        {
            var duration = ParseDuration(mcItem.Duration);
            var album = Normalize(mcItem.Album);

            return records
                .Where(r => !(r?.PlainLyrics).IsNullOrEmptyTrimmed()) // Instrumental tracks have no lyric
                .Select(r => new
                {
                    Record = r,
                    IsMatch = IsArtistMatch(r.ArtistName, mcItem.Artist) && IsTitleMatch(r.TrackName, mcItem.Name),
                    IsExactTitle = Normalize(r.TrackName) == Normalize(mcItem.Name),
                    DurationDifference = DurationDifference(r.Duration, duration),
                    IsAlbumMatch = (album.Length > 0) && (Normalize(r.AlbumName) == album)
                })
                .Where(c => c.IsMatch || !isMatchRequired)
                .OrderByDescending(c => c.IsMatch)
                .ThenByDescending(c => c.IsExactTitle)
                .ThenBy(c => c.DurationDifference)
                .ThenByDescending(c => c.IsAlbumMatch)
                .Select(c => c.Record)
                .GroupBy(r => Normalize(r.PlainLyrics)) // Keeps the order
                .Select(g => g.First())
                .ToList();
        }


        /// <summary>
        /// Parses the duration of a Media Center item.
        /// </summary>
        /// <param name="duration">The duration in seconds. Media Center writes it with the decimal separator of the Windows
        /// region settings, e.g. "198,426".</param>
        /// <returns>The duration in seconds; <c>null</c> if it is missing.</returns>
        private static double? ParseDuration(string duration)
        {
            return double.TryParse(duration?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var ret) && (ret > 0)
                ? ret
                : (double?)null;
        }


        /// <summary>
        /// Gets the difference of two durations, where a difference within the tolerance counts as none.
        /// </summary>
        private static double DurationDifference(double? recordDuration, double? itemDuration)
        {
            if (!itemDuration.HasValue)
                return 0; // Nothing to compare with, so all records are equal

            if (!recordDuration.HasValue)
                return double.MaxValue;

            var ret = Math.Abs(recordDuration.Value - itemDuration.Value);

            return (ret <= _durationToleranceSeconds) ? 0 : ret;
        }


        /// <summary>
        /// Determines whether one of the artists is the other one, or is named in it, e.g. "ABBA" and "ABBA/ABBA".
        /// </summary>
        private static bool IsArtistMatch(string recordArtist, string itemArtist)
        {
            var a = $" {Normalize(recordArtist)} ";
            var b = $" {Normalize(itemArtist)} ";

            if ((a.Trim().Length == 0) || (b.Trim().Length == 0))
                return false;

            // The spaces make it whole words only, so "Queen" is not found in "Queensryche"
            return a.Contains(b) || b.Contains(a);
        }


        /// <summary>
        /// Determines whether the titles are the same, apart from a note about the recording.
        /// </summary>
        private static bool IsTitleMatch(string recordTitle, string itemTitle)
        {
            var a = Normalize(_recordingNoteRegex.Replace(recordTitle ?? string.Empty, string.Empty));
            var b = Normalize(_recordingNoteRegex.Replace(itemTitle ?? string.Empty, string.Empty));

            return (a.Length > 0) && (a == b);
        }


        /// <summary>
        /// Reduces the text to lower case words with single spaces between them, without accents and punctuation.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The words; a text without any letters or digits is only trimmed.</returns>
        private static string Normalize(string text)
        {
            if (text.IsNullOrEmptyTrimmed()) return string.Empty;

            var ret = new StringBuilder();
            var isSpaceNeeded = false;

            foreach (var c in text.Replace("&", " and ").Normalize(NormalizationForm.FormD))
            {
                if (char.IsLetterOrDigit(c))
                {
                    if (isSpaceNeeded && (ret.Length > 0))
                        ret.Append(' ');

                    ret.Append(char.ToLowerInvariant(c));
                    isSpaceNeeded = false;
                }
                else if ((c != '\'') && (c != '’') && (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
                    isSpaceNeeded = true; // "Don't" stays one word, and an accent does not split one
            }

            return (ret.Length > 0) ? ret.ToString() : text.Trim();
        }

    }

}
