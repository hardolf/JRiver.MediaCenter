// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using log4net;
using log4net.Util;

using MediaCenter.LyricsFinder.Forms;
using MediaCenter.LyricsFinder.Model;
using MediaCenter.LyricsFinder.Model.Helpers;
using MediaCenter.LyricsFinder.Model.LyricServices;
using MediaCenter.McWs;
using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder
{

    partial class LyricsFinderCore
    {

        /***********************************/
        /******* Private class-wide   ******/
        /***** constants and variables *****/
        /***********************************/

        private const int _maxLyricToolTipLines = 40;
        private const int _mcStatusIntervalNormal = 300; // milliseconds
        private const int _mcStatusIntervalError = 5000; // milliseconds

        private const string _menuNameDelim = "_";
        private const string _zeroErrorMessage = "The operation completed successfully";
        private static readonly string _exceptionLoggingTerminateMessage = "The application is being terminated." + Constants.NewLine;

        private static int _globalExceptionHandlersRegistered; // 0 or 1, set once with Interlocked

        private bool _isConnectedToMc = false;
        private bool _isConnectionInitialized = false;
        private bool _isConnectionChangePending = false; // The connection options were changed during "Search all"

        private const string _connectionChangeNotice = "The new connection options are used when \"Search all\" is over.";
        private readonly List<string> _notices = new List<string>(); // The notice line, see AddNoticeAsync; UI thread only
        private readonly HashSet<AbstractLyricService> _droppedServiceNotices = new HashSet<AbstractLyricService>(); // UI thread only
        private readonly bool _isDesignTime = false;
        private bool _isGridDataChanged = false; // Do not change this in code, always change the <c>IsDataChanged</c> property instead.
        private bool _isOnHandleDestroyedDone = false;
        private readonly bool _isStandAlone = true;

        private int _gridDpi = SharedComponents.Utility.LogicalDpi; // The DPI the grid's sizes are scaled to, see ScaleForDpi
        private int _currentMouseColumnIndex = -1;
        private int _currentMouseRowIndex = -1;
        private int _playingIndex = -1;
        private int _playingKey = -1;
        private int _selectedKey = -1;
        private static int _progressPercentage = -1;

        // The last 10% step of the automatic search that was logged
        private int _loggedProgressTenth;

        private readonly string _logHeader = "".PadRight(80, '-');

        private DateTime _lastUpdateCheck = DateTime.MinValue;

        private BitmapForm _bitmapForm = null;
        private LyricForm _lyricForm = null;
        private McPlayControl _mainMcPlayControl = null; // The main window's own, see ShowMcPlayControl
        private Bitmap _contextPlayImage = null; // The icons of the context menu's play items, see ApplyButtonIcons
        private Bitmap _contextPauseImage = null;
        private Bitmap _contextStopImage = null;
        private Font _dataChangedFont = null; // See ApplyDataChangedFont

        // The play keys of the main window; in the plug-in, Media Center takes Ctrl+P and plays its own selected song
        private string MainPlayKeys => (_isStandAlone) ? "Space, Ctrl+P" : "Space";
        private readonly List<string> _noLyricsSearchList = new List<string>();
        private readonly McRestServiceClient _mcRestServiceClient = new McRestServiceClient();
        private McPlayListsResponse _currentUnsortedMcPlaylistsResponse = null;
        private McMplResponse _currentLyricsFinderPlaylist = null;
        private McMplResponse _currentMcPlaylist = null;
        private CancellationTokenSource _cancellationTokenSource = new CancellationTokenSource();
        private static readonly Bitmap _emptyCoverImage = new Bitmap(400, 400);
        private static readonly Bitmap _emptyPlayPauseImage = new Bitmap(16, 16);
        private static readonly List<Bitmap> _itemBitmaps = new List<Bitmap>(); // For disposing purpose

        // Instantiate a Singleton of the Semaphore with a value of 1. 
        // This means that only 1 thread can be granted access at a time. 
        // Source: https://blog.cdemi.io/async-waiting-inside-c-sharp-locks/
        private static readonly SemaphoreSlim _semaphoreSlim = new SemaphoreSlim(1, 1);


        /**********************************/
        /***** Private misc. routines *****/
        /**********************************/


        #region ErrorTest

        /// <summary>
        /// Test routine for the error handling.
        /// </summary>
        /// <exception cref="DivideByZeroException"></exception>
        /// <exception cref="Exception">Test error</exception>
        private static void ErrorTest()
        {
            try
            {
                throw new DivideByZeroException();
            }
            catch (Exception ex)
            {
                throw new Exception("Test error", ex);
            }
        }

        #endregion


        /// <summary>
        /// Blanks the play status bitmaps.
        /// </summary>
        /// <param name="exceptionIndex">Index of the exception song that should not be blanked.</param>
#pragma warning disable CS1998 // Async method lacks 'await' operators and will run synchronously
        private async Task BlankPlayStatusBitmapsAsync(int exceptionIndex = -1)
#pragma warning restore CS1998 // Async method lacks 'await' operators and will run synchronously
        {
            var rows = MainGridView.Rows;

            _emptyPlayPauseImage.MakeTransparent();

            // Clear all other bitmaps than the one in exceptionIndex row
            foreach (DataGridViewRow r in rows)
            {
                if (r.Index == exceptionIndex)
                    continue;

                var c = r.Cells[(int)GridColumnEnum.PlayImage] as DataGridViewImageCell;

                if (c.Value != _emptyPlayPauseImage)
                    c.Value = _emptyPlayPauseImage;
            }
        }


        /// <summary>
        /// Clears the lyrics of a row.
        /// </summary>
        /// <param name="rowIdx">Index of the row.</param>
        private void ClearLyrics(int rowIdx)
        {
            var dgv = MainGridView;

            if ((rowIdx < 0) || (rowIdx > dgv.RowCount - 1)) return;

            var row = dgv.Rows[rowIdx];
            var lyrics = row.Cells[(int)GridColumnEnum.Lyrics].Value?.ToString() ?? string.Empty;

            row.Selected = true;

            if (!lyrics.IsNullOrEmptyTrimmed())
            {
                row.Cells[(int)GridColumnEnum.Lyrics].Value = string.Empty;
                row.Cells[(int)GridColumnEnum.Status].Value = LyricsResultEnum.ManuallyEdited.ResultText();

                IsDataChanged = true;
            }
        }


        /// <summary>
        /// Enables or disables the tool strip items named in the toolStripItems.
        /// </summary>
        /// <param name="isEnabled">if set to <c>true</c>, the tool strip items are enabled; else they are disabled.</param>
        /// <param name="toolStripItems">The tool strip items.</param>
        /// <remarks>
        /// <para>If empty tool strip item list, all tool strip items are enabled or disabled.</para>
        /// </remarks>
        private void EnableOrDisableToolStripItems(bool isEnabled, params ToolStripItem[] toolStripItems)
        {
            if (toolStripItems.IsNullOrEmpty())
            {
                // Set ALL the items to isEnable value
                foreach (var item in TopMenu.Items)
                {
                    if (item is ToolStripItem itm)
                        SharedComponents.Utility.EnableOrDisableToolStripItems(isEnabled, itm);
                }
                foreach (var item in BottomMenu.Items)
                {
                    if (item is ToolStripItem itm)
                        SharedComponents.Utility.EnableOrDisableToolStripItems(isEnabled, itm);
                }
            }
            else
                SharedComponents.Utility.EnableOrDisableToolStripItems(isEnabled, toolStripItems);

            // File > Save is only enabled with unsaved changes; the IsDataChanged getter no longer resets it as a side effect
            if (isEnabled)
            {
                FileSaveMenuItem.Enabled = _isGridDataChanged;
                TopSaveButton.Enabled = _isGridDataChanged;
            }
        }


        /// <summary>
        /// Show and log a fatal error report.
        /// </summary>
        /// <param name="methodName">Name of the method.</param>
        /// <param name="exception">The exception.</param>
        /// <param name="message">The message.</param>
        /// <remarks>
        /// Fatal error reporting, normally called from an event routine.
        /// </remarks>
        private async Task ErrorReportAsync(string methodName, Exception exception, string message = null)
        {
            // An error in something that was still running when LyricsFinder was closed
            if (_isOnHandleDestroyedDone) return;

            // Stop the timers
            McStatusTimer.Stop();
            UpdateCheckTimer.Stop();

            message = message?.Trim() ?? string.Empty;
            message += " ";

            await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error {message}in {methodName} event.", exception, _progressPercentage);

            // Start the timers
            McStatusTimer.Start();
            UpdateCheckTimer.Start();
        }


        /// <summary>
        /// Fills the data grid.
        /// </summary>
        /// <returns></returns>
        /// <exception cref="Exception">Current playlist is not initializes yet.</exception>
        private async Task FillDataGridAsync()
        {
            if ((_currentLyricsFinderPlaylist == null) || ((_currentLyricsFinderPlaylist.Items?.Count ?? -1) < 0))
                throw new Exception("Current playlist is not initialized yet.");

            McStatusTimer.Stop();

            // ErrorTest();

            var idx = 0;
            var dgv = MainGridView;

            // Clean up the previous list
            dgv.Rows.Clear();
            IsDataChanged = false;

            foreach (var item in _currentLyricsFinderPlaylist.Items)
            {
                var initStatus = LyricsResultEnum.NotProcessedYet.ResultText();
                var row = new DataGridViewRow();
                var value = item.Value;
                var coverImage = GetCoverImage(value);

                _emptyPlayPauseImage.MakeTransparent();

                // Create the row and make it's height equal to the width of the bitmap img
                row.CreateCells(dgv, _emptyPlayPauseImage, idx, ++idx, value.Key, coverImage,
                    WebUtility.HtmlDecode(value.Artist), WebUtility.HtmlDecode(value.Album),
                    WebUtility.HtmlDecode(value.Name), value.Lyrics, initStatus);
                row.Height = dgv.Columns[(int)GridColumnEnum.Cover].Width;

                dgv.Rows.Add(row);
            }

            await SetPlayingImagesAndMenusAsync();

            // Scroll if necessary
            if ((_playingIndex >= 0) && (dgv.Rows.Count >= _playingIndex + 1))
            {
                var playingRow = dgv.Rows[_playingIndex];

                _playingKey = (int)playingRow.Cells[(int)GridColumnEnum.Key].Value;
                dgv.ClearSelection();
                dgv.FirstDisplayedScrollingRowIndex = (_playingIndex > 2) ? _playingIndex - 3 : 0;
                playingRow.Selected = true;
            }

            if (ToolsPlayStartStopButton.GetStartingEventSubscribers().Length == 0)
                ToolsPlayStartStopButton.Starting += ToolsPlayStartStopButton_StartingAsync;

            if (ToolsPlayStartStopButton.GetStoppingEventSubscribers().Length == 0)
                ToolsPlayStartStopButton.Stopping += ToolsPlayStartStopButton_StoppingAsync;

            McStatusTimer.Start();

            _ = IsDataChanged; // Force display of data change, if necessary
        }


        /// <summary>
        /// Gets the item's cover image.
        /// </summary>
        /// <param name="mcMplItem">The MediaCenter MPL item.</param>
        /// <returns>The item's cover image bitmap.</returns>
        private static Bitmap GetCoverImage(McMplItem mcMplItem)
        {
            Bitmap ret = null;

            // Get the item's cover image
            if ((mcMplItem.Image == null) && !mcMplItem.ImageFile.IsNullOrEmptyTrimmed())
            {
                var fn = WebUtility.HtmlDecode(mcMplItem.Filename);
                var ifn = WebUtility.HtmlDecode(mcMplItem.ImageFile);
                var ifi = new FileInfo(ifn);

                if (!ifi.Exists)
                {
                    if (!mcMplItem.Filename.IsNullOrEmptyTrimmed())
                    {
                        var dir = Path.GetDirectoryName(fn);

                        ifn = Path.Combine(dir, ifn);
                        ifi = new FileInfo(ifn);

                        if (!ifi.Exists)
                            ifn = string.Empty;
                    }
                }

                if (ifn.IsNullOrEmptyTrimmed())
                    ret = _emptyCoverImage;
                else
                {
                    // Get the item's bitmap
                    using (var fs = new FileStream(ifn, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        var image = new Bitmap(fs);

                        _itemBitmaps.Add(image);

                        ret = image;
                    }
                }
            }
            else if (mcMplItem.Image == null)
                ret = _emptyCoverImage;
            else
                ret = mcMplItem.Image;

            return ret;
        }


        /// <summary>
        /// Initializes the key down event for the UserControl and all its child controls recursively.
        /// </summary>
        /// <param name="control">The control.</param>
        private void InitKeyDownEvent(Control control = null)
        {
            if (control == null)
                InitKeyDownEvent(this);
            else
            {
                control.KeyDown += new KeyEventHandler(LyricsFinderCore_KeyDownAsync);

                // Iterate the child controls
                if (control.HasChildren)
                {
                    foreach (Control ctl in control.Controls)
                    {
                        InitKeyDownEvent(ctl);
                    }
                }
            }
        }


        /// <summary>
        /// Copies the data files from the pre-1.4.0 data folder, once, if the Documents folder has been moved.
        /// </summary>
        /// <param name="dataFile">The full path of the data file.</param>
        /// <remarks>
        /// <para>Up to 1.4.0 the data folder was always "%USERPROFILE%\Documents\LyricsFinder", even when the user's
        /// Documents folder had been moved elsewhere. Now it follows the real Documents folder, where such a user
        /// would otherwise start with an empty data file.</para>
        /// <para>Only done if the configured path uses <see cref="SharedComponents.Utility.MyDocumentsToken"/>, i.e. a user-chosen path is
        /// left alone. Files are copied, not moved, existing files are not overwritten, and the log files are skipped,
        /// as log4net already writes new ones in the new folder. A failure is shown, and the start continues.</para>
        /// </remarks>
        private async Task CopyDataFromOldFolderAsync(string dataFile)
        {
            try
            {
                if (LyricsFinderCoreConfigurationSectionHandler.LocalAppDataFile.IndexOf(SharedComponents.Utility.MyDocumentsToken, StringComparison.OrdinalIgnoreCase) < 0)
                    return;

                var oldDirectory = Environment.ExpandEnvironmentVariables(@"%USERPROFILE%\Documents\LyricsFinder");
                var oldDataFile = Path.Combine(oldDirectory, Path.GetFileName(dataFile));
                var newDirectory = Path.GetDirectoryName(dataFile);

                // Not moved (or a junction to the new place, which makes the new data file exist), or nothing to copy
                if (File.Exists(dataFile) || !File.Exists(oldDataFile)
                    || string.Equals(Path.GetFullPath(oldDirectory).TrimEnd('\\'), Path.GetFullPath(newDirectory).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    return;

                await Logging.LogAsync(_progressPercentage, $"Copying the data files from the old data folder \"{oldDirectory}\" to \"{newDirectory}\"...");

                Directory.CreateDirectory(newDirectory);

                foreach (var oldFile in Directory.GetFiles(oldDirectory, "LyricsFinder*"))
                {
                    if (string.Equals(Path.GetExtension(oldFile), ".log", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var newFile = Path.Combine(newDirectory, Path.GetFileName(oldFile));

                    if (!File.Exists(newFile))
                        File.Copy(oldFile, newFile);
                }
            }
            catch (Exception ex)
            {
                var msg = $"Failed copying the data files from the old data folder to \"{Path.GetDirectoryName(dataFile)}\": {ex.Message}";
                await ErrorHandling.ShowAndLogErrorHandlerAsync(msg, ex, _progressPercentage);
            }
        }


        /// <summary>
        /// Tests and initializes the data folder.
        /// </summary>
        public async Task InitLocalDataAsync() // "public" due to the unit tests
        {
            var dataFile = string.Empty;
            var tmpFile = string.Empty;

            // Logging
            try
            {
                await Logging.LogAsync(_progressPercentage, "Preparing load of local data...", true);
                dataFile = Path.GetFullPath(SharedComponents.Utility.ExpandPath(LyricsFinderCoreConfigurationSectionHandler.LocalAppDataFile));
                DataDirectory = Path.GetDirectoryName(dataFile);
                tmpFile = dataFile + ".tmp";

                await CopyDataFromOldFolderAsync(dataFile);

                // Try to create the data folder if necessary
                await Logging.LogAsync(_progressPercentage, $"Testing if local data directory \"{DataDirectory}\" is present, else creating it...", true);
                if (!Directory.Exists(DataDirectory))
                    Directory.CreateDirectory(DataDirectory);

                // Test if we may write files in the data folder
                await Logging.LogAsync(_progressPercentage, $"Testing if we may write to a file in the local data directory \"{tmpFile}\"...", true);
                using (var st = File.Create(tmpFile)) { }

                await Logging.LogAsync(_progressPercentage, $"Testing if we may delete the test file in the local data directory \"{tmpFile}\"...", true);
                File.Delete(tmpFile);
            }
            catch (Exception ex)
            {
                var msg = $"Failed writing to the data folder \"{DataDirectory}\": {ex.Message}";
                await ErrorHandling.ShowAndLogErrorHandlerAsync(msg, ex, _progressPercentage);
                await StatusMessageAsync("Warning");
            }

            // Before any request, so that the MCWS calls and the update check also name LyricsFinder
            SharedComponents.Utility.DefaultUserAgent = AbstractLyricService.UserAgent;
            await Logging.LogAsync(_progressPercentage, $"User-Agent: \"{SharedComponents.Utility.DefaultUserAgent}\".", true);

            // Lyric services and the local data file
            try
            {
                await Logging.LogAsync(_progressPercentage, $"Initializing dynamic lyric services...", true);
                var services = await InitLyricServicesAsync();

                // Prepare the load
                await Logging.LogAsync(_progressPercentage, "Preparing list of known XML types...", true);
                LyricsFinderDataType.XmlKnownTypes.Add(typeof(LyricsFinderDataType));
                LyricsFinderDataType.XmlKnownTypes.Add(typeof(AbstractLyricService));
                LyricsFinderDataType.XmlKnownTypes.Add(typeof(CreditType));
                foreach (var service in services)
                {
                    LyricsFinderDataType.XmlKnownTypes.Add(service.GetType());
                }

                // Create LyricsFinderData with its list of lyrics services
                await Logging.LogAsync(_progressPercentage, "Loading local data from XML...", true);
                try
                {
                    // Load previously saved services along with the main data
                    LyricsFinderData = LyricsFinderDataType.Load(dataFile);
                    LyricsFinderData.IsSaveOk = true;

                    // Before the save at the end of this method can overwrite it
                    await LyricsFinderData.BackupAsync();

                    // 1.4.0 named its backup without a version
                    await LyricsFinderData.RenameLegacyMigrationBackupAsync();

                    if (LyricsFinderData.RemovedLyricServiceTypes.Count > 0)
                    {
                        await Logging.LogAsync(_progressPercentage, "Removed lyric services that LyricsFinder no longer includes: "
                            + string.Join(", ", LyricsFinderData.RemovedLyricServiceTypes) + ".");

                        // Keep the file as it was, as the next save leaves those services out
                        await LyricsFinderData.EnsureMigrationBackupAsync();
                    }

                    if (LyricsFinderData.UnavailableLyricServiceTypes.Count > 0)
                        await Logging.LogAsync(_progressPercentage, "Warning: These lyric services are not available, as their DLLs are missing or cannot be read: "
                            + string.Join(", ", LyricsFinderData.UnavailableLyricServiceTypes) + ". Their settings are kept in the data file.");
                }
                catch (FileNotFoundException) when (!File.Exists(dataFile))
                {
                    // Normal for a new installation
                    await Logging.LogAsync(_progressPercentage, $"The LyricsFinder data file \"{dataFile}\" does not exist yet, initializing a new set of services.");
                    LyricsFinderData = new LyricsFinderDataType(dataFile)
                    {
                        IsSaveOk = true
                    };
                }
                catch (Exception ex)
                {
                    await ErrorHandling.ErrorLogAsync("Failed to load the lyric services, ask if we should initialize a new set of services.", ex);
                    LyricsFinderData = new LyricsFinderDataType(dataFile);

                    var result = MessageBox.Show(this, $"LyricsFinder data file " + Constants.NewLine
                        + $"\"{dataFile}\"" + Constants.NewLine
                        + "was found but could not be loaded, error: " + Constants.NewLine
                        + $"\"{ex.Message}\"" + Constants.NewLine
                        + "Will you initialize and save a new set of services?",
                        "LyricsFinder data file could not be loaded", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);

                    if (result == DialogResult.Yes)
                    {
                        // Keep the unreadable file, so it can still be rescued by hand
                        var unreadablePath = await LyricsFinderData.SetAsideUnreadableFileAsync();

                        if (unreadablePath == null)
                        {
                            LyricsFinderData.IsSaveOk = false;

                            await ErrorHandling.ShowErrorHandlerAsync(this, $"The unreadable data file \"{dataFile}\" could not be renamed, "
                                + "so no new data file is saved over it. See the log for details.");
                        }
                        else
                        {
                            await Logging.LogAsync(_progressPercentage, $"The unreadable data file was renamed to \"{unreadablePath}\".");

                            LyricsFinderData.IsSaveOk = true;
                            await LyricsFinderData.SaveAsync();
                        }
                    }
                    else
                        LyricsFinderData.IsSaveOk = false;
                }

                // Add any lyric services that were not loaded before. Those that are active from the start come first,
                // so that a new installation uses them first.
                await Logging.LogAsync(_progressPercentage, "Adding additional lyric services...", true);
                foreach (var service in services.OrderByDescending(s => s.IsActive))
                {
                    if (!LyricsFinderData.LyricServices.Any(t => t.GetType() == service.GetType()))
                        LyricsFinderData.LyricServices.Add(service);
                }

                await Logging.LogAsync(_progressPercentage, "Refreshing lyric services from data file or from their old configurations...", true);
                foreach (var service in LyricsFinderData.LyricServices)
                {
                    service.LyricsFinderData = LyricsFinderData;
                    await service.RefreshServiceSettingsAsync();
                }

                await LyricsFinderData.SaveAsync();

                if (services.Count == 0)
                {
                    var msg = "No lyric services were found, so LyricsFinder cannot search for lyrics." + Constants.DoubleNewLine
                        + $"Their DLL files are missing in the program folder \"{Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)}\". "
                        + "Please install LyricsFinder again. Saved settings, e.g. API keys, are kept.";

                    await Logging.LogAsync(_progressPercentage, "Warning: " + msg);
                    MessageBox.Show(this, msg, "No lyric services", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                var msg = $"Failed initializing the lyric services.";
                await ErrorHandling.ShowAndLogErrorHandlerAsync(msg, ex, _progressPercentage);
                await StatusMessageAsync("Warning");
            }
        }


        /// <summary>
        /// Initializes the logging.
        /// </summary>
        /// <param name="initMessages">The initialize messages.</param>
        private async Task InitLoggingAsync(string[] initMessages = null)
        {
            var assy = Assembly.GetExecutingAssembly();
            var appDir = Path.GetDirectoryName(assy.Location);
            var xmlConfigFilePath = (_isStandAlone) ? Path.Combine(appDir, "Log4net.Standalone.xml") : Path.Combine(appDir, "Log4net.Plugin.xml");
            var loggerName = (_isStandAlone) ? "LyricsFinder.Standalone" : "LyricsFinder.Plugin";
            var fi = new FileInfo(xmlConfigFilePath);

            Logging.Init(loggerName, fi);

            if (!fi.Exists)
                throw new FileNotFoundException($"LyricsFinder configuration file is not found: \"{fi.FullName}\".");

            if (LogManager.GetRepository().Configured)
            {
                if (initMessages != null)
                {
                    foreach (var msg in initMessages)
                    {
                        await StatusLogAsync(msg);
                    }
                }
            }
            else
            {
                // log4net is not configured
                var msg = "Configuration is not found for log4net in LyricsFinder for JRiver Media Center";
                var sb = new StringBuilder(msg);

                sb.AppendLine();
                sb.AppendLine();

                foreach (LogLog logMsg in LogManager.GetRepository().ConfigurationMessages.Cast<LogLog>())
                {
                    // Collect configuration message
                    sb.AppendLine(logMsg.Message);
                }

                await ErrorHandling.ShowErrorHandlerAsync(sb.ToString(), _progressPercentage);
            }
        }


        /// <summary>
        /// Initializes the lyric services.
        /// </summary>
        /// <remarks>
        /// The lyric services are not referenced directly.
        /// Instead, they are loaded dynamically, thus making it easy to add or remove them from the application.
        /// </remarks>
        private static async Task<List<AbstractLyricService>> InitLyricServicesAsync()
        {
            // Load the lyric service assemblies
            var dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

            await Logging.LogAsync(_progressPercentage, $"Finding lyric service client assemblies in \"{dir}\"...", true);

            var files = Directory.GetFiles(dir, "*.dll", SearchOption.TopDirectoryOnly);
            var ret = new List<AbstractLyricService>();

            // Load each assembly in the LyricServices folder
            await Logging.LogAsync(_progressPercentage, $"Loading dynamic lyric service client assemblies from \"{dir}\"...", true);
            foreach (var file in files)
            {
                await Logging.LogAsync(_progressPercentage, $"Looking at \"{file}\"...", true);

                var assy = Assembly.LoadFrom(file);

                // Get a list of the descendant lyrics service types
                await Logging.LogAsync(_progressPercentage, $"Trying to find service types in \"{file}\"...", true);

                IEnumerable<Type> assyLyricsServiceTypes = null;

                try
                {
                    assyLyricsServiceTypes = assy
                       .GetTypes()
                       .Where(t => t.IsSubclassOf(typeof(AbstractLyricService)));
                }
                catch (ReflectionTypeLoadException ex)
                {
                    // E.g. a lyric service built for another version of LyricsFinder. The loader exceptions tell the cause.
                    var reasons = ex.LoaderExceptions.Where(e => e != null).Select(e => e.Message).Distinct();

                    await Logging.LogAsync(_progressPercentage, $"Warning: \"{file}\" is skipped, as its types cannot be read. "
                        + $"If it contains a lyric service, that service is not available. Reason: {string.Join(" ", reasons)}");
                    continue;
                }
                catch (Exception ex)
                {
                    throw new Exception($"Error getting types from \"{file}\".", ex);
                }

                // Create service instance(s)
                await Logging.LogAsync(_progressPercentage,
                    ((assyLyricsServiceTypes != null) && (assyLyricsServiceTypes.Any()))
                    ? $"Creating service instance(s) from \"{file}\"..."
                    : $"No lyric services in \"{file}\"."
                    , true);

                foreach (var assyServiceType in assyLyricsServiceTypes)
                {
                    if (!ret.Any(t => t.GetType() == assyServiceType))
                    {
                        if (!(Activator.CreateInstance(assyServiceType) is AbstractLyricService newService))
                            throw new Exception($"Could not create instance of type \"{assyServiceType}\" or it was not an AbstractLyricService descendant type.");

                        if (!newService.IsImplemented)
                            newService.IsActive = false;

                        ret.Add(newService);
                    }
                }
            }

            return ret;
        }


        /// <summary>
        /// Loads the form settings.
        /// </summary>
        private void LoadFormSettings()
        {
            var ci = CultureInfo.CurrentCulture;
            string seq;

            //Properties.Settings.Default.Reload();
            _lastUpdateCheck = LyricsFinderData.MainData.LastUpdateCheck;

            // The sizes set in the designer are at 100 %, the saved widths too
            ScaleForDpi();

            // Restore the columns' widths
            seq = LyricsFinderData.MainData.MainGridColumnWidths;
            GridColumnWidths.Restore(MainGridView, seq, DeviceDpi);

            // The ColumnWidthChanged event may have stored the widths when only some of them were restored
            LyricsFinderData.MainData.MainGridColumnWidths = seq;

            // Restore the columns' display indices
            seq = LyricsFinderData.MainData.MainGridColumnDisplaySequence;

            if (!seq.IsNullOrEmptyTrimmed())
            {
                var colDisplayIndices = seq.Split(',');

                for (int i = 0; i < colDisplayIndices.Length; i++)
                {
                    if (int.TryParse(colDisplayIndices[i], NumberStyles.None, ci, out var displayIndex))
                        MainGridView.Columns[i].DisplayIndex = displayIndex;
                }
            }
        }


        /// <summary>
        /// Loads the playlist.
        /// </summary>
        /// <param name="menuItemName">Name of the menu item.</param>
        /// <returns>Playlist type <see cref="McMplResponse"/> object</returns>
        private async Task<McMplResponse> LoadPlaylistAsync(string menuItemName = null)
        {
            var id = 0;
            var name = string.Empty;

            if (menuItemName.IsNullOrEmptyTrimmed())
            {
                // If reload, get the ID and name of the current playlist
                id = _currentLyricsFinderPlaylist?.Id ?? 0;
                name = _currentLyricsFinderPlaylist?.Name ?? "Playing Now";
            }
            else
            {
                // If called from a select playlist menu, get the ID and name of the playlist
                var idx = menuItemName.LastIndexOf(_menuNameDelim, StringComparison.InvariantCultureIgnoreCase);
                var idString = menuItemName.Substring(idx + 1);
                var tmp = menuItemName.Substring(0, idx);

                id = int.Parse(idString, NumberStyles.None, CultureInfo.InvariantCulture);
                idx = tmp.LastIndexOf(_menuNameDelim, StringComparison.InvariantCultureIgnoreCase);
                name = tmp.Substring(idx + 1);
            }

            return await LoadPlaylistAsync(id, name);
        }


        /// <summary>
        /// Loads the playlist with the given ID, or "Playing Now" if the ID is 0.
        /// </summary>
        /// <param name="id">The playlist ID, 0 for "Playing Now".</param>
        /// <param name="name">The name of the playlist.</param>
        /// <returns>Playlist type <see cref="McMplResponse"/> object</returns>
        private async Task<McMplResponse> LoadPlaylistAsync(int id, string name)
        {
            McMplResponse ret;

            await StatusMessageAsync($"Collecting the \"{name}\" playlist...", true, true);

            try
            {
                McStatusTimer.Stop();

                // Get the playlist
                if (id > 0)
                    ret = await McService.GetPlaylistFilesAsync(id, name);
                else
                    ret = await McService.GetPlayNowListAsync();

                await StatusMessageAsync($"Connected to MediaCenter, the current playlist \"{ret.Name}\" has {ret.Items.Count} items.", true, true);

                // Reload the list of playlist IDs
                ReadyTimer.Start();
            }
            finally
            {
                McStatusTimer.Start();
            }

            return ret;
        }


        /// <summary>
        /// Loads the playlist that was shown last, as saved in the data file, at the start.
        /// </summary>
        /// <returns>A tuple of the playlist, and a status message if "Playing Now" was loaded instead; else <c>null</c>.</returns>
        /// <remarks>
        /// The playlist is found by its ID, so a renamed playlist is still found, and gets its new name. If it no longer
        /// exists, or Media Center cannot give its items, "Playing Now" is loaded instead, and saved as the last playlist.
        /// No answer from Media Center at all is thrown as usual, and the saved playlist is kept for the next try.
        /// </remarks>
        private async Task<(McMplResponse Playlist, string FallbackMessage)> LoadLastPlaylistAsync()
        {
            var data = LyricsFinderData.MainData;
            var id = data.LastPlaylistId;
            var savedName = data.LastPlaylistName.IsNullOrEmptyTrimmed() ? $"ID {id}" : data.LastPlaylistName;
            var list = await McService.GetPlayListsAsync();
            var idText = id.ToString(CultureInfo.InvariantCulture);
            var playlist = (list.IsOk) ? list.PlayLists.Values.FirstOrDefault(p => p.Id == idText) : null;

            if (playlist != null)
            {
                try
                {
                    var ret = await LoadPlaylistAsync(id, playlist.Name);

                    if (!string.Equals(playlist.Name, data.LastPlaylistName, StringComparison.Ordinal))
                        await RememberPlaylistAsync(id, playlist.Name);

                    return (ret, null);
                }
                catch (Exception ex)
                {
                    await ErrorHandling.ErrorLogAsync($"Error loading the last playlist \"{savedName}\".", ex);
                }
            }

            await RememberPlaylistAsync(0, null);

            return (await LoadPlaylistAsync(0, "Playing Now"),
                $"The last playlist \"{savedName}\" was not found; \"Playing Now\" is shown instead.");
        }


        /// <summary>
        /// Saves the playlist that is shown, so the next start shows it again.
        /// </summary>
        /// <param name="id">The playlist ID, 0 for "Playing Now".</param>
        /// <param name="name">The name of the playlist; <c>null</c> for "Playing Now".</param>
        /// <remarks>
        /// Standalone and plug-in share the data file, so they also share the last playlist. Nothing is written if
        /// the playlist is the one saved already.
        /// </remarks>
        private async Task RememberPlaylistAsync(int id, string name)
        {
            var data = LyricsFinderData.MainData;

            if (id <= 0)
            {
                id = 0;
                name = null;
            }

            if ((data.LastPlaylistId == id) && string.Equals(data.LastPlaylistName, name, StringComparison.Ordinal))
                return;

            data.LastPlaylistId = id;
            data.LastPlaylistName = name;

            await LyricsFinderData.SaveAsync();
        }


        /// <summary>
        /// Gets the real name of a playlist from the playlist menus, as a name parsed from a menu item name is cut at an
        /// underscore.
        /// </summary>
        /// <param name="id">The playlist ID.</param>
        /// <param name="fallbackName">The name to use if the playlist is not in the list.</param>
        private string GetPlaylistName(int id, string fallbackName)
        {
            var idText = id.ToString(CultureInfo.InvariantCulture);
            var playlist = CurrentSortedMcPlaylists.Values.FirstOrDefault(p => p.Id == idText);

            return playlist?.Name ?? fallbackName;
        }


        /// <summary>
        /// Loads a play list menu item recursively.
        /// </summary>
        /// <param name="parentMenuItem">The parent menu item.</param>
        /// <param name="nodes">The path nodes.</param>
        /// <param name="itemId">The item identifier.</param>
        private void LoadPlaylistMenu(ToolStripMenuItem parentMenuItem, List<string> nodes, string itemId)
        {
            var firstNode = nodes.FirstOrDefault();
            var remainingNodes = nodes.Skip(1).ToList();

            if (firstNode.IsNullOrEmptyTrimmed())
                return;
            else if (remainingNodes.Count < 1)
            {
                // Leaf node
                var menuItem = new ToolStripMenuItem
                {
                    Name = string.Join(_menuNameDelim, parentMenuItem.Name, firstNode, itemId),
                    Text = firstNode
                };

                menuItem.Click += MenuItem_ClickAsync;
                parentMenuItem.DropDownItems.Add(menuItem);
            }
            else
            {
                // Branch node
                var menuName = string.Join(_menuNameDelim, parentMenuItem.Name, firstNode);
                var menuItems = parentMenuItem.DropDownItems.Find(menuName, false);

                // Existing sub-menu found?
                if (menuItems.Length > 0)
                    LoadPlaylistMenu(menuItems.First() as ToolStripMenuItem, remainingNodes, itemId);
                else
                {
                    // Create new sub-menu
                    var menuItem = new ToolStripMenuItem
                    {
                        Name = menuName,
                        Text = firstNode
                    };

                    parentMenuItem.DropDownItems.Add(menuItem);
                    LoadPlaylistMenu(menuItem, remainingNodes, itemId);
                }
            }
        }


        /// <summary>
        /// Loads all the play lists from the Media Center.
        /// </summary>
        private async Task LoadPlaylistMenusAsync()
        {
            var list = await McService.GetPlayListsAsync();

            if (!list.IsOk)
                throw new Exception("Unknown error finding Media Center playlists.");

            if (list.PlayLists.Count == 0)
                throw new Exception("Empty list of playlists returned from Media Center.");

            if (_currentUnsortedMcPlaylistsResponse?.Equals(list) ?? false)
                return; // No changes since last fetch
            else
                _currentUnsortedMcPlaylistsResponse = list;

            // Sort the playlists by path
            CurrentSortedMcPlaylists.Clear();

            foreach (var item in list.PlayLists)
            {
                var playlist = item.Value;

                CurrentSortedMcPlaylists.Add(playlist.SortKey, playlist);
            }

            // Populate the dropdown menus
            FileSelectPlaylistMenuItem.DropDownItems.Clear();

            // Create the "Playing Now" menu item
            var menuItem = new ToolStripMenuItem
            {
                Name = string.Join(_menuNameDelim, nameof(FileSelectPlaylistMenuItem), "Playing Now", 0),
                Text = "Playing Now"
            };

            menuItem.Click += MenuItem_ClickAsync;
            FileSelectPlaylistMenuItem.DropDownItems.Add(menuItem);

            for (int i = 0; i < CurrentSortedMcPlaylists.Count; i++)
            {
                var currItem = CurrentSortedMcPlaylists.ElementAt(i);
                var currId = currItem.Value.Id;
                var currPath = currItem.Value.Path;
                var currNodes = currPath.Split('\\', '/').ToList();

                LoadPlaylistMenu(FileSelectPlaylistMenuItem, currNodes, currId);
            }
        }


        /// <summary>
        /// Stops playing any item.
        /// </summary>
        private async Task PlayStopAsync()
        {
            await McService.PlayStopAsync();

            await SetPlayingImagesAndMenusAsync();
        }


        /// <summary>
        /// Scales the sizes that Windows Forms does not scale itself to the DPI of the display LyricsFinder is on: the
        /// grid's column widths and row heights, and the data-changed text box on the menu bar. "Current playlist items"
        /// is a label, which sizes itself to its text.
        /// </summary>
        /// <remarks>Called once with the sizes at 100 % from the designer, then whenever LyricsFinder is moved to a display
        /// with another scale.</remarks>
        private void ScaleForDpi()
        {
            var dpi = DeviceDpi;

            MainGridView.ScaleColumnsForDpi(_gridDpi, dpi);
            _gridDpi = dpi;

            DataChangedTextBox.Width = LogicalToDeviceUnits(130);
            DataChangedTextBox.Height = LogicalToDeviceUnits(16);
            ApplyDataChangedFont();

            // "Current playlist items" in line with the text of File: a menu item has an inner padding and centres its text in
            // the room left over, a label has neither (Bent, 2026-12-27)
            var labelMargin = TopSubMenuTextBox.Margin;
            var fileWidth = FileMenuItem.GetPreferredSize(Size.Empty).Width;
            var fileTextWidth = TextRenderer.MeasureText(FileMenuItem.Text.Replace("&", string.Empty), FileMenuItem.Font).Width;
            var fileTextLeft = FileMenuItem.Padding.Left + Math.Max(0, (fileWidth - FileMenuItem.Padding.Horizontal - fileTextWidth) / 2);

            TopSubMenuTextBox.Margin = new Padding(fileTextLeft, labelMargin.Top, labelMargin.Right, labelMargin.Bottom);

            ApplyOverwriteCheckBoxFonts();

            // Once more after the layout, in case Windows Forms scales the hosted controls' own fonts after this
            if (IsHandleCreated)
            {
                BeginInvoke(new Action(ApplyDataChangedFont));
                BeginInvoke(new Action(ApplyOverwriteCheckBoxFonts));
            }
        }


        /// <summary>
        /// Opens the release notes installed with LyricsFinder in the default browser.
        /// </summary>
        private void ShowReleaseNotes()
        {
            var folder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            var path = Path.Combine(folder ?? string.Empty, "ReleaseNotes.html");

            if (File.Exists(path))
                System.Diagnostics.Process.Start(path);
            else
                MessageBox.Show(this, $"The release notes were not found:{Constants.NewLine}{path}", "Release notes",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
        }


        /// <summary>
        /// In the plug-in, moves the keyboard focus to the grid once Media Center has finished showing our window, so keys
        /// reach LyricsFinder without a click first. Only when Media Center is the active window, so another program never
        /// loses the focus, and only when the focus is not already inside LyricsFinder, so e.g. a text box keeps it.
        /// </summary>
        private void FocusGridInPlugin()
        {
            if (_isStandAlone || _isDesignTime || !IsHandleCreated || !Visible) return;

            BeginInvoke(new Action(() =>
            {
                if (IsDisposed || !Visible || !MainGridView.CanFocus || ContainsFocus) return;

                var root = NativeMethods.GetAncestor(Handle, NativeMethods.GaRoot);
                if (root == IntPtr.Zero || root != NativeMethods.GetForegroundWindow()) return;

                MainGridView.Focus();
            }));
        }


        /// <summary>
        /// The Win32 calls of <see cref="FocusGridInPlugin"/>.
        /// </summary>
        private static class NativeMethods
        {
            internal const uint GaRoot = 2;

            [System.Runtime.InteropServices.DllImport("user32.dll")]
            internal static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

            [System.Runtime.InteropServices.DllImport("user32.dll")]
            internal static extern IntPtr GetForegroundWindow();
        }


        /// <summary>
        /// In the plug-in, removes every Alt key of the main window: the shortcut keys of the menus and of the grid's
        /// context menu, and the access keys of the menu titles File, Tools and Help (Bent, 2026-12-27).
        /// </summary>
        /// <remarks>
        /// Media Center takes the Alt keys itself, e.g. Alt+E opens its Edit menu even when the plug-in has the focus,
        /// and a new Media Center version may take more. The letters inside an open menu are kept: they need no Alt.
        /// Keys without Alt, as Ctrl+S, Space and the arrow keys, are kept. The lyrics and search windows are windows
        /// of their own, where Media Center does not get the keys, and keep theirs.
        /// </remarks>
        private void RemoveAltKeysInPlugin()
        {
            foreach (var title in new[] { FileMenuItem, ToolsMenuItem, HelpMenuItem })
                title.Text = title.Text.Replace("&", string.Empty);

            RemoveAltShortcutKeys(TopMenu.Items);
            RemoveAltShortcutKeys(MainContextMenu.Items);

            const string overwriteToolTip = "Overwrite existing lyrics";
            TopOverwriteCheckBox.ToolTipText = overwriteToolTip;
            BottomOverwriteCheckBox.ToolTipText = overwriteToolTip;
        }


        /// <summary>
        /// Removes the Alt shortcut keys, and their display text, of the menu items and their sub-items.
        /// </summary>
        /// <param name="items">The menu items.</param>
        private static void RemoveAltShortcutKeys(ToolStripItemCollection items)
        {
            foreach (var item in items)
            {
                if (!(item is ToolStripMenuItem menuItem)) continue;

                if ((menuItem.ShortcutKeys & Keys.Alt) == Keys.Alt)
                    menuItem.ShortcutKeys = Keys.None;

                if (menuItem.ShortcutKeyDisplayString?.Contains("Alt+") == true)
                    menuItem.ShortcutKeyDisplayString = null;

                RemoveAltShortcutKeys(menuItem.DropDownItems);
            }
        }


        /// <summary>
        /// Puts the menu bar back in the top row, above "Current playlist items".
        /// </summary>
        /// <remarks>
        /// net48 workaround: a control hosted on the menu bar, the "Overwrite" check box, makes the tool-strip panel put
        /// the menu bar in the second row when the item is added inside InitializeComponent, whatever the designer's order
        /// and locations; added after it, it does not (tested with plain WinForms, 2026-12-27). Joining both rows again,
        /// each to row 0, puts the last one joined on top.
        /// </remarks>
        private void PutMenuBarOnTop()
        {
            var panel = MainContainer.TopToolStripPanel;

            panel.SuspendLayout();
            panel.Controls.Remove(TopMenu);
            panel.Controls.Remove(TopSubMenu);
            panel.Join(TopSubMenu, 0);
            panel.Join(TopMenu, 0);
            panel.ResumeLayout();
        }


        /// <summary>
        /// Gives the two "Overwrite" check boxes the font of their menu bars.
        /// </summary>
        /// <remarks>
        /// net48 DPI workaround: a hosted control may scale its own font wrongly after a change of scale, as the
        /// data-changed text box did (see <see cref="ApplyDataChangedFont"/>). The bar's font is shared, not copied, so
        /// there is nothing to dispose.
        /// </remarks>
        private void ApplyOverwriteCheckBoxFonts()
        {
            if (IsDisposed) return;

            if (!TopOverwriteCheckBox.IsDisposed)
                TopOverwriteCheckBox.Font = TopMenu.Font;

            if (!BottomOverwriteCheckBox.IsDisposed)
                BottomOverwriteCheckBox.Font = BottomMenu.Font;

            // The check box is now as wide as its final text, so the play control after the menu bar's buttons is placed again
            PositionAndResizeMcPlayControl();
        }


        /// <summary>
        /// Gives the data-changed text box the font of the bottom menu bar in bold.
        /// </summary>
        /// <remarks>
        /// net48 DPI workaround: a <see cref="ToolStripTextBox"/> is both a tool-strip item and a control, and Windows Forms
        /// scaled its own font wrongly, too large or too small after a change of scale (3i2u6, 2026-12-26). The bar's font is
        /// scaled right, as the items next to it show.
        /// </remarks>
        private void ApplyDataChangedFont()
        {
            if (IsDisposed || DataChangedTextBox.IsDisposed) return;

            var font = new Font(BottomMenu.Font, FontStyle.Bold);

            // Control.Font ignores a font equal by value to its own and keeps the old object, so an old font may only be
            // disposed when the text box no longer uses it
            if (font.Equals(DataChangedTextBox.Font))
            {
                font.Dispose();
                return;
            }

            var old = _dataChangedFont;

            _dataChangedFont = font;
            DataChangedTextBox.Font = font;

            if ((old != null) && !ReferenceEquals(DataChangedTextBox.Font, old))
                old.Dispose();
        }


        /// <inheritdoc />
        /// <remarks>Scales what Windows Forms leaves out, and places the play control again.</remarks>
        // net48 DPI workaround: scales what Windows Forms leaves out in the user control
        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            var oldDpi = _gridDpi;

            base.OnDpiChangedAfterParent(e);

            if (_isDesignTime) return;

            ScaleForDpi();
            SharedComponents.Utility.ScaleToolStripItemFontsForDpi(this, oldDpi, DeviceDpi);
            ApplyButtonIcons();
            PositionAndResizeMcPlayControl();

            // Once more after the menu bar has been laid out with its new fonts
            if (IsHandleCreated)
                BeginInvoke(new Action(PositionAndResizeMcPlayControl));
        }


        /// <summary>
        /// Gives the start/stop buttons of the main window and its Tools menu their icons, drawn for the display's scale.
        /// </summary>
        private void ApplyButtonIcons()
        {
            var dpi = DeviceDpi;

            ButtonIcons.Apply(SearchAllStartStopButton, ButtonIcons.Kind.SearchAllStart, ButtonIcons.Kind.SearchAllStop, dpi);
            ButtonIcons.Apply(ToolsSearchAllStartStopButton, ButtonIcons.Kind.SearchAllStart, ButtonIcons.Kind.SearchAllStop, dpi);
            ButtonIcons.Apply(TopSearchAllStartStopButton, ButtonIcons.Kind.SearchAllStart, ButtonIcons.Kind.SearchAllStop, dpi);
            ButtonIcons.ApplyImage(TopSaveButton, ButtonIcons.Kind.Save, dpi);

            // The same width for "Start search all" and "Stop search all", so the play control after it stays put
            SearchAllStartStopButton.FixWidthToWidestText();
            TopSearchAllStartStopButton.FixWidthToWidestText();
            ButtonIcons.Apply(ToolsPlayStartStopButton, ButtonIcons.Kind.Play, ButtonIcons.Kind.Stop, dpi); // This one stops

            // The play items of the grid's context menu; SetPlayingImagesAndMenusAsync picks the image with the text
            var size = 16 * dpi / SharedComponents.Utility.LogicalDpi;
            var oldImages = (_contextPlayImage, _contextPauseImage, _contextStopImage);

            _contextPlayImage = ButtonIcons.Create(ButtonIcons.Kind.Play, size);
            _contextPauseImage = ButtonIcons.Create(ButtonIcons.Kind.Pause, size);
            _contextStopImage = ButtonIcons.Create(ButtonIcons.Kind.Stop, size);

            ContextPlayPauseMenuItem.ImageScaling = ToolStripItemImageScaling.None;
            ContextPlayStopMenuItem.ImageScaling = ToolStripItemImageScaling.None;
            ContextPlayPauseMenuItem.Image = (ContextPlayPauseMenuItem.Text == "Pause") ? _contextPauseImage : _contextPlayImage;
            ContextPlayStopMenuItem.Image = _contextStopImage;

            oldImages.Item1?.Dispose();
            oldImages.Item2?.Dispose();
            oldImages.Item3?.Dispose();
        }


        /// <summary>
        /// Disposes the images of the play items of the grid's context menu.
        /// </summary>
        private void DisposeContextPlayImages()
        {
            _contextPlayImage?.Dispose();
            _contextPauseImage?.Dispose();
            _contextStopImage?.Dispose();
            _contextPlayImage = null;
            _contextPauseImage = null;
            _contextStopImage = null;
        }


        /// <summary>
        /// Resizes the Media Center play control.
        /// </summary>
        internal void PositionAndResizeMcPlayControl()
        {
            if (McPlayControl == null) return;

            var margin = LogicalToDeviceUnits(20); // Between "Current playlist items" and the play button (Bent, 2026-12-22)

            var refCtl = MainContainer.TopToolStripPanel;
            // var refScreenLocation = refCtl.PointToScreen(refCtl.Location);
            var labelRight = TopSubMenuTextBox.Margin.Left + TopSubMenuTextBox.Width + TopSubMenuTextBox.Margin.Right;

            // The play control covers both rows of the panel, so it starts after whichever row is longer: the label's or the
            // menu bar's, which ends with the Save, Overwrite and search-all buttons. The menu bar's length is the sum of the
            // items' sizes, not the place of its last item, which is out of date until the bar has been laid out again
            var menuRight = TopMenu.Left + TopMenu.Padding.Left;

            foreach (ToolStripItem item in TopMenu.Items)
            {
                if (!item.Available || (item.Alignment != ToolStripItemAlignment.Left)) continue;

                var itemWidth = item.AutoSize ? item.GetPreferredSize(Size.Empty).Width : item.Width;

                menuRight += item.Margin.Horizontal + itemWidth;
            }

            var leftOffset = Math.Max(labelRight, menuRight) + margin;
            //var left = refScreenLocation.X + leftOffset;
            //var top = refScreenLocation.Y;
            var left = refCtl.Left + leftOffset;
            var top = refCtl.Top;
            var width = refCtl.Width - leftOffset;
            var height = refCtl.Height;

            // MessageBox.Show($"left={left} top={top} width={width} height={height}", "Test");

            var oldBounds = McPlayControl.Bounds;
            var newBounds = new Rectangle(left, top, width, height);

            if (newBounds == oldBounds) return;

            McPlayControl.Bounds = newBounds;

            // The play control's background is transparent and it is not part of the bars below it, so Windows does not
            // repaint the place it left; the bars kept the old image of the play button
            Invalidate(oldBounds, true);
            McPlayControl.Invalidate(true);
        }


        /// <summary>
        /// Resets the items status.
        /// </summary>
        private void PrepareItemStatesBeforeSearch()
        {
            var rows = MainGridView.Rows;

            // Set the items' status
            for (int i = 0; i < rows.Count; i++)
            {
                var statusCell = rows[i].Cells[(int)GridColumnEnum.Status];
                var status = statusCell.Value.ToString().ToLyricResultEnum();

                if ((status & (LyricsResultEnum.NotFound | LyricsResultEnum.Error | LyricsResultEnum.Canceled | LyricsResultEnum.SkippedOldLyrics)) != 0) // If status is one of those enum values
                {
                    if (BottomOverwriteCheckBox.Checked || (status != LyricsResultEnum.SkippedOldLyrics))
                        statusCell.Value = LyricsResultEnum.NotProcessedYet.ResultText();
                }
            }
        }


        /// <summary>
        /// Saves the <c>LyricsFinderData</c> and the playlist items to the Media Center.
        /// </summary>
        private async Task SaveAllAsync()
        {
            if (!IsDataChanged) return;

            await StatusMessageAsync("Saving changed data...");

            var i = 0;
            var key = 0;

            try
            {
                // Iterate the displayed rows and save each row, if it is found or manually edited
                for (i = 0; i < MainGridView.Rows.Count; i++)
                {
                    var row = MainGridView.Rows[i];
                    var keyTxt = row.Cells[(int)GridColumnEnum.Key].Value?.ToString();
                    var lyrics = row.Cells[(int)GridColumnEnum.Lyrics].Value?.ToString();
                    var statusTxt = row.Cells[(int)GridColumnEnum.Status].Value?.ToString();

                    if (!int.TryParse(keyTxt, out key) || statusTxt.IsNullOrEmptyTrimmed())
                        throw new Exception($"Error parsing row {i} cell(s): keyTxt=\"{keyTxt}\", lyrics=\"{lyrics}\", status=\"{statusTxt}\".");

                    // We only save items if they are found or manually edited
                    if ((statusTxt.ToLyricResultEnum() & (LyricsResultEnum.Found | LyricsResultEnum.ManuallyEdited)) != 0) // If status is one of those enum values
                    {
                        var rsp = await McService.SetInfoAsync(key, "Lyrics", lyrics);

                        if (!rsp.IsOk)
                            throw new Exception($"Saving item to Media Center failed for index {i} with key {key}.");

                        row.Cells[(int)GridColumnEnum.Status].Value = LyricsResultEnum.Saved.ToString();
                    }
                }

                // The data file comes last, so that a locked data file cannot stop the lyrics from being saved
                await LyricsFinderData.SaveAsync();

                IsDataChanged = false;
                await StatusMessageAsync(string.Empty);
            }
            catch (Exception ex)
            {
                var msg = $"Saving data failed for index {i} with key {key}: {ex.Message}";

                await StatusMessageAsync(msg);
                throw new Exception(msg, ex);
            }
        }


        /// <summary>
        /// Scrolls the data grid.
        /// </summary>
        /// <param name="rowIndex">Index of the row.</param>
        private void ScrollDataGrid(int rowIndex)
        {
            if (rowIndex < 0) return;
            if (rowIndex > MainGridView.Rows.Count - 1) return;
            if ((rowIndex > MainGridView.FirstDisplayedScrollingRowIndex)
                && (rowIndex < MainGridView.FirstDisplayedScrollingRowIndex + MainGridView.DisplayedRowCount(false)))
                return;

            MainGridView.CurrentCell = MainGridView.Rows[rowIndex].Cells[0];

            if (rowIndex < MainGridView.FirstDisplayedScrollingRowIndex)
                MainGridView.FirstDisplayedScrollingRowIndex = rowIndex;
        }


        /// <summary>
        /// Sets the play images.
        /// </summary>
        /// <returns>Playing row index or -1 if nothing is playing.</returns>
        private async Task SetPlayingImagesAndMenusAsync()
        {
            var rows = MainGridView.Rows;
            var selectedRows = MainGridView.SelectedRows;

            if (selectedRows.Count < 1)
                return;

            var selectedKeyCell = selectedRows[0].Cells[(int)GridColumnEnum.Key] as DataGridViewTextBoxCell;
            var selectedKey = (int)(selectedKeyCell?.Value ?? -1);
            var mcInfo = await McService.InfoAsync();

            if (_isOnHandleDestroyedDone)
                return; // Closed meanwhile, so the images and controls are disposed

            _playingIndex = -1;
            _playingKey = -1;

            if (mcInfo == null)
                return;

            // Try to find a song in the current list matching the one (if any) that Media Center is playing
            // and set the bitmap to play or blank accordingly.
            // The reason we don't just use the index is, that the current playlist in LyricsFinder 
            // may be another than the Media Center "Playing Now" list.
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var indexCell = row.Cells[(int)GridColumnEnum.Index] as DataGridViewTextBoxCell;
                var keyCell = row.Cells[(int)GridColumnEnum.Key] as DataGridViewTextBoxCell;
                var index = (int)(indexCell?.Value ?? -1);
                var key = keyCell?.Value?.ToString() ?? string.Empty;
                var imgCell = row.Cells[(int)GridColumnEnum.PlayImage] as DataGridViewImageCell;

                if (mcInfo.FileKey.Equals(key, StringComparison.InvariantCultureIgnoreCase))
                {
                    _playingIndex = index;
                    _playingKey = int.Parse(mcInfo.FileKey, NumberStyles.None, CultureInfo.InvariantCulture);

                    await BlankPlayStatusBitmapsAsync(i); // Clear all other bitmaps than the one in playIdx row

                    if (mcInfo.Status?.StartsWith("Play", StringComparison.InvariantCultureIgnoreCase) ?? false)
                    {
                        imgCell.Value = Properties.Resources.Play;
                    }
                    else if (mcInfo.Status?.StartsWith("Pause", StringComparison.InvariantCultureIgnoreCase) ?? false)
                    {
                        imgCell.Value = Properties.Resources.Pause;
                    }
                    else
                    {
                        imgCell.Value = _emptyPlayPauseImage;
                    }

                    McPlayControl?.SetMaxState(int.Parse(mcInfo.DurationMS, CultureInfo.InvariantCulture) / 1000, rows.Count); // Set max state before setting the current state
                    McPlayControl?.SetCurrentState(int.Parse(mcInfo.PositionMS, CultureInfo.InvariantCulture) / 1000, _playingIndex + 1);

                    break;
                }
            }

            // If not found, blank all bitmaps
            if (_playingIndex < 0)
                await BlankPlayStatusBitmapsAsync();

            // Set the playing menus' states
            ContextPlayStopMenuItem.Text = "Stop";

            if (mcInfo.Status?.StartsWith("Play", StringComparison.InvariantCultureIgnoreCase) ?? false)
            {
                ContextPlayPauseMenuItem.Text = (_playingKey == selectedKey) ? "Pause" : "Play";
                ContextPlayPauseMenuItem.Image = (_playingKey == selectedKey) ? _contextPauseImage : _contextPlayImage;
                ContextPlayStopMenuItem.Visible = true;
                ToolsPlayStartStopButton.SetRunningState(true);
                _lyricForm?.SetPlayingState(true);
                McPlayControl?.PlayStat();
            }
            else if (mcInfo.Status?.StartsWith("Pause", StringComparison.InvariantCultureIgnoreCase) ?? false)
            {
                ContextPlayPauseMenuItem.Text = (_playingKey == selectedKey) ? "Resume" : "Play";
                ContextPlayPauseMenuItem.Image = _contextPlayImage;
                ContextPlayStopMenuItem.Visible = false;
                ToolsPlayStartStopButton.SetRunningState(false);
                _lyricForm?.SetPlayingState(false);
                McPlayControl?.PauseStat();
            }
            else
            {
                ContextPlayPauseMenuItem.Text = "Play";
                ContextPlayPauseMenuItem.Image = _contextPlayImage;
                ContextPlayStopMenuItem.Visible = false;
                ToolsPlayStartStopButton.SetRunningState(false);
                _lyricForm?.SetPlayingState(false);
                McPlayControl?.StopStat();
            }
        }


        /// <summary>
        /// Shows the bitmap form.
        /// </summary>
        /// <param name="colIdx">Index of the col.</param>
        /// <param name="rowIdx">Index of the row.</param>
        /// <returns></returns>
        /// <exception cref="ArgumentException">Column {colIdx}</exception>
        private BitmapForm ShowBitmap(int colIdx, int rowIdx)
        {
            var dgv = MainGridView;

            if ((colIdx < 0) || (colIdx > dgv.ColumnCount - 1)) return null;
            if ((rowIdx < 0) || (rowIdx > dgv.RowCount - 1)) return null;

            var row = dgv.Rows[rowIdx];
            var rect = dgv.RectangleToScreen(dgv.GetCellDisplayRectangle(colIdx, rowIdx, true));

            if (!(row.Cells[colIdx] is DataGridViewImageCell cell))
                throw new ArgumentException($"Column {colIdx} is not a DataGridViewImageCell.");

            if (!(cell.Value is Bitmap img)
                || (img.Equals(_emptyCoverImage)))
                return null;

            var pt = new Point(rect.Right, rect.Top);
            var location = new Point(pt.X, MousePosition.Y);
            var ret = new BitmapForm(img, location);

            ret.Show();

            return ret;
        }


        /// <summary>
        /// Shows the information for the currently selected item.
        /// </summary>
        internal void ShowItemInfo()
        {
            if (_selectedKey < 0)
                return;

            using (var frm = new ItemInfoForm(this, _selectedKey))
            {
                frm.ShowDialog(this);
            }
        }


        /// <summary>
        /// Shows the lyrics form.
        /// </summary>
        /// <param name="colIdx">Index of the col.</param>
        /// <param name="rowIdx">Index of the row.</param>
        /// <param name="isAutoOpen">if set to <c>true</c> the <see cref="LyricForm"/> is opened automatically when the mouse is moved over the lyrics column; else <c>false</c>.</param>
        /// <exception cref="ArgumentException">Column {colIdx}</exception>
        private void ShowLyrics(int colIdx, int rowIdx, bool isAutoOpen = false)
        {
            var dgv = MainGridView;

            if ((colIdx < 0) || (colIdx > dgv.ColumnCount - 1)) return;
            if ((rowIdx < 0) || (rowIdx > dgv.RowCount - 1)) return;

            SuspendLayout();

            var row = dgv.Rows[rowIdx];
            var rect = dgv.RectangleToScreen(dgv.GetCellDisplayRectangle(colIdx, rowIdx, true));

            if (!(row.Cells[colIdx] is DataGridViewTextBoxCell cell))
                throw new ArgumentException($"Column {colIdx} is not a DataGridViewTextBoxCell.");

            var location = (isAutoOpen) ? new Point(MousePosition.X, MousePosition.Y) : LyricsFinderData.MainData.LyricFormLocation;
            // Saved at 100 %
            var size = LyricsFinderData.MainData.LyricFormSize.ScaleForDpi(SharedComponents.Utility.LogicalDpi, DeviceDpi);

            if (isAutoOpen)
                location.Offset(-size.Width - 10, -Convert.ToInt32(size.Height / 2));
            else
            {
                // The saved position is shared by the plug-in and the standalone program, so it may be on another screen
                // than LyricsFinder, e.g. when Media Center is on a secondary screen. Then center it on LyricsFinder's screen.
                var workingArea = Screen.FromControl(this).WorkingArea;

                if (!workingArea.Contains(location))
                    location = new Point(workingArea.Left + Math.Max(0, (workingArea.Width - size.Width) / 2),
                        workingArea.Top + Math.Max(0, (workingArea.Height - size.Height) / 2));
            }

            _lyricForm = new LyricForm(null, cell, location, size, ShowLyricsCallbackAsync, LyricsFinderData, this);

            if (isAutoOpen)
                _lyricForm.Show(this);
            else
                _lyricForm.ShowDialog(this);

            ResumeLayout();
        }


        /// <summary>
        /// Shows the lyrics callback.
        /// </summary>
        /// <param name="lyricForm">The lyrics form.</param>
        private async void ShowLyricsCallbackAsync(LyricForm lyricForm)
        {
            if (lyricForm is null) throw new ArgumentNullException(nameof(lyricForm));

            try
            {
                SuspendLayout();

                if (lyricForm.Result == DialogResult.Yes)
                {
                    // Display the created/changed lyrics in the list
                    lyricForm.LyricCell.Value = lyricForm.Lyric;

                    var row = lyricForm.LyricCell.OwningRow;

                    row.Selected = true;
                    row.Cells[(int)GridColumnEnum.Status].Value = LyricsResultEnum.ManuallyEdited.ResultText();

                    IsDataChanged = true;
                }

                LyricsFinderData.MainData.LyricFormLocation = lyricForm.Location;
                LyricsFinderData.MainData.LyricFormSize = lyricForm.Size.ScaleForDpi(lyricForm.DeviceDpi, SharedComponents.Utility.LogicalDpi);
                await LyricsFinderData.SaveAsync();

                ShowMcPlayControl(this);
                this.Focus();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
            finally
            {
                ResumeLayout();
            }
        }


        /// <summary>
        /// Shows the Media Center play control.
        /// </summary>
        /// <param name="owner">The owner control.</param>
        /// <remarks>
        /// The main window keeps its own play control, made once and hidden while a lyrics window is open; a lyrics
        /// window gets one of its own, which is disposed with the window (1a6b7, 2026-12-23). A control is added to its
        /// window before it is placed, as Windows Forms scales a control on adding it to a window above 100 %.
        /// </remarks>
        internal void ShowMcPlayControl(Control owner)
        {
            if (owner is null) throw new ArgumentNullException(nameof(owner));
            if (!(owner is LyricsFinderCore || owner is LyricForm)) return;

            SuspendLayout();

            if (owner is LyricsFinderCore)
            {
                if ((_mainMcPlayControl == null) || _mainMcPlayControl.IsDisposed)
                {
                    _mainMcPlayControl = new McPlayControl(this, this) { Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
                    _mainMcPlayControl.SetPlayKeys(MainPlayKeys);
                    Controls.Add(_mainMcPlayControl);
                }

                McPlayControl = _mainMcPlayControl;
                PositionAndResizeMcPlayControl();
            }
            else if (owner is LyricForm form)
            {
                if (_mainMcPlayControl != null)
                    _mainMcPlayControl.Visible = false;

                // Not anchored to the right: the lyrics window places it again whenever its menu is laid out, also when the
                // window is resized, and the right anchor, set up before the window had its final size, moved it a whole
                // window width out to the left at the next layout (4n2, 2026-12-25)
                McPlayControl = new McPlayControl(form, this) { Anchor = AnchorStyles.Top | AnchorStyles.Left };
                form.Controls.Add(McPlayControl);
                form.PositionAndResizeMcPlayControl();
            }

            McPlayControl.Visible = (McPlayControl.MaxItems > 0);
            McPlayControl.BringToFront();

            ResumeLayout();
        }


        /// <summary>
        /// Shows the services callback.
        /// </summary>
        /// <param name="lyricsServiceForm">The lyrics service form.</param>
        internal async void ShowServicesCallbackAsync(LyricServiceForm lyricsServiceForm)
        {
            try
            {
                await LyricsFinderData.SaveAsync();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Shows or hides the menu shortcuts.
        /// </summary>
        /// <param name="isDisplayed">if set to <c>true</c> shortcuts are displayed; else they are hidden.</param>
        /// <param name="parentMenuItem">The parent menu item.</param>
        private void ShowShortcuts(bool isDisplayed, ToolStripMenuItem parentMenuItem = null)
        {
            if (parentMenuItem == null)
            {
                foreach (var item in TopMenu.Items)
                {
                    if (item is ToolStripMenuItem menuItem)
                    {
                        menuItem.ShowShortcutKeys = isDisplayed;
                        ShowShortcuts(isDisplayed, menuItem);
                    }
                }
            }
            else
            {
                foreach (var item in parentMenuItem.DropDownItems)
                {
                    if (item is ToolStripMenuItem menuItem)
                    {
                        menuItem.ShowShortcutKeys = isDisplayed;
                        ShowShortcuts(isDisplayed, menuItem);
                    }
                }
            }
        }


        /// <summary>
        /// Logs the message.
        /// </summary>
        /// <param name="message">The message.</param>
        /// <param name="isDebug">if set to <c>true</c> [is debug].</param>
        private static async Task StatusLogAsync(string message, bool isDebug = false)
        {
            await Logging.LogAsync(_progressPercentage, message, isDebug);
        }


        /// <summary>
        /// Logs the error message.
        /// </summary>
        /// <param name="message">The message.</param>
        /// <param name="ex">The exception.</param>
        private static async Task StatusLogAsync(string message, Exception ex)
        {
            await Logging.LogAsync(_progressPercentage, message, ex);
        }


        /// <summary>
        /// Shows status message.
        /// </summary>
        /// <param name="message">The message.</param>
        /// <param name="includeProgress">if set to <c>true</c> [include progress].</param>
        /// <param name="includeLogging">if set to <c>true</c> [include logging].</param>
        /// <param name="showSeconds">The seconds to show the message before the previous message is shown again. Permanently: 0 or negative.</param>
        private async Task StatusMessageAsync(string message, bool includeProgress = false, bool includeLogging = false, int showSeconds = 0)
        {
            var msg1 = message?.Trim() ?? string.Empty;
            var oldMsg = MainStatusLabel.Text;

            if (msg1.Length > 0)
            {
                msg1 = msg1.Substring(0, 1).ToUpperInvariant() + msg1.Remove(0, 1);
            }

            if (includeLogging)
                await StatusLogAsync(msg1);

            ShowStatusText(msg1, includeProgress);

            if (showSeconds > 0)
            {
                await Task.Delay(showSeconds * 1000);
                MainStatusLabel.Text = oldMsg;
                MainStatusStrip.Update();
            }
        }


        /// <summary>
        /// Shows the text in the status line, and the progress if asked; must run on the UI thread.
        /// </summary>
        /// <param name="message">The message.</param>
        /// <param name="includeProgress">if set to <c>true</c> the progress bar shows the progress.</param>
        private void ShowStatusText(string message, bool includeProgress)
        {
            if (MainStatusLabel.Text != message)
            {
                MainStatusLabel.Text = message;
                MainStatusLabel.ToolTipText = message;
            }

            if (includeProgress && (_progressPercentage > 0))
                MainProgressBar.Value = _progressPercentage;

            MainStatusStrip.Update();
        }


        /// <summary>
        /// Runs the action on the UI thread, and waits for it.
        /// </summary>
        /// <param name="action">The action, which must not await anything.</param>
        /// <remarks>
        /// The workers of "Search all" normally run on the UI thread already, as each await returns to it. That depends on the
        /// WinForms synchronization context, which the plug-in lost before 1.4.1 after the first modal dialog. So the
        /// workers read and write the grid only through this.
        /// </remarks>
        private void RunOnUiThread(Action action)
        {
            if (InvokeRequired)
                Invoke(action);
            else
                action();
        }


        /// <summary>
        /// Adds a notice to the notice line below the status line, under the notices already shown there.
        /// </summary>
        /// <param name="notice">The notice, which is also logged; a notice that is already shown is not added again.</param>
        /// <remarks>
        /// For a notice that must stay visible while the status line keeps changing, e.g. the progress of "Search all".
        /// </remarks>
        private async Task AddNoticeAsync(string notice)
        {
            var msg = notice?.Trim() ?? string.Empty;
            var isAdded = false;

            if (msg.Length == 0) return;

            RunOnUiThread(() =>
            {
                if (_notices.Contains(msg)) return;

                _notices.Add(msg);
                isAdded = true;
                ShowNotices();
            });

            if (isAdded)
                await StatusLogAsync(msg);
        }


        /// <summary>
        /// Removes a notice from the notice line, which is hidden when no notices are left.
        /// </summary>
        /// <param name="notice">The notice, as it was added.</param>
        private void RemoveNotice(string notice)
        {
            var msg = notice?.Trim() ?? string.Empty;

            RunOnUiThread(() =>
            {
                if (_notices.Remove(msg))
                    ShowNotices();
            });
        }


        /// <summary>
        /// Removes all the notices and hides the notice line.
        /// </summary>
        private void ClearNotices()
        {
            RunOnUiThread(() =>
            {
                _notices.Clear();
                ShowNotices();
            });
        }


        /// <summary>
        /// Shows the notices, one on each line, or hides the notice line when there are none.
        /// </summary>
        /// <remarks>Must run on the UI thread.</remarks>
        private void ShowNotices()
        {
            var text = string.Join(Constants.NewLine, _notices);

            NoticeStatusLabel.Text = text;
            NoticeStatusLabel.ToolTipText = text;
            NoticeStatusStrip.Visible = _notices.Count > 0;
            NoticeStatusStrip.Update();
        }

    }

}