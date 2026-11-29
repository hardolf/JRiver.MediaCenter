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

    }

}
