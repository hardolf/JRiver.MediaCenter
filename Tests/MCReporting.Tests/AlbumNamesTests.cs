// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.MCReporting.Tests
{

    /// <summary>
    /// Tests of <see cref="AlbumNames"/>.
    /// </summary>
    [TestClass]
    public class AlbumNamesTests
    {

        private static AlbumRow Album(string album, string artist = "Eagles", string media = "CD")
            => new AlbumRow { Artist = artist, Album = album, Media = media };


        [TestMethod]
        [DataRow("The Beatles", "beatles")]
        [DataRow("  AC/DC ", "ac dc")]
        [DataRow("Sgt. Pepper's Lonely Hearts Club Band", "sgt pepper s lonely hearts club band")]
        [DataRow("Rockin’", "rockin")]
        [DataRow("Mark Knopfler & Emmylou Harris", "mark knopfler and emmylou harris")]
        [DataRow("Lasse Og Mathilde", "lasse and mathilde")]
        [DataRow("Slàinte Mhath", "slainte mhath")]
        [DataRow("Små Giganter", "sma giganter")]
        [DataRow("Andy Etta", "andy etta")]
        [DataRow("E.T.", "e t")]
        [DataRow(null, "")]
        public void Normalize_KeepsLettersAndDigits_WithoutLeadingThe(string name, string expected)
        {
            Assert.AreEqual(expected, AlbumNames.Normalize(name));
        }


        [TestMethod]
        [DataRow("Long Road Out Of Eden (CD 1)", "Long Road Out Of Eden", "(CD 1)", 1)]
        [DataRow("Live in Boston (Disc 3)", "Live in Boston", "(Disc 3)", 3)]
        [DataRow("Just One Night (lp2)", "Just One Night", "(lp2)", 2)]
        [DataRow("Elvis Presley's Greatest Hits (MC 12)", "Elvis Presley's Greatest Hits", "(MC 12)", 12)]
        [DataRow("The Traveling Wilburys Collection (Vol 1)", "The Traveling Wilburys Collection (Vol 1)", "", 0)]
        [DataRow("(CD 1)", "(CD 1)", "", 0)]
        public void SplitDisc_TakesTheDiscOffTheEnd(string title, string expected, string disc, int number)
        {
            Assert.AreEqual(expected, AlbumNames.SplitDisc(title, out var actualDisc, out var actualNumber));
            Assert.AreEqual(disc, actualDisc);
            Assert.AreEqual(number, actualNumber);
        }


        [TestMethod]
        [DataRow("Count the Ways - Remastered", "Count the Ways")]
        [DataRow("Long distance - Bonus CD", "Long distance")]
        [DataRow("Shine on (Deluxe)", "Shine on")]
        [DataRow("Gold (Single)", "Gold")]
        [DataRow("Reckoning - The Album (2009 Deluxe Edition) (CD 1)", "Reckoning - The Album")]
        [DataRow("Profile (Best Of Emmylou Harris)", "Profile (Best Of Emmylou Harris)")]
        [DataRow("(Deluxe)", "(Deluxe)")]
        [DataRow("Remastered", "Remastered")]
        public void LookupTitle_LeavesOutDiscAndEdition(string title, string expected)
        {
            Assert.AreEqual(expected, AlbumNames.LookupTitle(title));
        }


        [TestMethod]
        [DataRow("Mark Knopfler And Emmylou Harris", "Mark Knopfler Emmylou Harris")]
        [DataRow("Lasse & Mathilde", "Lasse Mathilde")]
        [DataRow("The Best Of B. B. King", "The Best Of B.B. King")]
        [DataRow("The Dark Side Of The Moon", "The Dark Side Of The Moon")]
        [DataRow("And", "And")]
        public void SearchText_LeavesOutAnd_AndJoinsInitials(string name, string expected)
        {
            Assert.AreEqual(expected, AlbumNames.SearchText(name));
        }


        [TestMethod]
        [DataRow("(Multiple Artists)", true)]
        [DataRow("various artists", true)]
        [DataRow(" VA ", true)]
        [DataRow("Bob Dylan", false)]
        [DataRow(null, false)]
        public void IsCompilation_KnowsTheNamesForSeveralArtists(string artist, bool expected)
        {
            Assert.AreEqual(expected, AlbumNames.IsCompilation(artist));
        }


        [TestMethod]
        public void LaterDiscs_PointToTheFirstDiscOfTheirSet()
        {
            var first = Album("Eden (CD 1)");
            var second = Album("Eden (CD 2)");
            var later = AlbumNames.LaterDiscs(new[]
            {
                second, first, Album("Eden (CD 2)", media: "Vinyl"), Album("Eden (CD 2)", "Others"), Album("Eden"), Album("Other (Disc 2)"),
            });

            Assert.AreEqual(second.PriceKey, later.Keys.Single());
            Assert.AreSame(first, later[second.PriceKey]);
        }


        [TestMethod]
        public void LaterDiscs_StartAtTheLowestDiscThereIs()
        {
            var later = AlbumNames.LaterDiscs(new[] { Album("Eden (CD 10)"), Album("Eden (CD 3)") });

            Assert.AreEqual("Eden (CD 3)", later.Values.Single().Album);
        }

    }

}