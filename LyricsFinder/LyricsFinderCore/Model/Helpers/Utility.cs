using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using MediaCenter.LyricsFinder.Forms;
using MediaCenter.LyricsFinder.Model.LyricServices;
using MediaCenter.SharedComponents;

using Newtonsoft.Json;


namespace MediaCenter.LyricsFinder.Model.Helpers
{

    /// <summary>
    /// Utilities for the LyricsFinder.
    /// </summary>
    [ComVisible(false)]
    public static class Utility
    {

        // Private constants
        private const string UnInitializedPrivateSettingText = "YOUR_OWN_STRING";
        // From v1.4.0, releases live in their own repository; the source stays in JRiver.MediaCenter.
        // The list rather than releases/latest, and filtered by name, in case another product is ever released there.
        private static readonly Uri ReleasesUrl = new UriBuilder("https://api.github.com/repos/hardolf/JRiver.MediaCenter-LyricsFinder/releases?per_page=100").Uri;
        private const string ReleaseNamePrefix = "LyricsFinder v";

        // Public constants
#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
        public const string AppSettingsSectionName = "appSettings";
        public const string AppConfigFileExt = ".config";
        public const string PrivateConfigFileExt = ".private.config";
        public const string PrivateConfigTemplateFileExt = ".template.config";
        public static readonly Uri RepositoryUrl = new UriBuilder("https://github.com/hardolf/JRiver.MediaCenter").Uri;
        public static readonly Uri DownloadsUrl = new UriBuilder("https://github.com/hardolf/JRiver.MediaCenter-LyricsFinder/releases").Uri;
#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member



        /// <summary>
        /// Gets the application settings file path.
        /// </summary>
        /// <param name="assembly">The assembly.</param>
        /// <returns>
        /// String with the application settings file path.
        /// </returns>
        /// <exception cref="ArgumentNullException">assembly</exception>
        public static string GetAppSettingsFilePath(Assembly assembly)
        {
            if (assembly == null) throw new ArgumentNullException(nameof(assembly));

            var ret = assembly.Location + AppConfigFileExt;

            return ret;
        }


        /// <summary>
        /// Gets the private settings file path.
        /// </summary>
        /// <param name="assembly">The assembly.</param>
        /// <param name="dataDir">The data dir.</param>
        /// <returns>
        /// String with the private settings file path.
        /// </returns>
        /// <exception cref="ArgumentNullException">assembly
        /// or
        /// dataDir</exception>
        /// <remarks>Copying is no longer done after v1.2</remarks>
        public static string GetPrivateSettingsFilePath(Assembly assembly, string dataDir)
        {
            if (assembly == null) throw new ArgumentNullException(nameof(assembly));
            if (dataDir.IsNullOrEmptyTrimmed()) throw new ArgumentNullException(nameof(dataDir));

            var ret = Path.Combine(dataDir, Path.GetFileName(assembly.Location) + PrivateConfigFileExt);
            //var appConfigFilePath = assembly.Location + PrivateConfigFileExt;
            //var templateConfigFilePath = assembly.Location + PrivateConfigTemplateFileExt;

            // Create the private config. file if not found in the data dir.
            //if (!File.Exists(ret))
            //{
            //    if (File.Exists(appConfigFilePath))
            //        File.Copy(appConfigFilePath, ret, false); // Upgrade from LyricsFinder 1.0
            //    else if (File.Exists(templateConfigFilePath))
            //        File.Copy(templateConfigFilePath, ret, false); // First start
            //    else
            //        ret = string.Empty; // No private settings file found / needed
            //}

            return ret;
        }


        /// <summary>
        /// Gets the property value from the target object.
        /// </summary>
        /// <param name="displayPropertyDictionary">The display property dictionary.</param>
        /// <param name="propertyName">Name of the property.</param>
        /// <param name="ignorePropertyNameError">if set to <c>true</c> ignore property name error; else throw an exception on this error.</param>
        /// <returns>
        /// String value of the property from the target object.
        /// </returns>
        /// <exception cref="System.ArgumentNullException">obj</exception>
        /// <exception cref="System.Exception">PropertyName</exception>
        public static object GetPropertyValue(this Dictionary<string, DisplayProperty> displayPropertyDictionary, string propertyName, bool ignorePropertyNameError = false)
        {
            if (displayPropertyDictionary == null) throw new ArgumentNullException(nameof(displayPropertyDictionary));
            if (propertyName == null) throw new ArgumentNullException(nameof(propertyName));

