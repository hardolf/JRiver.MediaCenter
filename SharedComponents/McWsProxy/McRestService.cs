// Authors: Bent, with Claude Opus 5 and Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

using MediaCenter.SharedComponents;

/*
 * Documentation for JRiver MediaCenter REST Web service can be found here:
 * https://wiki.jriver.com/index.php/Web_Service_Interface
 * and on the installed Media Center:
 * http://localhost:52199/MCWS/v1/
 * 
 */


namespace MediaCenter.McWs
{

    /// <summary>
    /// JRiver MediaCenter REST Web service type.
    /// </summary>
    /// <remarks>
    /// Internal: callers use <see cref="McRestServiceClient"/> through <see cref="IMcReadService"/>,
    /// <see cref="IMcControlService"/>, <see cref="IMcWriteService"/> or <see cref="IMcRestService"/>.
    /// </remarks>
    internal static class McRestService
    {

        private const string _missingTokenMessage = "Token must be specified.";


        /// <summary>
        /// Gets the MediaCenter MCWS access key.
        /// </summary>
        /// <value>
        /// The MediaCenter MCWS access key.
        /// </value>
        public static string McWsAccessKey { get; private set; }

        /// <summary>
        /// Gets the MediaCenter MCWS password.
        /// </summary>
        /// <value>
        /// The MediaCenter MCWS password.
        /// </value>
        public static string McWsPassword { get; private set; }

        /// <summary>
        /// Gets the MediaCenter MCWS URL.
        /// </summary>
        /// <value>
        /// The MediaCenter MCWS URL.
        /// </value>
        public static string McWsUrl { get; private set; }

        /// <summary>
        /// Gets the MediaCenter MCWS user name.
        /// </summary>
        /// <value>
        /// The MediaCenter MCWS user name.
        /// </value>
        public static string McWsUserName { get; private set; }

        /// <summary>
        /// Gets or sets the token.
        /// </summary>
        /// <value>
        /// The token.
        /// </value>
        public static string McWsToken { get; private set; }

        /*
        /// <summary>
        /// Adds to playing now.
        /// </summary>
        /// <returns>
        ///   <see cref="McResponse" /> object.
        /// </returns>
        public static async Task<McResponse> AddToPlayingNow(int key)
        {
            var requestUrl = CreateRequestUrl(McCommandEnum.AddToPlayingNow, key);
            var rsp = await Utility.DoTextRequestAsync(requestUrl).ConfigureAwait(false);
            var ret = new McResponse(rsp);

            return ret;
        }
        */


