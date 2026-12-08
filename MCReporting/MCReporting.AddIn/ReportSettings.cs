// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// The settings read from <c>MCReporting.ini</c>.
    /// </summary>
    internal sealed class ReportSettings
    {

        /// <summary>The default playlist group whose child playlists name the media.</summary>
        public const string DefaultSourceGroup = @"Organization\Source";

        /// <summary>The default playlist of borrowed files.</summary>
        public const string DefaultBorrowedPlaylist = @"Organization\Situation\Borrowed";


        /// <summary>Gets the owner's name, shown in Heading 2. Optional.</summary>
        public string OwnerName { get; private set; }

        /// <summary>Gets the MCWS access key, checked against the one MediaCenter reports.</summary>
        public string McWsAccessKey { get; private set; }

        /// <summary>Gets the MCWS URL.</summary>
        public string McWsUrl { get; private set; }

        /// <summary>Gets the MCWS user name.</summary>
        public string McWsUsername { get; private set; }

        /// <summary>Gets the MCWS password.</summary>
        public string McWsPassword { get; private set; }

        /// <summary>Gets the Discogs token. Optional; phase 2.</summary>
        public string DiscogsToken { get; private set; }

        /// <summary>Gets the playlist group path whose child playlists name the media.</summary>
        public string SourceGroup { get; private set; }

        /// <summary>Gets the path of the playlist of borrowed files.</summary>
        public string BorrowedPlaylist { get; private set; }


        private ReportSettings()
        {
        }


        /// <summary>
        /// Reads the settings from a parsed INI file.
        /// </summary>
        /// <param name="ini">The parsed INI file.</param>
        /// <param name="missingKeys">The required keys that are missing or empty, as <c>[Section] Key</c>.</param>
        /// <returns>The settings; only usable when <paramref name="missingKeys"/> is empty.</returns>
        /// <exception cref="ArgumentNullException">ini</exception>
        public static ReportSettings FromIni(IniFile ini, out IReadOnlyList<string> missingKeys)
        {
            if (ini is null) throw new ArgumentNullException(nameof(ini));

            var missing = new List<string>();

            string Required(string section, string key)
            {
                var value = ini.Get(section, key);

                if (value.Length == 0)
                    missing.Add($"[{section}] {key}");

                return value;
            }

            string Optional(string section, string key, string defaultValue = "")
            {
                var value = ini.Get(section, key);

                return (value.Length == 0) ? defaultValue : value;
            }

            var ret = new ReportSettings
            {
                OwnerName = Optional("Owner", "Name"),
                McWsAccessKey = Required("McWs", "AccessKey"),
                McWsUrl = Required("McWs", "Url"),
                McWsUsername = Required("McWs", "Username"),
                McWsPassword = Required("McWs", "Password"),
                DiscogsToken = Optional("Discogs", "Token"),
                SourceGroup = Optional("Playlists", "SourceGroup", DefaultSourceGroup).Trim('\\'),
                BorrowedPlaylist = Optional("Playlists", "Borrowed", DefaultBorrowedPlaylist).Trim('\\'),
            };

            missingKeys = missing;

            return ret;
        }

    }

}
