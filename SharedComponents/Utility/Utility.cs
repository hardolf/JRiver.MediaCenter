// Authors: Bent, with Claude Opus 5 and Claude Opus 5.5 (Anthropic)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MediaCenter.SharedComponents
{

    /// <summary>
    /// StreamWriter extensions for UTF-8.
    /// </summary>
    public static class StreamWriterExtensions
    {

        /// <summary>
        /// Opretter en StreamWriter med korrekt UTF-8 encoding til XML header
        /// </summary>
        public static StreamWriter CreateUTF8(this Stream stream)
        {
            return new StreamWriterUTF8(stream);
        }


        public static StreamWriter CreateUTF8NoBOM(this Stream stream)
        {
            return new StreamWriterUTF8NoBOM(stream);
        }
    }



    /// <summary>
    /// StreamWriter for UTF-8 with BOM.
    /// </summary>
    public sealed class StreamWriterUTF8 : StreamWriter
    {
        public StreamWriterUTF8(Stream stream) : base(stream, Encoding.UTF8, 1024)
        {
        }

        public override Encoding Encoding => Encoding.UTF8;
    }



    /// <summary>
    /// StreamWriter for UTF-8 without BOM.
    /// </summary>
    public sealed class StreamWriterUTF8NoBOM : StreamWriter
    {
        public StreamWriterUTF8NoBOM(Stream stream)
            : base(stream, new UTF8Encoding(false), 1024)  // ← false = no BOM
        {
        }

        public override Encoding Encoding => Encoding.UTF8;
    }


    /// <summary>
    /// StringWriter with forced UTF-8 document header.
    /// </summary>
    public class StringWriterUTF8 : StringWriter
    {
        public StringWriterUTF8(StringBuilder sb) : base(sb, CultureInfo.InvariantCulture) { }
        public override Encoding Encoding => Encoding.UTF8;
    }



    /// <summary>
    /// Utilities for the LyricsFinder.
    /// </summary>
    public static class Utility
    {

        private const int _defaultHttpTimeoutMilliSeconds = 100000; // The default timeout of HttpClient

        // We don't dispose of these objects
        private static readonly HttpClient _httpClientAnonymous;
        private static readonly object _httpClientLock = new object();
        private static HttpClient _httpClientWithCredentials;
        private static string _httpClientUserName;
        private static string _httpClientPassword;
        private static readonly Dictionary<string, string> _httpHeaders = new Dictionary<string, string>
            {
                // { "Accept-Charset", "ISO-8859-1" }, // Avoid this, obsolete
                // { "Accept", "text/html,application/xhtml+xml,application/xml" }, // Not used yet...
                { "Accept-Encoding", "gzip, deflate" }, // Only use this if also using AutomaticDecompression on the handler, as it will otherwise make problems with some lyric services, e.g. CajunLyricsService
                // The User-Agent is not among these, as the application may set it after the clients are created, see DefaultUserAgent
            };

        // Utility's own User-Agent, until the application sets its own
        private static readonly string _ownUserAgent =
            $"JRiver.MediaCenter Utility v{typeof(Utility).Assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version ?? "0"} (https://github.com/hardolf/JRiver.MediaCenter)";

        private static string _defaultUserAgent = _ownUserAgent;


        /// <summary>
        /// Gets or sets the User-Agent sent with every HTTP request that does not set its own.
        /// </summary>
        /// <value>
        /// Set it once at start to the application's name, version and link, e.g.
        /// "LyricsFinder v1.4.2 (https://github.com/hardolf/JRiver.MediaCenter)"; empty or <c>null</c> restores Utility's
        /// own, "JRiver.MediaCenter Utility v&lt;version&gt; (…)".
        /// </value>
        /// <remarks>
        /// The application sets it rather than Utility finding it, as a plug-in or an add-in runs inside another program
        /// (Media Center, Excel), which would otherwise be named.
        /// </remarks>
        public static string DefaultUserAgent
        {
            get => Volatile.Read(ref _defaultUserAgent);
            set => Volatile.Write(ref _defaultUserAgent, value.IsNullOrEmptyTrimmed() ? _ownUserAgent : value.Trim());
        }


        /// <summary>
        /// Initializes the <see cref="Utility"/> class.
        /// </summary>
        static Utility()
        {
            _httpClientAnonymous = CreateHttpClient();
        }


        /// <summary>
        /// Make the TextBox fit its contents.
        /// </summary>
        /// <param name="control">The text box.</param>
        /// <param name="padding">The padding.</param>
        /// <exception cref="ArgumentNullException">control</exception>
        /// <remarks>
        /// Source: http://csharphelper.com/blog/2018/02/resize-a-textbox-to-fit-its-text-in-c/
        /// </remarks>
        public static void AutoSizeTextBox(this Control control, Padding? padding = null)
        {
            if (control is null) throw new ArgumentNullException(nameof(control));

            const int x_margin = 0;
            const int y_margin = 2;

            if (!padding.HasValue)
                padding = Padding.Empty;

            Size size = TextRenderer.MeasureText(control.Text, control.Font);

            control.ClientSize = new Size(size.Width + x_margin + padding.Value.Left + padding.Value.Right,
                size.Height + y_margin + padding.Value.Top + padding.Value.Bottom);
        }


        /// <summary>
        /// Capitalizes the word using proper case.
        /// </summary>
        /// <param name="word">The word.</param>
        /// <param name="cultureInfo">The culture information.</param>
        /// <returns>
        /// Capitalized word string.
        /// </returns>
        /// <exception cref="ArgumentNullException">word</exception>
        /// <exception cref="ArgumentException">The {nameof(word)} may not contain spaces: {word}.</exception>
        /// <remarks>
        /// For definition, <see href="https://www.computerhope.com/jargon/p/proper-case.htm" />.
        /// </remarks>
        public static string CapitalizeWord(this string word, CultureInfo cultureInfo = null)
        {
            if (word is null) throw new ArgumentNullException(nameof(word));

            var ci = cultureInfo ?? CultureInfo.CurrentCulture;
            var ret = word;

            if (ret.Contains(' ')) throw new ArgumentException($"The {nameof(word)} may not contain spaces: \"{word}\".");

            if (ret.Length > 0)
                ret = char.ToUpper(ret[0], ci) + ret.Substring(1);

            return ret;
        }


        /// <summary>
        /// Capitalizes the word using title case.
        /// </summary>
        /// <param name="word">The word.</param>
        /// <param name="cultureInfo">The culture information.</param>
        /// <returns>
        /// Capitalized word string.
        /// </returns>
        /// <exception cref="ArgumentNullException">word</exception>
        /// <exception cref="ArgumentException">The {nameof(word)} may not contain spaces: {word}.</exception>
        /// <remarks>
        /// For definition, <see href="https://www.computerhope.com/jargon/t/title-case.htm" />.
        /// </remarks>
        public static string CapitalizeWordTitle(this string word, CultureInfo cultureInfo = null)
        {
            if (word is null) throw new ArgumentNullException(nameof(word));

            var ci = cultureInfo ?? CultureInfo.CurrentCulture;
            var ret = word;

            if (ret.Contains(' ')) throw new ArgumentException($"The {nameof(word)} may not contain spaces: \"{word}\".");
            if (ret.Length > 3)
                ret = ret.CapitalizeWord();
            else
                ret = ret.ToLower(ci);

            return ret;
        }


        /// <summary>
        /// Determines whether the input string contains one or more of the strings in the specified compare list.
        /// </summary>
        /// <param name="input">The input.</param>
        /// <param name="compareList">The compare list.</param>
        /// <returns>
        ///   <c>true</c> if the input string contains one or more of the strings in the specified compare list; otherwise, <c>false</c>.
        /// </returns>
        /// <exception cref="ArgumentNullException">input or compareList</exception>
        /// <remarks>
        /// The comparison is case-insensitive. Empty or blank entries in <paramref name="compareList"/> are ignored,
        /// since every string contains the empty string and would otherwise always match.
        /// </remarks>
        public static bool Contains(this string input, IEnumerable<string> compareList)
        {
            if (input.IsNullOrEmptyTrimmed()) throw new ArgumentNullException(nameof(input));
            if (compareList == null) throw new ArgumentNullException(nameof(compareList));

            input = input.ToUpperInvariant();

            var ret = compareList
                .Where(s => !s.IsNullOrEmptyTrimmed())
                .Any(s => input.Contains(s.ToUpperInvariant()));

            return ret;
        }


        /// <summary>
        /// Splits the input string at the specified separators into a list of trimmed, non-empty entries.
        /// </summary>
        /// <param name="input">The input, e.g. a comma or semicolon separated list. May be <c>null</c> or empty.</param>
        /// <param name="separators">The separator characters.</param>
        /// <returns>
        /// The trimmed, non-empty entries; an empty list if <paramref name="input"/> is <c>null</c>, empty or blank.
        /// </returns>
        public static List<string> SplitToTrimmedList(this string input, params char[] separators)
        {
            if (input.IsNullOrEmptyTrimmed()) return new List<string>();

            var ret = input
                .Split(separators, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .ToList();

            return ret;
        }


        /// <summary>
        /// Creates the HTTP client.
        /// </summary>
        /// <param name="userName">Name of the user.</param>
        /// <param name="password">The password.</param>
        /// <returns>
        /// The new HTTP client.
        /// </returns>
        /// <remarks>
        /// <para>If <c>userName</c> is not specified, an anonymous HTTP client is created.</para>
        /// <para>The client has no timeout of its own, each request sets its own in <see cref="HttpGetAsync{T}"/>.</para>
        /// </remarks>
        private static HttpClient CreateHttpClient(string userName = "", string password = "")
        {
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            };

            if (!userName.IsNullOrEmptyTrimmed())
            {
                handler.Credentials = new NetworkCredential(userName, password);
                handler.PreAuthenticate = true; // Only the first request has to go through the 401 challenge
            }

            var ret = new HttpClient(handler, true)
            {
                Timeout = Timeout.InfiniteTimeSpan
            };

            foreach (var httpHeader in _httpHeaders)
            {
                ret.DefaultRequestHeaders.TryAddWithoutValidation(httpHeader.Key, httpHeader.Value);
            }

            return ret;
        }


        /// <summary>
        /// DLLs the configuration file.
        /// </summary>
        /// <returns></returns>
        public static string DllConfigurationFile()
        {
            var assy = Assembly.GetExecutingAssembly();
            var ret = $"{assy.Location}.config";

            return ret;
        }


        /// <summary>
        /// Enables or disables the tool strip items named in the toolStripItems.
        /// </summary>
        /// <param name="isEnabled">if set to <c>true</c>, the tool strip items are enabled; else they are disabled.</param>
        /// <param name="toolStripItems">The tool strip items.</param>
        /// <remarks>
        /// <para>If empty tool strip item list, all tool strip items are enabled or disabled.</para>
        /// </remarks>
        public static void EnableOrDisableToolStripItems(bool isEnabled, params ToolStripItem[] toolStripItems)
        {
            if (toolStripItems.IsNullOrEmpty()) throw new ArgumentNullException(nameof(toolStripItems));

            foreach (var item in toolStripItems)
            {
                if (item is ToolStripMenuItem menu)
                    EnableOrDisableToolStripMenuItems(menu, isEnabled);
                else if (item is ToolStripItem itm)
                    itm.Enabled = isEnabled;
            }
        }


        /// <summary>
        /// Enables or disables ALL the menu items under the parent menu.
        /// </summary>
        /// <param name="parentMenu">The parent menu.</param>
        /// <param name="isEnabled">If set to <c>true</c>, the menus are enabled; else they are disabled.</param>
        /// <remarks>
        /// <para>The process is recursive, i.e. if a menu is enabled, all its sub-menus are enabled too - and vice versa</para>
        /// </remarks>
        public static void EnableOrDisableToolStripMenuItems(ToolStripMenuItem parentMenu, bool isEnabled)
        {
            if (parentMenu is null) throw new ArgumentNullException(nameof(parentMenu));

            parentMenu.Enabled = isEnabled;

            foreach (var item in parentMenu.DropDownItems)
            {
                if (item is ToolStripMenuItem menu)
                {
                    menu.Enabled = isEnabled;

                    if (menu.DropDownItems.Count > 0)
                        EnableOrDisableToolStripMenuItems(menu, isEnabled);
                }
                else if (item is ToolStripItem subItem)
                    EnableOrDisableToolStripItems(isEnabled, subItem);
            }
        }


        public static string GetActualAsyncMethodName([CallerMemberName] string name = null) => name;


        /// <summary>
        /// Gets the total text from all the text boxes in the parent control.
        /// </summary>
        /// <param name="parentControl">The parent control.</param>
        /// <returns>
        /// Appended string with all the text boxes' trimmed texts, with CR+LF as separators.
        /// </returns>
        /// <remarks>This routine can be used as a simple "serialization" function.</remarks>
        public static string GetAllControlText(this Control parentControl)
        {
            if (parentControl is null) throw new ArgumentNullException(nameof(parentControl));

            var ret = new StringBuilder();

            ret.AppendLine($"{parentControl.Name}: {parentControl.Text.Trim()}");

            foreach (var ctl in parentControl.Controls)
            {
                if (ctl is TextBox txt)
                    ret.AppendLine($"{txt.Name}: {txt.Text.Trim()}");
                else if (ctl is NumericUpDown ud)
                    ret.AppendLine($"{ud.Name}: {ud.Value.ToString(CultureInfo.InvariantCulture).Trim()}");
                else if (ctl is CheckBox chk)
                    ret.AppendLine($"{chk.Name}: {chk.Checked}");
            }

            return ret.ToString();
        }


        /// <summary>
        /// Gets the focused control.
        /// </summary>
        /// <param name="control">The control.</param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException">control</exception>
        public static Control GetFocusedControl(Control control)
        {
            if (control is null) throw new ArgumentNullException(nameof(control));

            var container = control as IContainerControl;

            while (container != null)
            {
                control = container.ActiveControl;
                container = control as IContainerControl;
            }

            return control;
        }


        /// <summary>
        /// Gets the size of the control text.
        /// </summary>
        /// <param name="control">The control.</param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException">control</exception>
        public static Size GetControlTextSize(this Control control)
        {
            if (control is null) throw new ArgumentNullException(nameof(control));

            Size ret = TextRenderer.MeasureText(control.Text, control.Font);

            return ret;
        }


        /// <summary>
        /// Token for the user's Documents folder in configured paths, e.g. "%MYDOCUMENTS%\LyricsFinder\LyricsFinder.xml".
        /// </summary>
        /// <remarks>
        /// No environment variable points to Documents: "%USERPROFILE%\Documents" misses a moved Documents folder.
        /// </remarks>
        public const string MyDocumentsToken = "%MYDOCUMENTS%";


        /// <summary>
        /// Expands a configured path: <see cref="MyDocumentsToken"/> becomes the user's real Documents folder,
        /// then the environment variables are expanded.
        /// </summary>
        /// <param name="path">The path.</param>
        /// <returns>The expanded path.</returns>
        /// <exception cref="ArgumentNullException">path</exception>
        public static string ExpandPath(string path)
        {
            if (path is null) throw new ArgumentNullException(nameof(path));

            var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

            // No Documents folder, e.g. for some service accounts: fall back to the pre-1.4.0 location
            if (documents.Length == 0)
                documents = Environment.ExpandEnvironmentVariables(@"%USERPROFILE%\Documents");

            var ret = Regex.Replace(path, Regex.Escape(MyDocumentsToken), _ => documents, RegexOptions.IgnoreCase);

            return Environment.ExpandEnvironmentVariables(ret);
        }


        /// <summary>
        /// Gets the linker time.
        /// </summary>
        /// <param name="assembly">The assembly.</param>
        /// <param name="target">The target.</param>
        /// <returns>
        /// The assembly build datetime.
        /// </returns>
        /// <exception cref="ArgumentNullException">assembly</exception>
        /// <remarks>
        /// <para>Sources:</para>
        /// <para>https://stackoverflow.com/questions/1600962/displaying-the-build-date</para>
        /// <para>https://blog.codinghorror.com/determining-build-date-the-hard-way/</para>
        /// </remarks>
        public static DateTime GetLinkerTime(this Assembly assembly, TimeZoneInfo target = null)
        {
            if (assembly is null) throw new ArgumentNullException(nameof(assembly));

            const int c_PeHeaderOffset = 60;
            const int c_LinkerTimestampOffset = 8;

            var filePath = assembly.Location;
            var buffer = new byte[2048];

            using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read))
                stream.Read(buffer, 0, 2048);

            var offset = BitConverter.ToInt32(buffer, c_PeHeaderOffset);
            var secondsSince1970 = BitConverter.ToInt32(buffer, offset + c_LinkerTimestampOffset);
            var epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

            var linkTimeUtc = epoch.AddSeconds(secondsSince1970);

            var tz = target ?? TimeZoneInfo.Local;
            var localTime = TimeZoneInfo.ConvertTimeFromUtc(linkTimeUtc, tz);

            return localTime;
        }


        /// <summary>
        /// Gets the program info text.
        /// </summary>
        /// <param name="assembly">The assembly.</param>
        /// <returns>
        /// Program info text.
        /// </returns>
        public static string GetProgramInfo(Assembly assembly = null)
        {
            var assy = assembly ?? Assembly.GetCallingAssembly();
            //var company = string.Empty;
            var copyright = string.Empty;
            var description = string.Empty;
            var title = string.Empty;
            var v = assy?.GetName()?.Version ?? new Version();
            var version = v.ToString();
            var ret = new StringBuilder();

            foreach (var attr in Attribute.GetCustomAttributes(assy))
            {
                // Check for the AssemblyTitle attribute.
                if (attr is AssemblyTitleAttribute titleAttr)
                    title = titleAttr.Title;

                // Check for the AssemblyDescription attribute.
                else if (attr is AssemblyDescriptionAttribute descAttr)
                    description = descAttr.Description;

                // Check for the AssemblyCompany attribute.
                // else if (attr is AssemblyCompanyAttribute companyAttr)
                //    company = companyAttr.Company;

                // Check for the AssemblyCompany attribute.
                else if (attr is AssemblyCopyrightAttribute crAttr)
                    copyright = crAttr.Copyright;
            }

            ret.AppendFormat(CultureInfo.InvariantCulture, "{0} version {1}", title, version);
            ret.AppendLine();
            ret.AppendLine(description);
            ret.Append(copyright);

            return ret.ToString();
        }



        /// <summary>
        /// Gets the HTTP client to use for the specified credentials.
        /// </summary>
        /// <param name="userName">Name of the user.</param>
        /// <param name="password">The password.</param>
        /// <returns>
        /// The anonymous HTTP client if <c>userName</c> is not specified; else the HTTP client with these credentials.
        /// </returns>
        private static HttpClient GetHttpClient(string userName, string password)
        {
            if (userName.IsNullOrEmptyTrimmed())
                return _httpClientAnonymous;

            lock (_httpClientLock)
            {
                if ((_httpClientWithCredentials == null) || (userName != _httpClientUserName) || (password != _httpClientPassword))
                {
                    // The old HTTP client is not disposed, as a request in progress may still be using it
                    _httpClientWithCredentials = CreateHttpClient(userName, password);
                    _httpClientUserName = userName;
                    _httpClientPassword = password;
                }

                return _httpClientWithCredentials;
            }
        }


        /// <summary>
        /// Gets the time to wait from the Retry-After header, which holds either a number of seconds or a date.
        /// </summary>
        /// <param name="response">The response.</param>
        /// <returns>The time to wait; <c>null</c> if the response has no such header.</returns>
        private static TimeSpan? GetRetryAfter(HttpResponseMessage response)
        {
            var retryAfter = response.Headers.RetryAfter;
            var ret = retryAfter?.Delta ?? (retryAfter?.Date - DateTimeOffset.UtcNow);

            return (ret < TimeSpan.Zero) ? TimeSpan.Zero : ret;
        }


        /// <summary>
        /// Throws if the response is a bot protection challenge instead of the real response.
        /// </summary>
        /// <param name="response">The response.</param>
        /// <param name="requestUrl">The request URL, shown redacted in the message.</param>
        /// <exception cref="HttpBotChallengeException">The response is an AWS WAF or Cloudflare challenge, or an empty 202 response.</exception>
        /// <remarks>
        /// <para>An empty 202 is counted as a challenge, because that is how AWS WAF answers a client that does not
        /// ask for HTML; see section 9.7 of the architecture report. A 202 with content and no challenge header
        /// passes, as it may be a valid response.</para>
        /// <para>The response content is buffered by SendAsync, so reading it here does not consume it.</para>
        /// </remarks>
        private static async Task ThrowIfBotChallengeAsync(HttpResponseMessage response, Uri requestUrl)
        {
            string protection = null;

            if (response.Headers.Contains("x-amzn-waf-action"))
                protection = "AWS WAF";
            else if (response.Headers.TryGetValues("cf-mitigated", out var values)
                && values.Any(v => v.Trim().Equals("challenge", StringComparison.OrdinalIgnoreCase)))
                protection = "Cloudflare";
            else if (response.StatusCode == HttpStatusCode.Accepted)
            {
                var body = (response.Content == null)
                    ? Array.Empty<byte>()
                    : await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);

                if (body.Length == 0)
                    protection = "unidentified";
            }

            if (protection == null) return;

            throw new HttpBotChallengeException(
                $"The service answered with a bot protection challenge ({protection}, HTTP {(int)response.StatusCode}) "
                + $"instead of a response. Request: \"{requestUrl.RedactQuery()}\".",
                response.StatusCode, protection);
        }


        /// <summary>
        /// Sends the GET request and reads the response content.
        /// </summary>
        /// <typeparam name="T">The type of the content.</typeparam>
        /// <param name="requestUrl">The request URL.</param>
        /// <param name="userName">Name of the user.</param>
        /// <param name="password">The password.</param>
        /// <param name="timeoutMilliSeconds">The timeout in milliseconds. 0 or negative: 100 seconds.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <param name="readContent">The function reading the response content.</param>
        /// <param name="headers">The request headers, or <c>null</c>. A header given here replaces the default one, e.g. User-Agent.</param>
        /// <returns>
        /// The response content.
        /// </returns>
        /// <exception cref="HttpStatusException">The service answered with a status code that is not a success.</exception>
        /// <exception cref="HttpRequestException">\"The call to the service failed: \"{ex.Message}\". Request: \"{requestUrl.RedactQuery()}\".
        /// or
        /// \"The call to the service timed out after {timeout} ms. Request: \"{requestUrl.RedactQuery()}\".</exception>
        /// <exception cref="HttpBotChallengeException">The service answered with a bot protection challenge.</exception>
        /// <exception cref="OperationCanceledException">The <c>cancellationToken</c> was canceled.</exception>
        private static async Task<T> HttpGetAsync<T>(Uri requestUrl, string userName, string password, int timeoutMilliSeconds, CancellationToken cancellationToken, Func<HttpContent, Task<T>> readContent,
            IEnumerable<KeyValuePair<string, string>> headers = null)
        {
            var client = GetHttpClient(userName, password);
            var timeout = (timeoutMilliSeconds > 0) ? timeoutMilliSeconds : _defaultHttpTimeoutMilliSeconds;

            using (var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            using (var request = new HttpRequestMessage(HttpMethod.Get, requestUrl))
            {
                HttpStatusCode? failedStatusCode = null;
                TimeSpan? retryAfter = null;

                foreach (var header in headers ?? Enumerable.Empty<KeyValuePair<string, string>>())
                {
                    request.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }

                if (!request.Headers.Contains("User-Agent"))
                    request.Headers.TryAddWithoutValidation("User-Agent", DefaultUserAgent);

                timeoutSource.CancelAfter(timeout);

                try
                {
                    // SendAsync buffers the whole response by default, so the token also covers reading the content
                    using (var response = await client.SendAsync(request, timeoutSource.Token).ConfigureAwait(false))
                    {
                        // Before the status check: a challenge may come with a success status such as 202
                        await ThrowIfBotChallengeAsync(response, requestUrl).ConfigureAwait(false);

                        if (!response.IsSuccessStatusCode)
                        {
                            failedStatusCode = response.StatusCode;
                            retryAfter = GetRetryAfter(response);
                        }

                        response.EnsureSuccessStatusCode();

                        return await readContent(response.Content).ConfigureAwait(false);
                    }
                }
                catch (HttpBotChallengeException)
                {
                    throw; // Already describes the failure, and the callers look for its type
                }
                catch (HttpRequestException ex)
                {
                    var msg = $"\"The call to the service failed: \"{ex.Message}\". Request: \"{requestUrl.RedactQuery()}\".";

                    if (failedStatusCode.HasValue)
                        throw new HttpStatusException(msg, failedStatusCode.Value, retryAfter, ex);

                    throw new HttpRequestException(msg, ex);
                }
                catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new HttpRequestException($"\"The call to the service timed out after {timeout} ms. Request: \"{requestUrl.RedactQuery()}\".", ex);
                }
            }
        }


        /// <summary>
        /// Sends the request to the MC server and reads the response.
        /// </summary>
        /// <param name="requestUrl">The request URL.</param>
        /// <param name="userName">Name of the user.</param>
        /// <param name="password">The password.</param>
        /// <param name="timeoutMilliSeconds">The timeout in milliseconds. 0 or negative: 100 seconds.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>
        /// Complete REST service Web request image.
        /// </returns>
        /// <exception cref="ArgumentNullException">requestUrl</exception>
        /// <exception cref="HttpRequestException">\"The call to the service failed: \"{ex.Message}\". Request: \"{requestUrl.RedactQuery()}\".</exception>
        public static async Task<Bitmap> HttpGetImageAsync(this Uri requestUrl, string userName = "", string password = "", int timeoutMilliSeconds = 0, CancellationToken cancellationToken = default)
        {
            if (requestUrl is null) throw new ArgumentNullException(nameof(requestUrl));

            var bytes = await HttpGetAsync(requestUrl, userName, password, timeoutMilliSeconds, cancellationToken, content => content.ReadAsByteArrayAsync()).ConfigureAwait(false);

            // The stream must stay open for the lifetime of the Bitmap, and a MemoryStream needs no disposing
            var ret = new Bitmap(new MemoryStream(bytes));

            return ret;
        }


        /// <summary>
        /// Sends the request to the MC server and reads the response.
        /// </summary>
        /// <param name="requestUrl">The request URL.</param>
        /// <param name="userName">Name of the user.</param>
        /// <param name="password">The password.</param>
        /// <param name="timeoutMilliSeconds">The timeout in milliseconds. 0 or negative: 100 seconds.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>
        /// Complete REST service Web request string.
        /// </returns>
        /// <exception cref="ArgumentNullException">requestUrl</exception>
        /// <exception cref="HttpRequestException">\"The call to the service failed: \"{ex.Message}\". Request: \"{requestUrl.RedactQuery()}\".</exception>
        public static async Task<string> HttpGetStringAsync(this Uri requestUrl, string userName = "", string password = "", int timeoutMilliSeconds = 0, CancellationToken cancellationToken = default)
        {
            if (requestUrl is null) throw new ArgumentNullException(nameof(requestUrl));

            var ret = await HttpGetAsync(requestUrl, userName, password, timeoutMilliSeconds, cancellationToken, content => content.ReadAsStringAsync()).ConfigureAwait(false);

            return ret;
        }


        /// <summary>
        /// Sends the request with the specified headers and reads the response.
        /// </summary>
        /// <param name="requestUrl">The request URL.</param>
        /// <param name="headers">The request headers, or <c>null</c>. A header given here replaces the default one, e.g. User-Agent.</param>
        /// <param name="timeoutMilliSeconds">The timeout in milliseconds. 0 or negative: 100 seconds.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <returns>
        /// The response string.
        /// </returns>
        /// <exception cref="ArgumentNullException">requestUrl</exception>
        /// <exception cref="HttpRequestException">The call to the service failed or timed out.</exception>
        /// <exception cref="HttpStatusException">The service answered with a status code that is not a success.</exception>
        public static Task<string> HttpGetStringAsync(this Uri requestUrl, IEnumerable<KeyValuePair<string, string>> headers, int timeoutMilliSeconds = 0, CancellationToken cancellationToken = default)
        {
            if (requestUrl is null) throw new ArgumentNullException(nameof(requestUrl));

            return HttpGetAsync(requestUrl, string.Empty, string.Empty, timeoutMilliSeconds, cancellationToken, content => content.ReadAsStringAsync(), headers);
        }


        /// <summary>
        /// Joins the strings.
        /// </summary>
        /// <param name="separator">The separator.</param>
        /// <param name="strings">The strings.</param>
        /// <returns>
        /// Joined string.
        /// </returns>
        /// <exception cref="ArgumentNullException">separator
        /// or
        /// separator</exception>
        /// <remarks>
        /// <para>This function is an improved version of the <see cref="string.Join" /> method.</para>
        /// <para>It removes any duplicate trailing separators.</para>
        /// </remarks>
        public static string JoinTrimmedStrings(string separator, params string[] strings)
        {
            if (separator.IsNullOrEmptyTrimmed()) throw new ArgumentNullException(nameof(separator));
            if (strings.IsNullOrEmpty()) throw new ArgumentNullException(nameof(separator));

            var ret = new StringBuilder();
            var trimmedSeparator = separator.Trim();

            foreach (var str in strings)
            {
                var s = str.Trim();

                if (ret.Length > 0)
                    ret.Append(separator);

                // Remove any trailing separators
                if (s.EndsWith(trimmedSeparator, StringComparison.InvariantCultureIgnoreCase))
                    s = s.Substring(0, s.LastIndexOf(trimmedSeparator, StringComparison.InvariantCultureIgnoreCase));

                ret.Append(s);
            }

            return ret.ToString();
        }


        /// <summary>
        /// Determines whether the array is null or empty.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="arr">The array.</param>
        /// <returns>
        /// 	<c>true</c> if the array is null or empty; otherwise, <c>false</c>.
        /// </returns>
        public static bool IsNullOrEmpty<T>(this T[] arr)
        {
            return arr == null || arr.Length == 0;
        }


        /// <summary>
        /// Determines whether the list is null or empty.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="arr">The list.</param>
        /// <returns>
        /// 	<c>true</c> if the list is null or empty; otherwise, <c>false</c>.
        /// </returns>
        public static bool IsNullOrEmpty<T>(this IList<T> arr)
        {
            return arr == null || arr.Count == 0;
        }


        /// <summary>
        /// Determines whether the text is null or empty when trimmed.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>
        ///   <c>true</c> if the text is null or empty when trimmed; otherwise, <c>false</c>.
        /// </returns>
        public static bool IsNullOrEmptyTrimmed(
            this string text)
        {
            return string.IsNullOrEmpty(text?.Trim());
        }


        /// <summary>
        /// Determines whether the specified form is completely on screen.
        /// </summary>
        /// <param name="form">The form.</param>
        /// <returns>
        ///   <c>true</c> if the specified form is completely on screen; otherwise, <c>false</c>.
        /// </returns>
        public static bool IsOnScreenAll(this Form form)
        {
            if (form is null) throw new ArgumentNullException(nameof(form));

            Screen[] screens = Screen.AllScreens;

            foreach (Screen screen in screens)
            {
                Rectangle formRectangle = new Rectangle(form.Left, form.Top, form.Width, form.Height);

                if (screen.WorkingArea.Contains(formRectangle))
                {
                    return true;
                }
            }

            return false;
        }


        /// <summary>
        /// Determines whether the top left point of the specified form is on screen.
        /// </summary>
        /// <param name="form">The form.</param>
        /// <returns>
        ///   <c>true</c> if the top left point of the specified form is on screen; otherwise, <c>false</c>.
        /// </returns>
        public static bool IsOnScreenTopLeft(this Form form)
        {
            if (form is null) throw new ArgumentNullException(nameof(form));

            Screen[] screens = Screen.AllScreens;

            foreach (Screen screen in screens)
            {
                Point formTopLeft = new Point(form.Left, form.Top);

                if (screen.WorkingArea.Contains(formTopLeft))
                {
                    return true;
                }
            }

            return false;
        }


        /// <summary>
        /// Determines whether parenthesized text is present in the specified text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns><c>true</c> if parenthesized text is present in the specified text; else <c>false</c>.</returns>
        /// <exception cref="System.ArgumentNullException">text</exception>
        public static bool IsParenthesizedTextPresent(this string text)
        {
            if (text.IsNullOrEmptyTrimmed()) return false;

            var openingChars = new[] { '(', '[', '{' };
            var closingChars = new[] { ')', ']', '}' };
            var idx1 = text.IndexOfAny(openingChars);
            var idx2 = text.IndexOfAny(closingChars);

            return ((idx1 >= 0) || (idx2 >= 0));
        }


        /// <summary>
        /// Converts Unix-style linefeeds to Windows-style line endings (LF to CR + LF)
        /// </summary>
        /// <param name="input">The input.</param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException">input</exception>
        public static string LfToCrLf(this string input)
        {
            if (input is null) throw new ArgumentNullException(nameof(input));
            if (input.IsNullOrEmptyTrimmed()) return input;

            var ret = new StringBuilder(input);

            for (int i = 0; i < ret.Length; i++)
            {
                if ((ret[i] == '\n') && ((i == 0) || (ret[i - 1] != '\r')))
                    ret.Insert(i, '\r');
            }

            return ret.ToString();
        }


        /// <summary>
        /// Collapses every run of whitespace - spaces, tabs, line breaks - to a single space and trims the ends.
        /// </summary>
        /// <param name="input">The input.</param>
        /// <returns>The collapsed string.</returns>
        /// <exception cref="ArgumentNullException">input</exception>
        public static string CollapseWhitespace(this string input)
        {
            if (input is null) throw new ArgumentNullException(nameof(input));

            var ret = new StringBuilder(input.Length);
            var isInWhitespace = false;

            foreach (var c in input.Trim())
            {
                if (char.IsWhiteSpace(c))
                {
                    if (!isInWhitespace)
                        ret.Append(' ');

                    isInWhitespace = true;
                }
                else
                {
                    ret.Append(c);
                    isInWhitespace = false;
                }
            }

            return ret.ToString();
        }


        /// <summary>
        /// Determines whether a text is a multi-line original whose line breaks have been flattened to spaces.
        /// </summary>
        /// <param name="flattened">The text that may have lost its line breaks.</param>
        /// <param name="original">The multi-line original.</param>
        /// <returns>
        ///   <c>true</c> if <paramref name="original"/> has line breaks, <paramref name="flattened"/> has none, and the two
        ///   are otherwise the same text; otherwise, <c>false</c>.
        /// </returns>
        /// <remarks>
        /// XML attribute-value normalization turns every literal line break into a space, see section 5.8 of the
        /// architecture report. Whitespace is compared collapsed, because a stray space next to a line break
        /// becomes a double space. Any other difference - a text the user has edited - returns <c>false</c>.
        /// </remarks>
        public static bool IsLineBreakFlattenedOf(this string flattened, string original)
        {
            var lineBreakChars = new[] { '\r', '\n' };

            if (flattened.IsNullOrEmptyTrimmed() || original.IsNullOrEmptyTrimmed()) return false;
            if (original.IndexOfAny(lineBreakChars) < 0) return false;
            if (flattened.IndexOfAny(lineBreakChars) >= 0) return false;

            return string.Equals(flattened.CollapseWhitespace(), original.CollapseWhitespace(), StringComparison.Ordinal);
        }


        /// <summary>
        /// Determines the minimum of the parameters.
        /// </summary>
        /// <param name="integers">The integers.</param>
        /// <returns>The lowest of the specified integers.</returns>
        public static int Min(params int[] integers)
        {
            if (integers.IsNullOrEmpty()) throw new ArgumentException("You must specify 1 or more integers.");

            var ret = integers[0];

            for (int i = 1; i < integers.Length; i++)
            {
                if (integers[i] < ret)
                    ret = integers[i];
            }

            return ret;
        }


        /// <summary>
        /// Removes the parenthesized text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>
        /// Original text with the parenthesized text removed.
        /// </returns>
        /// <exception cref="ArgumentNullException">text</exception>
        public static string RemoveParenthesizedText(this string text)
        {
            if (text is null) throw new ArgumentNullException(nameof(text));

            var ret = text;
            var openingChars = new[] { '(', '[', '{' };
            var closingChars = new[] { ')', ']', '}' };

            var idx1 = ret.IndexOfAny(openingChars);
            var idx2 = ret.IndexOfAny(closingChars);

            while ((idx1 >= 0) && (idx2 > idx1))
            {
                ret = ret.Remove(idx1, idx2 - idx1 + 1);

                idx1 = ret.IndexOfAny(openingChars);
                idx2 = ret.IndexOfAny(closingChars);
            }

            return ret?.Trim() ?? string.Empty;
        }


        /// <summary>
        /// The DPI of a display at 100 %, the unit of sizes that are saved independently of the display's scale.
        /// </summary>
        public const int LogicalDpi = 96;


        /// <summary>
        /// Scales a number of pixels from one DPI to another, e.g. a saved width from <see cref="LogicalDpi"/> to the
        /// DPI of the display a window is on.
        /// </summary>
        /// <param name="value">The number of pixels at <paramref name="fromDpi"/>.</param>
        /// <param name="fromDpi">The DPI the value belongs to.</param>
        /// <param name="toDpi">The DPI to scale it to.</param>
        /// <returns>The number of pixels at <paramref name="toDpi"/>, rounded; the value itself if either DPI is not
        /// positive or both are the same.</returns>
        public static int ScaleForDpi(int value, int fromDpi, int toDpi)
        {
            if ((fromDpi <= 0) || (toDpi <= 0) || (fromDpi == toDpi)) return value;

            return (int)Math.Round(value * (double)toDpi / fromDpi, MidpointRounding.AwayFromZero);
        }


        /// <summary>
        /// Scales a size from one DPI to another, see <see cref="ScaleForDpi(int, int, int)"/>.
        /// </summary>
        /// <param name="size">The size at <paramref name="fromDpi"/>.</param>
        /// <param name="fromDpi">The DPI the size belongs to.</param>
        /// <param name="toDpi">The DPI to scale it to.</param>
        /// <returns>The size at <paramref name="toDpi"/>.</returns>
        public static Size ScaleForDpi(this Size size, int fromDpi, int toDpi)
        {
            return new Size(ScaleForDpi(size.Width, fromDpi, toDpi), ScaleForDpi(size.Height, fromDpi, toDpi));
        }


        /// <summary>
        /// Sets the minimum and maximum size of a form to its limits at 100 %, scaled to a DPI.
        /// </summary>
        /// <param name="form">The form.</param>
        /// <param name="minimumSizeAtLogicalDpi">The minimum size at <see cref="LogicalDpi"/>.</param>
        /// <param name="maximumSizeAtLogicalDpi">The maximum size at <see cref="LogicalDpi"/>.</param>
        /// <param name="toDpi">The DPI to scale them to.</param>
        /// <exception cref="ArgumentNullException">form</exception>
        /// <remarks>
        /// Windows Forms on .NET Framework does not keep the limits right when a window changes DPI. They are set from
        /// the limits at 100 % every time, never scaled from the present ones, as the DPI messages a new window gets do
        /// not always match the DPI its limits are in (1a8m). A limit of 0 means no limit and stays 0. The minimum is
        /// cleared first, so the two limits never conflict on the way.
        /// </remarks>
        // net48 DPI workaround: the size limits do not follow a DPI change
        public static void ScaleSizeLimitsForDpi(this Form form, Size minimumSizeAtLogicalDpi, Size maximumSizeAtLogicalDpi, int toDpi)
        {
            if (form is null) throw new ArgumentNullException(nameof(form));
            if (toDpi <= 0) return;

            form.MinimumSize = Size.Empty;
            form.MaximumSize = maximumSizeAtLogicalDpi.ScaleForDpi(LogicalDpi, toDpi);
            form.MinimumSize = minimumSizeAtLogicalDpi.ScaleForDpi(LogicalDpi, toDpi);
        }


        /// <summary>
        /// Scales the fixed column widths, the minimum column widths and the row heights of a grid from one DPI to
        /// another, as Windows Forms does not scale them itself.
        /// </summary>
        /// <param name="grid">The grid.</param>
        /// <param name="fromDpi">The DPI of the present sizes, <see cref="LogicalDpi"/> for those set in the designer.</param>
        /// <param name="toDpi">The DPI to scale them to.</param>
        /// <exception cref="ArgumentNullException">grid</exception>
        /// <remarks>A column that fills the grid keeps its share and only gets its minimum width scaled.</remarks>
        // net48 DPI workaround: column widths and row heights do not follow a DPI change
        public static void ScaleColumnsForDpi(this DataGridView grid, int fromDpi, int toDpi)
        {
            if (grid is null) throw new ArgumentNullException(nameof(grid));
            if ((fromDpi <= 0) || (toDpi <= 0) || (fromDpi == toDpi)) return;

            const int minimumColumnWidth = 2; // The lowest DataGridViewColumn.MinimumWidth allows

            foreach (DataGridViewColumn column in grid.Columns)
            {
                var minimumWidth = Math.Max(minimumColumnWidth, ScaleForDpi(column.MinimumWidth, fromDpi, toDpi));

                if (column.AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill)
                {
                    column.MinimumWidth = minimumWidth;
                    continue;
                }

                var width = Math.Max(minimumWidth, ScaleForDpi(column.Width, fromDpi, toDpi));

                // The width may never be below the minimum, so the order depends on the direction
                if (toDpi > fromDpi)
                {
                    column.MinimumWidth = minimumWidth;
                    column.Width = width;
                }
                else
                {
                    column.Width = width;
                    column.MinimumWidth = minimumWidth;
                }
            }

            grid.RowTemplate.Height = ScaleForDpi(grid.RowTemplate.Height, fromDpi, toDpi);

            // Rows that size themselves follow their contents anyway
            if (grid.AutoSizeRowsMode == DataGridViewAutoSizeRowsMode.None)
            {
                foreach (DataGridViewRow row in grid.Rows)
                    row.Height = ScaleForDpi(row.Height, fromDpi, toDpi);
            }
        }


        /// <summary>
        /// Sets the font of the form and of each text box in it explicitly to the font it has now. The other controls go
        /// on inheriting the form's font.
        /// </summary>
        /// <param name="form">The form, right after InitializeComponent.</param>
        /// <exception cref="ArgumentNullException">form</exception>
        /// <remarks>
        /// In .NET Framework the ambient default font is not scaled when a window moves to a display with another scale,
        /// so neither are the controls inheriting it; an explicitly set form font is. A text box that inherits the
        /// scaled font goes on showing its text in the old size, so text boxes get a font of their own, which Windows
        /// Forms scales. The fonts set here are the same, so nothing changes until the window is moved.
        /// </remarks>
        // net48 DPI workaround: the ambient font does not follow a DPI change
        public static void SetFontExplicitly(this Form form)
        {
            if (form is null) throw new ArgumentNullException(nameof(form));

            form.Font = new Font(form.Font, form.Font.Style);
            SetTextBoxFontsExplicitly(form);
        }


        private static void SetTextBoxFontsExplicitly(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                if (child is TextBoxBase)
                    child.Font = new Font(child.Font, child.Font.Style);
                else if (!(child is ToolStrip) && !(child is UserControl))
                    SetTextBoxFontsExplicitly(child);
            }
        }


        /// <summary>
        /// Gets the DPI of the display at a point, or of the nearest display if the point is on none.
        /// </summary>
        /// <param name="point">The point, in screen coordinates.</param>
        /// <returns>The DPI as Windows gives it to this process; 0 before Windows 8.1, which cannot tell.</returns>
        public static int GetDisplayDpi(Point point)
        {
            try
            {
                var monitor = NativeMethods.MonitorFromPoint(new NativeMethods.PointStruct { X = point.X, Y = point.Y }, NativeMethods.MONITOR_DEFAULTTONEAREST);

                if (NativeMethods.GetDpiForMonitor(monitor, NativeMethods.MDT_EFFECTIVE_DPI, out var dpiX, out _) != 0) return 0;

                return (int)dpiX;
            }
            catch (DllNotFoundException)
            {
                return 0;
            }
            catch (EntryPointNotFoundException)
            {
                return 0;
            }
        }


        /// <summary>
        /// Sets the location of a form before its window is created, so that the window is created on a display with the
        /// DPI Windows Forms expects (point 1a, 2026-12-23).
        /// </summary>
        /// <param name="form">The form, before its handle is created.</param>
        /// <param name="preferredLocation">Where the form should be.</param>
        /// <returns><c>true</c> if the form was placed on another display and must be moved to
        /// <paramref name="preferredLocation"/> when it is shown; else <c>false</c>, and the form is there already.</returns>
        /// <exception cref="ArgumentNullException">form</exception>
        /// <remarks>
        /// In .NET Framework a new form gets the DPI the process started with, the one of the primary display at sign-in.
        /// Created on a display with another scale, it keeps that DPI, and Windows Forms scales it only halfway. So such
        /// a form is created on a display with the expected DPI, the primary one if possible, and moved once it is shown:
        /// then Windows sends the real DPI messages, and Windows Forms and WPF scale it as on a move by the user.
        /// </remarks>
        // net48 DPI workaround: a window born on a display with another scale is scaled only halfway
        public static bool PlaceForDisplayDpi(this Form form, Point preferredLocation)
        {
            if (form is null) throw new ArgumentNullException(nameof(form));

            var formDpi = form.DeviceDpi; // Does not create the handle
            var dpi = GetDisplayDpi(preferredLocation);

            if (!form.IsHandleCreated && (dpi > 0) && (dpi != formDpi))
            {
                var birthScreen = Screen.AllScreens
                    .OrderByDescending(s => s.Primary)
                    .FirstOrDefault(s => GetDisplayDpi(s.WorkingArea.Location) == formDpi);

                if (birthScreen != null)
                {
                    form.Location = birthScreen.WorkingArea.Location;
                    return true;
                }
            }

            form.Location = preferredLocation;
            return false;
        }


        /// <summary>
        /// Scales the form to the DPI of the display it is on, if it was created there with another DPI.
        /// </summary>
        /// <param name="form">The form, with its handle created, typically when it is loaded.</param>
        /// <exception cref="ArgumentNullException">form</exception>
        /// <remarks>
        /// In .NET Framework a form starts with the DPI of the primary display, and Windows only tells it about another
        /// DPI when it moves to another display while it is visible. A form created on a display with another scale
        /// therefore keeps the wrong DPI. This sends the form and its controls the messages Windows sends on such a move,
        /// in the same order: first to the controls from the bottom up, then to the form, then to the controls from the
        /// top down. So Windows Forms scales it the usual way: each control its own font, the form the rest. Nothing is
        /// done before Windows 10 version 1607, which cannot tell the DPI.
        /// </remarks>
        // net48 DPI workaround: to be removed when all windows use PlaceForDisplayDpi
        public static void ApplyDisplayDpi(this Form form)
        {
            if (form is null) throw new ArgumentNullException(nameof(form));
            if (!form.IsHandleCreated) return;

            int dpi;

            try
            {
                dpi = (int)NativeMethods.GetDpiForWindow(form.Handle);
            }
            catch (EntryPointNotFoundException)
            {
                return;
            }

            if ((dpi <= 0) || (dpi == form.DeviceDpi)) return;

            var bounds = form.Bounds;
            var size = bounds.Size.ScaleForDpi(form.DeviceDpi, dpi);
            var rect = new NativeMethods.Rect { Left = bounds.Left, Top = bounds.Top, Right = bounds.Left + size.Width, Bottom = bounds.Top + size.Height };

            var controls = new List<Control>();

            AddControlsTopDown(form, controls);

            var fonts = controls.ToDictionary(c => c, c => c.Font);

            for (var i = controls.Count - 1; i >= 0; i--)
                NativeMethods.SendMessage(controls[i].Handle, NativeMethods.WM_DPICHANGED_BEFOREPARENT, 0, 0);

            // A control's DPI is already right when it is created, so Windows Forms does not scale a font of its own on
            // the message above; scale it here, unless it was. Inherited fonts follow the form's.
            foreach (var control in controls)
            {
                if ((control is ToolStrip) || (control.Parent == null)) continue;

                var font = control.Font;

                if (!ReferenceEquals(font, control.Parent.Font) && ReferenceEquals(font, fonts[control]))
                    control.Font = new Font(font.FontFamily, font.Size * dpi / form.DeviceDpi, font.Style, font.Unit);
            }

            NativeMethods.SendMessage(form.Handle, NativeMethods.WM_DPICHANGED, new IntPtr((dpi << 16) | dpi), ref rect);

            foreach (var control in controls)
                NativeMethods.SendMessage(control.Handle, NativeMethods.WM_DPICHANGED_AFTERPARENT, 0, 0);
        }


        /// <summary>
        /// Adds the controls below the parent that have a window handle, each before its own child controls.
        /// </summary>
        private static void AddControlsTopDown(Control parent, List<Control> controls)
        {
            foreach (Control child in parent.Controls)
            {
                if (!child.IsHandleCreated) continue;

                controls.Add(child);
                AddControlsTopDown(child, controls);
            }
        }


        /// <summary>
        /// Gets the fonts of a control, its child controls, the items of its tool strips and the cell styles of its
        /// grids, to compare with after a DPI change, see <see cref="DescribeFontsAfterDpiChange"/>.
        /// </summary>
        /// <param name="root">The form or user control.</param>
        /// <returns>The font of each element, by reference.</returns>
        /// <exception cref="ArgumentNullException">root</exception>
        public static Dictionary<object, Font> GetFontsForDpiChange(Control root)
        {
            if (root is null) throw new ArgumentNullException(nameof(root));

            var ret = new Dictionary<object, Font>();

            foreach (var (element, _, font, _, _) in GetFontElements(root))
                ret[element] = font;

            return ret;
        }


        /// <summary>
        /// Scales the fonts of the tool-strip items that have a font of their own, which Windows Forms leaves out when
        /// the window moves to a display with another scale.
        /// </summary>
        /// <param name="root">The form or user control.</param>
        /// <param name="fromDpi">The DPI before the change.</param>
        /// <param name="toDpi">The DPI after the change.</param>
        /// <exception cref="ArgumentNullException">root</exception>
        /// <remarks>
        /// Windows Forms scales the fonts of forms, controls, tool strips and grid cell styles itself, but not a font set
        /// on a single item, such as a <see cref="ToolStripLabel"/>. A user control inside the root is left out: it
        /// scales its own items, so they also follow in a host that is not a Windows Forms form.
        /// </remarks>
        // net48 DPI workaround: fonts of single tool-strip items do not follow a DPI change
        public static void ScaleToolStripItemFontsForDpi(Control root, int fromDpi, int toDpi)
        {
            if (root is null) throw new ArgumentNullException(nameof(root));
            if ((fromDpi <= 0) || (toDpi <= 0) || (fromDpi == toDpi)) return;

            foreach (var (element, _, font, isExplicit, isOwn) in GetFontElements(root).ToList())
            {
                if (isOwn && isExplicit && (element is ToolStripItem item))
                    item.Font = new Font(font.FontFamily, font.Size * toDpi / fromDpi, font.Style, font.Unit);
            }
        }


        /// <summary>
        /// Describes what happened to each font when the window moved to a display with another scale (diagnosis).
        /// </summary>
        /// <param name="root">The form or user control.</param>
        /// <param name="before">The fonts from <see cref="GetFontsForDpiChange"/>, taken before the change.</param>
        /// <returns>One line for each element: its name, type, font size before and after, and whether it changed.</returns>
        /// <exception cref="ArgumentNullException">root or before</exception>
        public static List<string> DescribeFontsAfterDpiChange(Control root, Dictionary<object, Font> before)
        {
            if (root is null) throw new ArgumentNullException(nameof(root));
            if (before is null) throw new ArgumentNullException(nameof(before));

            var ret = new List<string>();

            foreach (var (element, name, font, isExplicit, _) in GetFontElements(root))
            {
                var oldFont = before.TryGetValue(element, out var f) ? f : null;
                var what = (!isExplicit) ? "inherited" : (ReferenceEquals(oldFont, font) ? "unchanged" : "changed");

                ret.Add(FormattableString.Invariant($"{name} [{element.GetType().Name}]: {oldFont?.Size ?? 0:0.##} -> {font.Size:0.##} {font.Unit}, {what}"));
            }

            return ret;
        }


        /// <summary>
        /// Gets each element of a control tree that has a font: the controls, the items of the tool strips among them
        /// (not those of drop-down menus, which are separate windows) and the cell styles of the grids. IsOwn is false
        /// inside a user control below the root.
        /// </summary>
        private static IEnumerable<(object Element, string Name, Font Font, bool IsExplicit, bool IsOwn)> GetFontElements(Control root)
        {
            var stack = new Stack<(Control Control, bool IsOwn)>();

            stack.Push((root, true));

            while (stack.Count > 0)
            {
                var (control, parentIsOwn) = stack.Pop();
                var isOwn = parentIsOwn && ((control == root) || !(control is UserControl));
                var isExplicit = (control == root) || (control.Parent == null) || !ReferenceEquals(control.Font, control.Parent.Font);

                yield return (control, control.Name, control.Font, isExplicit, isOwn);

                if (control is ToolStrip strip)
                {
                    foreach (ToolStripItem item in strip.Items)
                        yield return (item, $"{strip.Name}.{item.Name}", item.Font, !ReferenceEquals(item.Font, strip.Font), isOwn);
                }

                if (control is DataGridView grid)
                {
                    if (grid.ColumnHeadersDefaultCellStyle?.Font != null)
                        yield return (grid.ColumnHeadersDefaultCellStyle, $"{grid.Name}.ColumnHeadersDefaultCellStyle", grid.ColumnHeadersDefaultCellStyle.Font, true, isOwn);

                    if (grid.DefaultCellStyle?.Font != null)
                        yield return (grid.DefaultCellStyle, $"{grid.Name}.DefaultCellStyle", grid.DefaultCellStyle.Font, true, isOwn);

                    foreach (DataGridViewColumn column in grid.Columns)
                    {
                        if (column.HasDefaultCellStyle && (column.DefaultCellStyle.Font != null))
                            yield return (column.DefaultCellStyle, $"{grid.Name}.{column.Name}.DefaultCellStyle", column.DefaultCellStyle.Font, true, isOwn);
                    }
                }

                foreach (Control child in control.Controls)
                    stack.Push((child, isOwn));
            }
        }


        /// <summary>
        /// Sets the location and size of the target form.
        /// </summary>
        /// <param name="targetForm">The target form.</param>
        /// <param name="preferredLocation">The preferred location.</param>
        /// <param name="preferredSize">The preferred size.</param>
        public static void SetFormLocationAndSize(this Form targetForm, Point preferredLocation, Size preferredSize)
        {
            if (targetForm is null) throw new ArgumentNullException(nameof(targetForm));

            // The screen of the preferred location, which may be another than the one the form is created on
            var activeWorkingArea = Screen.FromPoint(preferredLocation).WorkingArea;
            var rect1 = new Rectangle(preferredLocation, preferredSize);

            if (activeWorkingArea.Contains(rect1.Location)
                && (rect1.Height >= targetForm.MinimumSize.Height)
                && (rect1.Width >= targetForm.MinimumSize.Width))
            {
                // Place the form like the last time, but wholly on the screen, which a larger scale may have prevented
                // since (1a9)
                var width = Math.Min(rect1.Width, activeWorkingArea.Width);
                var height = Math.Min(rect1.Height, activeWorkingArea.Height);
                var left = Math.Max(activeWorkingArea.Left, Math.Min(rect1.Left, activeWorkingArea.Right - width));
                var top = Math.Max(activeWorkingArea.Top, Math.Min(rect1.Top, activeWorkingArea.Bottom - height));

                targetForm.Location = new Point(left, top);
                targetForm.Size = new Size(width, height);
            }
            else
            {
                // The last time the form was placed (in part) outside the screen, so reset the size and center on screen
                // targetForm.Size = targetForm.MinimumSize;

                // Relative to the screen's own corner, which is not (0,0) on a secondary screen
                var horOffset = activeWorkingArea.Left + (int)((activeWorkingArea.Width / 2) - (0.5 * targetForm.Width));
                var vertOffset = activeWorkingArea.Top + (int)((activeWorkingArea.Height / 2) - (0.5 * targetForm.Height));

                targetForm.Location = new Point(horOffset, vertOffset);
            }
        }


        /// <summary>
        /// Counts all of the string's lines.
        /// </summary>
        /// <param name="input">The input.</param>
        /// <returns>Number of lines in the <c>input</c> string.</returns>
        public static int StringLineCount(this string input)
        {
            var ret = 0;

            using (var sr = new StringReader(input))
            {
                while (sr.ReadLine() != null)
                {
                    ret++;
                }
            }

            return ret;
        }


        public static string ToAmpersandCorrected(this string input)
        {
            if (input is null) throw new ArgumentNullException(nameof(input));

            var searchStrings = new[] { "&amp;amp;" };
            var ret = new StringBuilder(input);

            foreach (var s in searchStrings)
            {
                ret.Replace(s, "&");
            }

            return ret.ToString();
        }


        public static string ToBracketsCorrected(this string input)
        {
            if (input is null) throw new ArgumentNullException(nameof(input));

            var ret = new StringBuilder(input);

            ret.Replace("&lt;", "<");
            ret.Replace("&gt;", ">");

            return ret.ToString();
        }


        /// <summary>
        /// Capitalize letter after each period.
        /// </summary>
        /// <param name="input">The input.</param>
        /// <param name="cultureInfo">The culture information.</param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException">input</exception>
        public static string ToCapitalizedAfterPeriod(this string input, CultureInfo cultureInfo = null)
        {
            if (input is null) throw new ArgumentNullException(nameof(input));

            var ci = cultureInfo ?? CultureInfo.CurrentCulture;
            var isPeriod = false;
            var ret = new StringBuilder();
            var ws = new[] { ' ', '\t' };

            for (int i = 0; i < input.Length; i++)
            {
                var ch = input[i];

                if (ch == '.')
                    isPeriod = true;
                else if (isPeriod && !ws.Contains(ch))
                {
                    isPeriod = false;
                    ch = char.ToUpper(ch, ci);
                }

                ret.Append(ch);
            }

            return ret.ToString();
        }


        /// <summary>
        /// Converts to to a string where single '\r' and '\n' are replaced by '\r\n'.
        /// </summary>
        /// <param name="input">The input.</param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException">input</exception>
        public static string ToNormalizedLineEndings(this string input)
        {
            if (input is null) throw new ArgumentNullException(nameof(input));

            input = input.Trim(' ', '\t');

            var len = input.Length;
            var ret = new StringBuilder();

            for (int i = 0; i < len; i++)
            {
                var ch = input[i];

                if ((ch == '\r') && (i < len - 1))
                {
                    if (input[i + 1] == '\n')
                        ret.Append(ch);
                    else
                        ret.Append(Constants.NewLine);
                }
                else if ((ch == '\n') && (i > 0))
                {
                    if (input[i - 1] == '\r')
                        ret.Append(ch);
                    else
                        ret.Append(Constants.NewLine);
                }
                else
                    ret.Append(ch);
            }

            return ret.ToString();
        }


        /// <summary>
        /// Converts input string to a string without double spaces and with no more than 2 consecutive line endings.
        /// </summary>
        /// <param name="input">The input string.</param>
        /// <returns>
        /// Normalized input string.
        /// </returns>
        /// <exception cref="ArgumentNullException">input</exception>
        public static string ToNormalizedString(this string input)
        {
            if (input is null) throw new ArgumentNullException(nameof(input));

            var ret = new StringBuilder(input.Trim(' ', '\t'));

            ret.Replace("  ", " ");
            ret.Replace(Constants.TripleNewLine, Constants.DoubleNewLine);
            ret.Replace("\n\n\n", Constants.DoubleNewLine);
            ret.Replace("\n\n", Constants.DoubleNewLine);
            ret.Replace("\r\r\r", Constants.DoubleNewLine);
            ret.Replace("\r\r", Constants.DoubleNewLine);

            return ret.ToString();
        }


        /// <summary>
        /// Converts input string to proper case.
        /// </summary>
        /// <param name="input">The input string.</param>
        /// <param name="cultureInfo">The culture information.</param>
        /// <returns>
        /// Proper case version of the input string.
        /// </returns>
        /// <exception cref="ArgumentNullException">input</exception>
        public static string ToProperCase(this string input, CultureInfo cultureInfo = null)
        {
            if (input is null) throw new ArgumentNullException(nameof(input));

            var ci = cultureInfo ?? CultureInfo.CurrentCulture;
            var ti = ci.TextInfo;
            var ret = input;

            ret = ti.ToTitleCase(ret); // Microsoft's version of Title Case is really a Proper Case

            return ret;
        }


        /// <summary>
        /// Converts input string to sentence case.
        /// </summary>
        /// <param name="input">The input string.</param>
        /// <param name="cultureInfo">The culture information.</param>
        /// <returns>
        /// Sentence case version of the input string.
        /// </returns>
        /// <exception cref="ArgumentNullException">input</exception>
        /// <remarks>
        /// The first letter of each line is made uppercase, the remaining is left as it is.
        /// </remarks>
        public static string ToSentenceCase(this string input, CultureInfo cultureInfo = null)
        {
            if (input is null) throw new ArgumentNullException(nameof(input));

            var ci = cultureInfo ?? CultureInfo.CurrentCulture;
            var ret = input.ToNormalizedString();
            var lines = ret.Split(new[] { Constants.NewLine }, StringSplitOptions.None);
            var skippedFirstCharacters = new[] { '\'', '(', '[', '{' };

            // Transform the lines
            for (var i = 0; i < lines.Length; i++)
            {
                var tmp = lines[i];
                var firstCharIdx = 0;

                if (tmp.IsNullOrEmptyTrimmed()) continue;

                if (tmp.Length > 1)
                {
                    foreach (var ch in tmp)
                    {
                        // Find the index of the first character that should not be skipped
                        if (skippedFirstCharacters.Contains(ch))
                            firstCharIdx++;
                        else
                            break;
                    }

                    // Make the first 'real' character uppercase and preserve the rest of the string
                    tmp = ((firstCharIdx > 0) ? tmp.Substring(0, firstCharIdx) : string.Empty)
                        + tmp[firstCharIdx].ToString(ci).ToUpper(ci) + tmp.Substring(firstCharIdx + 1);
                }
                else
                    tmp = tmp.ToUpper(ci);

                lines[i] = tmp.ToCapitalizedAfterPeriod(cultureInfo);
            }

            // Assemble the complete text
            ret = string.Join(Constants.NewLine, lines);

            return ret;
        }


        /// <summary>
        /// Converts to singlelineendings.
        /// </summary>
        /// <param name="input">The input.</param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException">input</exception>
        public static string ToSingleLineEndings(this string input)
        {
            if (input is null) throw new ArgumentNullException(nameof(input));

            var ret = new StringBuilder(input.ToNormalizedString());

            ret.Replace(Constants.DoubleNewLine, Constants.NewLine);

            return ret.ToString();
        }


        /// <summary>
        /// Converts input string to title case.
        /// </summary>
        /// <param name="input">The input string.</param>
        /// <param name="cultureInfo">The culture information.</param>
        /// <returns>
        /// Title case version of the input string.
        /// </returns>
        /// <exception cref="ArgumentNullException">input</exception>
        public static string ToTitleCase(this string input, CultureInfo cultureInfo = null)
        {
            if (input is null) throw new ArgumentNullException(nameof(input));

            var ci = cultureInfo ?? CultureInfo.CurrentCulture;
            var ret = input.ToNormalizedString();
            var lines = ret.Split(new[] { Constants.NewLine }, StringSplitOptions.None);

            // Transform the lines
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].IsNullOrEmptyTrimmed()) continue;

                var words = lines[i].Trim().Split(' ');

                // Transform the words of the line
                for (var j = 0; j < words.Length; j++)
                {
                    words[j] = words[j].CapitalizeWordTitle();
                }

                // Assemble the line, with the first letter in upper case
                lines[i] = string.Join(" ", words);
                lines[i] = char.ToUpper(lines[i][0], ci) + lines[i].Substring(1);
            }

            // Assemble the complete text
            ret = string.Join(Constants.NewLine, lines);

            return ret;
        }


        /// <summary>
        /// Trims all of the string's lines.
        /// </summary>
        /// <param name="input">The input.</param>
        /// <returns>The <c>input</c> string with each of it's lines trimmed.</returns>
        public static string TrimStringLines(this string input)
        {
            if (input.IsNullOrEmptyTrimmed()) return input;

            var ret = new StringBuilder();

            using (var sr = new StringReader(input))
            {
                string line;

                while ((line = sr.ReadLine()) != null)
                {
                    ret.AppendLine(line.Trim());
                }
            }

            // Remove the last line-end if the input string does not end with a line-end
            if (!input.EndsWith(Constants.NewLine, StringComparison.InvariantCultureIgnoreCase))
                ret.Length -= Constants.NewLine.Length;

            return ret.ToString();
        }


        /// <summary>
        /// Trims all of the string's lines.
        /// </summary>
        /// <param name="input">The input.</param>
        /// <param name="numberOfLines">The number of lines.</param>
        /// <returns>
        /// The first <c>numberOfLines</c> lines of the <c>input</c> string.
        /// </returns>
        public static string TruncateStringLines(this string input, int numberOfLines)
        {
            var cnt = 0;
            var ret = new StringBuilder();

            using (var sr = new StringReader(input))
            {
                string line;

                while ((cnt < numberOfLines) && ((line = sr.ReadLine()) != null))
                {
                    cnt++;
                    ret.AppendLine(line.Trim());
                }
            }

            return ret.ToString();
        }


        /// <summary>
        /// URL-encodes the text for safe use as a query string parameter value.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>
        /// The percent-encoded <c>text</c>, or an empty string if <c>text</c> is null.
        /// </returns>
        /// <remarks>
        /// <para>The <see cref="Uri" /> and <see cref="UriBuilder" /> constructors escape spaces, control
        /// characters and non-ASCII characters on their own, but they leave "&amp;", "#", "+" and existing
        /// percent sequences untouched. In a query string value those either truncate the value or are
        /// decoded into something else by the receiving server, so every interpolated value must be
        /// encoded here first.</para>
        /// <para><see cref="Uri.EscapeDataString(string)" /> is used rather than HttpUtility.UrlEncode,
        /// because the latter encodes a space as "+", which only survives if the server form-decodes the
        /// query string.</para>
        /// </remarks>
        public static string UrlEncoded(this string text)
        {
            return (text is null)
                ? string.Empty
                : Uri.EscapeDataString(text);
        }


        /// <summary>
        /// Builds a request URI from a base URL and query parameters, URL-encoding every parameter name and value.
        /// </summary>
        /// <param name="baseUrl">The base URL, e.g. "https://api.example.com/search". It may already have a query.</param>
        /// <param name="queryParameters">The query parameters in the order they are added. A parameter whose value is
        /// <c>null</c> is left out; any other value is formatted with the invariant culture.</param>
        /// <returns>The request URI.</returns>
        /// <exception cref="ArgumentNullException">baseUrl</exception>
        /// <remarks>
        /// Use this rather than interpolating values into a query string: an unencoded "&amp;", "#", "+" or "%" in
        /// e.g. an artist name cuts the value off or changes it, see <see cref="UrlEncoded(string)"/>.
        /// </remarks>
        public static Uri BuildRequestUri(string baseUrl, params (string Name, object Value)[] queryParameters)
        {
            if (baseUrl.IsNullOrEmptyTrimmed()) throw new ArgumentNullException(nameof(baseUrl));

            var sb = new StringBuilder(baseUrl);
            var separator = baseUrl.EndsWith("?", StringComparison.Ordinal) || baseUrl.EndsWith("&", StringComparison.Ordinal) ? string.Empty
                : baseUrl.Contains("?") ? "&" : "?";

            foreach (var (name, value) in queryParameters ?? Array.Empty<(string, object)>())
            {
                if (value is null) continue;

                sb.Append(separator)
                    .Append(name.UrlEncoded())
                    .Append('=')
                    .Append(Convert.ToString(value, CultureInfo.InvariantCulture).UrlEncoded());

                separator = "&";
            }

            return new UriBuilder(sb.ToString()).Uri;
        }


        /// <summary>
        /// Determines whether the address is the same as the specified HTTPS address, except that it uses HTTP.
        /// </summary>
        /// <param name="uri">The address, or <c>null</c>.</param>
        /// <param name="httpsUri">The HTTPS address, or <c>null</c>.</param>
        /// <returns>
        ///   <c>true</c> if HTTP instead of HTTPS is the only difference; otherwise, <c>false</c>. A trailing slash is ignored.
        /// </returns>
        public static bool IsHttpVersionOf(this Uri uri, Uri httpsUri)
        {
            if ((uri is null) || (httpsUri is null)
                || (uri.Scheme != Uri.UriSchemeHttp) || (httpsUri.Scheme != Uri.UriSchemeHttps)
                || !uri.IsDefaultPort || !httpsUri.IsDefaultPort)
                return false;

            const UriComponents components = UriComponents.UserInfo | UriComponents.Host | UriComponents.PathAndQuery;

            return uri.GetComponents(components, UriFormat.UriEscaped).TrimEnd('/')
                == httpsUri.GetComponents(components, UriFormat.UriEscaped).TrimEnd('/');
        }


        // Query parameters that carry credentials: Musixmatch "apikey", STANDS4 "uid" and "tokenid", MCWS "Token"
        private static readonly System.Text.RegularExpressions.Regex _secretQueryValueRegex = new System.Text.RegularExpressions.Regex(
            @"(?<=[?&](?:apikey|token|tokenid|uid)=)[^&#]*",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);


        /// <summary>
        /// Returns the URL with the values of credential-carrying query parameters replaced by "***",
        /// so that it can be shown in an error message or written to a log.
        /// </summary>
        /// <param name="url">The URL.</param>
        /// <returns>The redacted URL; an empty string if <paramref name="url"/> is <c>null</c>.</returns>
        public static string RedactQuery(this string url)
        {
            return (url is null)
                ? string.Empty
                : _secretQueryValueRegex.Replace(url, "***");
        }


        /// <summary>
        /// Returns the URL with the values of credential-carrying query parameters replaced by "***",
        /// so that it can be shown in an error message or written to a log.
        /// </summary>
        /// <param name="uri">The URI.</param>
        /// <returns>The redacted URL; an empty string if <paramref name="uri"/> is <c>null</c>.</returns>
        public static string RedactQuery(this Uri uri)
        {
            return uri?.AbsoluteUri.RedactQuery() ?? string.Empty;
        }


        /// <summary>
        /// Enumerates the inner exception chain of the exception, expanding any <see cref="AggregateException"/>
        /// into all of its inner exceptions instead of just the first one.
        /// </summary>
        /// <param name="exception">The exception.</param>
        /// <returns>The inner exceptions, outermost level first.</returns>
        /// <exception cref="ArgumentNullException">exception</exception>
        /// <remarks>
        /// The exception itself is not returned, only the exceptions below it.
        /// </remarks>
        public static IEnumerable<Exception> InnerExceptionChain(this Exception exception)
        {
            if (exception is null) throw new ArgumentNullException(nameof(exception));

            // The iteration is in a separate method, so that the argument is checked when this method is
            // called and not when the caller starts enumerating the result.
            return InnerExceptionChainIterator(exception);
        }


        /// <summary>
        /// Iterates the inner exception chain of the exception.
        /// </summary>
        /// <param name="exception">The exception.</param>
        /// <returns>The inner exceptions, outermost level first.</returns>
        private static IEnumerable<Exception> InnerExceptionChainIterator(Exception exception)
        {
            var queue = new Queue<Exception>(NextExceptions(exception));

            while (queue.Count > 0)
            {
                var ret = queue.Dequeue();

                yield return ret;

                foreach (var next in NextExceptions(ret))
                {
                    queue.Enqueue(next);
                }
            }
        }


        /// <summary>
        /// Gets the exceptions immediately below the specified exception, i.e. all the inner exceptions
        /// of an <see cref="AggregateException"/>, else the single inner exception, if any.
        /// </summary>
        /// <param name="exception">The exception.</param>
        /// <returns>The exceptions immediately below the specified exception.</returns>
        private static IEnumerable<Exception> NextExceptions(Exception exception)
        {
            if (exception is AggregateException aggregateException)
                return aggregateException.Flatten().InnerExceptions;

            return (exception.InnerException is null)
                ? Enumerable.Empty<Exception>()
                : new[] { exception.InnerException };
        }

    }

}
