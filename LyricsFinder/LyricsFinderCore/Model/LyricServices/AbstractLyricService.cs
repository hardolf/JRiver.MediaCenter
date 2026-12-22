// Authors: Bent, with Claude Opus 5 and Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Configuration;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.InteropServices;
using System.ServiceModel.Configuration;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Serialization;

using MediaCenter.LyricsFinder.Model.Helpers;
using MediaCenter.McWs;
using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder.Model.LyricServices
{

    /// <summary>
    /// Abstract lyric service type.
    /// </summary>
    [ComVisible(false)]
    [Serializable]
    public abstract class AbstractLyricService : ILyricService
    {

        // Guards this instance's counters. Per instance, as it protects instance fields only; it used to be a
        // static semaphore that made every service and clone wait for each other. A plain lock suffices, as no
        // await happens while it is held.
        private readonly object _counterLock = new object();

        // Guards the found lyric list: ExtractAllLyricTextsAsync extracts the URIs in parallel, on thread pool threads,
        // and each extraction adds its hit through AddFoundLyric.
        private readonly object _foundLyricLock = new object();

        // One throttle per service type, shared by the service and all its search clones
        private static readonly ConcurrentDictionary<Type, RequestThrottle> _throttles = new ConcurrentDictionary<Type, RequestThrottle>();

        // Shared by the service and its search clones
        private RequestThrottle Throttle => _throttles.GetOrAdd(GetType(), _ => new RequestThrottle());


        /**********************/
        /***** Properties *****/
        /**********************/

        /// <summary>
        /// Gets or sets the lyric service comment.
        /// </summary>
        /// <value>
        /// The comment.
        /// </value>
        [XmlElement]
        public virtual string Comment { get; set; }

        /// <summary>
        /// Gets or sets the credit.
        /// </summary>
        /// <value>
        /// The credit.
        /// </value>
        [XmlElement("Credit")]
        public virtual CreditType Credit { get; set; }

        /// <summary>
        /// Gets or sets the delay milli seconds between searches.
        /// </summary>
        /// <value>
        /// The delay milli seconds between searches.
        /// </value>
        [XmlIgnore]
        public virtual int DelayMilliSecondsBetweenSearches { get; set; }

        /// <summary>
        /// Gets or sets the display properties.
        /// </summary>
        /// <value>
        /// The display properties.
        /// </value>
        [XmlIgnore]
        public virtual Dictionary<string, DisplayProperty> DisplayProperties { get; private set; }

        /// <summary>
        /// Gets or sets the internal found lyric list.
        /// </summary>
        /// <value>
        /// The internal found lyric list.
        /// </value>
        [XmlIgnore]
        private FoundLyricListType<FoundLyricType> InternalFoundLyricList { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the configuration file have been used.
        /// </summary>
        /// <value>
        ///   <c>true</c> if the configuration file have been used; otherwise, <c>false</c>.
        /// </value>
        /// <remarks>
        /// Per service: it used to be static, shared by all services, and only worked because the services
        /// are initialized one at a time.
        /// </remarks>
        [XmlIgnore]
        public bool IsConfigurationFileUsed { get; set; } = false;

        /// <summary>
        /// Gets a list of the found lyric texts.
        /// </summary>
        /// <value>
        /// The public list of found lyric texts.
        /// </value>
        [XmlIgnore]
        public virtual ReadOnlyCollection<FoundLyricType> FoundLyricList { get; }

        /// <summary>
        /// Gets or sets the hit count today.
        /// </summary>
        /// <value>
        /// The hit count today.
        /// </value>
        [XmlElement]
        public virtual int HitCountToday { get; set; }

        /// <summary>
        /// Gets or sets the hit count total.
        /// </summary>
        /// <value>
        /// The hit count total.
        /// </value>
        [XmlElement]
        public virtual int HitCountTotal { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether this <see cref="AbstractLyricService"/> is active, i.e. should be part of the lyric search.
        /// </summary>
        /// <value>
        ///   <c>true</c> if active; otherwise, <c>false</c>.
        /// </value>
        [XmlElement]
        public virtual bool IsActive { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether this instance is implemented.
        /// </summary>
        /// <value>
        ///   <c>true</c> if this instance is implemented; otherwise, <c>false</c>.
        /// </value>
        [XmlIgnore]
        public virtual bool IsImplemented { get; set; }

        /// <summary>
        /// Gets a value indicating whether this service is suspended for the rest of this session.
        /// </summary>
        /// <value>
        ///   <c>true</c> if suspended; otherwise, <c>false</c>.
        /// </value>
        /// <remarks>
        /// A suspended service is left out of the search, see <see cref="LyricsFinderDataType.ActiveLyricServices"/>.
        /// Unlike <see cref="IsActive"/>, which is the user's own choice and is saved, a suspension is never saved,
        /// so the service is active again after a restart. See <see cref="SuspendedReason"/>.
        /// </remarks>
        [XmlIgnore]
        public virtual bool IsSuspended => SuspendedReason != null;

        /// <summary>
        /// Gets or sets the last request.
        /// </summary>
        /// <value>
        /// The last request.
        /// </value>
        [XmlElement]
        public virtual DateTime LastRequest { get; set; }

        /// <summary>
        /// Gets or sets the last search start time.
        /// </summary>
        /// <value>
        /// The last search start time.
        /// </value>
        [XmlIgnore]
        public virtual DateTime LastSearchStart { get; set; }

        /// <summary>
        /// Gets or sets the last search stop time.
        /// </summary>
        /// <value>
        /// The last search stop time.
        /// </value>
        [XmlIgnore]
        public virtual DateTime LastSearchStop { get; set; }

        /// <summary>
        /// Gets or sets the lyric result. If set to <c>Found</c> increments the hit counters.
        /// </summary>
        /// <value>
        /// The lyric result.
        /// </value>
        [XmlIgnore]
        public virtual LyricsResultEnum LyricResult { get; set; }

        /// <summary>
        /// Gets the result text.
        /// </summary>
        /// <returns>Result message for the status.</returns>
        [XmlIgnore]
        public virtual string LyricResultMessage
        {
            get
            {
                var ret = new StringBuilder(LyricResult.ResultText());

                if (LyricResult == LyricsResultEnum.Found)
                    ret.Append($" by service \"{Credit.ServiceName}\"");

                return ret.ToString();
            }
        }

        /// <summary>
        /// Gets or sets the lyrics finder data.
        /// </summary>
        /// <value>
        /// The lyrics finder data.
        /// </value>
        [XmlIgnore]
        public virtual LyricsFinderDataType LyricsFinderData { get; set; }

        /// <summary>
        /// Gets the text telling which setting the service needs but does not have, e.g. its API key.
        /// </summary>
        /// <value>
        /// The text, e.g. "the API key (Token) is missing"; <c>null</c> if nothing is missing.
        /// </value>
        /// <remarks>
        /// A service with a missing setting is skipped in the searches, as its requests can only fail.
        /// </remarks>
        [XmlIgnore]
        public virtual string MissingSettingText => null;

        /// <summary>
        /// Gets the shortest pause in milliseconds between two requests that this service allows.
        /// </summary>
        /// <value>
        /// The shortest pause; 0 if the service has no limit of its own.
        /// </value>
        /// <remarks>
        /// The pause is the longer of this one and the randomized <see cref="MainDataType.DelayMilliSecondsBetweenSearches"/>.
        /// </remarks>
        [XmlIgnore]
        protected virtual int MinimumPauseMilliSeconds => 0;

        /// <summary>
        /// Gets the text telling that this service is exceeding its quota.
        /// </summary>
        /// <value>
        /// One sentence naming the service, used in the quota error message and as the suspension reason.
        /// </value>
        /// <remarks>
        /// Override it to describe a service's own quota, e.g. a daily request limit.
        /// </remarks>
        [XmlIgnore]
        protected virtual string QuotaExceededText => $"Lyric service \"{Credit.ServiceName}\" is exceeding its quota.";

        /// <summary>
        /// Gets the User-Agent that LyricsFinder sends to every lyric service.
        /// </summary>
        /// <value>
        /// The name, the version and a link, e.g. "LyricsFinder v1.4.2 (https://github.com/hardolf/JRiver.MediaCenter)".
        /// </value>
        /// <remarks>
        /// The version stays in the string: a service blocks by IP or key, a filter on the User-Agent matches the
        /// "LyricsFinder" prefix, and the version lets a service block one faulty version only. LRCLIB asks for this form.
        /// </remarks>
        public static string UserAgent { get; } =
            $"LyricsFinder v{typeof(AbstractLyricService).Assembly.GetName().Version.ToString(3)} (https://github.com/hardolf/JRiver.MediaCenter)";

        /// <summary>
        /// Gets the HTTP headers to send with every request.
        /// </summary>
        /// <value>
        /// The headers; by default only the <see cref="UserAgent"/>. An override adds its own headers to these.
        /// </value>
        [XmlIgnore]
        protected virtual IReadOnlyDictionary<string, string> RequestHeaders
            => new Dictionary<string, string> { { "User-Agent", UserAgent } };

        /// <summary>
        /// Gets or sets the request count today.
        /// </summary>
        /// <value>
        /// The request count today.
        /// </value>
        [XmlElement]
        public virtual int RequestCountToday { get; set; }

        /// <summary>
        /// Gets or sets the request count total.
        /// </summary>
        /// <value>
        /// The request count total.
        /// </value>
        [XmlElement]
        public virtual int RequestCountTotal { get; set; }

        /// <summary>
        /// Gets or sets the settings.
        /// </summary>
        /// <value>
        /// The settings.
        /// </value>
        [XmlIgnore]
        protected virtual KeyValueConfigurationCollection Settings { get; private set; }

        /// <summary>
        /// Gets the lyric service settings, read from both supported forms in the service configuration file.
        /// </summary>
        /// <value>
        /// The service settings, keyed case insensitively by setting name.
        /// </value>
        /// <remarks>
        /// Unlike <see cref="Settings"/>, which only ever sees the <c>appSettings</c> section, this dictionary also
        /// carries the settings written as child elements of a <c>lyricService</c> section. See
        /// <see cref="ReadServiceSettings(Assembly)"/>.
        /// </remarks>
        [XmlIgnore]
        protected virtual IReadOnlyDictionary<string, string> ServiceSettings { get; private set; }

        /// <summary>
        /// Gets or sets the reason this service is suspended for the rest of this session.
        /// </summary>
        /// <value>
        /// The reason, normally the message of the error that made the service disable itself;
        /// <c>null</c> if the service is not suspended.
        /// </value>
        /// <remarks>
        /// Set by <see cref="LyricSearch"/> when a service disables itself during a search, e.g. on a quota or an IP ban
        /// error. Setting it to <c>null</c> resumes the service. Never saved, see <see cref="IsSuspended"/>.
        /// </remarks>
        [XmlIgnore]
        public virtual string SuspendedReason { get; set; }

        [NonSerialized]
        private IProgress<LyricPageProgress> _pageProgress;

        /// <summary>
        /// Gets or sets where the service reports the lyric page it is fetching, see <see cref="ExtractMatchingLyricTextsAsync"/>.
        /// </summary>
        /// <value>
        /// The receiver of the progress; <c>null</c> for none. Set by <see cref="LyricSearch"/> on the search clone, never copied
        /// or saved.
        /// </value>
        [XmlIgnore]
        public IProgress<LyricPageProgress> PageProgress
        {
            get => _pageProgress;
            set => _pageProgress = value;
        }

        /// <summary>
        /// Gets or sets the timeout in milliseconds.
        /// </summary>
        /// <value>
        /// The timeout milli seconds.
        /// </value>
        [XmlElement]
        public virtual int TimeoutMilliSeconds { get; set; } = 0; // Default: 100 seconds


        /************************/
        /***** Constructors *****/
        /************************/

        /// <summary>
        /// Initializes a new instance of the <see cref="AbstractLyricService"/> class.
        /// </summary>
        public AbstractLyricService()
        {
            Comment = string.Empty;
            Credit = new CreditType();
            DisplayProperties = new Dictionary<string, DisplayProperty>();
            InternalFoundLyricList = new FoundLyricListType<FoundLyricType>();
            FoundLyricList = new ReadOnlyCollection<FoundLyricType>(InternalFoundLyricList);
            IsActive = false;
            IsImplemented = false;
            LyricResult = LyricsResultEnum.NotProcessedYet;
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="AbstractLyricService" /> class as a copy of the specified source.
        /// </summary>
        /// <param name="source">The source.</param>
        /// <exception cref="System.ArgumentNullException">source</exception>
        public AbstractLyricService(AbstractLyricService source)
            : this()
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            Comment = source.Comment;
            Credit = source.Credit.Clone();
            DelayMilliSecondsBetweenSearches = source.DelayMilliSecondsBetweenSearches;
            IsActive = source.IsActive;
            IsImplemented = source.IsImplemented;
            LyricsFinderData = source.LyricsFinderData;
            LyricResult = LyricsResultEnum.NotProcessedYet;

            HitCountToday = source.HitCountToday;
            HitCountTotal = source.HitCountTotal;
            RequestCountToday = source.RequestCountToday;
            RequestCountTotal = source.RequestCountTotal;
        }


        /*********************/
        /****** Methods ******/
        /*********************/

        /// <summary>
        /// Adds the found lyric.
        /// </summary>
        /// <param name="lyricText">The lyric text.</param>
        /// <param name="lyricUrl">The lyric URL.</param>
        /// <param name="trackingUrl">The tracking URL.</param>
        /// <param name="copyright">The copyright.</param>
        /// <returns>
        ///   <see cref="FoundLyricType" /> object.
        /// </returns>
        public virtual async Task<FoundLyricType> AddFoundLyric(string lyricText, Uri lyricUrl, Uri trackingUrl = null, string copyright = null)
        {
            if (lyricText.IsNullOrEmptyTrimmed()) return null;

            lyricText = WebUtility.HtmlDecode(lyricText).Trim();

            FoundLyricType ret;
            int diff;

            // No await while the lock is held
            lock (_foundLyricLock)
            {
                if (!copyright.IsNullOrEmptyTrimmed())
                    Credit.Copyright = copyright;

                var beforeCount = InternalFoundLyricList.Count;
                ret = InternalFoundLyricList.Add(this, lyricText, Credit.ToString(), lyricUrl, trackingUrl);
                diff = (InternalFoundLyricList.Count - beforeCount);
            }

            // This construct ensures that we don't count duplicates
            await IncrementHitCountersAsync(diff);

            LyricResult = LyricsResultEnum.Found;

            return ret;
        }


        /// <summary>
        /// Clones this instance.
        /// </summary>
        /// <returns><see cref="AbstractLyricService"/> descendant object.</returns>
        public virtual ILyricService Clone()
        {
            return null;
        }


        /// <summary>
        /// Creates the display properties.
        /// </summary>
        public virtual void CreateDisplayProperties()
        {
            DisplayProperties.Clear();

            Credit.CreateDisplayProperties();

            DisplayProperties.Add(nameof(Comment), Comment,
                "Service comment", "Special comments for the lyric service", true);
            DisplayProperties.Add(nameof(TimeoutMilliSeconds), TimeoutMilliSeconds.ToString(Constants.IntegerFormat, CultureInfo.CurrentCulture),
                "Timeout", "Lyric service call timeout in milliseconds, 0 or negative: 100 seconds", true);
            DisplayProperties.Add(nameof(RequestCountToday), RequestCountToday.ToString(Constants.IntegerFormat, CultureInfo.CurrentCulture),
                "Requests, today", "Number of requests to the lyric service since midnight (local client time)", false);
            DisplayProperties.Add(nameof(HitCountToday), HitCountToday.ToString(Constants.IntegerFormat, CultureInfo.CurrentCulture),
                "Hits, today", "Number of successful results (hits) from the lyric service since midnight (local client time)", false);
            DisplayProperties.Add(nameof(RequestCountTotal), RequestCountTotal.ToString(Constants.IntegerFormat, CultureInfo.CurrentCulture),
                "Requests, total", "Total number of requests to the lyric service since the creation of the local client datafile", false);
            DisplayProperties.Add(nameof(HitCountTotal), HitCountTotal.ToString(Constants.IntegerFormat, CultureInfo.CurrentCulture),
                "Hits, total", "Total number of successful results (hits) from the lyric service since the creation of the local client datafile", false);
        }


        /// <summary>
        /// Extracts all the lyrics from all the Uris.
        /// </summary>
        /// <param name="uris">The uris.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <param name="isGetAll">if set to <c>true</c> extracts all lyrics from all the Uris deafult using parallell search; else exits after the first hit, default using serial search.</param>
        /// <param name="isSerialSearchForced">if set to <c>true</c> serial search is forced even when getting all hits; else default to parallell search when getting all hits.</param>
        /// <exception cref="ArgumentNullException">uris</exception>
        protected virtual async Task ExtractAllLyricTextsAsync(IEnumerable<Uri> uris, CancellationToken cancellationToken, bool isGetAll = false, bool isSerialSearchForced = false)
        {
            if (uris == null) throw new ArgumentNullException(nameof(uris));

            if (isGetAll && !isSerialSearchForced)
            {
                // Parallel search
                var tasks = new List<Task>();

                foreach (var uri in uris)
                {
                    tasks.Add(ExtractOneLyricTextAsync(uri, cancellationToken));
                }

                await Task.WhenAll(tasks).ConfigureAwait(false);
            }
            else
            {
                // Serial search, breaks on the first hit if not getting all hits
                foreach (var uri in uris)
                {
                    var lyricText = await ExtractOneLyricTextAsync(uri, cancellationToken).ConfigureAwait(false);

                    if (!lyricText.IsNullOrEmptyTrimmed() && !isGetAll)
                        break;
                }
            }
        }


        /// <summary>
        /// Extracts the result text from a Uri and adds the found lyric text to the list.
        /// </summary>
        /// <param name="uri">The URI.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>
        /// If found, the found lyric text string; else null.
        /// </returns>
        /// <exception cref="ArgumentNullException">uri</exception>
#pragma warning disable CS1998 // Async method lacks 'await' operators and will run synchronously
        protected virtual async Task<string> ExtractOneLyricTextAsync(Uri uri, CancellationToken cancellationToken)
#pragma warning restore CS1998 // Async method lacks 'await' operators and will run synchronously
        {
            if (uri == null) throw new ArgumentNullException(nameof(uri));

            var ret = string.Empty;

            /**************************************************
             * This must be done in every descendant routine: *
             **************************************************
             * At the top:
             **************************************************
            var ret = await base.ExtractOneLyricTextAsync(uri).ConfigureAwait(false);

             **************************************************
             * At the bottom:
             **************************************************

            // If found, add the found lyric to the list
            if (!ret.IsNullOrEmptyTrimmed())
                AddFoundLyric(ret, new UriBuilder(uri.AbsoluteUri).Uri);
            */

            return ret;
        }


        /// <summary>
        /// Gets the statistics of the requests to this service since the program started.
        /// </summary>
        /// <returns>The statistics, shared by all search clones of the service.</returns>
        public RequestStatistics GetRequestStatistics() => Throttle.GetStatistics();


        /// <summary>
        /// Gets the maximum number of lyrics the service fetches in a manual search, see
        /// <see cref="MainDataType.MaxLyricsPerService"/>.
        /// </summary>
        /// <value>
        /// The maximum number of lyrics, the default when the service has no data yet.
        /// </value>
        protected int MaxLyricsPerService => LyricsFinderData?.MainData?.MaxLyricsPerService ?? MainDataType.MaxLyricsPerServiceDefault;


        /// <summary>
        /// Takes the songs whose lyrics the search may fetch: in a manual search the first
        /// <see cref="MaxLyricsPerService"/>, in an automatic search all, as it stops at the first lyric anyway.
        /// </summary>
        /// <typeparam name="T">The type of a found song.</typeparam>
        /// <param name="songs">The songs in the order they are to be fetched, the best first.</param>
        /// <param name="isGetAll">if set to <c>true</c> the user chooses among all the lyrics; else the first one is taken.</param>
        /// <returns>The songs to fetch.</returns>
        /// <exception cref="ArgumentNullException">songs</exception>
        protected IEnumerable<T> TakeMaxLyrics<T>(IEnumerable<T> songs, bool isGetAll)
        {
            if (songs == null) throw new ArgumentNullException(nameof(songs));

            return isGetAll ? songs.Take(MaxLyricsPerService) : songs;
        }


        /// <summary>
        /// Determines whether a found song must have the artist of the item, and not only the title.
        /// </summary>
        /// <param name="mcItem">The Media Center item.</param>
        /// <param name="isGetAll">if set to <c>true</c> the user chooses among all the lyrics; else the first one is taken.</param>
        /// <returns>
        /// <c>true</c> in an automatic search, where nobody checks the lyric, and with
        /// <see cref="MainDataType.StrictSearchOnly"/>; <c>false</c> in other manual searches, e.g. to find a song that
        /// Joan Baez sings with the lyric found for Bob Dylan, and for an item without an artist.
        /// </returns>
        /// <exception cref="ArgumentNullException">mcItem</exception>
        protected bool IsArtistRequired(McMplItem mcItem, bool isGetAll)
        {
            if (mcItem == null) throw new ArgumentNullException(nameof(mcItem));

            return !mcItem.Artist.IsNullOrEmptyTrimmed()
                && (!isGetAll || (LyricsFinderData?.MainData?.StrictSearchOnly ?? false));
        }


        /// <summary>
        /// Selects the songs found by the service that fit the item, those with the item's artist first.
        /// </summary>
        /// <typeparam name="T">The service's own type of a found song.</typeparam>
        /// <param name="songs">The songs.</param>
        /// <param name="getNames">The function getting the artist and title of a song.</param>
        /// <param name="mcItem">The Media Center item.</param>
        /// <param name="isGetAll">if set to <c>true</c> the user chooses among all the lyrics; else the first one is taken.</param>
        /// <returns>The songs with the item's title, and with its artist if <see cref="IsArtistRequired"/>. The order is
        /// otherwise kept. An item without an artist matches all artists.</returns>
        /// <exception cref="ArgumentNullException">songs
        /// or
        /// getNames
        /// or
        /// mcItem</exception>
        /// <remarks>
        /// Use this in every service that does not only answer with the exact song, as most services also answer with
        /// songs that merely resemble the one asked for.
        /// </remarks>
        protected List<(T Song, bool IsArtistMatch)> SelectMatchingSongs<T>(IEnumerable<T> songs, Func<T, (string Artist, string Title)> getNames, McMplItem mcItem, bool isGetAll)
        {
            if (songs == null) throw new ArgumentNullException(nameof(songs));
            if (getNames == null) throw new ArgumentNullException(nameof(getNames));
            if (mcItem == null) throw new ArgumentNullException(nameof(mcItem));

            var isArtistRequired = IsArtistRequired(mcItem, isGetAll);
            var hasArtist = !mcItem.Artist.IsNullOrEmptyTrimmed();

            return songs
                .Select(s => (Song: s, Names: getNames(s)))
                .Where(x => SongMatcher.IsTitleMatch(x.Names.Title, mcItem.Name))
                .Select(x => (x.Song, IsArtistMatch: !hasArtist || SongMatcher.IsArtistMatch(x.Names.Artist, mcItem.Artist)))
                .Where(x => x.IsArtistMatch || !isArtistRequired)
                .OrderByDescending(x => x.IsArtistMatch)
                .ToList();
        }


        /// <summary>
        /// Gets the lyrics of the matching songs in their order.
        /// </summary>
        /// <param name="songs">The address of each lyric, and whether the song has the item's artist.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <param name="isGetAll">if set to <c>true</c> get all the lyrics; else stop at the first one.</param>
        /// <exception cref="ArgumentNullException">songs</exception>
        /// <remarks>Each page is reported to <see cref="PageProgress"/> before it is fetched, and the end once more as done.
        /// A manual search fetches at most <see cref="MaxLyricsPerService"/> pages, the first ones.</remarks>
        protected async Task ExtractMatchingLyricTextsAsync(IEnumerable<(Uri Uri, bool IsArtistMatch)> songs, CancellationToken cancellationToken, bool isGetAll)
        {
            if (songs == null) throw new ArgumentNullException(nameof(songs));

            var songList = TakeMaxLyrics(songs, isGetAll).ToList();
            var page = 0;

            while (page < songList.Count)
            {
                var (uri, isArtistMatch) = songList[page++];

                PageProgress?.Report(new LyricPageProgress(Credit.ServiceName, page, songList.Count));

                var oldCount = FoundLyricList.Count;
                var lyricText = await ExtractOneLyricTextAsync(uri, cancellationToken).ConfigureAwait(false);

                foreach (var foundLyric in FoundLyricList.Skip(oldCount))
                    foundLyric.IsOtherArtist = !isArtistMatch;

                if (!isGetAll && !lyricText.IsNullOrEmptyTrimmed())
                    break;
            }

            if (page > 0)
                PageProgress?.Report(new LyricPageProgress(Credit.ServiceName, page, songList.Count, isDone: true));
        }


        /// <summary>
        /// Get string asynchronous from HTTP request to the lyric service.
        /// </summary>
        /// <param name="requestUri">The request URI. Build it with <see cref="SharedComponents.Utility.BuildRequestUri"/>,
        /// which URL-encodes every query value; never interpolate artist, album or title into a query string.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>Response text from lyric service.</returns>
        /// <exception cref="LyricServiceBlockedException">The site's bot protection answered with a challenge; the service is stopped.</exception>
        /// <exception cref="LyricsQuotaExceededException">The service still answers "too many requests" after the waiting it asked for; the service is stopped.</exception>
        /// <remarks>
        /// <para>We use a central routine here, so that the request counters may be properly updated.</para>
        /// <para>The requests to one service are sent one at a time, also when several items are searched at once,
        /// see <see cref="RequestThrottle"/>.</para>
        /// </remarks>
        protected virtual async Task<string> HttpGetStringAsync(Uri requestUri, CancellationToken cancellationToken)
        {
            if (IsActive && await IsQuotaExceededAsync())
                QuotaError();

            var ret = string.Empty;

            var throttle = Throttle;
            var pause = Math.Max(MinimumPauseMilliSeconds,
                AsyncUtility.GetRandomizedDelay(LyricsFinderData.MainData.DelayMilliSecondsBetweenSearches));

            try
            {
                ret = await throttle.RunAsync(async () =>
                {
                    var clock = Stopwatch.StartNew();
                    var outcome = "failed";

                    try
                    {
                        var text = await SendHttpGetAsync(requestUri, cancellationToken).ConfigureAwait(false);

                        outcome = $"OK, {(text?.Length ?? 0).ToString(CultureInfo.InvariantCulture)} characters";

                        return text;
                    }
                    catch (Exception ex)
                    {
                        outcome = GetRequestOutcome(ex, cancellationToken);
                        throw;
                    }
                    finally
                    {
                        await IncrementRequestCountersAsync().ConfigureAwait(false); // Every attempt counts

                        // Each attempt is logged when it ends, so a search that is canceled or hangs still shows its requests
                        await Logging.LogAsync(0, $"{Credit.ServiceName} request {outcome} after {clock.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture)} ms: {requestUri.RedactQuery()}", true).ConfigureAwait(false);
                    }
                }, pause, cancellationToken).ConfigureAwait(false);
            }
            catch (HttpStatusException ex) when (ex.StatusCode == HttpStatusException.TooManyRequests)
            {
                IsActive = false;

                throw new LyricsQuotaExceededException(Constants.NewLine
                    + $"Lyric service \"{Credit.ServiceName}\" answers that it gets too many requests. " + Constants.NewLine
                    + "The service is suspended for the rest of this session; it can be resumed in the lyric service form.",
                    false, Credit, null, ex);
            }
            catch (HttpBotChallengeException ex)
            {
                // Every further request would meet the same challenge, so the service stops itself; on a search
                // clone, LyricSearch turns that into a suspension for the rest of the session.
                IsActive = false;

                throw new LyricServiceBlockedException(Constants.NewLine
                    + $"Lyric service \"{Credit.ServiceName}\" is blocked by the site's bot protection ({ex.Protection} challenge, HTTP {(int)ex.StatusCode}). " + Constants.NewLine
                    + "LyricsFinder cannot answer such a challenge. " + Constants.NewLine
                    + "The service is suspended for the rest of this session; it can be resumed in the lyric service form.",
                    false, Credit, null, ex);
            }

            return ret;
        }


        /// <summary>
        /// Sends one HTTP GET request to the lyric service.
        /// </summary>
        /// <param name="requestUri">The request URI.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>Response text from lyric service.</returns>
        /// <remarks>
        /// Call <see cref="HttpGetStringAsync(Uri, CancellationToken)"/> instead, which also counts the requests and
        /// limits how often they are sent. A network-free test overrides this one to return a fixed answer.
        /// </remarks>
        protected virtual Task<string> SendHttpGetAsync(Uri requestUri, CancellationToken cancellationToken)
        {
            return SharedComponents.Utility.HttpGetStringAsync(requestUri, RequestHeaders, TimeoutMilliSeconds, cancellationToken);
        }


        /// <summary>
        /// Gets a short text telling how a failed request ended, for the request log.
        /// </summary>
        /// <param name="exception">The exception the request ended with.</param>
        /// <param name="cancellationToken">The cancellation token of the search.</param>
        /// <returns>E.g. "canceled", "timed out", "HTTP 403" or "failed (IOException)".</returns>
        protected static string GetRequestOutcome(Exception exception, CancellationToken cancellationToken)
        {
            switch (exception)
            {
                case OperationCanceledException _ when cancellationToken.IsCancellationRequested:
                    return "canceled";
                case HttpBotChallengeException ex:
                    return $"met a bot challenge, HTTP {(int)ex.StatusCode}";
                case HttpStatusException ex:
                    return $"HTTP {(int)ex.StatusCode}";
                case System.Net.Http.HttpRequestException ex when ex.InnerException is OperationCanceledException:
                    return "timed out";
                default:
                    return $"failed ({exception?.GetType().Name})";
            }
        }


        /// <summary>
        /// Increments the hit counters.
        /// </summary>
        /// <param name="count">The count.</param>
        public virtual Task IncrementHitCountersAsync(int count = 1)
        {
            lock (_counterLock)
            {
                HitCountToday += count;
                HitCountTotal += count;

                CreateDisplayProperties();
            }

            return Task.CompletedTask;
        }


        /// <summary>
        /// Increments the request counters.
        /// </summary>
        /// <param name="count">The count.</param>
        public virtual Task IncrementRequestCountersAsync(int count = 1)
        {
            lock (_counterLock)
            {
                LastRequest = DateTime.Now;
                RequestCountToday += count;
                RequestCountTotal += count;

                CreateDisplayProperties();
            }

            return Task.CompletedTask;
        }


        /// <summary>
        /// Gets value indicating whether this service's quota is exceeded.
        /// </summary>
        /// <returns>
        ///   <c>true</c> if this service's quota is exceeded; otherwise, <c>false</c>.
        /// </returns>
#pragma warning disable CS1998 // Async method lacks 'await' operators and will run synchronously
        public virtual async Task<bool> IsQuotaExceededAsync() => false;
#pragma warning restore CS1998 // Async method lacks 'await' operators and will run synchronously


        /// <summary>
        /// Processes the specified MediaCenter item.
        /// </summary>
        /// <param name="mcItem">The current Media Center item.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <param name="isGetAll">if set to <c>true</c> get all search hits; else get the first one only.</param>
        /// <returns>
        ///   <see cref="AbstractLyricService" /> descendant object.
        /// </returns>
        /// <exception cref="ArgumentNullException">item</exception>
        /// <exception cref="LyricsQuotaExceededException">The service is exceeding its quota; it is suspended for the rest of the session.</exception>
        /// <exception cref="System.ArgumentNullException">item</exception>
        public virtual async Task<AbstractLyricService> ProcessAsync(McMplItem mcItem, CancellationToken cancellationToken, bool isGetAll = false)
        {
            if (mcItem == null) throw new ArgumentNullException(nameof(mcItem));

            InternalFoundLyricList.Clear();
            LyricResult = LyricsResultEnum.NotFound;

            // Skip if we are over the quota limit
            if (IsActive && await IsQuotaExceededAsync())
                QuotaError(mcItem, isGetAll);

            return this;
        }


        /// <summary>
        /// Processes the specified MediaCenter item, wrapper for ProcessAsync.
        /// </summary>
        /// <param name="mcItem">The current Media Center item.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <param name="isGetAll">if set to <c>true</c> get all search hits; else get the first one only.</param>
        /// <returns>
        ///   <see cref="AbstractLyricService" /> descendant object.
        /// </returns>
        /// <exception cref="ArgumentNullException">item</exception>
        /// <exception cref="LyricsQuotaExceededException">The service is exceeding its quota; it is suspended for the rest of the session.</exception>
        /// <exception cref="System.ArgumentNullException">item</exception>
        public virtual async Task<AbstractLyricService> ProcessAsyncWrapper(McMplItem mcItem, CancellationToken cancellationToken, bool isGetAll = false)
        {
            if (mcItem == null) throw new ArgumentNullException(nameof(mcItem));

            LastSearchStart = DateTime.Now;
            LastSearchStop = LastSearchStart;

            var ret = await ProcessAsync(mcItem, cancellationToken, isGetAll)
                ?? throw new InvalidOperationException($"{GetType().Name}.ProcessAsync returned null.");

            // If failed search and still active, retry with the parenthesized text removed from artist and title,
            // but only if that changes what is sent, see SongMatcher.GetRetryItem.
            // IsActive is enough here: this always runs on a search clone, which never carries a SuspendedReason,
            // and a service that stops itself during the search clears IsActive on the clone and throws.
            if (IsActive && (ret.LyricResult == LyricsResultEnum.NotFound))
            {
                var retryItem = SongMatcher.GetRetryItem(mcItem);

                if (retryItem != null)
                    ret = await ProcessAsync(retryItem, cancellationToken, isGetAll)
                        ?? throw new InvalidOperationException($"{GetType().Name}.ProcessAsync returned null.");
            }

            LastSearchStop = DateTime.Now;

            return ret;
        }


        /// <summary>
        /// Sets the IsActive property to <c>false</c> and throws a quota error.
        /// </summary>
        /// <param name="mcItem">The current Media Center item.</param>
        /// <param name="isGetAll">if set to <c>true</c> get all search hits; else get the first one only.</param>
        /// <exception cref="LyricsQuotaExceededException">Lyric service ... is exceeding its quota...</exception>
        /// <remarks>
        /// Called on a search clone, where <see cref="LyricSearch"/> turns the cleared IsActive into a suspension
        /// of the original service for the rest of the session.
        /// </remarks>
        protected virtual void QuotaError(McMplItem mcItem = null, bool isGetAll = false)
        {
            IsActive = false;

            throw new LyricsQuotaExceededException(Constants.NewLine
                + QuotaExceededText + " " + Constants.NewLine
                + "The service is suspended for the rest of this session. " + Constants.NewLine
                + "Check it in the lyric service form, where it can also be resumed.",
                isGetAll, Credit, mcItem);
        }


        /// <summary>
        /// Refreshes the service settings from the service configuration file, if needed.
        /// </summary>
        public virtual async Task RefreshServiceSettingsAsync()
        {
            var assy = Assembly.GetAssembly(GetType());
            var config = ConfigurationManager.OpenExeConfiguration(assy.Location);

            if (!IsImplemented)
                IsActive = false;

            IsConfigurationFileUsed = (Credit == null)
                || (Comment.IsNullOrEmptyTrimmed()
                    && ((Credit.CreditUrl == null) || Credit.CreditUrl.AbsoluteUri.ToUpperInvariant().Contains("LOCALHOST"))
                    && ((Credit.ServiceUrl == null) || Credit.ServiceUrl.AbsoluteUri.ToUpperInvariant().Contains("LOCALHOST"))
                    && Credit.Company.IsNullOrEmptyTrimmed()
                    && Credit.ServiceName.IsNullOrEmptyTrimmed());

            if (IsConfigurationFileUsed)
            {
                Settings = config.AppSettings.Settings;
                ServiceSettings = ReadServiceSettings(assy);

                Comment = ServiceSettingsValue("Comment");

                Credit = new CreditType
                {
                    Company = ServiceSettingsValue("Company"),
                    CreditDate = DateTime.Now,
                    CreditTextFormat = ServiceSettingsValue("CreditTextFormat"),
                    CreditUrl = new UriBuilder(ServiceSettingsValue("CreditUrl")).Uri,
                    DateFormat = ServiceSettingsValue("DateFormat"),
                    ServiceName = ServiceSettingsValue("ServiceName"),
                    ServiceUrl = new UriBuilder(ServiceSettingsValue("ServiceUrl")).Uri,
                };
            }
            else
                await MigrateSavedSettingsAsync(assy);

            Credit.CreditDate = DateTime.Now;
            DelayMilliSecondsBetweenSearches = LyricsFinderData.MainData.DelayMilliSecondsBetweenSearches;

            if (LastRequest.Date < DateTime.Now.Date)
                await ResetTodayCountersAsync();

            CreateDisplayProperties();

            // No quota check here: ProcessAsync and HttpGetStringAsync check the quota before every request, so an
            // exceeded quota is reported at the first search and suspends the service there.
        }


        /// <summary>
        /// Corrects the settings that an older version saved in the data file: the line breaks it flattened to spaces
        /// in <see cref="Comment"/> and <see cref="CreditType.CreditTextFormat"/>, and a service address with HTTP.
        /// </summary>
        /// <param name="assembly">The lyric service assembly, whose configuration file holds the multi-line originals.</param>
        /// <remarks>
        /// <para>Before section 5.8 of the architecture report was fixed, the configuration file lost every line
        /// break in these two settings, and a data file created then still holds the flattened text. The data file
        /// is preferred over the configuration file once it has a credit section, so the flattened text would
        /// otherwise stay forever.</para>
        /// <para>A value is only replaced if it is exactly the configured text with its line breaks flattened - see
        /// <see cref="SharedComponents.Utility.IsLineBreakFlattenedOf(string, string)"/> - so a text the user has
        /// edited is left alone.</para>
        /// <para>The service address is only replaced if HTTP instead of HTTPS is its only difference from the
        /// configured one, so an address the user has changed is left alone too. CajunLyrics redirects HTTP to HTTPS,
        /// which costs an extra request, and Musixmatch would get the user's API key unencrypted.</para>
        /// <para>Nothing is changed unless
        /// <see cref="LyricsFinderDataType.EnsureMigrationBackupAsync"/> has a backup in place first. An unreadable
        /// configuration file only skips the migration; it is reported elsewhere, where it is needed.</para>
        /// </remarks>
        private async Task MigrateSavedSettingsAsync(Assembly assembly)
        {
            Dictionary<string, string> settings;

            try
            {
                settings = ReadServiceSettings(assembly);
            }
            catch (Exception ex) when ((ex is IOException) || (ex is UnauthorizedAccessException) || (ex is XmlException))
            {
                return;
            }

            settings.TryGetValue("Comment", out var comment);
            settings.TryGetValue("CreditTextFormat", out var creditTextFormat);
            settings.TryGetValue("ServiceUrl", out var serviceUrlText);

            var isCommentFlattened = Comment.IsLineBreakFlattenedOf(comment);
            var isCreditTextFormatFlattened = Credit.CreditTextFormat.IsLineBreakFlattenedOf(creditTextFormat);

            var isServiceUrlHttp = Uri.TryCreate(serviceUrlText, UriKind.Absolute, out var serviceUrl)
                && Credit.ServiceUrl.IsHttpVersionOf(serviceUrl);

            if (!isCommentFlattened && !isCreditTextFormatFlattened && !isServiceUrlHttp)
                return;

            if ((LyricsFinderData == null) || !await LyricsFinderData.EnsureMigrationBackupAsync())
                return;

            if (isCommentFlattened)
                Comment = comment;

            if (isCreditTextFormatFlattened)
                Credit.CreditTextFormat = creditTextFormat;

            if (isServiceUrlHttp)
            {
                Credit.ServiceUrl = serviceUrl;

                await Logging.LogAsync(0, $"Changed the address of {Credit.ServiceName} from http to https.");
            }

            if (isCommentFlattened || isCreditTextFormatFlattened)
                await Logging.LogAsync(0, $"Restored the line breaks in the {Credit.ServiceName} settings that an older version had flattened.");
        }


        /// <summary>
        /// Resets the today counters.
        /// </summary>
        public virtual Task ResetTodayCountersAsync()
        {
            lock (_counterLock)
            {
                HitCountToday = 0;
                RequestCountToday = 0;

                CreateDisplayProperties();
            }

            return Task.CompletedTask;
        }


        /// <summary>
        /// Resets the total counters.
        /// </summary>
        public virtual Task ResetTotalCountersAsync()
        {
            lock (_counterLock)
            {
                HitCountTotal = 0;
                RequestCountTotal = 0;

                CreateDisplayProperties();
            }

            return Task.CompletedTask;
        }


        /// <summary>
        /// Reads the lyric service settings from the service configuration file.
        /// </summary>
        /// <param name="assembly">The lyric service assembly.</param>
        /// <returns>
        /// Dictionary of the settings, keyed case insensitively by setting name.
        /// </returns>
        /// <exception cref="ArgumentNullException">assembly</exception>
        /// <exception cref="FileNotFoundException">Lyric service configuration file not found: \"{configPath}\"</exception>
        /// <remarks>
        /// <para>Two forms are supported, and both may appear in the same file:</para>
        /// <para>
        /// The attribute form, <c>&lt;appSettings&gt;&lt;add key="Comment" value="…" /&gt;&lt;/appSettings&gt;</c>.
        /// A line break written literally in an attribute value is replaced by a single space by any conforming
        /// parser (XML 1.0 §3.3.3), so a multi-line value must be written with the <c>&amp;#xD;&amp;#xA;</c>
        /// character references. The parser decodes those, so the line breaks are intact by the time we see them.
        /// </para>
        /// <para>
        /// The element form, <c>&lt;lyricService&gt;&lt;Comment&gt;…&lt;/Comment&gt;&lt;/lyricService&gt;</c>.
        /// Element content keeps a literal line break, but the parser normalises CR+LF to a single LF
        /// (XML 1.0 §2.11), hence the <see cref="SharedComponents.Utility.LfToCrLf(string)"/> call. Note that the
        /// indentation of a continuation line becomes part of the value, so a multi-line value must start in
        /// column 1.
        /// </para>
        /// <para>A setting present in both forms takes its value from the element form.</para>
        /// </remarks>
        protected static Dictionary<string, string> ReadServiceSettings(Assembly assembly)
        {
            if (assembly == null) throw new ArgumentNullException(nameof(assembly));

            var configPath = $"{assembly.Location}.config";

            if (!File.Exists(configPath))
                throw new FileNotFoundException($"Lyric service configuration file not found: \"{configPath}\"", configPath);

            var ret = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var doc = new XmlDocument { XmlResolver = null };
            var readerSettings = new XmlReaderSettings { XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit };

            using (var reader = XmlReader.Create(configPath, readerSettings))
            {
                doc.Load(reader);
            }

            foreach (XmlNode node in doc.SelectNodes("/configuration/appSettings/add[@key]"))
            {
                var valueAttribute = node.Attributes["value"];

                ret[node.Attributes["key"].Value] = (valueAttribute == null) ? string.Empty : valueAttribute.Value;
            }

            foreach (XmlNode node in doc.SelectNodes("/configuration/lyricService/*"))
            {
                ret[node.Name] = node.InnerText.LfToCrLf();
            }

            return ret;
        }


        /// <summary>
        /// Gets the lyric service settings value.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns>
        /// String representing the value of the setting.
        /// </returns>
        /// <exception cref="ArgumentNullException">key</exception>
        /// <exception cref="InvalidOperationException">The lyric service settings are not loaded yet...</exception>
        /// <exception cref="IndexOutOfRangeException">Configuration value for key '{key}</exception>
        /// <remarks>
        /// Reads from <see cref="ServiceSettings"/> and therefore sees both configuration file forms, unlike the
        /// <see cref="ServiceSettingsValue(KeyValueConfigurationCollection, string)"/> overload.
        /// </remarks>
        protected string ServiceSettingsValue(string key)
        {
            if (key.IsNullOrEmptyTrimmed()) throw new ArgumentNullException(nameof(key));

            if (ServiceSettings == null)
                throw new InvalidOperationException($"The lyric service settings are not loaded yet, cannot read the key '{key}'.");

            if (!ServiceSettings.TryGetValue(key, out var ret))
                throw new IndexOutOfRangeException($"Configuration value for key '{key}' not found.");

            return ret;
        }


        /// <summary>
        /// Gets the lyric service settings value.
        /// </summary>
        /// <param name="settings">The settings.</param>
        /// <param name="key">The key.</param>
        /// <returns>
        /// String representing the value of the setting.
        /// </returns>
        /// <exception cref="ArgumentNullException">settings</exception>
        /// <exception cref="IndexOutOfRangeException">Configuration value for key '{key}</exception>
        /// <exception cref="ArgumentException">Argument '{nameof(key)}</exception>
        /// <remarks>
        /// Only sees the <c>appSettings</c> section. Prefer <see cref="ServiceSettingsValue(string)"/>, which also
        /// sees settings written as child elements of a <c>lyricService</c> section.
        /// </remarks>
        protected static string ServiceSettingsValue(
            KeyValueConfigurationCollection settings,
            string key)
        {
            if ((settings == null) || (key.IsNullOrEmptyTrimmed()))
                throw new ArgumentNullException(nameof(settings));

            var ret = string.Empty;

            try
            {
                ret = settings[key].Value;
            }
            catch (Exception ex)
            {
                throw new IndexOutOfRangeException($"Configuration value for key '{key}' not found.", ex);
            }

            return ret;
        }


        /// <summary>
        /// Validates the display properties.
        /// </summary>
        public virtual void ValidateDisplayProperties()
        {
            var dps = new Dictionary<string, DisplayProperty>();

            Credit.ValidateDisplayProperties();

            // Test initialization
            dps.Add(nameof(Comment), Comment);
            dps.Add(nameof(RequestCountToday), RequestCountToday, null, RequestCountToday.ToString(Constants.IntegerFormat, CultureInfo.CurrentCulture));
            dps.Add(nameof(HitCountToday), HitCountToday, null, HitCountToday.ToString(Constants.IntegerFormat, CultureInfo.CurrentCulture));
            dps.Add(nameof(RequestCountTotal), RequestCountTotal, null, RequestCountTotal.ToString(Constants.IntegerFormat, CultureInfo.CurrentCulture));
            dps.Add(nameof(HitCountTotal), HitCountTotal, null, HitCountTotal.ToString(Constants.IntegerFormat, CultureInfo.CurrentCulture));
            dps.Add(nameof(TimeoutMilliSeconds), TimeoutMilliSeconds, null, TimeoutMilliSeconds.ToString(Constants.IntegerFormat, CultureInfo.CurrentCulture));
        }

    }

}
