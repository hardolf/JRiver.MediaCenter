using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml.Serialization;

using MediaCenter.LyricsFinder.Model.Helpers;
using MediaCenter.LyricsFinder.Model.LyricServices;

namespace MediaCenter.LyricsFinder.Model
{

    /// <summary>
    /// Main LyricsFinder data such as update info and connection data for the JRiver Media Center.
    /// </summary>
    [ComVisible(false)]
    [Serializable]
    public class MainDataType
    {

        /// <summary>
        /// The default of <see cref="MaxLyricsPerService"/>.
        /// </summary>
        public const int MaxLyricsPerServiceDefault = 10;

        /// <summary>
        /// The highest value of <see cref="MaxLyricsPerService"/>.
        /// </summary>
        public const int MaxLyricsPerServiceMaximum = 100;

        /// <summary>
        /// The lowest value of <see cref="MaxLyricsPerService"/>.
        /// </summary>
        public const int MaxLyricsPerServiceMinimum = 1;

        private Size _itemInfoFormSize;
        private Size _lyricFormSize;
        private int _maxLyricsPerService;


        /// <summary>
        /// Gets or sets the delay milliseconds between item searches.
        /// </summary>
        /// <value>
        /// The delay milliseconds between searches.
        /// </value>
        [XmlElement]
        public int DelayMilliSecondsBetweenSearches { get; set; }

        /// <summary>
        /// Gets or sets the item information form location.
        /// </summary>
        /// <value>
        /// The item information form location.
        /// </value>
        [XmlElement]
        public Point ItemInfoFormLocation { get; set; }

