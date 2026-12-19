// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using MediaCenter.LyricsFinder.Model.LyricServices;
using MediaCenter.McWs;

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


        [TestMethod]
        [DataRow("The Rolling Stones", "(I Can't Get No) Satisfaction", "The Rolling Stones", "Satisfaction")]
        [DataRow("Prince (and the Revolution)", "Purple Rain", "Prince", "Purple Rain")]
        [DataRow("Pink Floyd", "Another Brick in the Wall (Part 2) (Extended)", "Pink Floyd", "Another Brick in the Wall (Part 2)")]
        [DataRow("Pink Floyd", "(Pt. 2) Another Brick [Demo]", "Pink Floyd", "Another Brick (Pt. 2)")]
        [DataRow("Artist", "A (x) B", "Artist", "A B")]
        public void GetRetryItem_WhenWhatIsSentChanges_RemovesParenthesizedTextButKeepsTheParts(string artist, string title, string expectedArtist, string expectedTitle)
        {
            var item = new McMplItem { Artist = artist, Album = "Album (Deluxe)", Name = title };

            var retry = SongMatcher.GetRetryItem(item);

            Assert.IsNotNull(retry);
            Assert.AreEqual(expectedArtist, retry.Artist);
            Assert.AreEqual(expectedTitle, retry.Name);
            Assert.AreEqual("Album (Deluxe)", retry.Album, "The album is kept, as some services use it to choose.");
            Assert.AreEqual(title, item.Name, "The item itself is not changed.");
        }


        [TestMethod]
        [DataRow("ABBA", "Album (Deluxe)", "Waterloo")]
        [DataRow("The Mamas & The Papas", "Album", "California Dreamin' (Live at Monterey)")]
        [DataRow("Pink Floyd", "Album", "Another Brick in the Wall (Part 2)")]
        [DataRow("Pink Floyd", "Album", "Another Brick in the Wall (Part 2) [Remastered]")]
        [DataRow("Pink Floyd", "Album", "Another Brick in the Wall (Part 2) (Remix)")]
        [DataRow("Artist", "Album", "(Untitled)")]
        [DataRow(null, null, "Song")]
        public void GetRetryItem_WhenWhatIsSentIsTheSame_ReturnsNull(string artist, string album, string title)
        {
            var item = new McMplItem { Artist = artist, Album = album, Name = title };

            Assert.IsNull(SongMatcher.GetRetryItem(item));
        }

    }

}
