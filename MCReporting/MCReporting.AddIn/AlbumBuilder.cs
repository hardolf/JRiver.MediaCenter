// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Linq;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// One row of the <c>Albums</c> sheet.
    /// </summary>
    internal sealed class AlbumRow
    {

        /// <summary>Gets or sets the album artist.</summary>
        public string Artist { get; set; }

        /// <summary>Gets or sets the album.</summary>
        public string Album { get; set; }

        /// <summary>Gets or sets the year; the most common one if the tracks disagree.</summary>
        public string Year { get; set; }

        /// <summary>Gets or sets the media.</summary>
        public string Media { get; set; }

        /// <summary>Gets or sets a value indicating whether the album is borrowed; true if any track is.</summary>
        public bool Borrowed { get; set; }

        /// <summary>Gets or sets the consistency problems, or an empty string if there are none.</summary>
        public string Issues { get; set; }

        /// <summary>Gets or sets the number of tracks.</summary>
        public int TrackCount { get; set; }

    }


    /// <summary>
    /// Groups tracks into album rows and runs the consistency checks.
    /// </summary>
    /// <remarks>
    /// The album key is <c>Album Artist (auto)</c> + <c>Album</c> + Media, compared exactly, so a CD and a vinyl copy
    /// are separate rows and differently spelled names stay visible as separate rows.
    /// </remarks>
    internal static class AlbumBuilder
    {

        /// <summary>The text shown for an empty artist, album or media.</summary>
        public const string None = "(none)";


        /// <summary>
        /// Builds the album rows, sorted by artist, album and media.
        /// </summary>
        /// <param name="tracks">The tracks.</param>
        /// <returns>The album rows.</returns>
        /// <exception cref="ArgumentNullException">tracks</exception>
        public static IReadOnlyList<AlbumRow> Build(IEnumerable<TrackInfo> tracks)
        {
            if (tracks is null) throw new ArgumentNullException(nameof(tracks));

            return tracks
                .GroupBy(t => (Artist: OrNone(t.AlbumArtist), Album: OrNone(t.Album), Media: OrNone(t.Media)))
                .Select(g => CreateRow(g.Key.Artist, g.Key.Album, g.Key.Media, g.ToList()))
                .OrderBy(r => r.Artist, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(r => r.Album, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(r => r.Media, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }


        private static AlbumRow CreateRow(string artist, string album, string media, IReadOnlyList<TrackInfo> tracks)
        {
            var issues = new List<string>();
            var years = tracks
                .GroupBy(t => t.Year ?? string.Empty)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => g.Key, StringComparer.Ordinal)
                .ToList();
            var borrowedCount = tracks.Count(t => t.Borrowed);

            if (years.Count > 1)
            {
                var list = string.Join(", ", years.Select(g => (g.Key.Length == 0) ? "none" : g.Key).OrderBy(s => s, StringComparer.Ordinal));

                issues.Add($"Year differs between tracks ({list})");
            }

            if ((borrowedCount > 0) && (borrowedCount < tracks.Count))
                issues.Add($"Borrowed on {borrowedCount} of {tracks.Count} tracks");

            if (media.Contains(" + "))
                issues.Add("Tracks in more than one source playlist");

            return new AlbumRow
            {
                Artist = artist,
                Album = album,
                Year = years.Select(g => g.Key).FirstOrDefault(y => y.Length > 0) ?? string.Empty,
                Media = media,
                Borrowed = borrowedCount > 0,
                Issues = string.Join("; ", issues),
                TrackCount = tracks.Count,
            };
        }


        private static string OrNone(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? None : value.Trim();
        }

    }

}
