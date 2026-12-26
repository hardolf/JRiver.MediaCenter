// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;


namespace MediaCenter.SharedComponents
{

    /// <summary>
    /// Finds text in a text the way an editor's find does: from a position, forward or backward, starting over at the
    /// other end when nothing is found before it (2026-12-25).
    /// </summary>
    public static class TextSearch
    {

        /// <summary>
        /// Finds the first occurrence of <paramref name="findText"/> at or after <paramref name="startIndex"/>, or else the
        /// first one from the beginning of the text.
        /// </summary>
        /// <param name="text">The text to search.</param>
        /// <param name="findText">The text to find.</param>
        /// <param name="startIndex">The position to search from, typically the end of the selection.</param>
        /// <param name="isMatchCase">if set to <c>true</c> the case must match; else it is ignored.</param>
        /// <returns>The index of the occurrence, or -1 if there is none.</returns>
        public static int FindNext(string text, string findText, int startIndex, bool isMatchCase)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(findText)) return -1;

            var start = Math.Max(0, Math.Min(startIndex, text.Length));
            var idx = text.IndexOf(findText, start, GetComparison(isMatchCase));

            return (idx >= 0) ? idx : text.IndexOf(findText, 0, GetComparison(isMatchCase));
        }


        /// <summary>
        /// Finds the last occurrence of <paramref name="findText"/> that ends at or before <paramref name="endIndex"/>, or
        /// else the last one in the text.
        /// </summary>
        /// <param name="text">The text to search.</param>
        /// <param name="findText">The text to find.</param>
        /// <param name="endIndex">The position to search back from, typically the start of the selection.</param>
        /// <param name="isMatchCase">if set to <c>true</c> the case must match; else it is ignored.</param>
        /// <returns>The index of the occurrence, or -1 if there is none.</returns>
        public static int FindPrevious(string text, string findText, int endIndex, bool isMatchCase)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(findText)) return -1;

            var end = Math.Max(0, Math.Min(endIndex, text.Length));
            var idx = (end >= findText.Length)
                ? text.LastIndexOf(findText, end - 1, end, GetComparison(isMatchCase))
                : -1;

            return (idx >= 0) ? idx : text.LastIndexOf(findText, GetComparison(isMatchCase));
        }


        /// <summary>
        /// Finds all occurrences of <paramref name="findText"/>, without overlaps, from the beginning of the text.
        /// </summary>
        /// <param name="text">The text to search.</param>
        /// <param name="findText">The text to find.</param>
        /// <param name="isMatchCase">if set to <c>true</c> the case must match; else it is ignored.</param>
        /// <returns>The indexes of the occurrences in ascending order; empty if there are none.</returns>
        public static IList<int> FindAll(string text, string findText, bool isMatchCase)
        {
            var ret = new List<int>();

            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(findText)) return ret;

            var idx = text.IndexOf(findText, 0, GetComparison(isMatchCase));

            while (idx >= 0)
            {
                ret.Add(idx);
                idx = (idx + findText.Length < text.Length)
                    ? text.IndexOf(findText, idx + findText.Length, GetComparison(isMatchCase))
                    : -1;
            }

            return ret;
        }


        /// <summary>
        /// Determines whether a text, typically the selection, is the find text.
        /// </summary>
        /// <param name="text">The text, e.g. the selected text.</param>
        /// <param name="findText">The text to find.</param>
        /// <param name="isMatchCase">if set to <c>true</c> the case must match; else it is ignored.</param>
        /// <returns><c>true</c> if the texts are equal; else <c>false</c>, also if the find text is empty.</returns>
        public static bool IsMatch(string text, string findText, bool isMatchCase)
        {
            if (string.IsNullOrEmpty(findText)) return false;

            return string.Equals(text, findText, GetComparison(isMatchCase));
        }


        // Ordinal, so that an occurrence is always exactly as long as the find text, which the caller selects
        private static StringComparison GetComparison(bool isMatchCase)
        {
            return isMatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        }

    }

}
