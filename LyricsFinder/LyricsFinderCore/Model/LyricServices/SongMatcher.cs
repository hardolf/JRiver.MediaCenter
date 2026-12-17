// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder.Model.LyricServices
{

    /// <summary>
    /// Compares the artist and title found by a lyric service with those of a Media Center item.
    /// </summary>
    /// <remarks>
    /// For the services that answer with other songs too, when they do not have the one asked for.
    /// </remarks>
    [ComVisible(false)]
    public static class SongMatcher
    {

        // A note about the recording, which does not change the lyric: "(Remastered 2011)", "[Live]", "(w/ Cass Elliot)" or " - 2011 Remaster".
        // A CD number, e.g. "(CD 1)", is a note too, as it only tells where the song is.
        // Other additions, e.g. "(Part 2)", are part of the title.
        private const string _noteWords = @"(?:\b(?:remaster(?:ed)?|live|mono|stereo|version|edit|mix|remix|feat|ft|featuring|explicit|bonus track|cd\s*\d+)\b|\bw/)";

        private static readonly Regex _recordingNoteRegex = new Regex(
            $@"\s*\([^)]*{_noteWords}[^)]*\)|\s*\[[^\]]*{_noteWords}[^\]]*\]|\s+-\s+.*{_noteWords}.*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        // The ways to write a part number in a normalized title: "part 1", "part1", "pt 1" and "pt1"
        private static readonly Regex _partNumberRegex = new Regex(@"\b(?:part|pt) ?(\d+)\b", RegexOptions.CultureInvariant | RegexOptions.Compiled);


        /// <summary>
        /// Determines whether one of the artists is the other one, or is named in it, e.g. "ABBA" and "ABBA/ABBA".
        /// </summary>
        /// <param name="foundArtist">The artist from the lyric service.</param>
        /// <param name="itemArtist">The artist of the Media Center item.</param>
        /// <returns><c>true</c> if the artists match; <c>false</c> if not, or if one of them is empty.</returns>
        public static bool IsArtistMatch(string foundArtist, string itemArtist)
        {
            var a = $" {Normalize(foundArtist)} ";
            var b = $" {Normalize(itemArtist)} ";

            if ((a.Trim().Length == 0) || (b.Trim().Length == 0))
                return false;

            // The spaces make it whole words only, so "Queen" is not found in "Queensryche"
            return a.Contains(b) || b.Contains(a);
        }


        /// <summary>
        /// Determines whether the titles are the same, apart from a note about the recording and the way a part number
        /// is written, e.g. "(Part 1)", "(Part1)" or "(Pt. 1)".
        /// </summary>
        /// <param name="foundTitle">The title from the lyric service.</param>
        /// <param name="itemTitle">The title of the Media Center item.</param>
        /// <returns><c>true</c> if the titles match; <c>false</c> if not, or if one of them is empty.</returns>
        public static bool IsTitleMatch(string foundTitle, string itemTitle)
        {
            var a = NormalizeTitle(foundTitle);
            var b = NormalizeTitle(itemTitle);

            return (a.Length > 0) && (a == b);
        }


        /// <summary>
        /// Normalizes the title without a note about the recording, and with part numbers written in one way.
        /// </summary>
        /// <param name="title">The title.</param>
        private static string NormalizeTitle(string title)
        {
            return _partNumberRegex.Replace(Normalize(RemoveRecordingNote(title)), "part $1");
        }


        /// <summary>
        /// Removes a note about the recording from the title, e.g. "(Live)". Use it in the search too, as a service may
        /// find nothing with the note.
        /// </summary>
        /// <param name="title">The title.</param>
        /// <returns>The trimmed title without the note; the whole title if there is nothing else in it.</returns>
        public static string RemoveRecordingNote(string title)
        {
            var whole = (title ?? string.Empty).Trim();
            var ret = _recordingNoteRegex.Replace(whole, string.Empty).Trim();

            return (ret.Length > 0) ? ret : whole;
        }


        /// <summary>
        /// Reduces the text to lower case words with single spaces between them, without accents and punctuation.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The words; a text without any letters or digits is only trimmed.</returns>
        public static string Normalize(string text)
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
