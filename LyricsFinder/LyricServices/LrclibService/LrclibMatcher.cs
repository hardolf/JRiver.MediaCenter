// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using MediaCenter.McWs;
using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder.Model.LyricServices
{

    /// <summary>
    /// Sorts the LRCLIB records that fit a Media Center item.
    /// </summary>
    internal static class LrclibMatcher
    {

        // LRCLIB itself counts durations within 2 seconds as the same recording
        private const double _durationToleranceSeconds = 2;


        /// <summary>
        /// Sorts the matching records with the best one first, and leaves out those with the same lyric as a better one.
        /// </summary>
        /// <param name="matches">The records with the item's title, and whether they have its artist too.</param>
        /// <param name="mcItem">The Media Center item.</param>
        /// <returns>The sorted records with different lyrics.</returns>
        /// <remarks>
        /// LRCLIB has many records for a well-known song, one for each album it is on, mostly with the same lyric.
        /// </remarks>
        public static List<(LrclibRecord Record, bool IsArtistMatch)> Sort(IEnumerable<(LrclibRecord Record, bool IsArtistMatch)> matches, McMplItem mcItem)
        {
            var duration = ParseDuration(mcItem.Duration);
            var album = SongMatcher.Normalize(mcItem.Album);
            var title = SongMatcher.Normalize(mcItem.Name);

            return matches
                .Where(m => !m.Record.PlainLyrics.IsNullOrEmptyTrimmed()) // Instrumental tracks have no lyric
                .OrderByDescending(m => m.IsArtistMatch)
                .ThenByDescending(m => SongMatcher.Normalize(m.Record.TrackName) == title)
                .ThenBy(m => DurationDifference(m.Record.Duration, duration))
                .ThenByDescending(m => (album.Length > 0) && (SongMatcher.Normalize(m.Record.AlbumName) == album))
                .GroupBy(m => SongMatcher.Normalize(m.Record.PlainLyrics)) // Keeps the order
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

    }

}
