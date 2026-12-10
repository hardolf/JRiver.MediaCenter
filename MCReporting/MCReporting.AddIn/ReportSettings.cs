// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// The optional columns of the <c>Albums</c> table. Each is shown only when the settings give it a source.
    /// </summary>
    [Flags]
    internal enum OptionalColumns
    {

        /// <summary>Neither optional column.</summary>
        None = 0,

        /// <summary>The <c>Media</c> column, from a playlist group or a field.</summary>
        Media = 1,

        /// <summary>The <c>Borrowed</c> column, from a playlist or a field.</summary>
        Borrowed = 2,

        /// <summary>Both optional columns.</summary>
        All = Media | Borrowed,

    }


    /// <summary>
    /// The settings read from <c>MCReporting.ini</c>.
    /// </summary>
    /// <remarks>
    /// Media and Borrowed are the owner's own organisation of the library, so they have no defaults: an empty or
    /// missing key means "not used". Each column takes its values from a playlist or from a field, never both.
    /// </remarks>
    internal sealed class ReportSettings
    {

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

        /// <summary>Gets the path of the playlist group whose child playlists name the media; empty if not used.</summary>
        public string SourcePlaylistGroup { get; private set; }

        /// <summary>Gets the path of the playlist of borrowed files; empty if not used.</summary>
        public string BorrowedPlaylist { get; private set; }

        /// <summary>Gets the name of the field that holds the media; empty if not used.</summary>
        public string SourceField { get; private set; }

        /// <summary>Gets the name of the field that marks borrowed files; empty if not used.</summary>
        public string BorrowedField { get; private set; }

        /// <summary>Gets the optional columns that have a source.</summary>
        public OptionalColumns Columns
            => ((SourcePlaylistGroup.Length > 0) || (SourceField.Length > 0) ? OptionalColumns.Media : OptionalColumns.None)
            | ((BorrowedPlaylist.Length > 0) || (BorrowedField.Length > 0) ? OptionalColumns.Borrowed : OptionalColumns.None);

        /// <summary>
        /// Gets the column sources as one string, stored with each refresh, so a later change of them can be noticed.
        /// </summary>
        public string ColumnSourcesKey
            => string.Join("|", SourcePlaylistGroup, BorrowedPlaylist, SourceField, BorrowedField).ToUpperInvariant();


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

            string Optional(string section, string key)
            {
                return ini.Get(section, key);
            }

            var ret = new ReportSettings
            {
                OwnerName = Optional("Owner", "Name"),
                McWsAccessKey = Required("McWs", "AccessKey"),
                McWsUrl = Required("McWs", "Url"),
                McWsUsername = Required("McWs", "Username"),
                McWsPassword = Required("McWs", "Password"),
                DiscogsToken = Optional("Discogs", "Token"),
                SourcePlaylistGroup = Optional("Playlists", "SourcePlaylistGroup").Trim('\\'),
                BorrowedPlaylist = Optional("Playlists", "BorrowedPlaylist").Trim('\\'),
                SourceField = Optional("Fields", "SourceField"),
                BorrowedField = Optional("Fields", "BorrowedField"),
            };

            missingKeys = missing;

            return ret;
        }


        /// <summary>
        /// Checks that no column has both a playlist and a field as its source.
        /// </summary>
        /// <exception cref="InvalidOperationException">A column has two sources.</exception>
        public void CheckColumnSources()
        {
            if ((SourcePlaylistGroup.Length > 0) && (SourceField.Length > 0))
                throw new InvalidOperationException("Set either [Playlists] SourcePlaylistGroup or [Fields] SourceField in MCReporting.ini, not both.");

            if ((BorrowedPlaylist.Length > 0) && (BorrowedField.Length > 0))
                throw new InvalidOperationException("Set either [Playlists] BorrowedPlaylist or [Fields] BorrowedField in MCReporting.ini, not both.");
        }

    }

}
