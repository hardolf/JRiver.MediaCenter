// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.IO;
using System.Text;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// The locations of MCReporting's files outside the repository, and the INI template.
    /// </summary>
    internal sealed class ReportFiles
    {

        internal const string TemplateResourceName = "MCReporting.sample.ini";


        /// <summary>
        /// Initializes a new instance of the <see cref="ReportFiles"/> class.
        /// </summary>
        /// <param name="folder">The data folder.</param>
        /// <exception cref="ArgumentNullException">folder</exception>
        public ReportFiles(string folder)
        {
            Folder = folder ?? throw new ArgumentNullException(nameof(folder));
        }


        /// <summary>
        /// Gets the default locations: <c>Documents\MCReporting\</c>, following a moved Documents folder.
        /// </summary>
        public static ReportFiles Default { get; } = new ReportFiles(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MCReporting"));


        /// <summary>Gets the data folder.</summary>
        public string Folder { get; }

        /// <summary>Gets the path of the settings file.</summary>
        public string IniPath => Path.Combine(Folder, "MCReporting.ini");

        /// <summary>Gets the path of the database.</summary>
        public string DatabasePath => Path.Combine(Folder, "MCReporting.db");


        /// <summary>
        /// Creates the settings file from the embedded template if it does not exist.
        /// </summary>
        /// <returns><c>true</c> if the file was created now; <c>false</c> if it already existed.</returns>
        public bool EnsureIniExists()
        {
            if (File.Exists(IniPath))
                return false;

            Directory.CreateDirectory(Folder);
            File.WriteAllText(IniPath, ReadTemplate(), new UTF8Encoding(false));

            return true;
        }


        /// <summary>
        /// Reads the embedded INI template.
        /// </summary>
        /// <returns>The template text.</returns>
        /// <exception cref="InvalidOperationException">The template resource is missing from the add-in.</exception>
        public static string ReadTemplate()
        {
            using (var stream = typeof(ReportFiles).Assembly.GetManifestResourceStream(TemplateResourceName))
            {
                if (stream is null)
                    throw new InvalidOperationException($"The add-in is missing its embedded {TemplateResourceName}.");

                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    return reader.ReadToEnd();
            }
        }

    }

}
