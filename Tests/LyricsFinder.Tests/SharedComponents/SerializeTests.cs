// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.IO;
using System.Linq;
using System.Xml;

using MediaCenter.SharedComponents;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace MediaCenter.LyricsFinder.Tests.SharedComponents
{

    /// <summary>
    /// Unit tests of <see cref="Serialize.RemoveElementsOfUnknownXsiType"/>.
    /// </summary>
    /// <remarks>
    /// <para>These tests are hermetic: no network, no data file, no user configuration.</para>
    /// <para>LyricsFinder 1.3.x added the Apiseeds service to every data file, and 1.4.0 no longer includes it.
    /// Without this removal the serializer rejects the whole data file at the first start after an upgrade.</para>
    /// </remarks>
    [TestClass]
    public class SerializeTests
    {

        private const string XsiNamespace = "http://www.w3.org/2001/XMLSchema-instance";

        private const string DataXml =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n"
            + "<LyricsFinderData xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\">\r\n"
            + "  <LyricServices>\r\n"
            + "    <LyricService xsi:type=\"Stands4Service\">\r\n"
            + "      <Comment>Line 1\r\nLine 2</Comment>\r\n"
            + "    </LyricService>\r\n"
            + "    <LyricService xsi:type=\"ApiseedsService\">\r\n"
            + "      <Comment>Gone</Comment>\r\n"
            + "    </LyricService>\r\n"
            + "    <LyricService xsi:type=\"MusiXmatchService\" />\r\n"
            + "  </LyricServices>\r\n"
            + "</LyricsFinderData>\r\n";

        private static readonly string[] KnownTypes = { "Stands4Service", "MusiXmatchService" };


        [TestMethod]
        public void RemoveElementsOfUnknownXsiType_WithAnUnknownService_RemovesOnlyThatService()
        {
            var result = DataXml.RemoveElementsOfUnknownXsiType("LyricService", KnownTypes, out var removed);

            CollectionAssert.AreEqual(new[] { "ApiseedsService" }, removed.ToList());

            var doc = new XmlDocument();
            doc.LoadXml(result);
            var services = doc.GetElementsByTagName("LyricService");

            Assert.AreEqual(2, services.Count);
            Assert.AreEqual("Stands4Service", ((XmlElement)services[0]).GetAttribute("type", XsiNamespace));
            Assert.AreEqual("MusiXmatchService", ((XmlElement)services[1]).GetAttribute("type", XsiNamespace));
            Assert.IsFalse(result.Contains("Gone"));
            Assert.IsTrue(result.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"?>", StringComparison.Ordinal));
        }


        [TestMethod]
        public void RemoveElementsOfUnknownXsiType_WithAnUnknownService_KeepsTheLineBreaksInTheOtherServices()
        {
            var result = DataXml.RemoveElementsOfUnknownXsiType("LyricService", KnownTypes, out _);

            // Read as the serializer does, through XmlReader.Create, which normalizes CRLF to LF.
            // XmlDocument.LoadXml does not: it uses an XmlTextReader with Normalization off.
            var doc = new XmlDocument();
            using (var reader = XmlReader.Create(new StringReader(result)))
                doc.Load(reader);

            Assert.AreEqual("Line 1\nLine 2", doc.GetElementsByTagName("Comment")[0].InnerText);
        }


        [TestMethod]
        public void RemoveElementsOfUnknownXsiType_WithAnUnknownService_KeepsTheSavedCarriageReturnsInTheOtherServices()
        {
            // LyricsFinder saves CR+LF as "&#xD;" and a line feed
            var result = DataXml.Replace("Line 1\r\n", "Line 1&#xD;\n").RemoveElementsOfUnknownXsiType("LyricService", KnownTypes, out _);

            var doc = new XmlDocument();
            using (var reader = XmlReader.Create(new StringReader(result)))
                doc.Load(reader);

            Assert.AreEqual("Line 1\r\nLine 2", doc.GetElementsByTagName("Comment")[0].InnerText);
        }


        [TestMethod]
        public void RemoveElementsOfUnknownXsiType_WithOnlyKnownServices_ReturnsTheSameText()
        {
            var knownTypes = new[] { "Stands4Service", "ApiseedsService", "MusiXmatchService" };

            var result = DataXml.RemoveElementsOfUnknownXsiType("LyricService", knownTypes, out var removed);

            Assert.AreSame(DataXml, result);
            Assert.AreEqual(0, removed.Count);
        }


        [TestMethod]
        public void RemoveElementsOfUnknownXsiType_WithAnElementWithoutXsiType_KeepsIt()
        {
            const string xml = "<Root><LyricService><Comment>Untyped</Comment></LyricService></Root>";

            var result = xml.RemoveElementsOfUnknownXsiType("LyricService", KnownTypes, out var removed);

            Assert.AreSame(xml, result);
            Assert.AreEqual(0, removed.Count);
        }


        [TestMethod]
        public void RemoveElementsOfUnknownXsiType_WithNullKnownTypes_Throws()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => { _ = DataXml.RemoveElementsOfUnknownXsiType("LyricService", null, out _); });
        }

    }

}
