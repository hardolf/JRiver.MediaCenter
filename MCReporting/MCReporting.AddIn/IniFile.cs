// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.IO;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// A minimal INI file reader: <c>[Section]</c> headers, <c>Key=Value</c> lines, and <c>;</c> or <c>#</c> comment lines.
    /// </summary>
    /// <remarks>
    /// Section and key names are case-insensitive. Values are trimmed and taken verbatim otherwise, so
    /// backslashes in paths need no escaping. A key repeated within a section has its last value,
    /// unless every value is asked for, see <see cref="GetAll"/>.
    /// </remarks>
    internal sealed class IniFile
    {

        private readonly Dictionary<string, Dictionary<string, List<string>>> _sections
            = new Dictionary<string, Dictionary<string, List<string>>>(StringComparer.OrdinalIgnoreCase);


        private IniFile()
        {
        }


        /// <summary>
        /// Parses the INI text.
        /// </summary>
        /// <param name="text">The INI file contents.</param>
        /// <returns>The parsed file.</returns>
        /// <exception cref="ArgumentNullException">text</exception>
        public static IniFile Parse(string text)
        {
            if (text is null) throw new ArgumentNullException(nameof(text));

            var ret = new IniFile();
            Dictionary<string, List<string>> section = null;

            using (var reader = new StringReader(text))
            {
                string line;

                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();

                    if ((line.Length == 0) || line.StartsWith(";", StringComparison.Ordinal) || line.StartsWith("#", StringComparison.Ordinal))
                        continue;

                    if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal))
                    {
                        var name = line.Substring(1, line.Length - 2).Trim();

                        if (!ret._sections.TryGetValue(name, out section))
                        {
                            section = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                            ret._sections.Add(name, section);
                        }

                        continue;
                    }

                    var pos = line.IndexOf('=');

                    if ((pos <= 0) || (section is null))
                        continue; // Not a key line, or a key before any section: ignored

                    var key = line.Substring(0, pos).Trim();

                    if (!section.TryGetValue(key, out var values))
                        section.Add(key, values = new List<string>());

                    values.Add(line.Substring(pos + 1).Trim());
                }
            }

            return ret;
        }


        /// <summary>
        /// Gets a value.
        /// </summary>
        /// <param name="section">The section name.</param>
        /// <param name="key">The key name.</param>
        /// <returns>The trimmed value, or an empty string if the section or key is missing.</returns>
        public string Get(string section, string key)
        {
            var values = GetAll(section, key);

            return (values.Count > 0) ? values[values.Count - 1] : string.Empty;
        }


        /// <summary>
        /// Gets every value of a key that may be repeated within its section.
        /// </summary>
        /// <param name="section">The section name.</param>
        /// <param name="key">The key name.</param>
        /// <returns>The trimmed values, in the order of the file; empty if the section or key is missing.</returns>
        public IReadOnlyList<string> GetAll(string section, string key)
        {
            return (_sections.TryGetValue(section, out var keys) && keys.TryGetValue(key, out var values))
                ? values
                : new List<string>();
        }

    }

}