            var isOk = displayPropertyDictionary.TryGetValue(propertyName, out var dp);
            object ret = null;

            if (isOk)
                ret = dp.Value;
            else if (!ignorePropertyNameError)
                throw new KeyNotFoundException($"The dictionary has no \"{propertyName}\" key.");

            return ret;
        }


        /// <summary>
        /// Shows the server error message.
        /// </summary>
        /// <param name="response">The HTTP Web response.</param>
        /// <returns>HTTP error message.</returns>
        /// <exception cref="ArgumentNullException">response</exception>
        public static string HttpWebServerErrorMessage(HttpWebResponse response)
        {
            if (response == null) throw new ArgumentNullException(nameof(response));

            return $"Server error (HTTP {response.StatusCode}: {response.StatusDescription}).";
        }


        /// <summary>
        /// Determines whether the setting valye is initialized.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>
        ///   <c>true</c> if [is private setting initialized] [the specified value]; otherwise, <c>false</c>.
        /// </returns>
        public static bool IsPrivateSettingInitialized(this string value)
        {
            return (!value.IsNullOrEmptyTrimmed() && !value.Equals(UnInitializedPrivateSettingText, StringComparison.InvariantCultureIgnoreCase));
        }

        /// <summary>
        /// Gets the null responce message.
        /// </summary>
        /// <value>
        /// The null responce message.
        /// </value>
        public static string NullResponseMessage => "Response is null";


        /// <summary>
        /// Sets the property value on the target object.
        /// </summary>
        /// <param name="displayPropertyDictionary">The display property dictionary.</param>
        /// <param name="propertyName">Name of the property.</param>
        /// <param name="value">The value.</param>
        /// <param name="ignorePropertyNameError">if set to <c>true</c> ignore property name error; else throw an exception on this error.</param>
        /// <exception cref="System.ArgumentNullException">obj</exception>
        /// <exception cref="System.Collections.Generic.KeyNotFoundException">The dictionary has no \"{propertyName}\" key.</exception>
        /// <exception cref="System.Exception">PropertyName</exception>
        public static void SetPropertyValue(this Dictionary<string, DisplayProperty> displayPropertyDictionary, string propertyName, object value, bool ignorePropertyNameError = false)
        {
            if (displayPropertyDictionary == null) throw new ArgumentNullException(nameof(displayPropertyDictionary));
            if (propertyName == null) throw new ArgumentNullException(nameof(propertyName));
            if (value == null) throw new ArgumentNullException(nameof(value));

            var isOk = displayPropertyDictionary.TryGetValue(propertyName, out var dp);

            if (isOk)
                dp.Value = value;
            else if (!ignorePropertyNameError)
                throw new KeyNotFoundException($"The dictionary has no \"{propertyName}\" key.");
        }