        /// <summary>
        /// Creates the request URL for MC server.
        /// </summary>
        /// <param name="command">The command.</param>
        /// <param name="key">The key.</param>
        /// <param name="field">The field.</param>
        /// <param name="value">The value.</param>
        /// <returns>
        /// MediaCenter REST service request URL string.
        /// </returns>
        /// <exception cref="Exception">Token must be specified.
        /// or
        /// Token must be specified.</exception>
        /// <exception cref="NotImplementedException">CreateRequestUrl for command \"{command}</exception>
        /// <exception cref="ArgumentException">id must be specified.</exception>
        private static Uri CreateRequestUrl(McCommandEnum command, int key = -1, string field = null, string value = null)
        {
            var sb = new StringBuilder(McWsUrl);
            UriBuilder ret;

            if ((sb[sb.Length - 1] == '\\')
                || (sb[sb.Length - 1] == '/'))
                sb.Length--;

            if (!(new[] { McCommandEnum.Alive, McCommandEnum.Authenticate }).Contains(command)
                && McWsToken.IsNullOrEmptyTrimmed())
                    throw new ArgumentException(_missingTokenMessage);

            switch (command)
            {
                case McCommandEnum.AddToPlayingNow:
                    sb.Append($"/Playlist/AddFile?Token={McWsToken.UrlEncoded()}&PlaylistType=ID&FileType=Key&File={key}");
                    break;

                case McCommandEnum.Alive:
                case McCommandEnum.Authenticate:
                    sb.Append($"/{command}");
                    break;

                case McCommandEnum.GetImage:
                    sb.Append($"/File/{command}?Token={McWsToken.UrlEncoded()}&File={key}&FileType=Key&Type=Thumbnail&ThumbnailSize=Large&Format=jpg");
                    break;

                case McCommandEnum.GetInfo:
                    sb.Append($"/File/{command}?Token={McWsToken.UrlEncoded()}&Action=MPL&File={value.UrlEncoded()}");
                    break;

                case McCommandEnum.GetInfoFull:
                    sb.Append($"/File/GetInfo?Token={McWsToken.UrlEncoded()}&Action=MPL&Fields=Calculated&File={value.UrlEncoded()}");
                    break;

                case McCommandEnum.Info:
                case McCommandEnum.PlayPause:
                case McCommandEnum.Stop:
                    sb.Append($"/Playback/{command}?Token={McWsToken.UrlEncoded()}");
                    break;

                case McCommandEnum.PlayByIndex:
                    sb.Append($"/Playback/{command}?Token={McWsToken.UrlEncoded()}&Index={key}");
                    break;

                case McCommandEnum.PlayByKey:
                    sb.Append($"/Playback/{command}?Token={McWsToken.UrlEncoded()}&Key={key}");
                    break;

                case McCommandEnum.Playlist:
                    sb.Append($"/Playback/{command}?Token={McWsToken.UrlEncoded()}&Action=MPL");
                    break;

                case McCommandEnum.PlaylistFiles:
                    sb.Append($"/Playlist/Files?Token={McWsToken.UrlEncoded()}&PlaylistType=ID&Action=MPL&Playlist={key}");
                    break;

                case McCommandEnum.PlaylistFields:
                    sb.Append($"/Playlist/Files?Token={McWsToken.UrlEncoded()}&PlaylistType=ID&Action=MPL&Playlist={key}&Fields={field.UrlEncoded()}");
                    break;

                case McCommandEnum.SearchFields:
                    sb.Append($"/Files/Search?Token={McWsToken.UrlEncoded()}&Action=MPL&Query={value.UrlEncoded()}&Fields={field.UrlEncoded()}");
                    break;

                case McCommandEnum.LibraryFields:
                    sb.Append($"/Library/Fields?Token={McWsToken.UrlEncoded()}");
                    break;

                case McCommandEnum.PlaylistList:
                    sb.Append($"/Playlists/List?Token={McWsToken.UrlEncoded()}");
                    break;

                case McCommandEnum.PlaylistListForItem:
                    sb.Append($"/File/GetPlaylists?Token={McWsToken.UrlEncoded()}&File={key}");
                    break;

                case McCommandEnum.PlayPlaylist:
                    sb.Append($"/Playback/{command}?Token={McWsToken.UrlEncoded()}&Playlist={key}");
                    break;

                case McCommandEnum.Position:
                    if (key < -1)
                        sb.Append($"/Playback/{command}?Token={McWsToken.UrlEncoded()}");
                    else
                        sb.Append($"/Playback/{command}?Token={McWsToken.UrlEncoded()}&Position={key}");

                    if (!field.IsNullOrEmptyTrimmed())
                    {
                        var rel = int.Parse(field, CultureInfo.InvariantCulture);

                        if (rel != 0)
                            sb.Append($"&Relative={rel}");
                    }
                    break;

                case McCommandEnum.SetInfo:
                    sb.Append($"/File/{command}?Token={McWsToken.UrlEncoded()}&File={key}&FileType=Key&Formatted=1&Field={field.UrlEncoded()}&Value={value.UrlEncoded()}");
                    break;

                default:
                    throw new NotImplementedException($"CreateRequestUrl for command \"{command}\" is not implemented.");
            }

            try
            {
                ret = new UriBuilder(sb.ToString());
            }
            catch (UriFormatException ex)
            {
                throw new UriFormatException($"{ex.Message}, URI: {sb.ToString().RedactQuery()}", ex);
            }

            return ret.Uri;
        }


