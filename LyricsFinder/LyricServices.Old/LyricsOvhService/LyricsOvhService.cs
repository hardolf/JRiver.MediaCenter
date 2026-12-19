// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

using MediaCenter.McWs;
using MediaCenter.SharedComponents;

using Newtonsoft.Json;


namespace MediaCenter.LyricsFinder.Model.LyricServices
{

    /// <summary>
    /// lyrics.ovh lyrics service, used in a manual search only.
    /// </summary>
    /// <seealso cref="AbstractLyricService" />
    /// <remarks>
    /// <para>API: <c>GET https://api.lyrics.ovh/v1/{artist}/{title}</c> answers <c>{"lyrics": "..."}</c>, or 404 when
    /// nothing is found, which takes about 5 seconds.</para>
    /// <para>The answer does not tell which song was found, and the lookup is loose: "Another Brick in the Wall (Part 2)"
    /// gave the lyric of Part I in a test. As nobody checks the lyric in "Search all", the service is only used in a
    /// manual search, where the user sees the lyric before it is saved (Bent, 2026-12-19).</para>
    /// </remarks>
    [Serializable]
    public class LyricsOvhService : AbstractLyricService, ILyricService
    {

        // No limit is documented
        private const int _pauseMilliSeconds = 1000;

        // A first line naming the song: "Pink Floyd -- Another Brick In The Wall (Part I)" followed by an empty line, as a
        // verse may hold " -- " too, or the French "Paroles de la chanson Waterloo par ABBA", with or without one
        private static readonly Regex _headingRegex = new Regex(
            @"\A\s*(?:[^\r\n]+ -- [^\r\n]+\r?\n[ \t]*\r?\n|Paroles de la chanson [^\r\n]+ par [^\r\n]+\r?\n(?:[ \t]*\r?\n)?)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly IReadOnlyDictionary<string, string> _requestHeaders = new Dictionary<string, string>
        {
            { "User-Agent", $"LyricsFinder v{typeof(LyricsOvhService).Assembly.GetName().Version.ToString(3)} (https://github.com/hardolf/JRiver.MediaCenter)" }
        };


        /// <inheritdoc />
        protected override int MinimumPauseMilliSeconds => _pauseMilliSeconds;

        /// <inheritdoc />
        protected override IReadOnlyDictionary<string, string> RequestHeaders => _requestHeaders;


        /// <summary>
        /// The answer of lyrics.ovh.
        /// </summary>
        private sealed class LyricsOvhAnswer
        {
            [JsonProperty("lyrics")]
            public string Lyrics { get; set; }
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="LyricsOvhService"/> class.
        /// </summary>
        /// <remarks>
        /// The service is active from the start, as it needs neither an account nor a key.
        /// </remarks>
        public LyricsOvhService()
            : base()
        {
            IsActive = true;
            IsImplemented = true;
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="LyricsOvhService" /> class as a copy of the specified source.
        /// </summary>
        /// <param name="source">The source.</param>
        public LyricsOvhService(LyricsOvhService source)
            : base(source)
        {
            IsImplemented = true;
        }


        /// <summary>
        /// Clones this instance.
        /// </summary>
        /// <returns>
        ///   <see cref="LyricsOvhService" /> object.
        /// </returns>
        public override ILyricService Clone()
        {
            var ret = new LyricsOvhService(this);

            // The hit and request counters are added back to the source service after a search.
            // This is done in the LyricSearch.SearchAsync method.

            ret.CreateDisplayProperties();

            return ret;
        }


        /// <summary>
        /// Removes a first line that only names the song.
        /// </summary>
        /// <param name="lyric">The lyric from lyrics.ovh.</param>
        /// <returns>The lyric without such a line.</returns>
        public static string RemoveHeading(string lyric)
        {
            return (lyric == null) ? null : _headingRegex.Replace(lyric, string.Empty, 1);
        }


        /// <summary>
        /// Processes the specified MediaCenter item.
        /// </summary>
        /// <param name="mcItem">The current Media Center item.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <param name="isGetAll">if set to <c>true</c> get all search hits, in a manual search; else get the first one only, in "Search all".</param>
        /// <returns>
        ///   <see cref="AbstractLyricService" /> descendant object of type <see cref="LyricsOvhService" />.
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

                // Only in a manual search, see the remarks; lyrics.ovh needs both artist and title
                if (!isGetAll || mcItem.Name.IsNullOrEmptyTrimmed() || mcItem.Artist.IsNullOrEmptyTrimmed())
                    return this;

                // Example request:
                // https://api.lyrics.ovh/v1/Dire%20Straits/Sultans%20of%20Swing

                var serviceUrl = Credit.ServiceUrl.AbsoluteUri.TrimEnd('/');
                var title = SongMatcher.RemoveRecordingNote(mcItem.Name);

                uri = new Uri($"{serviceUrl}/{Uri.EscapeDataString(mcItem.Artist.Trim())}/{Uri.EscapeDataString(title)}");

                string json;

                try
                {
                    json = await HttpGetStringAsync(uri, cancellationToken).ConfigureAwait(false);
                }
                catch (HttpStatusException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
                {
                    return this; // lyrics.ovh answers 404 when it has no lyric
                }

                var answer = JsonConvert.DeserializeObject<LyricsOvhAnswer>(json);

                await AddFoundLyric(RemoveHeading(answer?.Lyrics), uri).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw; // A canceled search is not a service failure
            }
            catch (LyricServiceBaseException)
            {
                throw; // Already describes the failure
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
