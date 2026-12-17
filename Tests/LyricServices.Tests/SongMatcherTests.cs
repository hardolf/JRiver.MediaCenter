// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using MediaCenter.LyricsFinder.Model.LyricServices;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.LyricsFinder.ServiceTests
{

    /// <summary>
    /// Unit tests of <see cref="SongMatcher"/>.
    /// </summary>
    [TestClass]
    public class SongMatcherTests
    {

        [TestMethod]
        [DataRow("Do You Believe in Magic (w/ Barry McGuire & The Mamas & The Papas)", "Do You Believe in Magic")]
        [DataRow("California Dreamin' (Live at Monterey)", "California Dreamin'")]
        [DataRow("Creeque Alley (Mono Version)", "Creeque Alley")]
        [DataRow("Sultans of Swing - 1996 Remaster", "Sultans of Swing")]
        [DataRow("Another Brick in the Wall (Part 2)", "Another Brick in the Wall (Part 2)")]
        [DataRow("Song (CD 1)", "Song")]
        [DataRow("Song [CD1]", "Song")]
        [DataRow("Song - CD 2", "Song")]
        [DataRow("CD 1", "CD 1")]
        [DataRow("Song (CD)", "Song (CD)")]
        [DataRow("Live and Let Die", "Live and Let Die")]
        [DataRow("(Live)", "(Live)")]
        [DataRow(" Title ", "Title")]
        [DataRow(null, "")]
        public void RecordingNote_IsRemoved(string title, string expected)
        {
            Assert.AreEqual(expected, SongMatcher.RemoveRecordingNote(title));
        }


        [TestMethod]
        [DataRow("Song (Part 1)", "Song (Part1)", true)]
        [DataRow("Song (Part 1)", "Song (Pt. 1)", true)]
        [DataRow("Song, Pt.1", "Song (part 1)", true)]
        [DataRow("Song (Part 1)", "Song (Part 2)", false)]
        [DataRow("Song (Part 1)", "Song (Part 11)", false)]
        [DataRow("Song (Part 1)", "Song", false)]
        [DataRow("Apart 1", "Apt 1", false)]
        [DataRow("Song (Part 1) (CD 2)", "Song (Part1)", true)]
        public void PartNumber_MustMatch_HoweverItIsWritten(string foundTitle, string itemTitle, bool expected)
        {
            Assert.AreEqual(expected, SongMatcher.IsTitleMatch(foundTitle, itemTitle));
        }

    }

}
