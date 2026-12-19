using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

using MediaCenter.SharedComponents;

namespace MediaCenter.LyricsFinder
{

    class Program
    {

        /// <summary>
        /// Defines the entry point of the application.
        /// Makes the release package.
        /// </summary>
        static void Main()
        {
            const string packageRootFolder = "LyricsFinder"; // For installation in plugins sub-folder, use "LyricsFinder"

            // Get the version
            var assy = Assembly.GetExecutingAssembly();
            var version = assy.GetName().Version;
            var versionText = string.Join(".", version.Major, version.Minor, version.Build);

            // Make the MJP files
            // We do not use MJP files from v1.3.1 since they have never worked in Media Center,
            // mainly because MC uses RegSvr32 for registering COM objects, while .NET COM callable objects need to use RegAsm.
            // MakeMjpFiles(assy, versionText, packageRootFolder);

            // Only the zip files of this build may be found there, so an old one is never published by mistake;
            // earlier releases are kept in ReleaseArchive
            var releaseDir = Path.GetFullPath(@"..\..\Release");

            Directory.CreateDirectory(releaseDir);

            foreach (var oldZipPath in Directory.GetFiles(releaseDir, "*.zip"))
                File.Delete(oldZipPath);

            // Pack the release files
            PackageSetupFile(new[] { Path.GetFullPath(@"..\..\..\Documentation\Build")
                , Path.GetFullPath(@"..\..\Output") }, Path.GetFullPath(@"..\..\Release"), "Setup", versionText);

            // The first folder wins a duplicate name, so Plugin and Standalone come first: BuildSetups.cmd signs our own
            // DLLs in place there, but not the copies in LyricServices, e.g. Utility.dll, which Setup.iss excludes
            PackageSetupFile(new[] { Path.GetFullPath(@"..\..\..\Installation\Build\Plugin"), Path.GetFullPath(@"..\..\..\Installation\Build\Standalone"), Path.GetFullPath(@"..\..\..\Installation\Build\LyricServices")
                , Path.GetFullPath(@"..\..\Output") }, Path.GetFullPath(@"..\..\Release"), "LyricsFinderFiles", versionText, packageRootFolder);
        }


        /// <summary>
        /// Makes the MJP files.
        /// </summary>
        /// <param name="assembly">The assy.</param>
        /// <param name="versionText">The version text.</param>
        /// <exception cref="System.Exception">MjpCreator failed creating MJP files.</exception>
        private static void MakeMjpFiles(Assembly assembly, string versionText, string packageRootFolder = "")
        {
            if (assembly is null) throw new ArgumentNullException(nameof(assembly));

            var currentDir = Path.GetDirectoryName(Path.GetFullPath(assembly.Location));
            var instDir = Path.GetFullPath(Path.Combine(currentDir, $@"..\..\..\Installation"));

            packageRootFolder = packageRootFolder?.Trim() ?? string.Empty;

            if ((!string.IsNullOrEmpty(packageRootFolder)) && (!packageRootFolder.EndsWith(@"\", StringComparison.InvariantCultureIgnoreCase)))
                packageRootFolder += @"\";

            var args = new List<string>
            {
                "-n", "LyricsFinder",
                "-v", $"{versionText}",
                "-url", $"https://github.com/hardolf/JRiver.MediaCenter-LyricsFinder/releases/download/v{versionText}/LyricsFinderFiles.{versionText}.zip",
                "-dd", $@"{instDir}\Release",
                //"-sd", $@"{instDir}\Build\Plugin;{instDir}\Build\Standalone;{instDir}\Build\LyricServices",
                "-com", $@"{packageRootFolder}LyricsFinderCore.dll;{packageRootFolder}LyricsFinderPlugin.dll"
            };

            if (0 != MjpCreator.MjpCreatorExecute(args.ToArray()))
                throw new Exception("MjpCreator failed creating MJP files.");
        }


        /// <summary>
        /// Packages the setup.
        /// </summary>
        /// <param name="sourceDirectories">The source directories.</param>
        /// <param name="destinationDirectory">The destination directory.</param>
        /// <param name="destinationFileRootName">Name of the destination file root.</param>
        /// <param name="versionText">The version text.</param>
        /// <param name="packageRootFolder">The package root folder.</param>
        private static void PackageSetupFile(IEnumerable<string> sourceDirectories, string destinationDirectory, string destinationFileRootName, string versionText, string packageRootFolder = "")
        {
            var packageFiles = new SortedDictionary<string, string>();
            var zipPath = Path.Combine(destinationDirectory, $"{destinationFileRootName}.{versionText}.zip");

            // Delete the packed destination file if already there
            if (File.Exists(zipPath))
                File.Delete(zipPath);

            // Pack the release files
            using (ZipArchive zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                foreach (var sourceDir in sourceDirectories)
                {
                    foreach (var setupFilePath in Directory.GetFiles(sourceDir))
                    {
                        var setupFileName = Path.GetFileName(setupFilePath);

                        if (!string.IsNullOrEmpty(packageRootFolder))
                            setupFileName = Path.Combine(packageRootFolder, setupFileName);

                        // Avoid duplicate files in the package
                        if (packageFiles.ContainsKey(setupFileName))
                            continue;
                        else
                            packageFiles.Add(setupFileName, setupFilePath);

                        zip.CreateEntryFromFile(setupFilePath, setupFileName, CompressionLevel.Fastest);
                    }
                }
            }
        }

    }

}