        /// <summary>
        /// Gets authentication from MC server.
        /// </summary>
        /// <returns>
        ///   <see cref="McAliveResponse" /> object.
        /// </returns>
        /// <remarks>
        /// This must be the first command to the MediaCenter Web Service.
        /// </remarks>
        public static async Task<McAliveResponse> GetAliveAsync()
        {
            var requestUrl = CreateRequestUrl(McCommandEnum.Alive);
            var rsp = await Utility.HttpGetStringAsync(requestUrl).ConfigureAwait(false);
            var ret = new McAliveResponse(rsp);

            return ret;
        }


        /// <summary>
        /// Gets authentication from MC server.
        /// </summary>
        /// <returns>
        ///   <see cref="McAuthenticationResponse" /> object.
        /// </returns>
        /// <remarks>
        /// <para>This must be the second command to the MediaCenter Web Service.</para>
        /// <para>For subsequent requests, the returned authentication token is taken from the static <see cref="McWsToken" /> property.</para>
        /// </remarks>
        public static async Task<McAuthenticationResponse> GetAuthenticationAsync()
        {
            var user = McWsUserName;
            var psw = McWsPassword;
            var requestUrl = CreateRequestUrl(McCommandEnum.Authenticate);
            var rsp = await Utility.HttpGetStringAsync(requestUrl, user, psw).ConfigureAwait(false);
            var ret = new McAuthenticationResponse(rsp);

            McWsToken = ret.Token;

            return ret;
        }


        /// <summary>
        /// Gets the image from MC server.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns>
        ///   <see cref="McGetImageResponse" /> object.
        /// </returns>
        public static async Task<McGetImageResponse> GetImageAsync(int key)
        {
            var requestUrl = CreateRequestUrl(McCommandEnum.GetImage, key);
            var rsp = await Utility.HttpGetImageAsync(requestUrl).ConfigureAwait(false);
            var ret = new McGetImageResponse(rsp);

            return ret;
        }


        /// <summary>
        /// Get the playback info.
        /// </summary>
        /// <param name="fileKey">The file key.</param>
        /// <param name="includeCalculated">if set to <c>true</c> include calculated fields; else do not.</param>
        /// <returns>
        ///   <see cref="McInfoResponse" /> object.
        /// </returns>
        public static async Task<McMplResponse> GetInfoAsync(string fileKey, bool includeCalculated = false)
        {
            var cmd = (includeCalculated) ? McCommandEnum.GetInfoFull : McCommandEnum.GetInfo;
            var requestUrl = CreateRequestUrl(cmd, value: fileKey);
            var rsp = await Utility.HttpGetStringAsync(requestUrl).ConfigureAwait(false);
            var ret = await McMplResponse.CreateMcMplResponseAsync(rsp).ConfigureAwait(false);

            return ret;
        }


        /// <summary>
        /// Gets the a playlist from MC server.
        /// </summary>
        /// <param name="id">The identifier.</param>
        /// <param name="name">The name, optional.</param>
        /// <returns>
        ///   <see cref="McMplResponse" /> object.
        /// </returns>
        public static async Task<McMplResponse> GetPlaylistFilesAsync(int id, string name = "")
        {
            var requestUrl = CreateRequestUrl(McCommandEnum.PlaylistFiles, id);
            var rsp = await Utility.HttpGetStringAsync(requestUrl).ConfigureAwait(false);
            var ret = await McMplResponse.CreateMcMplResponseAsync(rsp, id, name).ConfigureAwait(false);

            return ret;
        }


