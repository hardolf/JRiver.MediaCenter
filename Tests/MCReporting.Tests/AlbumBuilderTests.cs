// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.MCReporting.Tests
{

    /// <summary>
    /// Tests of <see cref="AlbumBuilder"/>.
    /// </summary>
    [TestClass]
    public class AlbumBuilderTests
    {

        private static TrackInfo Track(int id, string artist, string album, string year, string media, bool borrowed = false, string folder = "")
            => new TrackInfo { Id = id, AlbumArtist = artist, Album = album, Year = year, Media = media, Borrowed = borrowed, Folder = folder };


        [TestMethod]
        public void Build_WithoutMedia_TwoCopiesInTwoFolders_GiveTwoRows()
        {
            var rows = AlbumBuilder.Build(new[]
            {
                Track(1, "Artist", "Album", "1975", "", folder: @"D:\Music\CD\Artist\Album\"),
                Track(2, "Artist", "Album", "1975", "", folder: @"D:\Music\CD\Artist\Album\"),
                Track(3, "Artist", "Album", "1975", "", folder: @"D:\Music\Vinyl\Artist\Album\"),
            }, OptionalColumns.Borrowed);

            Assert.AreEqual(2, rows.Count);
            Assert.IsTrue(rows.All(r => r.Media.Length == 0));
            Assert.IsTrue(rows.All(r => r.Issues.Length == 0), "No media issues when the Media column is not used.");
        }


        [TestMethod]
        public void Build_WithoutMedia_DiscFoldersOfOneAlbum_GiveOneRow()
        {
            var rows = AlbumBuilder.Build(new[]
            {
                Track(1, "A", "B", "1975", "", folder: @"D:\Music\A\B\CD1\"),
                Track(2, "A", "B", "1975", "", folder: @"D:\Music\A\B\cd 2\"),
                Track(3, "A", "B", "1975", "", folder: @"D:\Music\A\B\Disc 3"),
                Track(4, "A", "B", "1975", "", folder: @"D:\Music\A\b\Disk4\"),
            }, OptionalColumns.None);

            Assert.AreEqual(4, rows.Single().TrackCount);
        }


        [TestMethod]
        public void Build_WithMedia_IgnoresTheFolder()
        {
            var rows = AlbumBuilder.Build(new[]
            {
                Track(1, "A", "B", "1975", "CD", folder: @"D:\One\"),
                Track(2, "A", "B", "1975", "CD", folder: @"D:\Two\"),
            });

            Assert.AreEqual(1, rows.Count);
        }


        [TestMethod]
        public void Build_WithoutBorrowed_IsNeverBorrowed_AndHasNoBorrowedIssue()
        {
            var row = AlbumBuilder.Build(new[]
            {
                Track(1, "A", "B", "1980", "CD", borrowed: true),
                Track(2, "A", "B", "1980", "CD"),
            }, OptionalColumns.Media).Single();

            Assert.IsFalse(row.Borrowed);
            Assert.AreEqual(string.Empty, row.Issues);
        }


        [TestMethod]
        public void AlbumFolder_DropsDiscFolderAndTrailingSeparator()
        {
            Assert.AreEqual(@"D:\Music\A\B", AlbumBuilder.AlbumFolder(@"D:\Music\A\B\CD 2\"));
            Assert.AreEqual(@"D:\Music\A\B", AlbumBuilder.AlbumFolder(@"D:\Music\A\B\"));
            Assert.AreEqual(@"D:\Music\A\CD Singles", AlbumBuilder.AlbumFolder(@"D:\Music\A\CD Singles\"), "Only a disc number makes a disc folder.");
            Assert.AreEqual(string.Empty, AlbumBuilder.AlbumFolder(null));
        }


        [TestMethod]
        public void Build_SameAlbumOnTwoMedia_GivesTwoRows()
        {
            var rows = AlbumBuilder.Build(new[]
            {
                Track(1, "Artist", "Album", "1975", "CD"),
                Track(2, "Artist", "Album", "1975", "CD"),
                Track(3, "Artist", "Album", "1975", "Vinyl"),
            });

            Assert.AreEqual(2, rows.Count);
            Assert.AreEqual(2, rows.Single(r => r.Media == "CD").TrackCount);
            Assert.IsTrue(rows.All(r => r.Issues.Length == 0));
        }


        [TestMethod]
        public void Build_YearsSpread_IsNoIssue_AndShowsTheRange()
        {
            var row = AlbumBuilder.Build(new[]
            {
                Track(1, "A", "B", "1978", "CD"),
                Track(2, "A", "B", "1965", "CD"),
                Track(3, "A", "B", "1965", "CD"),
                Track(4, "A", "B", "1978", "CD"),
                Track(5, "A", "B", "1970", "CD"),
            }).Single();

            Assert.AreEqual("1965-1978", row.Year);
            Assert.AreEqual(string.Empty, row.Issues);
        }


        [TestMethod]
        public void Build_OneTrackWithAnotherYear_ReportsIssue()
        {
            var row = AlbumBuilder.Build(new[]
            {
                Track(1, "A", "B", "1963", "CD"),
                Track(2, "A", "B", "1999", "CD"),
                Track(3, "A", "B", "1999", "CD"),
            }).Single();

            Assert.AreEqual("1963-1999", row.Year);
            Assert.AreEqual("Year differs on 1 of 3 tracks (1963)", row.Issues);
        }


        [TestMethod]
        public void Build_TwoTracksWithTwoYears_IsNoIssue()
        {
            var row = AlbumBuilder.Build(new[]
            {
                Track(1, "A", "B", "1956", "78"),
                Track(2, "A", "B", "1957", "78"),
            }).Single();

            Assert.AreEqual("1956-1957", row.Year);
            Assert.AreEqual(string.Empty, row.Issues);
        }


        [TestMethod]
        public void Build_YearZero_ReportsIssue_AndIsLeftOutOfTheYear()
        {
            var row = AlbumBuilder.Build(new[]
            {
                Track(1, "A", "B", "0", "CD"),
                Track(2, "A", "B", "2009", "CD"),
                Track(3, "A", "B", "2009", "CD"),
            }).Single();

            Assert.AreEqual("2009", row.Year);
            Assert.AreEqual("Year 0 on 1 track", row.Issues);
        }


        [TestMethod]
        public void Build_YearMissingOnSomeTracks_ReportsIssue_AndKeepsTheYear()
        {
            var row = AlbumBuilder.Build(new[]
            {
                Track(1, "A", "B", "", "CD"),
                Track(2, "A", "B", "", "CD"),
                Track(3, "A", "B", "1980", "CD"),
            }).Single();

            Assert.AreEqual("1980", row.Year);
            Assert.AreEqual("Year missing on 2 of 3 tracks", row.Issues);
        }


        [TestMethod]
        public void Build_YearMissingOnAllTracks_IsNoIssue()
        {
            var row = AlbumBuilder.Build(new[]
            {
                Track(1, "A", "B", "", "CD"),
                Track(2, "A", "B", "", "CD"),
            }).Single();

            Assert.AreEqual(string.Empty, row.Year);
            Assert.AreEqual(string.Empty, row.Issues);
        }


        [TestMethod]
        public void Build_BorrowedOnSomeTracks_ReportsIssue_AndCountsAsBorrowed()
        {
            var row = AlbumBuilder.Build(new[]
            {
                Track(1, "A", "B", "1980", "CD", borrowed: true),
                Track(2, "A", "B", "1980", "CD"),
            }).Single();

            Assert.IsTrue(row.Borrowed);
            Assert.AreEqual("Borrowed on 1 of 2 tracks", row.Issues);
        }


        [TestMethod]
        public void Build_EmptyValues_BecomeNone_AndAreReported()
        {
            var row = AlbumBuilder.Build(new[] { Track(1, " ", "", "", AlbumBuilder.None) }).Single();

            Assert.AreEqual(AlbumBuilder.None, row.Artist);
            Assert.AreEqual(AlbumBuilder.None, row.Album);
            Assert.AreEqual(AlbumBuilder.None, row.Media);
            Assert.AreEqual(string.Empty, row.Year);
            Assert.AreEqual("Artist missing; Album missing; No media", row.Issues);
        }


        [TestMethod]
        public void Build_TrackWithTwoMedia_ReportsIssue()
        {
            var row = AlbumBuilder.Build(new[] { Track(1, "A", "B", "1980", "CD + Vinyl") }).Single();

            Assert.AreEqual("More than one media", row.Issues);
        }


        [TestMethod]
        public void Build_SortsByArtistThenAlbumThenMedia()
        {
            var rows = AlbumBuilder.Build(new[]
            {
                Track(1, "b", "x", "", "CD"),
                Track(2, "A", "y", "", "Vinyl"),
                Track(3, "A", "y", "", "CD"),
                Track(4, "A", "x", "", "CD"),
            });

            CollectionAssert.AreEqual(new[] { "A|x|CD", "A|y|CD", "A|y|Vinyl", "b|x|CD" },
                rows.Select(r => $"{r.Artist}|{r.Album}|{r.Media}").ToArray());
        }

    }

}
