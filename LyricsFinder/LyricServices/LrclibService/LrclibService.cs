// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Serialization;

using MediaCenter.McWs;
using MediaCenter.SharedComponents;

using Newtonsoft.Json;


namespace MediaCenter.LyricsFinder.Model.LyricServices
{

    /// <summary>
    /// LRCLIB lyrics service.
    /// </summary>
    /// <seealso cref="AbstractLyricService" />
    /// <remarks>
    /// API documentation: https://lrclib.net/docs.
    /// </remarks>
    [Serializable]
    public class LrclibService : AbstractLyricService, ILyricService
    {

        // LRCLIB allows about 90 requests a minute, and about 180 with an application ID
        private const int _pauseMilliSeconds = 700;
        private const int _pauseWithAppIdMilliSeconds = 350;

        // LRCLIB requires the name and version of the application and a link to it
        private static readonly string _userAgent =
            $"LyricsFinder v{typeof(LrclibService).Assembly.GetName().Version.ToString(3)} (https://github.com/hardolf/JRiver.MediaCenter)";


        /// <summary>
        /// Gets or sets the optional application ID from https://lrclib.net/developers.
        /// </summary>
        /// <value>
        /// The application ID, sent in the Lrclib-App-Id header; empty for anonymous access. It is not a secret.
        /// </value>
        [XmlElement]
        public string AppId { get; set; }

        /// <inheritdoc />
        [XmlIgnore]
        protected override int MinimumPauseMilliSeconds => AppId.IsNullOrEmptyTrimmed() ? _pauseMilliSeconds : _pauseWithAppIdMilliSeconds;