        /// <summary>
        /// Gets or sets the size of the item information form.
        /// </summary>
        /// <value>
        /// The size of the item information form.
        /// </value>
        [XmlElement]
        public Size ItemInfoFormSize
        {
            get => (_itemInfoFormSize.Height == 0 || _itemInfoFormSize.Width == 0) ? new Size(500, 800) : _itemInfoFormSize;
            set => _itemInfoFormSize = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether the calculated properties are shown from start on the item information form.
        /// </summary>
        /// <value>
        ///   <c>true</c> if the calculated properties are shown from start on the item information form; otherwise, <c>false</c>.
        /// </value>
        [XmlElement]
        public bool ItemInfoFormShowCalculatedProperties { get; set; }

        /// <summary>
        /// Gets or sets the last Media Center status check.
        /// </summary>
        /// <value>
        /// The last Media Center status check.
        /// </value>
        [XmlElement]
        public DateTime LastMcStatusCheck { get; set; }

        /// <summary>
        /// Gets or sets the ID of the Media Center playlist that was shown last.
        /// </summary>
        /// <value>
        /// The playlist ID, or 0 for "Playing Now" (default).
        /// </value>
        /// <remarks>
        /// Shown again at the next start, by standalone and plug-in alike, as they share the data file. Older versions
        /// skip the element when they read the data file, and a data file without it gives "Playing Now".
        /// </remarks>
        [XmlElement]
        public int LastPlaylistId { get; set; }

        /// <summary>
        /// Gets or sets the name of the Media Center playlist that was shown last.
        /// </summary>
        /// <value>
        /// The playlist name, or <c>null</c> for "Playing Now".
        /// </value>
        /// <remarks>
        /// Only for the message when the playlist is no longer found; the playlist itself is found by
        /// <see cref="LastPlaylistId"/>.
        /// </remarks>
        [XmlElement]
        public string LastPlaylistName { get; set; }

        /// <summary>
        /// Gets or sets the last update check date/time.
        /// </summary>
        /// <value>
        /// The last update check date/time.
        /// </value>
        [XmlElement]
        public DateTime LastUpdateCheck { get; set; }

        /// <summary>
        /// Gets or sets the lyric form location.
        /// </summary>
        /// <value>
        /// The lyric form location.
        /// </value>
        [XmlElement]
        public Point LyricFormLocation { get; set; }

        /// <summary>
        /// Gets or sets the size of the lyric form.
        /// </summary>
        /// <value>
        /// The size of the lyric form.
        /// </value>
        [XmlElement]
        public Size LyricFormSize
        {
            get => (_lyricFormSize.Height == 0 || _lyricFormSize.Width == 0) ? new Size(400, 600) : _lyricFormSize;
            set => _lyricFormSize = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether collecting playlist information should be done on reconnect in the plug-in.
        /// </summary>
        /// <value>
        ///   <c>true</c> if collecting playlist information should be done on reconnect in the plug-in; otherwise, <c>false</c>.
        /// </value>
        [XmlElement]
        public bool CollectPlaylistInfoOnMcReconnectPlugin { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether collecting playlist information should be done on reconnect in the standalone.
        /// </summary>
        /// <value>
        ///   <c>true</c> if collecting playlist information should be done on reconnect in the standalone; otherwise, <c>false</c>.
        /// </value>
        [XmlElement]
        public bool CollectPlaylistInfoOnMcReconnectStandalone { get; set; }

        /// <summary>
        /// Gets or sets the main grid column display sequence.
        /// </summary>
        /// <value>
        /// The main grid column display sequence.
        /// </value>
        [XmlElement]
        public string MainGridColumnDisplaySequence { get; set; }

        /// <summary>
        /// Gets or sets the main grid column widths.
        /// </summary>
        /// <value>
        /// The main grid column widths.
        /// </value>
        [XmlElement]
        public string MainGridColumnWidths { get; set; }

        /// <summary>
        /// Gets or sets the number of attempts to connect with the Media Center web service (MCWS) before showing an error.
        /// </summary>
        /// <value>
        /// The Media Center web service (MCWS) connect attempts (default: 10).
        /// </value>
        [XmlElement]
        public int MaxMcWsConnectAttempts { get; set; }

        /// <summary>
        /// Gets or sets the maximum number of lyrics each lyric service fetches in a manual search.
        /// </summary>
        /// <value>
        /// The maximum number of lyrics per service, <see cref="MaxLyricsPerServiceMinimum"/> to
        /// <see cref="MaxLyricsPerServiceMaximum"/> (default: <see cref="MaxLyricsPerServiceDefault"/>). A value outside
        /// that range, e.g. 0 from an edited data file, gives the default.
        /// </value>
        /// <remarks>
        /// Each lyric costs a request, and a service may limit the requests per minute or per day. Older versions skip
        /// the element when they read the data file, and a data file without it gets the default.
        /// </remarks>
        [XmlElement]
        public int MaxLyricsPerService
        {
            get => (_maxLyricsPerService < MaxLyricsPerServiceMinimum || _maxLyricsPerService > MaxLyricsPerServiceMaximum)
                ? MaxLyricsPerServiceDefault : _maxLyricsPerService;
            set => _maxLyricsPerService = value;
        }

        /// <summary>
        /// Gets or sets the maximum length of the queue during automatic search all.
        /// </summary>
        /// <value>
        /// The maximum length of the queue (default: 10).
        /// </value>
        [XmlElement]
        public int MaxQueueLength { get; set; }

        /// <summary>
        /// Gets or sets the Media Center web service (MCWS) access key.
        /// </summary>
        /// <value>
        /// The Media Center web service (MCWS) access key.
        /// </value>
        [XmlElement]
        public string McAccessKey { get; set; }

        /// <summary>
        /// Gets or sets the Media Center web service (MCWS) password.
        /// </summary>
        /// <value>
        /// The Media Center web service (MCWS) password.
        /// </value>
        [XmlElement]
        public string McWsPassword { get; set; }

        /// <summary>
        /// Gets or sets the Media Center web service (MCWS) URL.
        /// </summary>
        /// <value>
        /// The Media Center web service (MCWS) URL (default: http://localhost:52199/MCWS/v1).
        /// </value>
        [XmlElement]
        public string McWsUrl { get; set; }

        /// <summary>
        /// Gets or sets the Media Center web service (MCWS) username.
        /// </summary>
        /// <value>
        /// The Media Center web service (MCWS) username.
        /// </value>
        [XmlElement]
        public string McWsUsername { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether a mouse move in the lyrics column should open the lyrics form.
        /// </summary>
        /// <value>
        ///   <c>true</c> if a mouse move in the lyrics column should open the lyrics form; otherwise, <c>false</c> (default).
        /// </value>
        [XmlElement]
        public bool MouseMoveOpenLyricsForm { get; set; }

        /// <summary>
        /// Gets or sets the lyrics search filter, a comma or semicolon separated list of strings.
        /// </summary>
        /// <value>
        /// The lyrics search filter.
        /// </value>
        [XmlElement]
        public string NoLyricsSearchFilter { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether service requests should be sent in sequence during automatic search.
        /// </summary>
        /// <value>
        ///   <c>true</c> if service requests should be sent in sequence during automatic search; otherwise, <c>false</c>, the requests are sent in parallel.
        /// </value>
        /// <remarks>
        /// <para>This property is typically set to <c>true</c> when service requests should be kept at a minimum due to service request quota limits.</para>
        /// <para>The downside with serial requests is longer automatic search times.</para>
        /// </remarks>
        [XmlElement]
        public bool SerialServiceRequestsDuringAutomaticSearch { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether strict search only is to be used.
        /// In a strict search, both artist and song name must mach; else a match on song name is sufficient.
        /// </summary>
        /// <value>
        ///   <c>true</c> if strict search only is to be used; otherwise, <c>false</c>.
        /// </value>
        [XmlElement]
        public bool StrictSearchOnly { get; set; }

        /// <summary>
        /// Gets or sets the update check interval days.
        /// </summary>
        /// <value>
        /// The update check interval days (default: 0, i.e. at each Media Center start).
        /// </value>
        [XmlElement]
        public int UpdateCheckIntervalDays { get; set; }


        /// <summary>
        /// Initializes a new instance of the <see cref="MainDataType"/> class.
        /// </summary>
        public MainDataType()
        {
            // Set defaults
            MaxLyricsPerService = MaxLyricsPerServiceDefault;
            MaxQueueLength = 10;
            MaxMcWsConnectAttempts = 10;
            McAccessKey = string.Empty;
            McWsPassword = string.Empty;
            McWsUrl = "http://localhost:52199/MCWS/v1";
            McWsUsername = string.Empty;
            NoLyricsSearchFilter = string.Empty;
            UpdateCheckIntervalDays = 0; // Default: 0, i.e. at each Media Center start
        }

    }

}