        /// <summary>
        /// Gets the named fields of every file in a playlist, as raw MCWS strings.
        /// </summary>
        /// <remarks>
        /// Unlike <see cref="GetPlaylistFilesAsync"/> it fetches no cover images and only the fields asked for,
        /// so it scales to the whole library. Calculated fields such as <c>Album Artist (auto)</c> are only
        /// delivered when named here. A field MediaCenter has no value for is left out of that file's dictionary.
        /// </remarks>
        /// <param name="playlistId">The playlist ID.</param>
        /// <param name="fields">The MediaCenter field names, e.g. <c>Key</c>, <c>Album</c>, <c>Date (year)</c>.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>One case-insensitive field dictionary per file, in playlist order.</returns>
        /// <exception cref="ArgumentNullException">fields</exception>
        /// <exception cref="ArgumentException">At least one field must be specified.</exception>
        public static async Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> GetPlaylistFieldsAsync(int playlistId, IEnumerable<string> fields, CancellationToken cancellationToken)
        {
            if (fields is null) throw new ArgumentNullException(nameof(fields));

            var fieldList = string.Join(",", fields.Where(f => !f.IsNullOrEmptyTrimmed()).Select(f => f.Trim()));

            if (fieldList.Length == 0) throw new ArgumentException("At least one field must be specified.", nameof(fields));

            var requestUrl = CreateRequestUrl(McCommandEnum.PlaylistFields, playlistId, fieldList);
            var rsp = await Utility.HttpGetStringAsync(requestUrl, cancellationToken: cancellationToken).ConfigureAwait(false);

            return ParseMplFields(rsp);
        }


        /// <summary>
        /// Searches the library and gets the named fields of every matching file, as raw MCWS strings.
        /// </summary>
        /// <remarks>
        /// Like <see cref="GetPlaylistFieldsAsync"/>, it fetches no cover images and only the fields asked for.
        /// </remarks>
        /// <param name="query">The MediaCenter search, e.g. <c>[Media Type]=[Audio]</c>.</param>
        /// <param name="fields">The MediaCenter field names, e.g. <c>Key</c>, <c>Album</c>, <c>Date (year)</c>.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>One case-insensitive field dictionary per file.</returns>
        /// <exception cref="ArgumentNullException">query or fields</exception>
        /// <exception cref="ArgumentException">At least one field must be specified.</exception>
        public static async Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> SearchFieldsAsync(string query, IEnumerable<string> fields, CancellationToken cancellationToken)
        {
            if (query is null) throw new ArgumentNullException(nameof(query));
            if (fields is null) throw new ArgumentNullException(nameof(fields));

            var fieldList = string.Join(",", fields.Where(f => !f.IsNullOrEmptyTrimmed()).Select(f => f.Trim()));

            if (fieldList.Length == 0) throw new ArgumentException("At least one field must be specified.", nameof(fields));

            var requestUrl = CreateRequestUrl(McCommandEnum.SearchFields, field: fieldList, value: query);
            var rsp = await Utility.HttpGetStringAsync(requestUrl, cancellationToken: cancellationToken).ConfigureAwait(false);

            return ParseMplFields(rsp);
        }


        /// <summary>
        /// Gets the definitions of every field in the library, standard and user-defined.
        /// </summary>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>
        /// One case-insensitive attribute dictionary per field, as MCWS delivers them: <c>Name</c>, <c>DisplayName</c>,
        /// <c>DataType</c>, <c>EditType</c> and <c>Type</c>.
        /// </returns>
        public static async Task<IReadOnlyList<IReadOnlyDictionary<string, string>>> GetLibraryFieldsAsync(CancellationToken cancellationToken)
        {
            var requestUrl = CreateRequestUrl(McCommandEnum.LibraryFields);
            var rsp = await Utility.HttpGetStringAsync(requestUrl, cancellationToken: cancellationToken).ConfigureAwait(false);
            var ret = new List<IReadOnlyDictionary<string, string>>();

            foreach (var field in XDocument.Parse(rsp).Descendants("Field"))
            {
                var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                foreach (var attribute in field.Attributes())
                {
                    if (!dict.ContainsKey(attribute.Name.LocalName))
                        dict.Add(attribute.Name.LocalName, attribute.Value);
                }

                ret.Add(dict);
            }

            return ret;
        }


