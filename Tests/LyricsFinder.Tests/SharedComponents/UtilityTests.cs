// Authors: Bent, with Claude Opus 5 and Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Linq;

using MediaCenter.SharedComponents;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.LyricsFinder.Tests.SharedComponents
{

    /// <summary>
    /// Unit tests of the exception and string extensions in <see cref="Utility"/>.
    /// </summary>
    /// <remarks>
    /// <para>These tests are hermetic: no network, no data file, no user configuration.</para>
    /// <para><c>InnerExceptionChain</c> is what lets the error dialog show every failing lyric service and
    /// not just the first one, see section 5.6 of the architecture report.</para>
    /// </remarks>
    [TestClass]
    public class UtilityTests
    {

        [TestMethod]
        public void InnerExceptionChain_WithAPlainChain_ReturnsTheInnerExceptionsInOrder()
        {
            var innermost = new InvalidOperationException("Innermost");
            var middle = new NotSupportedException("Middle", innermost);
            var outer = new Exception("Outer", middle);

            var chain = outer.InnerExceptionChain().ToList();

            Assert.AreEqual(2, chain.Count);
            Assert.AreSame(middle, chain[0]);
            Assert.AreSame(innermost, chain[1]);
        }


        [TestMethod]
        public void InnerExceptionChain_WithoutAnyInnerException_ReturnsNothing()
        {
            var chain = new Exception("Alone").InnerExceptionChain().ToList();

            Assert.AreEqual(0, chain.Count);
        }


        [TestMethod]
        public void InnerExceptionChain_WithAnAggregateException_ReturnsAllOfItsInnerExceptions()
        {
            var boom1 = new InvalidOperationException("Boom 1");
            var boom2 = new NotSupportedException("Boom 2");
            var boom3 = new TimeoutException("Boom 3");
            var aggregate = new AggregateException(boom1, boom2, boom3);

            var chain = aggregate.InnerExceptionChain().ToList();

            // The plain InnerException walk would have stopped after the first one.
            Assert.AreEqual(3, chain.Count);
            Assert.AreSame(boom1, chain[0]);
            Assert.AreSame(boom2, chain[1]);
            Assert.AreSame(boom3, chain[2]);
        }


        [TestMethod]
        public void InnerExceptionChain_WithANestedAggregateException_ReturnsEveryLevel()
        {
            // This is the shape the error dialog gets when several lyric services fail on the same song.
            var innermost = new TimeoutException("Innermost");
            var boom1 = new InvalidOperationException("Boom 1", innermost);
            var boom2 = new NotSupportedException("Boom 2");
            var aggregate = new AggregateException(boom1, boom2);
            var outer = new Exception("A lyric service failed.", aggregate);

            var chain = outer.InnerExceptionChain().ToList();

            Assert.AreEqual(4, chain.Count);
            Assert.AreSame(aggregate, chain[0]);
            Assert.AreSame(boom1, chain[1]);
            Assert.AreSame(boom2, chain[2]);
            Assert.AreSame(innermost, chain[3]);
        }


        [TestMethod]
        public void InnerExceptionChain_WithNull_ThrowsBeforeItIsEnumerated()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => { _ = ((Exception)null).InnerExceptionChain(); });
        }


        // Contains(string, IEnumerable<string>) and SplitToTrimmedList guard the "No lyrics search filter" option.
        // An empty filter used to become [""], which every lyric contains, so Search all ignored
        // "Skip existing lyrics" and searched every song again.

        [TestMethod]
        public void Contains_WithAListHoldingOnlyAnEmptyString_ReturnsFalse()
        {
            Assert.IsFalse("Some real lyrics".Contains(new List<string> { string.Empty }));
        }


        [TestMethod]
        public void Contains_WithBlankEntries_IgnoresThem()
        {
            Assert.IsFalse("Some real lyrics".Contains(new List<string> { " ", "	", null }));
        }


        [TestMethod]
        public void Contains_WithAnEmptyList_ReturnsFalse()
        {
            Assert.IsFalse("Some real lyrics".Contains(new List<string>()));
        }


        [TestMethod]
        public void Contains_WithAMatchingEntry_IsNotCaseSensitive()
        {
            Assert.IsTrue("Sorry, no lyrics found for this song".Contains(new List<string> { "", "No Lyrics Found" }));
        }


        [TestMethod]
        public void Contains_WithNullList_Throws()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => { _ = "Some real lyrics".Contains((IEnumerable<string>)null); });
        }


        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("   ")]
        [DataRow(" , ; ,")]
        public void SplitToTrimmedList_WithNoRealEntries_ReturnsAnEmptyList(string input)
        {
            Assert.AreEqual(0, input.SplitToTrimmedList(',', ';').Count);
        }


        [TestMethod]
        public void SplitToTrimmedList_WithSpacesAroundEntries_TrimsThem()
        {
            var list = "No Lyrics Found, Instrumental ;;Unknown".SplitToTrimmedList(',', ';');

            CollectionAssert.AreEqual(new[] { "No Lyrics Found", "Instrumental", "Unknown" }, list);
        }


        // RedactQuery keeps API keys and tokens out of error messages and logs.

        [TestMethod]
        [DataRow("http://api.musixmatch.com/ws/1.1/track.search?apikey=0123abcd&q_artist=Abba", "http://api.musixmatch.com/ws/1.1/track.search?apikey=***&q_artist=Abba")]
        [DataRow("https://www.stands4.com/services/v2/lyrics.php?uid=1234&tokenid=SeCrEt&term=Angeles", "https://www.stands4.com/services/v2/lyrics.php?uid=***&tokenid=***&term=Angeles")]
        [DataRow("http://localhost:52199/MCWS/v1/Playlists/List?Token=abc123", "http://localhost:52199/MCWS/v1/Playlists/List?Token=***")]
        [DataRow("http://example.com/search?q=token=x&artist=Abba", "http://example.com/search?q=token=x&artist=Abba")]
        public void RedactQuery_MasksOnlyCredentialParameters(string url, string expected)
        {
            Assert.AreEqual(expected, url.RedactQuery());
        }


        [TestMethod]
        public void RedactQuery_WithUri_MasksTheKey()
        {
            var uri = new Uri("http://api.musixmatch.com/ws/1.1/track.lyrics.get?track_id=1&apikey=0123abcd");

            Assert.AreEqual("http://api.musixmatch.com/ws/1.1/track.lyrics.get?track_id=1&apikey=***", uri.RedactQuery());
        }


        [TestMethod]
        public void RedactQuery_WithNull_ReturnsEmpty()
        {
            Assert.AreEqual(string.Empty, ((string)null).RedactQuery());
            Assert.AreEqual(string.Empty, ((Uri)null).RedactQuery());
        }


        // BuildRequestUri is how every lyric service builds its request, so an artist like "Simon & Garfunkel"
        // reaches the service whole.
        [TestMethod]
        public void BuildRequestUri_EncodesReservedCharactersAndSpaces()
        {
            var uri = Utility.BuildRequestUri("http://api.example.com/search",
                ("artist", "Simon & Garfunkel"), ("track", "#1 C++ 100%"));

            Assert.AreEqual("http://api.example.com/search?artist=Simon%20%26%20Garfunkel&track=%231%20C%2B%2B%20100%25", uri.AbsoluteUri);
        }


        [TestMethod]
        public void BuildRequestUri_LeavesOutNullValues()
        {
            var uri = Utility.BuildRequestUri("http://api.example.com/search", ("artist", null), ("track", "Lions"));

            Assert.AreEqual("http://api.example.com/search?track=Lions", uri.AbsoluteUri);
        }


        [TestMethod]
        public void BuildRequestUri_KeepsAnEmptyValue()
        {
            var uri = Utility.BuildRequestUri("http://api.example.com/search", ("apikey", string.Empty), ("track", "Lions"));

            Assert.AreEqual("http://api.example.com/search?apikey=&track=Lions", uri.AbsoluteUri);
        }


        [TestMethod]
        [DataRow("http://api.example.com/search?type=lyrics","http://api.example.com/search?type=lyrics&track=Lions")]
        [DataRow("http://api.example.com/search?", "http://api.example.com/search?track=Lions")]
        [DataRow("http://api.example.com/search?type=lyrics&", "http://api.example.com/search?type=lyrics&track=Lions")]
        public void BuildRequestUri_AppendsToAnExistingQuery(string baseUrl, string expected)
        {
            var uri = Utility.BuildRequestUri(baseUrl, ("track", "Lions"));

            Assert.AreEqual(expected, uri.AbsoluteUri);
        }


        [TestMethod]
        public void BuildRequestUri_FormatsNumbersWithTheInvariantCulture()
        {
            var savedCulture = System.Threading.Thread.CurrentThread.CurrentCulture;

            try
            {
                // Danish uses a comma as decimal separator
                System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("da-DK");

                var uri = Utility.BuildRequestUri("http://api.example.com/lyrics", ("track_id", 72952844L), ("score", 1.5));

                Assert.AreEqual("http://api.example.com/lyrics?track_id=72952844&score=1.5", uri.AbsoluteUri);
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = savedCulture;
            }
        }


        [TestMethod]
        public void BuildRequestUri_WithoutParameters_ReturnsTheBaseUrl()
        {
            var uri = Utility.BuildRequestUri("http://api.example.com/search");

            Assert.AreEqual("http://api.example.com/search", uri.AbsoluteUri);
        }


        [TestMethod]
        public void BuildRequestUri_WithoutBaseUrl_Throws()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => { _ = Utility.BuildRequestUri(" ", ("track", "Lions")); });
        }


        [TestMethod]
        [DataRow("  a \t b\r\n\r\nc  ", "a b c")]
        [DataRow("abc", "abc")]
        [DataRow("   ", "")]
        public void CollapseWhitespace_CollapsesRunsAndTrims(string input, string expected)
        {
            Assert.AreEqual(expected, input.CollapseWhitespace());
        }


        [TestMethod]
        [DataRow("Lyrics by {0}. Visit {1}", "Lyrics by {0}.\r\nVisit {1}", DisplayName = "One break, one space")]
        [DataRow("Lyrics by {0}.  Visit {1}", "Lyrics by {0}. \r\nVisit {1}", DisplayName = "Stray space before the break")]
        [DataRow("Lyrics by {0}. Visit {1}", "Lyrics by {0}.\nVisit {1}", DisplayName = "LF only")]
        public void IsLineBreakFlattenedOf_WithTheFlattenedOriginal_ReturnsTrue(string flattened, string original)
        {
            Assert.IsTrue(flattened.IsLineBreakFlattenedOf(original));
        }


        [TestMethod]
        [DataRow("Lyrics from {0}. Visit {1}", "Lyrics by {0}.\r\nVisit {1}", DisplayName = "Edited by the user")]
        [DataRow("Lyrics by {0}.\r\nVisit {1}", "Lyrics by {0}.\r\nVisit {1}", DisplayName = "Still has its line breaks")]
        [DataRow("Lyrics by {0}. Visit {1}", "Lyrics by {0}. Visit {1}", DisplayName = "Original is single-line")]
        [DataRow("", "Lyrics by {0}.\r\nVisit {1}", DisplayName = "Empty")]
        [DataRow(null, "Lyrics by {0}.\r\nVisit {1}", DisplayName = "Null text")]
        [DataRow("Lyrics by {0}. Visit {1}", null, DisplayName = "Null original")]
        public void IsLineBreakFlattenedOf_OtherwiseReturnsFalse(string flattened, string original)
        {
            Assert.IsFalse(flattened.IsLineBreakFlattenedOf(original));
        }


        [TestMethod]
        [DataRow(@"%MYDOCUMENTS%\LyricsFinder\LyricsFinder.xml", DisplayName = "Upper case")]
        [DataRow(@"%MyDocuments%\LyricsFinder\LyricsFinder.xml", DisplayName = "Mixed case")]
        public void ExpandPath_WithTheDocumentsToken_UsesTheRealDocumentsFolder(string path)
        {
            var expected = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) + @"\LyricsFinder\LyricsFinder.xml";

            Assert.AreEqual(expected, Utility.ExpandPath(path));
        }


        [TestMethod]
        public void ExpandPath_WithAnEnvironmentVariable_ExpandsIt()
        {
            var expected = Environment.GetEnvironmentVariable("USERPROFILE") + @"\Documents\LyricsFinder\LyricsFinder.xml";

            Assert.AreEqual(expected, Utility.ExpandPath(@"%USERPROFILE%\Documents\LyricsFinder\LyricsFinder.xml"));
        }


        [TestMethod]
        public void ExpandPath_WithoutAnyToken_ReturnsThePathUnchanged()
        {
            Assert.AreEqual(@"D:\Data\LyricsFinder.xml", Utility.ExpandPath(@"D:\Data\LyricsFinder.xml"));
        }


        [TestMethod]
        public void ExpandPath_WithNull_Throws()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => { _ = Utility.ExpandPath(null); });
        }


        [TestMethod]
        [DataRow("http://api.example.com/", "https://api.example.com", true)]
        [DataRow("http://api.example.com/ws/1.1", "https://api.example.com/ws/1.1/", true)]
        [DataRow("https://api.example.com", "https://api.example.com", false, DisplayName = "Already https")]
        [DataRow("http://api.example.com", "http://api.example.com", false, DisplayName = "Configured as http")]
        [DataRow("http://other.example.com", "https://api.example.com", false, DisplayName = "Another host")]
        [DataRow("http://api.example.com/ws/1.0", "https://api.example.com/ws/1.1", false, DisplayName = "Another path")]
        [DataRow("http://api.example.com:8080", "https://api.example.com", false, DisplayName = "Own port")]
        [DataRow(null, "https://api.example.com", false)]
        public void IsHttpVersionOf_IsTrue_OnlyWhenTheSchemeIsTheOnlyDifference(string address, string httpsAddress, bool expected)
        {
            var uri = (address == null) ? null : new Uri(address);

            Assert.AreEqual(expected, uri.IsHttpVersionOf(new Uri(httpsAddress)));
        }


        [TestMethod]
        public void DefaultUserAgent_IsUtilitysOwn_UntilTheApplicationSetsIt()
        {
            var old = Utility.DefaultUserAgent;

            try
            {
                Utility.DefaultUserAgent = null;
                var own = Utility.DefaultUserAgent;

                Assert.StartsWith("JRiver.MediaCenter Utility v", own);
                Assert.DoesNotContain("Mozilla", own);

                Utility.DefaultUserAgent = "  Test v1.0  ";
                Assert.AreEqual("Test v1.0", Utility.DefaultUserAgent);

                Utility.DefaultUserAgent = " ";
                Assert.AreEqual(own, Utility.DefaultUserAgent);
            }
            finally
            {
                Utility.DefaultUserAgent = old;
            }
        }


        [TestMethod]
        [DataRow(400, 96, 120, 500)]
        [DataRow(500, 120, 96, 400)]
        [DataRow(130, 96, 144, 195)]
        [DataRow(45, 96, 120, 56)]   // 56.25
        [DataRow(10, 96, 120, 13)]   // 12.5, rounded away from zero
        [DataRow(400, 96, 96, 400)]
        [DataRow(400, 0, 120, 400)]  // An unknown DPI leaves the value
        public void ScaleForDpi_ScalesAndRounds(int value, int fromDpi, int toDpi, int expected)
        {
            Assert.AreEqual(expected, Utility.ScaleForDpi(value, fromDpi, toDpi));
        }


        [TestMethod]
        public void ScaleForDpi_OfASize_ScalesBothDimensions_AndBack()
        {
            var saved = new System.Drawing.Size(400, 600);
            var shown = saved.ScaleForDpi(Utility.LogicalDpi, 120);

            Assert.AreEqual(new System.Drawing.Size(500, 750), shown);
            Assert.AreEqual(saved, shown.ScaleForDpi(120, Utility.LogicalDpi));
        }

    }

}