        /// <summary>
        /// Check for updates.
        /// </summary>
        /// <param name="currentVersion">The current version.</param>
        /// <param name="maxWindowSize">Maximum size of the window.</param>
        /// <param name="isInteractive">if set to <c>true</c> [is interactive].</param>
        /// <returns>
        ///   <c>false</c> if a newer release is available; else <c>true</c>.
        /// </returns>
        /// <exception cref="ArgumentNullException">currentVersion</exception>
        /// <exception cref="NullReferenceException">Response is null</exception>
        /// <exception cref="Exception">Server error (HTTP {rsp.StatusCode}: {rsp.StatusDescription}</exception>
        public static async Task<bool> UpdateCheckAsync(Version currentVersion, Size maxWindowSize, bool isInteractive = false)
        {
            if (currentVersion == null) throw new ArgumentNullException(nameof(currentVersion));

            var req = WebRequest.Create(ReleasesUrl) as HttpWebRequest;
            var json = string.Empty;

            req.Method = "GET";
            req.UserAgent = "request";

            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;

            // Make the request for the releases
            using (var rsp = req.GetResponse() as HttpWebResponse)
            {
                if (rsp == null)
                    throw new NullReferenceException(NullResponseMessage);
                if (rsp.StatusCode != HttpStatusCode.OK)
                    throw new Exception(HttpWebServerErrorMessage(rsp));

                using (var reader = new StreamReader(rsp.GetResponseStream(), Encoding.UTF8))
                {
                    json = reader.ReadToEnd();
                }
            }

            // The newest published LyricsFinder release: the name tells the product, the tag the version
            var releasesDyn = JsonConvert.DeserializeObject<dynamic>(json);
            Version latestVersion = null;
            var urlString = string.Empty;

            foreach (var releaseDyn in releasesDyn)
            {
                var name = (string)releaseDyn.name;

                if ((bool)releaseDyn.draft || (bool)releaseDyn.prerelease
                    || (name == null) || !name.StartsWith(ReleaseNamePrefix, StringComparison.Ordinal))
                    continue;

                var version = TagVersion((string)releaseDyn.tag_name);

                if ((latestVersion == null) || (version > latestVersion))
                {
                    latestVersion = version;
                    urlString = (string)releaseDyn.html_url;
                }
            }

            if (latestVersion == null)
                throw new Exception($"No \"{ReleaseNamePrefix}...\" release found at {ReleasesUrl}.");

            // Compare the versions
            var cmp = currentVersion.CompareTo(latestVersion);
            var ret = (cmp >= 0);

            if (!isInteractive)
                return ret;

            // This is the interactive part
            string msg;

            if (ret)
                msg = $"LyricsFinder v{currentVersion} is the latest release." + Constants.NewLine
                    + "No update is necessary.";
            else
                msg = $"LyricsFinder v{currentVersion} is not the latest release." + Constants.NewLine
                    + $"An update to v{latestVersion} is available." + Constants.DoubleNewLine
                    + $"You can visit the download site here:" + Constants.DoubleNewLine
                    + $"{urlString}";

            await ErrorForm.ShowAsync(null, "Update information", msg, maxWindowSize);

            return ret;
        }


        /// <summary>
        /// Gets the version from a release tag, such as "v1.3.6", by keeping only its digits and dots.
        /// </summary>
        /// <param name="tagName">The release tag.</param>
        /// <returns>The version in the tag.</returns>
        private static Version TagVersion(string tagName)
        {
            var sb = new StringBuilder();

            foreach (var ch in tagName ?? string.Empty)
            {
                if ("0123456789.".Contains(ch))
                    sb.Append(ch);
            }

            return Version.Parse(sb.ToString());
        }


        /// <summary>
        /// Check for updates and retries 5 times.
        /// </summary>
        /// <param name="currentVersion">The current version.</param>
        /// <param name="maxWindowSize">Maximum size of the window.</param>
        /// <param name="isInteractive">if set to <c>true</c> [is interactive].</param>
        /// <param name="retryCount">The retry count.</param>
        /// <returns>
        ///   <c>false</c> if a newer release is available; else <c>true</c>.
        /// </returns>
        /// <exception cref="WebException">Error contacting the release site ({ReleasesUrl}): {ex.Message}</exception>
        /// <exception cref="NullReferenceException">Response is null</exception>
        /// <exception cref="Exception">Server error (HTTP {rsp.StatusCode}: {rsp.StatusDescription}</exception>
        public static async Task<bool> UpdateCheckWithRetriesAsync(Version currentVersion, Size maxWindowSize, bool isInteractive = false, int retryCount = 5)
        {
            const int retryInterval = 500; // Milliseconds

            var ret = true;

            for (int i = 0; i < retryCount; i++)
            {
                try
                {
                    ret = await UpdateCheckAsync(currentVersion, maxWindowSize, isInteractive);

                    break;
                }
                catch (WebException ex)
                {
                    // Should we ignore this exception for now?
                    if (i < retryCount - 1)
                        Thread.Sleep(retryInterval);
                    else
                        throw new WebException($"Error contacting the release site ({ReleasesUrl}): {ex.Message}");
                }
            }

            return ret;
        }

    }

}
