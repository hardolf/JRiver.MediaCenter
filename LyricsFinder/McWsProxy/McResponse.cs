// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Serialization;


namespace MediaCenter.McWs
{

    /// <summary>
    /// JRiver MediaCenter Web Service base response type.
    /// </summary>
    [Serializable, XmlType("Response")]
    public class McResponse
    {

        /// <summary>
        /// Gets or sets a value indicating whether this instance is ok.
        /// </summary>
        /// <value>
        ///   <c>true</c> if this instance is ok; otherwise, <c>false</c>.
        /// </value>
        [XmlIgnore]
        public virtual bool IsOk { get; set; }

        /// <summary>
        /// Gets or sets the items.
        /// </summary>
        /// <value>
        /// The items.
        /// </value>
        [XmlIgnore]
        public virtual Dictionary<string, string> Items { get; } = new Dictionary<string, string>();

        /// <summary>
        /// Gets or sets the XML root element.
        /// </summary>
        /// <value>
        /// The XML root element.
        /// </value>
        [XmlIgnore]
        private XmlElement XmlRoot { get; set; }

        [XmlAttribute("Status")]
        private string Status
        {
            get
            {
                return (IsOk) ? "OK" : "";
            }
            set
            {
                IsOk = value.Equals("OK", StringComparison.InvariantCultureIgnoreCase);
            }
        }


        // The MCWS Authenticate response carries the access token as <Item Name="Token">...</Item>
        private static readonly Regex _tokenItemValueRegex = new Regex(
            @"(?<=<Item\s+Name\s*=\s*[""']Token[""']\s*>)[^<]*",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // The longest part of an unreadable response that is quoted in the error message
        private const int _maxExcerptLength = 500;


        /// <summary>
        /// Initializes a new instance of the <see cref="McResponse"/> class.
        /// </summary>
        protected McResponse()
        {
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="McResponse"/> class.
        /// </summary>
        /// <param name="xml">The XML string.</param>
        public McResponse(string xml)
            : this()
        {
            var xDoc = new XmlDocument() { XmlResolver = null };

            StringReader sr = null;
            try
            {
                sr = new StringReader(xml);
                using (var xr = XmlReader.Create(sr, new XmlReaderSettings() { XmlResolver = null }))
                    xDoc.Load(xr);
            }
            catch (Exception ex)
            {
                throw new Exception($"Error loading the MCWS response as XML ({xml?.Length ?? 0} characters): \"{ResponseExcerpt(xml)}\".", ex);
            }
            finally
            {
                if (sr != null)
                    sr.Dispose();
            }

            XmlRoot = xDoc.DocumentElement;
            Status = XmlRoot.GetAttribute("Status");

            var xItems = XmlRoot.GetElementsByTagName("Item");

            foreach (XmlElement xItem in xItems)
            {
                var name = xItem.GetAttribute("Name");

                Items.Add(name, xItem.InnerXml);
            }
        }


        /// <summary>
        /// Fills the properties from the <see cref="Items"/> dictionary.
        /// </summary>
        public virtual void FillPropertiesFromItems()
        {
            foreach (var item in this.Items)
            {
                var typ = this.GetType();
                var props = typ.GetProperties();

                foreach (var prop in props)
                {
                    if (prop.Name == item.Key)
                        prop.SetValue(this, item.Value);
                }
            }
        }


        /// <summary>
        /// Gets the start of a response for an error message, with any access token masked as "***".
        /// </summary>
        /// <param name="response">The response text.</param>
        /// <returns>At most the first 500 characters of the masked response, followed by "..." if cut;
        /// an empty string if <paramref name="response"/> is <c>null</c>.</returns>
        /// <remarks>The token is masked before the text is cut, so a cut can never leave part of a token unmasked.</remarks>
        private static string ResponseExcerpt(string response)
        {
            if (response == null) return string.Empty;

            var ret = _tokenItemValueRegex.Replace(response, "***");

            return (ret.Length > _maxExcerptLength)
                ? ret.Substring(0, _maxExcerptLength) + "..."
                : ret;
        }

    }

}
