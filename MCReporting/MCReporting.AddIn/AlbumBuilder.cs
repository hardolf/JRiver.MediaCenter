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

        /// <summary>Gets or sets the year, or the range <c>first-last</c> if the tracks have several; empty if none has one.</summary>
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
            var borrowedCount = tracks.Count(t => t.Borrowed);

            // Gaps in the tagging; the report is also a check of the Media Center data
            if (artist == None)
                issues.Add("Artist missing");

            if (album == None)
                issues.Add("Album missing");

            if (media == None)
                issues.Add("In no source playlist");

            AddYearIssues(tracks, issues);

            if ((borrowedCount > 0) && (borrowedCount < tracks.Count))
                issues.Add($"Borrowed on {borrowedCount} of {tracks.Count} tracks");

            if (media.Contains(" + "))
                issues.Add("Tracks in more than one source playlist");

            return new AlbumRow
            {
                Artist = artist,
                Album = album,
                Year = YearRange(tracks),
                Media = media,
                Borrowed = borrowedCount > 0,
                Issues = string.Join("; ", issues),
                TrackCount = tracks.Count,
            };
        }


        /// <summary>
        /// Adds the year problems. Different years on different tracks are fine, since a compilation or a tape has
        /// them; a single track that differs from all the others, year 0, and a year missing on only some tracks are not.
        /// </summary>
        private static void AddYearIssues(IReadOnlyList<TrackInfo> tracks, List<string> issues)
        {
            var missing = tracks.Count(t => YearOf(t).Length == 0);
            var zero = tracks.Count(t => YearOf(t) == "0");
            var years = tracks
                .Select(YearOf)
                .Where(IsValidYear)
                .GroupBy(y => y)
                .OrderBy(g => g.Count())
                .ToList();

            if ((missing > 0) && (missing < tracks.Count))
                issues.Add($"Year missing on {missing} of {tracks.Count} tracks");

            if (zero > 0)
                issues.Add((zero == 1) ? "Year 0 on 1 track" : $"Year 0 on {zero} tracks");

            // Two years where one of them is on a single track, among at least three tracks; with two tracks, neither is the odd one
            var dated = years.Sum(g => g.Count());

            if ((years.Count == 2) && (years[0].Count() == 1) && (dated >= 3))
                issues.Add($"Year differs on 1 of {dated} tracks ({years[0].Key})");
        }


        /// <summary>
        /// Gets the year, or the range <c>first-last</c> when the tracks have several. Missing years and year 0 are left out.
        /// </summary>
        private static string YearRange(IReadOnlyList<TrackInfo> tracks)
        {
            // Years are four digits, so ordinal order is numeric order
            var years = tracks.Select(YearOf).Where(IsValidYear).Distinct().OrderBy(y => y, StringComparer.Ordinal).ToList();

            switch (years.Count)
            {
                case 0: return string.Empty;
                case 1: return years[0];
                default: return $"{years[0]}-{years[years.Count - 1]}";
            }
        }


        private static string YearOf(TrackInfo track)
        {
            return (track.Year ?? string.Empty).Trim();
        }


        private static bool IsValidYear(string year)
        {
            return (year.Length > 0) && (year != "0");
        }


        private static string OrNone(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? None : value.Trim();
        }

    }

}
