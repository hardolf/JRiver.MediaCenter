// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

using ExcelDna.Integration;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// The functions the workbook's VBA calls through <c>Application.Run</c>.
    /// </summary>
    /// <remarks>
    /// <para>Hidden from the function wizard. Each one returns a string - empty on success where nothing else is
    /// returned - or a table, and never lets an exception reach Excel: an error comes back as text starting with
    /// <see cref="ErrorPrefix"/>.</para>
    /// <para>Only methods with <see cref="ExcelFunctionAttribute"/> are registered (<c>ExplicitExports</c>).</para>
    /// </remarks>
    public static class AddInFunctions
    {

        /// <summary>The prefix of every error message returned to VBA.</summary>
        public const string ErrorPrefix = "Error: ";


        /// <summary>
        /// Checks <c>MCReporting.ini</c>. On first start it creates the file from the template; if the file is new
        /// or incomplete, it opens it in Notepad.
        /// </summary>
        /// <returns>An empty string if the settings are complete; otherwise the message to show before the workbook closes.</returns>
        [ExcelFunction(Name = "MCR_CheckSettings", IsHidden = true)]
        public static string CheckSettings()
        {
            try
            {
                var service = ReportService.Default;
                var state = service.CheckSettings(out _, out var missingKeys);

                switch (state)
                {
                    case SettingsState.Ok:
                        return string.Empty;

                    case SettingsState.Created:
                        OpenInNotepad(service.IniPath);
                        return "MCReporting needs its settings before first use." + Environment.NewLine + Environment.NewLine
                            + $"The settings file has been created and opened in Notepad:{Environment.NewLine}{service.IniPath}" + Environment.NewLine + Environment.NewLine
                            + "Fill it in, save it, and open the workbook again.";

                    default:
                        OpenInNotepad(service.IniPath);
                        return $"These settings are missing in {service.IniPath}:" + Environment.NewLine + Environment.NewLine
                            + string.Join(Environment.NewLine, missingKeys) + Environment.NewLine + Environment.NewLine
                            + "The file has been opened in Notepad. Fill them in, save it, and open the workbook again.";
                }
            }
            catch (Exception ex)
            {
                return ErrorPrefix + ex.Message;
            }
        }


        /// <summary>
        /// Reads Media Center into the database. Slow: it reads the whole library over the network.
        /// </summary>
        /// <returns>A summary such as "Read 11313 tracks in 1234 albums.", or an error message.</returns>
        [ExcelFunction(Name = "MCR_RefreshData", IsHidden = true)]
        public static string RefreshData()
        {
            try
            {
                // Application.Run is synchronous, so this is the one place the async code is waited for.
                // Task.Run keeps the continuations off Excel's thread, so the wait cannot deadlock.
                var (tracks, albums) = Task.Run(() => ReportService.Default.RefreshAsync(CancellationToken.None)).GetAwaiter().GetResult();

                return string.Format(CultureInfo.CurrentCulture, "Read {0:N0} tracks in {1:N0} albums.", tracks, albums);
            }
            catch (Exception ex)
            {
                return ErrorPrefix + (ex.GetBaseException().Message);
            }
        }


        /// <summary>
        /// Gets the rows of the <c>Albums</c> table from the database.
        /// </summary>
        /// <returns>A 2-D array of rows (no heading row), an empty string if there is no data yet, or an error message.</returns>
        [ExcelFunction(Name = "MCR_GetAlbums", IsHidden = true)]
        public static object GetAlbums()
        {
            try
            {
                return (object)ReportService.Default.GetAlbumTable() ?? string.Empty;
            }
            catch (Exception ex)
            {
                return ErrorPrefix + ex.Message;
            }
        }


        /// <summary>
        /// Gets the optional columns of the <c>Albums</c> table that the last refresh had no source for.
        /// </summary>
        /// <returns>Their headings separated by commas, such as "Media,Borrowed"; an empty string if all are used.</returns>
        [ExcelFunction(Name = "MCR_GetUnusedColumns", IsHidden = true)]
        public static string GetUnusedColumns()
        {
            try
            {
                return string.Join(",", ReportService.Default.GetUnusedColumns());
            }
            catch (Exception ex)
            {
                return ErrorPrefix + ex.Message;
            }
        }


        /// <summary>
        /// Tells whether the Media and Borrowed sources in <c>MCReporting.ini</c> have changed since the last refresh.
        /// </summary>
        /// <returns>"1" if they have changed; otherwise an empty string.</returns>
        [ExcelFunction(Name = "MCR_GetColumnSourcesChanged", IsHidden = true)]
        public static string GetColumnSourcesChanged()
        {
            try
            {
                return ReportService.Default.ColumnSourcesChanged() ? "1" : string.Empty;
            }
            catch (Exception ex)
            {
                return ErrorPrefix + ex.Message;
            }
        }


        /// <summary>
        /// Gets the owner's name for Heading 2.
        /// </summary>
        /// <returns>The name, or an empty string.</returns>
        [ExcelFunction(Name = "MCR_GetOwnerName", IsHidden = true)]
        public static string GetOwnerName()
        {
            try
            {
                return ReportService.Default.GetOwnerName();
            }
            catch (Exception ex)
            {
                return ErrorPrefix + ex.Message;
            }
        }


        /// <summary>
        /// Gets the time of the last refresh.
        /// </summary>
        /// <returns>The local time as text, or an empty string if data has never been refreshed.</returns>
        [ExcelFunction(Name = "MCR_GetRefreshed", IsHidden = true)]
        public static string GetRefreshed()
        {
            try
            {
                return ReportService.Default.GetRefreshedLocal()?.ToString("g", CultureInfo.CurrentCulture) ?? string.Empty;
            }
            catch (Exception ex)
            {
                return ErrorPrefix + ex.Message;
            }
        }


        private static void OpenInNotepad(string path)
        {
            using (Process.Start("notepad.exe", "\"" + path + "\""))
            {
            }
        }

    }

}
