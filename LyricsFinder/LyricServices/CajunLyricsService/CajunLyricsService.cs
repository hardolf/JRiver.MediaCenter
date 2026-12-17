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
using System.Xml.Linq;
using System.Xml.Serialization;

using MediaCenter.McWs;
using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder.Model.LyricServices
{

    /// <summary>
    /// CajunLyrics Lyrics API service.
    /// </summary>
    /// <seealso cref="AbstractLyricService" />
    [Serializable]
    public class CajunLyricsService : AbstractLyricService, ILyricService
    {

        /// <summary>
        /// Initializes a new instance of the <see cref="CajunLyricsService"/> class.
        /// </summary>
        public CajunLyricsService()
            : base()
        {
            IsImplemented = true;
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="CajunLyricsService" /> class as a copy of the specified source.
        /// </summary>
        /// <param name="source">The source.</param>
        public CajunLyricsService(CajunLyricsService source)
            : base(source)
        {
            IsImplemented = true;
        }


        /// <summary>
        /// Clones this instance.
        /// </summary>
        /// <returns>
        ///   <see cref="CajunLyricsService" /> object.
        /// </returns>
        public override ILyricService Clone()
        {
            var ret = new CajunLyricsService(this);

            // The hit and request counters are added back to the source service after a search.
            // This is done in the LyricSearch.SearchAsync method.

            ret.CreateDisplayProperties();

            return ret;
        }


        /// <summary>
        /// Gets the shortest pause in milliseconds between two requests to the service.
        /// </summary>
        /// <remarks>
        /// Measured 2026-12-17: 11 requests with a pause of 1 second gave "429 Too Many Requests" with a wait of 10 seconds,
        /// while 14 requests with a pause of 1.5 seconds gave none.
        /// </remarks>
        protected override int MinimumPauseMilliSeconds => 1500;


        /// <summary>
        /// Searches for songs.
        /// </summary>
        /// <param name="uri">The URI of the search.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>The found songs. The service answers with up to 25 songs that only share a word or less with the item,
        /// also when the artist is in the request.</returns>
        private async Task<List<(string Id, string Artist, string Title)>> SearchSongsAsync(Uri uri, CancellationToken cancellationToken)
        {
            string Text(XElement parent, string name) => parent.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value;

            var xmlText = await HttpGetStringAsync(uri, cancellationToken).ConfigureAwait(false);

            return XElement.Parse(xmlText, LoadOptions.PreserveWhitespace)
                .Descendants()
                .Where(e => e.Name.LocalName == "SearchLyricsResult")
                .Select(e => (Id: Text(e, "Id"), Artist: Text(e, "Artist"), Title: Text(e, "Title")))
                .Where(x => int.TryParse(x.Id, out _))
                .ToList();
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
            var xmlText = await HttpGetStringAsync(uri, cancellationToken).ConfigureAwait(false);

            // Deserialize the returned XML
            var loadOptions = LoadOptions.PreserveWhitespace;
            var xElement = XElement.Parse(xmlText, loadOptions);
            var lyrics = xElement.DescendantNodes()
                         .OfType<XElement>()
                         .Where(n => n.Name.LocalName == "Lyric");

            if (lyrics.Any() && (lyrics.First().Value != "Not found"))
                ret = lyrics.First().Value;

            // If found, add the found lyric to the list
            if (!ret.IsNullOrEmptyTrimmed())
                await AddFoundLyric(ret, null, null, null).ConfigureAwait(false);

            return ret;
        }


        /// <summary>
        /// Processes the specified MediaCenter item.
        /// </summary>
        /// <param name="mcItem">The current Media Center item.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <param name="isGetAll">if set to <c>true</c> get all search hits; else get the first one only.</param>
        /// <returns>
        ///   <see cref="AbstractLyricService" /> descendant object of type <see cref="CajunLyricsService" />.
        /// </returns>
        /// <exception cref="ArgumentNullException">item</exception>
        /// <exception cref="LyricServiceCommunicationException"></exception>
        /// <exception cref="LyricServiceBaseException"></exception>
        /// <exception cref="System.ArgumentNullException">item</exception>
        public override async Task<AbstractLyricService> ProcessAsync(McMplItem mcItem, CancellationToken cancellationToken, bool isGetAll = false)
        {
            if (mcItem == null) throw new ArgumentNullException(nameof(mcItem));

            Uri uri = null;

            try
            {
                await base.ProcessAsync(mcItem, cancellationToken).ConfigureAwait(false); // Result: not found

                // Example GET requests:
                // https://api.cajunlyrics.com/LyricSearchList.php?artist=Bruce%20Daigrepont&title=La%20Jalouserie
                // https://api.cajunlyrics.com/LyricDirectSearch.php?artist=Bruce%20Daigrepont&title=La%20Jalouserie
                // https://api.cajunlyrics.com/LyricDirectSearch.php?ID=64

                var itemName = SongMatcher.RemoveRecordingNote(mcItem.Name);
                var uriText = Credit.ServiceUrl.ToString();

                if (itemName.EndsWith("?", StringComparison.InvariantCultureIgnoreCase))
                    itemName = itemName.Substring(0, itemName.Length - 1);

                if (uriText.EndsWith("/", StringComparison.InvariantCultureIgnoreCase))
                    uriText = uriText.Substring(0, uriText.Length - 1);

                // First we search for the artist and track title
                uri = Utility.BuildRequestUri($"{uriText}/LyricSearchList.php", ("artist", mcItem.Artist), ("title", itemName));

                var songs = await SearchSongsAsync(uri, cancellationToken).ConfigureAwait(false);

                // Then for the track title alone, if lyrics by other artists are wanted too
                if (!mcItem.Artist.IsNullOrEmptyTrimmed() && !IsArtistRequired(mcItem, isGetAll))
                {
                    uri = Utility.BuildRequestUri($"{uriText}/LyricSearchList.php", ("title", itemName));
                    songs = songs.Union(await SearchSongsAsync(uri, cancellationToken).ConfigureAwait(false)).ToList();
                }

                var matches = SelectMatchingSongs(songs, x => (x.Artist, x.Title), mcItem, isGetAll)
                    .Select(m => (Utility.BuildRequestUri($"{uriText}/LyricDirectSearch.php", ("id", m.Song.Id)), m.IsArtistMatch));

                await ExtractMatchingLyricTextsAsync(matches, cancellationToken, isGetAll).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw; // A canceled search is not a service failure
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