        /// <inheritdoc />
        [XmlIgnore]
        protected override IReadOnlyDictionary<string, string> RequestHeaders
        {
            get
            {
                var ret = new Dictionary<string, string> { { "User-Agent", _userAgent } };

                if (!AppId.IsNullOrEmptyTrimmed())
                    ret.Add("Lrclib-App-Id", AppId.Trim());

                return ret;
            }
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="LrclibService"/> class.
        /// </summary>
        /// <remarks>
        /// The service is active from the start, as it needs neither an account nor a key.
        /// </remarks>
        public LrclibService()
            : base()
        {
            IsActive = true;
            IsImplemented = true;
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="LrclibService" /> class as a copy of the specified source.
        /// </summary>
        /// <param name="source">The source.</param>
        public LrclibService(LrclibService source)
            : base(source)
        {
            AppId = source.AppId;
            IsImplemented = true;
        }


        /// <summary>
        /// Clones this instance.
        /// </summary>
        /// <returns>
        ///   <see cref="LrclibService" /> object.
        /// </returns>
        public override ILyricService Clone()
        {
            var ret = new LrclibService(this);

            // The hit and request counters are added back to the source service after a search.
            // This is done in the LyricSearch.SearchAsync method.

            ret.CreateDisplayProperties();

            return ret;
        }


        /// <summary>
        /// Creates the display properties.
        /// </summary>
        public override void CreateDisplayProperties()
        {
            base.CreateDisplayProperties();

            DisplayProperties.Add(nameof(AppId), AppId, caption: "Lrclib-App-Id",
                toolTips: "Optional application ID from https://lrclib.net/developers, allows more requests per minute", isEditAllowed: true);
        }


        /// <summary>
        /// Searches for records.
        /// </summary>
        /// <param name="uri">The URI of the search.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The found records.</returns>
        private async Task<List<LrclibRecord>> SearchRecordsAsync(Uri uri, CancellationToken cancellationToken)
        {
            var json = await HttpGetStringAsync(uri, cancellationToken).ConfigureAwait(false);

            return JsonConvert.DeserializeObject<List<LrclibRecord>>(json) ?? new List<LrclibRecord>();
        }


        /// <summary>
        /// Processes the specified MediaCenter item.
        /// </summary>
        /// <param name="mcItem">The current Media Center item.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <param name="isGetAll">if set to <c>true</c> get all search hits; else get the first one only.</param>
        /// <returns>
        ///   <see cref="AbstractLyricService" /> descendant object of type <see cref="LrclibService" />.
        /// </returns>
        /// <exception cref="ArgumentNullException">mcItem</exception>
        /// <exception cref="LyricServiceCommunicationException">The request failed.</exception>
        /// <exception cref="LyricServiceBaseException">The search failed for another reason.</exception>
        public override async Task<AbstractLyricService> ProcessAsync(McMplItem mcItem, CancellationToken cancellationToken, bool isGetAll = false)
        {
            if (mcItem == null) throw new ArgumentNullException(nameof(mcItem));

            Uri uri = null;

            try
            {
                await base.ProcessAsync(mcItem, cancellationToken, isGetAll).ConfigureAwait(false); // Result: not found

                // LRCLIB cannot search without a title, and without an artist no hit can be trusted in an automatic search
                if (mcItem.Name.IsNullOrEmptyTrimmed() || (!isGetAll && mcItem.Artist.IsNullOrEmptyTrimmed()))
                    return this;

                // Example request:
                // https://lrclib.net/api/search?track_name=Sultans%20of%20Swing&artist_name=Dire%20Straits

                var serviceUrl = Credit.ServiceUrl.AbsoluteUri.TrimEnd('/');

                var title = SongMatcher.RemoveRecordingNote(mcItem.Name);
                var hasArtist = !mcItem.Artist.IsNullOrEmptyTrimmed();

                uri = Utility.BuildRequestUri($"{serviceUrl}/search", ("track_name", title),
                    ("artist_name", hasArtist ? mcItem.Artist.Trim() : null));

                // The answer holds the complete lyrics, so one request is enough
                var records = await SearchRecordsAsync(uri, cancellationToken).ConfigureAwait(false);

                // But search for the title alone too, if lyrics by other artists are wanted
                if (hasArtist && !IsArtistRequired(mcItem, isGetAll))
                {
                    uri = Utility.BuildRequestUri($"{serviceUrl}/search", ("track_name", title));
                    records.AddRange(await SearchRecordsAsync(uri, cancellationToken).ConfigureAwait(false));
                }

                var matches = SelectMatchingSongs(records.Where(r => r != null), r => (r.ArtistName, r.TrackName), mcItem, isGetAll);

                foreach (var (record, isArtistMatch) in LrclibMatcher.Sort(matches, mcItem))
                {
                    var foundLyric = await AddFoundLyric(record.PlainLyrics, new Uri($"{serviceUrl}/get/{record.Id}")).ConfigureAwait(false);

                    if (foundLyric != null)
                        foundLyric.IsOtherArtist = !isArtistMatch;

                    if (!isGetAll)
                        break;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw; // A canceled search is not a service failure
            }
            catch (LyricServiceBaseException)
            {
                throw; // Already describes the failure
            }
            catch (HttpStatusException ex) when ((ex.StatusCode == HttpStatusCode.Unauthorized) && !AppId.IsNullOrEmptyTrimmed())
            {
                IsActive = false; // Every further request would fail too

                throw new LyricServiceBaseException($"{Credit.ServiceName} does not accept the Lrclib-App-Id. " + Constants.NewLine
                    + "The service is suspended for the rest of this session. " + Constants.NewLine
                    + "Correct or clear the ID in the lyric service form, where the service can also be resumed.",
                    isGetAll, Credit, mcItem, ex);
            }
            catch (HttpRequestException ex)
            {
                throw new LyricServiceCommunicationException($"{Credit.ServiceName} request failed for: " +
                    Constants.NewLine + $"\"{mcItem.Artist}\" - \"{mcItem.Album}\" - \"{mcItem.Name}\".",
                    isGetAll, Credit, mcItem, uri, ex);
            }
            catch (Exception ex)
            {
                throw new LyricServiceBaseException($"{Credit.ServiceName} process failed for: " +
                    Constants.NewLine + $"\"{mcItem.Artist}\" - \"{mcItem.Album}\" - \"{mcItem.Name}\".",
                    isGetAll, Credit, mcItem, ex);
            }

            return this;
        }


        /// <summary>
        /// Refreshes the service settings from the service configuration file.
        /// </summary>
        public override async Task RefreshServiceSettingsAsync()
        {
            await base.RefreshServiceSettingsAsync().ConfigureAwait(false);

            CreateDisplayProperties();
        }

    }

}