        /// <summary>
        /// Parses an MPL document into one field dictionary per item.
        /// </summary>
        /// <param name="mplXml">The MPL XML.</param>
        /// <returns>One case-insensitive field dictionary per item; the first of duplicate field names wins.</returns>
        internal static IReadOnlyList<IReadOnlyDictionary<string, string>> ParseMplFields(string mplXml)
        {
            var ret = new List<IReadOnlyDictionary<string, string>>();

            foreach (var item in XDocument.Parse(mplXml).Descendants("Item"))
            {
                var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                foreach (var field in item.Elements("Field"))
                {
                    var name = (string)field.Attribute("Name");

                    if (!name.IsNullOrEmptyTrimmed() && !dict.ContainsKey(name))
                        dict.Add(name, field.Value);
                }

                ret.Add(dict);
            }

            return ret;
        }


        /// <summary>
        /// Gets the play list from MC server.
        /// </summary>
        /// <returns>
        ///   <see cref="McMplResponse" /> object.
        /// </returns>
        public static async Task<McPlayListsResponse> GetPlayListsAsync()
        {
            var requestUrl = CreateRequestUrl(McCommandEnum.PlaylistList);
            var rsp = await Utility.HttpGetStringAsync(requestUrl).ConfigureAwait(false);
            var ret = await McPlayListsResponse.CreateMcPlayListsResponseAsync(rsp).ConfigureAwait(false);

            return ret;
        }


        /// <summary>
        /// Gets the play list for a single item from MC server.
        /// </summary>
        /// <param name="key">The item key.</param>
        /// <returns>
        ///   <see cref="McMplResponse" /> object.
        /// </returns>
        public static async Task<McResponse> GetPlayListsForItemAsync(int key)
        {
            var requestUrl = CreateRequestUrl(McCommandEnum.PlaylistListForItem, key);
            var rsp = await Utility.HttpGetStringAsync(requestUrl).ConfigureAwait(false);
            var ret = new McResponse(rsp);

            return ret;
        }


        /// <summary>
        /// Gets the current "Playing Now" list from MC server.
        /// </summary>
        /// <returns>
        ///   <see cref="McMplResponse" /> object.
        /// </returns>
        public static async Task<McMplResponse> GetPlayNowListAsync()
        {
            var requestUrl = CreateRequestUrl(McCommandEnum.Playlist);
            var rsp = await Utility.HttpGetStringAsync(requestUrl).ConfigureAwait(false);
            var ret = await McMplResponse.CreateMcMplResponseAsync(rsp, 0, "Playing Now").ConfigureAwait(false);

            return ret;
        }


        /// <summary>
        /// Get the playback info.
        /// </summary>
        /// <returns>
        ///   <see cref="McInfoResponse" /> object.
        /// </returns>
        public static async Task<McInfoResponse> InfoAsync()
        {
            var requestUrl = CreateRequestUrl(McCommandEnum.Info);
            var rsp = await Utility.HttpGetStringAsync(requestUrl).ConfigureAwait(false);
            var ret = new McInfoResponse(rsp);

            return ret;
        }


        /// <summary>
        /// Initializes this instance with the specified MediaCenter MCWS parameters.
        /// </summary>
        /// <param name="mcWebServiceAccessKey">The MediaCenter MCWS access key.</param>
        /// <param name="mcWebServiceUrl">The MediaCenter MCWS URL.</param>
        /// <param name="mcWsUserName">Name of the MediaCenter MCWS user.</param>
        /// <param name="mcWsPassword">The MediaCenter MCWS password.</param>
        /// <exception cref="ArgumentNullException">Parameter must be specified: {nameof(mcWebServiceAccessKey)}.
        /// or
        /// Parameter must be specified: {nameof(mcWebServiceUrl)}.
        /// or
        /// Parameter must be specified: {nameof(mcWsUserName)}.
        /// or
        /// Parameter must be specified: {nameof(mcWsPassword)}.</exception>
        public static void Init(string mcWebServiceAccessKey, string mcWebServiceUrl, string mcWsUserName, string mcWsPassword)
        {
            if (mcWebServiceAccessKey.IsNullOrEmptyTrimmed()) throw new ArgumentNullException(nameof(mcWebServiceAccessKey));
            if (mcWebServiceUrl.IsNullOrEmptyTrimmed()) throw new ArgumentNullException(nameof(mcWebServiceUrl));
            if (mcWsUserName.IsNullOrEmptyTrimmed()) throw new ArgumentNullException(nameof(mcWsUserName));
            if (mcWsPassword.IsNullOrEmptyTrimmed()) throw new ArgumentNullException(nameof(mcWsPassword));

            McWsAccessKey = mcWebServiceAccessKey;
            McWsUrl = mcWebServiceUrl;
            McWsUserName = mcWsUserName;
            McWsPassword = mcWsPassword;
        }


