// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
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
                if (CurrentPriceJob()?.IsActive == true)
                    return ErrorPrefix + RefreshDataUnavailable;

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
        /// Gets the collection value line for the heading row of <c>Albums</c>, <c>Summary</c> and <c>Prices</c>.
        /// </summary>
        /// <returns>The line; an empty string if there are no albums; or an error message.</returns>
        [ExcelFunction(Name = "MCR_GetPriceTotals", IsHidden = true)]
        public static string GetPriceTotals()
        {
            try
            {
                return ReportService.Default.GetPriceTotals();
            }
            catch (Exception ex)
            {
                return ErrorPrefix + ex.Message;
            }
        }


        /// <summary>
        /// Gets the rows of the <c>Prices</c> table: Artist, Album, Year, Media; per site the span in its currency,
        /// the span in the home currency, the hyperlink address and its ScreenTip; then Notes and Issues.
        /// </summary>
        /// <returns>A 2-D array of rows (no heading row), an empty string if there are no albums, or an error message.</returns>
        [ExcelFunction(Name = "MCR_GetPriceTable", IsHidden = true)]
        public static object GetPriceTable()
        {
            try
            {
                return (object)ReportService.Default.GetPriceTable() ?? string.Empty;
            }
            catch (Exception ex)
            {
                return ErrorPrefix + ex.Message;
            }
        }


        /// <summary>
        /// Gets the site headings of the <c>Prices</c> table.
        /// </summary>
        /// <returns>A 2-D array with one row per site shown: the site, its currency code and the note of its heading; or an error message.</returns>
        [ExcelFunction(Name = "MCR_GetPriceHeadings", IsHidden = true)]
        public static object GetPriceHeadings()
        {
            try
            {
                return ReportService.Default.GetPriceHeadings();
            }
            catch (Exception ex)
            {
                return ErrorPrefix + ex.Message;
            }
        }


        /// <summary>
        /// Gets the value of each media on each site for <c>Summary</c>.
        /// </summary>
        /// <returns>A 2-D array: first <c>Media</c> and the sites, then each media and its price span on each site, the last
        /// row the total with an empty media; an empty string if there are no albums; or an error message.</returns>
        [ExcelFunction(Name = "MCR_GetPriceSpansByMedia", IsHidden = true)]
        public static object GetPriceSpansByMedia()
        {
            try
            {
                return (object)ReportService.Default.GetPriceSpansByMedia() ?? string.Empty;
            }
            catch (Exception ex)
            {
                return ErrorPrefix + ex.Message;
            }
        }


        /// <summary>
        /// Gets one table of the <c>Master Data</c> sheet.
        /// </summary>
        /// <param name="table"><c>Settings</c>, <c>Currencies</c>, <c>Sources</c>, <c>PriceIssues</c>, <c>Conditions</c> or <c>Notice</c>.</param>
        /// <returns>A 2-D array of rows (no heading row), an empty string if the table has none, or an error message.</returns>
        [ExcelFunction(Name = "MCR_GetMasterData", IsHidden = true)]
        public static object GetMasterData(string table)
        {
            try
            {
                return (object)ReportService.Default.GetMasterData(table) ?? string.Empty;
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
        /// Gets the currency the prices are shown in, for the headings such as <c>Price Span [DKK]</c>.
        /// </summary>
        /// <returns>The currency code, such as <c>DKK</c>, or <c>EUR *</c> in place of one without a rate; or an error message.</returns>
        [ExcelFunction(Name = "MCR_GetHomeCurrency", IsHidden = true)]
        public static string GetHomeCurrency()
        {
            try
            {
                return ReportService.Default.GetHomeCurrency();
            }
            catch (Exception ex)
            {
                return ErrorPrefix + ex.Message;
            }
        }


        /// <summary>
        /// Gets why the prices are not in the home currency asked for, for the note on the headings marked <c>*</c>.
        /// </summary>
        /// <returns>The reason; an empty string if they are, or if it cannot be told.</returns>
        [ExcelFunction(Name = "MCR_GetHomeCurrencyNote", IsHidden = true)]
        public static string GetHomeCurrencyNote()
        {
            try
            {
                return ReportService.Default.GetHomeCurrencyNote();
            }
            catch (Exception)
            {
                return string.Empty; // The headings then go without a note; GetHomeCurrency reports the error
            }
        }


        /// <summary>
        /// Gets the report's title for Heading 1 and the workbook's Title property, from <c>[Owner] Title</c>.
        /// </summary>
        /// <returns>The title; an empty string if none is set, and the workbook uses its default; or an error message.</returns>
        [ExcelFunction(Name = "MCR_GetTitle", IsHidden = true)]
        public static string GetTitle()
        {
            try
            {
                return ReportService.Default.GetOwnerTitle();
            }
            catch (Exception ex)
            {
                return ErrorPrefix + ex.Message;
            }
        }


        /// <summary>
        /// Gets the add-in's version for the status line, from its <c>AssemblyFileVersion</c>.
        /// </summary>
        /// <returns>The version as major.minor.patch, such as <c>1.1.0</c>; or an error message.</returns>
        [ExcelFunction(Name = "MCR_GetVersion", IsHidden = true)]
        public static string GetVersion()
        {
            try
            {
                var text = typeof(AddInFunctions).Assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version ?? string.Empty;

                return Version.TryParse(text, out var version) ? version.ToString(3) : text;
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


        /// <summary>
        /// Starts fetching prices in the background; if a price job is already running or paused, asks whether to
        /// pause, resume or stop it instead.
        /// </summary>
        /// <param name="callbackMacro">
        /// The workbook macro told of the progress, such as <c>'MCReporting.xlsm'!PriceJobProgress</c>, run through
        /// Excel's macro queue without arguments after each album and on every change of state. It reads the
        /// progress with <see cref="GetPriceProgress"/>.
        /// </param>
        /// <returns>An empty string, or an error message such as missing settings.</returns>
        [ExcelFunction(Name = "MCR_GetPrices", IsHidden = true)]
        public static string GetPrices(string callbackMacro)
        {
            try
            {
                var running = CurrentPriceJob();

                if (running?.IsActive == true)
                {
                    switch (PriceJobDialog.Show(ExcelDnaUtil.WindowHandle, running.Progress))
                    {
                        case PriceJobChoice.Pause:
                            running.Pause();
                            break;

                        case PriceJobChoice.Resume:
                            running.Resume();
                            break;

                        case PriceJobChoice.Stop:
                            running.Stop();
                            break;
                    }

                    return string.Empty;
                }

                var (job, resources) = ReportService.Default.CreatePriceJob(p => Notify(callbackMacro, p));

                lock (_priceJobLock)
                    _priceJob = job;

                Task.Run(async () =>
                {
                    using (resources)
                        await job.RunAsync().ConfigureAwait(false);
                });

                return string.Empty;
            }
            catch (Exception ex)
            {
                return ErrorPrefix + ex.GetBaseException().Message;
            }
        }


        /// <summary>
        /// Stops the price job, if one is running or paused; for the workbook closing.
        /// </summary>
        /// <returns>An empty string.</returns>
        [ExcelFunction(Name = "MCR_StopPrices", IsHidden = true)]
        public static string StopPrices()
        {
            CurrentPriceJob()?.Stop();

            return string.Empty;
        }


        /// <summary>
        /// Gets the state of the price job, so the workbook can disable <c>Refresh Data</c> while it runs.
        /// </summary>
        /// <returns><c>Running</c> or <c>Paused</c> while a job has not ended; otherwise an empty string.</returns>
        [ExcelFunction(Name = "MCR_GetPriceJobState", IsHidden = true)]
        public static string GetPriceJobState()
        {
            var job = CurrentPriceJob();

            if (job?.IsActive != true)
                return string.Empty;

            return (job.Progress.State == PriceJobState.Paused) ? nameof(PriceJobState.Paused) : nameof(PriceJobState.Running);
        }


        /// <summary>
        /// Gets the progress of the latest price job, for the callback macro of <see cref="GetPrices"/>.
        /// </summary>
        /// <returns>A 1 x 4 array: the state (<c>Running</c>, <c>Paused</c>, <c>Finished</c>, <c>Stopped</c>,
        /// <c>Failed</c>), the progress text, the share done from 0 to 1, and the closing message; an empty string if
        /// no job has run.</returns>
        [ExcelFunction(Name = "MCR_GetPriceProgress", IsHidden = true)]
        public static object GetPriceProgress()
        {
            var job = CurrentPriceJob();

            if (job is null)
                return string.Empty;

            var p = job.Progress;

            return new object[,] { { p.State.ToString(), p.Text, p.Fraction, p.Message } };
        }


        /// <summary>Why <c>Refresh Data</c> is unavailable while prices are fetched; also its tooltip.</summary>
        public const string RefreshDataUnavailable = "Refresh Data is unavailable while Get Prices runs, as album keys may change. Stop Get Prices first, or wait for it to finish.";

        private static readonly object _priceJobLock = new object();
        private static PriceJob _priceJob;


        private static PriceJob CurrentPriceJob()
        {
            lock (_priceJobLock)
                return _priceJob;
        }


        /// <summary>
        /// Hands the progress to the workbook macro on Excel's thread. If the workbook is closed or the macro is
        /// missing, the progress is dropped; the job carries on, and the workbook stops it on closing.
        /// </summary>
        /// <remarks>
        /// The macro is run without arguments and reads the progress with <c>MCR_GetPriceProgress</c>: the C API's
        /// <c>xlcRun</c> is the XLM <c>RUN(reference, step)</c> and passes none, while the object model's
        /// <c>Application.Run</c>, called from here, leaves the macro unable to set <c>ScreenUpdating</c> or
        /// <c>OnTime</c>.
        /// </remarks>
        private static void Notify(string callbackMacro, PriceJobProgress progress)
        {
            if (string.IsNullOrWhiteSpace(callbackMacro))
                return;

            ExcelAsyncUtil.QueueAsMacro(() =>
            {
                try
                {
                    XlCall.Excel(XlCall.xlcRun, callbackMacro);
                }
                catch (Exception)
                {
                    // Nothing to tell: the workbook is gone, or is not listening
                }
            });
        }


        private static void OpenInNotepad(string path)
        {
            using (Process.Start("notepad.exe", "\"" + path + "\""))
            {
            }
        }

    }

}
