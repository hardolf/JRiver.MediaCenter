// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Serialization;

using MediaCenter.McWs;
using MediaCenter.SharedComponents;

using Newtonsoft.Json;


namespace MediaCenter.LyricsFinder.Model.LyricServices
{

    /// <summary>
    /// MusiXmatchService lyrics service.
    /// </summary>
    /// <seealso cref="AbstractLyricService" />
    [Serializable]
    public class MusiXmatchService : AbstractLyricService, ILyricService
    {

        // The current search, for the error message when a lyric request fails. Each search has its own clone of the service.
        [NonSerialized]
        private McMplItem _mcItem;

        [NonSerialized]
        private bool _isGetAll;


        /// <summary>
        /// Gets or sets the token.
        /// </summary>
        /// <value>
        /// The token.
        /// </value>
        [XmlElement]
        public string Token { get; set; }

        /// <inheritdoc />
        [XmlIgnore]
        public override string MissingSettingText => Token.IsNullOrEmptyTrimmed() ? "the API key (Token) is missing" : null;


        /// <summary>
        /// Initializes a new instance of the <see cref="MusiXmatchService"/> class.
        /// </summary>
        public MusiXmatchService()
            : base()
        {
            IsImplemented = true;
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="MusiXmatchService" /> class as a copy of the specified source.
        /// </summary>
        /// <param name="source">The source.</param>
        public MusiXmatchService(MusiXmatchService source)
            : base(source)
        {
            IsImplemented = true;
        }


        /// <summary>
        /// Clones this instance.
        /// </summary>
        /// <returns>
        ///   <see cref="MusiXmatchService" /> object.
        /// </returns>
        public override ILyricService Clone()
        {
            var ret = new MusiXmatchService(this)
            {
                Token = Token
            };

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

            DisplayProperties.Add(nameof(Token), Token, null, isEditAllowed: true);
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
        /// <exception cref="System.ArgumentNullException">uri</exception>
        protected override async Task<string> ExtractOneLyricTextAsync(Uri uri, CancellationToken cancellationToken)
        {
            if (uri == null) throw new ArgumentNullException(nameof(uri));

            var ret = await base.ExtractOneLyricTextAsync(uri, cancellationToken).ConfigureAwait(false);
            var json = await HttpGetStringAsync(uri, cancellationToken).ConfigureAwait(false);

            // Deserialize the returned JSON
            var lyricDyn = JsonConvert.DeserializeObject<dynamic>(json);

            // As in the search, the real status is in the JSON header. The search may still be answered when the
            // usage limit is reached for the lyrics, so it must be checked here too.
            var statusCode = (int?)lyricDyn?.message?.header?.status_code ?? 0;

            if (statusCode == 404)
                return null; // The track has no lyric

            if (statusCode != 200)
                ApiStatusError(statusCode, (string)lyricDyn?.message?.header?.hint, _mcItem, _isGetAll, isLyricRequest: true);

            var lyricDynBody = lyricDyn.message.body;
            dynamic lyricsDyn;

            try
            {
                lyricsDyn = lyricDynBody?.lyrics;
            }
            catch
            {
                return null;
            }

            ret = (string)lyricsDyn?.lyrics_body ?? string.Empty;

            var lyricUrl = (lyricsDyn?.backlink_url == null) ? null : new Uri((string)lyricsDyn?.backlink_url);
            var lyricTrackingUrl = (lyricsDyn?.html_tracking_url == null) ? null : new Uri((string)lyricsDyn?.html_tracking_url);
            var copyright = (string)lyricsDyn?.lyrics_copyright ?? string.Empty;

            // If found, add the found lyric to the list
            if (!ret.IsNullOrEmptyTrimmed())
                await AddFoundLyric(ret, lyricUrl, lyricTrackingUrl, copyright).ConfigureAwait(false);

            return ret;
        }


        /// <summary>
        /// Searches for tracks.
        /// </summary>
        /// <param name="uri">The URI of the search.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The found tracks, without those that Musixmatch says have no lyric.</returns>
        private async Task<List<(long TrackId, long CommonTrackId, string Artist, string Title)>> SearchTracksAsync(Uri uri, CancellationToken cancellationToken)
        {
            var ret = new List<(long TrackId, long CommonTrackId, string Artist, string Title)>();
            var json = await HttpGetStringAsync(uri, cancellationToken).ConfigureAwait(false);

            // Deserialize the returned JSON
            var searchDyn = JsonConvert.DeserializeObject<dynamic>(json);

            // Musixmatch answers HTTP 200 even on failure; the real status is in the JSON header,
            // and on failure the body is an empty array instead of an object holding track_list.
            var statusCode = (int?)searchDyn?.message?.header?.status_code ?? 0;

            if (statusCode == 404)
                return ret; // Nothing found

            if (statusCode != 200)
                ApiStatusError(statusCode, (string)searchDyn?.message?.header?.hint, _mcItem, _isGetAll);

            var returnedCount = 0;

            foreach (var trackDyn in searchDyn.message.body.track_list)
            {
                var track = trackDyn?.track;

                returnedCount++;

                if (((int?)track?.has_lyrics ?? 1) == 0)
                    continue;

                // The values are converted, so the dynamic JSON values do not make the later calls dynamically bound
                ret.Add(((long)(track?.track_id ?? 0), (long)(track?.commontrack_id ?? 0), (string)track?.artist_name, (string)track?.track_name));
            }

            // To compare with the Musixmatch dashboard, which seems to count each returned track as a "Track" hit
            int available = (int?)searchDyn?.message?.header?.available ?? -1;
            await Helpers.Logging.LogAsync(0, $"{Credit.ServiceName} track.search for \"{_mcItem?.Artist}\" - \"{_mcItem?.Name}\": "
                + $"{returnedCount} tracks returned, {ret.Count} with lyrics, {available} available.", true).ConfigureAwait(false);

            return ret;
        }


        /// <summary>
        /// Processes the specified MediaCenter item.
        /// </summary>
        /// <param name="mcItem">The current Media Center item.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <param name="isGetAll">if set to <c>true</c> get all search hits; else get the first one only.</param>
        /// <returns>
        ///   <see cref="AbstractLyricService" /> descendant object of type <see cref="MusiXmatchService" />.
        /// </returns>
        /// <exception cref="ArgumentNullException">item</exception>
        /// <exception cref="LyricServiceCommunicationException"></exception>
        /// <exception cref="LyricServiceBaseException"></exception>
        /// <exception cref="System.ArgumentNullException">item</exception>
        public override async Task<AbstractLyricService> ProcessAsync(McMplItem mcItem, CancellationToken cancellationToken, bool isGetAll = false)
        {
            if (mcItem == null) throw new ArgumentNullException(nameof(mcItem));

            _mcItem = mcItem;
            _isGetAll = isGetAll;

            var title = SongMatcher.RemoveRecordingNote(mcItem.Name);
            // Musixmatch counts each returned track against the daily limit, not each call (proven 2026-12-19), so only
            // tracks with lyrics are asked for; the others were dropped below anyway
            // A manual search asks for no more tracks than it may fetch lyrics for; an automatic one keeps the default page
            var uri = Utility.BuildRequestUri($"{Credit.ServiceUrl}/track.search",
                ("apikey", Token), ("q_artist", mcItem.Artist), ("q_track", title), ("f_has_lyrics", "1"),
                ("page_size", isGetAll ? (object)MaxLyricsPerService : null));

            try
            {
                await base.ProcessAsync(mcItem, cancellationToken).ConfigureAwait(false); // Result: not found

                // Example requests:
                // https://api.musixmatch.com/ws/1.1/track.search?apikey=xxxxxxxxxxxxxxxxxxxxx&q_artist=Dire%20Straits&q_track=Lions
                // https://api.musixmatch.com/ws/1.1/track.lyrics.get?apikey=xxxxxxxxxxxxxxxxxxxxx&track_id=72952844&commontrack_id=61695

                // First we search for the track by the artist
                var tracks = await SearchTracksAsync(uri, cancellationToken).ConfigureAwait(false);

                // Then for the track title alone, if lyrics by other artists are wanted too
                if (!mcItem.Artist.IsNullOrEmptyTrimmed() && !IsArtistRequired(mcItem, isGetAll))
                {
                    // Half the default page of 10: songs with the same title by other artists are only a fallback
                    uri = Utility.BuildRequestUri($"{Credit.ServiceUrl}/track.search",
                        ("apikey", Token), ("q_track", title), ("f_has_lyrics", "1"), ("page_size", Math.Min(5, MaxLyricsPerService)));
                    tracks = tracks.Union(await SearchTracksAsync(uri, cancellationToken).ConfigureAwait(false)).ToList();
                }

                // Now we get the lyrics for the matching tracks, each with one request
                var matches = SelectMatchingSongs(tracks, t => (t.Artist, t.Title), mcItem, isGetAll)
                    .Select(m => (Utility.BuildRequestUri($"{Credit.ServiceUrl}/track.lyrics.get",
                        ("apikey", Token), ("track_id", m.Song.TrackId), ("commontrack_id", m.Song.CommonTrackId)), m.IsArtistMatch));

                await ExtractMatchingLyricTextsAsync(matches, cancellationToken, isGetAll).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw; // A canceled search is not a service failure
            }
            catch (LyricServiceBaseException)
            {
                throw; // Already describes the failure, see ApiStatusError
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
        /// Throws an exception describing a failure status from the Musixmatch API.
        /// A status that will not go away by itself during the search disables the service.
        /// </summary>
        /// <param name="statusCode">The status code from the JSON response header.</param>
        /// <param name="hint">The hint from the JSON response header, if any.</param>
        /// <param name="mcItem">The current Media Center item.</param>
        /// <param name="isGetAll">if set to <c>true</c> get all search hits; else get the first one only.</param>
        /// <param name="isLyricRequest">if set to <c>true</c> the failing request was for a lyric; else it was the search for the track.</param>
        /// <exception cref="LyricsQuotaExceededException">On status 401, 402 or 429, or 403 from the search; the service is suspended for the rest of the session.</exception>
        /// <exception cref="LyricServiceBaseException">On any other failure status.</exception>
        private void ApiStatusError(int statusCode, string hint, McMplItem mcItem, bool isGetAll, bool isLyricRequest = false)
        {
            var reason = statusCode switch
            {
                400 => "bad request",
                401 => "invalid or missing API key",
                402 => "usage limit reached",
                403 => "not authorized",
                429 => "too many requests",
                500 => "internal server error",
                503 => "service unavailable",
                _ => hint.IsNullOrEmptyTrimmed() ? "unknown status" : hint,
            };

            var msg = $"{Credit.ServiceName} returned status {statusCode} ({reason}) for: " + Constants.NewLine
                + $"\"{mcItem.Artist}\" - \"{mcItem.Album}\" - \"{mcItem.Name}\".";

            // A 403 on a lyric may be about that track only, so it is a failure but does not suspend the service
            if ((statusCode is 401 or 402 or 429) || ((statusCode == 403) && !isLyricRequest))
            {
                IsActive = false;

                throw new LyricsQuotaExceededException(msg + Constants.NewLine
                    + "The service is suspended for the rest of this session. " + Constants.NewLine
                    + "Check it in the lyric service form, where it can also be resumed.",
                    isGetAll, Credit, mcItem);
            }

            throw new LyricServiceBaseException(msg, isGetAll, Credit, mcItem);
        }


        /// <summary>
        /// Refreshes the service settings from the service configuration file.
        /// </summary>
        public override async Task RefreshServiceSettingsAsync()
        {
            await base.RefreshServiceSettingsAsync().ConfigureAwait(false);

            CreateDisplayProperties();
        }


        /// <summary>
        /// Validates the display properties.
        /// </summary>
        public override void ValidateDisplayProperties()
        {
            base.ValidateDisplayProperties();

            // Test initialization
            var dps = new Dictionary<string, DisplayProperty>
            {
                { nameof(Token), Token }
            };
        }

    }

}