        /// <summary>
        /// Plays the item in the Playing Now list by the index.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <returns>
        ///   <see cref="McResponse" /> object.
        /// </returns>
        public static async Task<McResponse> PlayByIndexAsync(int index)
        {
            var requestUrl = CreateRequestUrl(McCommandEnum.PlayByIndex, index);
            var rsp = await Utility.HttpGetStringAsync(requestUrl).ConfigureAwait(false);
            var ret = new McResponse(rsp);

            return ret;
        }


        /// <summary>
        /// Plays the item by the file key.
        /// </summary>
        /// <param name="key">The file key.</param>
        /// <returns>
        ///   <see cref="McResponse" /> object.
        /// </returns>
        public static async Task<McResponse> PlayByKeyAsync(int key)
        {
            var requestUrl = CreateRequestUrl(McCommandEnum.PlayByKey, key);
            var rsp = await Utility.HttpGetStringAsync(requestUrl).ConfigureAwait(false);
            var ret = new McResponse(rsp);

            return ret;
        }


        /// <summary>
        /// Pauses the playing.
        /// </summary>
        /// <returns>
        ///   <see cref="McResponse" /> object.
        /// </returns>
        public static async Task<McResponse> PlayPauseAsync()
        {
            var requestUrl = CreateRequestUrl(McCommandEnum.PlayPause);
            var rsp = await Utility.HttpGetStringAsync(requestUrl).ConfigureAwait(false);
            var ret = new McResponse(rsp);

            return ret;
        }


        /// <summary>
        /// Plays the playlist with the specified ID.
        /// </summary>
        /// <param name="id">The identifier.</param>
        /// <returns>
        ///   <see cref="McResponse" /> object.
        /// </returns>
        public static async Task<McResponse> PlayPlaylistAsync(int id)
        {
            var requestUrl = CreateRequestUrl(McCommandEnum.PlayPlaylist, id);
            var rsp = await Utility.HttpGetStringAsync(requestUrl).ConfigureAwait(false);
            var ret = new McResponse(rsp);

            return ret;
        }


        /// <summary>
        /// Stops the playing.
        /// </summary>
        /// <returns>
        ///   <see cref="McResponse" /> object.
        /// </returns>
        public static async Task<McResponse> PlayStopAsync()
        {
            var requestUrl = CreateRequestUrl(McCommandEnum.Stop);
            var rsp = await Utility.HttpGetStringAsync(requestUrl).ConfigureAwait(false);
            var ret = new McResponse(rsp);

            return ret;
        }


        public static async Task<McResponse> PositionAsync(int? position = null, int? relative = null)
        {
            var requestUrl = CreateRequestUrl(McCommandEnum.Position, position ?? int.MinValue, relative?.ToString(CultureInfo.InvariantCulture));
            var rsp = await Utility.HttpGetStringAsync(requestUrl).ConfigureAwait(false);
            var ret = new McResponse(rsp);

            return ret;
        }


        /// <summary>
        /// Sets the information of an item to the MC server.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <param name="field">The field.</param>
        /// <param name="value">The value.</param>
        /// <returns>
        ///   <see cref="McSetInfoResponse" /> object.
        /// </returns>
        public static async Task<McSetInfoResponse> SetInfoAsync(int key, string field, string value)
        {
            var requestUrl = CreateRequestUrl(McCommandEnum.SetInfo, key, field, value);
            var rsp = await Utility.HttpGetStringAsync(requestUrl).ConfigureAwait(false);
            var ret = new McSetInfoResponse(rsp);

            return ret;
        }

    }

}
