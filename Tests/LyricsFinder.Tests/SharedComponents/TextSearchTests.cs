// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System.Linq;

using MediaCenter.SharedComponents;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.LyricsFinder.Tests.SharedComponents
{

    /// <summary>
    /// Unit tests of <see cref="TextSearch"/>, the find logic of the lyrics window's find panel.
    /// </summary>
    [TestClass]
    public class TextSearchTests
    {

        private const string Lyric = "All the leaves are brown\r\nAnd the sky is gray\r\nall the leaves";


        [TestMethod]
        public void FindNext_FromStart_FindsFirst()
        {
            Assert.AreEqual(0, TextSearch.FindNext(Lyric, "all", 0, false));
        }


        [TestMethod]
        public void FindNext_AfterFirst_FindsSecond()
        {
            Assert.AreEqual(Lyric.LastIndexOf("all", System.StringComparison.Ordinal), TextSearch.FindNext(Lyric, "all", 3, false));
        }


        [TestMethod]
        public void FindNext_PastLast_StartsOver()
        {
            Assert.AreEqual(Lyric.IndexOf("leaves", System.StringComparison.Ordinal), TextSearch.FindNext(Lyric, "leaves", Lyric.Length - 2, false));
        }


        [TestMethod]
        public void FindNext_MatchCase_SkipsOtherCase()
        {
            Assert.AreEqual(Lyric.LastIndexOf("all", System.StringComparison.Ordinal), TextSearch.FindNext(Lyric, "all", 0, true));
        }


        [TestMethod]
        public void FindNext_NotThere_ReturnsMinusOne()
        {
            Assert.AreEqual(-1, TextSearch.FindNext(Lyric, "winter", 0, false));
        }


        [TestMethod]
        public void FindNext_EmptyTexts_ReturnMinusOne()
        {
            Assert.AreEqual(-1, TextSearch.FindNext(string.Empty, "x", 0, false));
            Assert.AreEqual(-1, TextSearch.FindNext(Lyric, string.Empty, 0, false));
            Assert.AreEqual(-1, TextSearch.FindNext(null, "x", 0, false));
        }


        [TestMethod]
        public void FindNext_StartOutOfRange_IsClamped()
        {
            Assert.AreEqual(0, TextSearch.FindNext(Lyric, "All", -5, true));
            Assert.AreEqual(0, TextSearch.FindNext(Lyric, "All", Lyric.Length + 5, true));
        }


        [TestMethod]
        public void FindPrevious_BeforeLast_FindsFirst()
        {
            var last = Lyric.LastIndexOf("leaves", System.StringComparison.Ordinal);

            Assert.AreEqual(Lyric.IndexOf("leaves", System.StringComparison.Ordinal), TextSearch.FindPrevious(Lyric, "leaves", last, false));
        }


        [TestMethod]
        public void FindPrevious_BeforeFirst_StartsOverAtEnd()
        {
            Assert.AreEqual(Lyric.LastIndexOf("leaves", System.StringComparison.Ordinal), TextSearch.FindPrevious(Lyric, "leaves", 0, false));
        }


        [TestMethod]
        public void FindPrevious_OccurrenceMustEndBeforeIndex()
        {
            // "All" at 0 ends at 3, so searching back from 2 does not find it, and starts over at the end instead
            Assert.AreEqual(Lyric.LastIndexOf("all", System.StringComparison.OrdinalIgnoreCase), TextSearch.FindPrevious(Lyric, "all", 2, false));
            Assert.AreEqual(0, TextSearch.FindPrevious(Lyric, "all", 3, false));
        }


        [TestMethod]
        public void FindAll_FindsEveryOccurrence()
        {
            var indexes = TextSearch.FindAll(Lyric, "the", false);

            Assert.AreEqual(3, indexes.Count);
            Assert.IsTrue(indexes.SequenceEqual(indexes.OrderBy(i => i)));
        }


        [TestMethod]
        public void FindAll_NoOverlaps()
        {
            Assert.AreEqual(2, TextSearch.FindAll("aaaa", "aa", false).Count);
        }


        [TestMethod]
        public void FindAll_NotThere_IsEmpty()
        {
            Assert.AreEqual(0, TextSearch.FindAll(Lyric, "winter", false).Count);
        }


        [TestMethod]
        public void IsMatch_ComparesCaseAsAsked()
        {
            Assert.IsTrue(TextSearch.IsMatch("Brown", "brown", false));
            Assert.IsFalse(TextSearch.IsMatch("Brown", "brown", true));
            Assert.IsFalse(TextSearch.IsMatch("Brown", string.Empty, false));
        }

    }

}
