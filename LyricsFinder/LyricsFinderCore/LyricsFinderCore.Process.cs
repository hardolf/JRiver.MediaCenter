// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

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

        /************************************/
        /***** Private process routines *****/
        /************************************/

        /// <summary>
        /// Connects to the MediaCenter.
        /// </summary>
        /// <returns><see cref="Task"/> object.</returns>
        /// <exception cref="System.Exception">The connected MediaCenter Web Service has AccessKey \"{alive.AccessKey}\" but \"{expectedAccessKey}\" was expected.
        /// or
        /// Failed to connect to MediaCenter Web Service \"{url}\". The service is {msg}.
        /// or
        /// Error in MediaCenter routine \"{typeNs}.{typeName}.{routineName}\".</exception>
        /// <exception cref="Exception">The connected MediaCenter Web Service has AccessKey \"{alive.AccessKey}\", ...
        /// or
        /// Failed to connect to MediaCenter Web Service \"{url}
        /// or
        /// Error in MediaCenter routine \"{typeNs}.{typeName}.{routineName}</exception>
        private async Task ConnectAsync()
        {
            var cnt = 0;
            var maxConnectAttempts = LyricsFinderData.MainData.MaxMcWsConnectAttempts;
            var url = LyricsFinderData.MainData.McWsUrl;
            McAliveResponse alive = null;

            _isConnectedToMc = false;

            // Try to get the MCWS connection
            do
            {
                cnt++;

                try
                {
                    await StatusMessageAsync($"Connecting to the MCWS {((cnt > 1) ? "failed " : string.Empty)}- attempt {cnt}...", true, true);

                    alive = await McService.GetAliveAsync();
                }
                catch
                {
                    if (cnt < maxConnectAttempts)
                    {
                        // Ignore and wait ½ sec.
                        await Task.Delay(500);
                    }
                    else
                        throw;
                }
            } while (((alive == null) || (!alive.IsOk))
                && (cnt < maxConnectAttempts));

            // If we got the MCWS connection, let's try to authenticate
            if ((alive != null) && alive.IsOk)
            {
                var expectedAccessKey = LyricsFinderData.MainData.McAccessKey;

                if (alive.AccessKey == expectedAccessKey)
                {
                    try
                    {
                        Authentication = await McService.GetAuthenticationAsync();
                        _isConnectedToMc = true;
                        if (Version.TryParse(alive.ProgramVersion, out var tmp))
                            McVersion = tmp;
                        await StatusMessageAsync($"Connected successfully to the MCWS after {cnt} attempt(s).", true, true);
                    }
                    catch
                    {
                        throw;
                    }
                }
                else
                {
                    // We probably never get here
                    throw new Exception($"The connected JRiver MediaCenter Web Service (MCWS) has AccessKey \"{alive.AccessKey}\" but \"{expectedAccessKey}\" was expected.");
                }
            }
            else
            {
                var msg = (alive == null) ? "not alive" : "alive";

                if (alive != null)
                    msg += (alive.IsOk) ? " and OK" : " but not OK";

                throw new Exception($"Error connecting to the JRiver Media Center Web Service (MCWS) \"{url}\". The service is {msg}.");
            }
        }


        /// <summary>
        /// Initializes this instance.
        /// </summary>
        /// <returns></returns>
        public async Task InitCoreAsync()
        {
            if (_isDesignTime) return;

            var msg = string.Empty;

            try
            {
                EnableOrDisableToolStripItems(false, FileMenuItem, HelpMenuItem, ToolsMenuItem);
                IsDataChanged = false; // The designer shows "Playlist data changed"; the plug-in, unlike MainForm, never resets it
                await StatusMessageAsync("LyricsFinder initializes...", true, false); // Do NOT log here, before the InitLogging!

                // Init the log. This must be done as the very first thing, before trying to write to the log.
                msg = "LyricsFinder for JRiver Media Center is started" + (_isStandAlone ? " standalone." : " from Media Center.");
                await InitLoggingAsync(new[] { _logHeader, msg });

                msg = "initializing the application configuration handler";
                await Logging.LogAsync(_progressPercentage, msg + "...", true);
                LyricsFinderCoreConfigurationSectionHandler.Init(Assembly.GetExecutingAssembly());

                msg = "initializing the local data";
                await Logging.LogAsync(_progressPercentage, msg + "...", true);
                await InitLocalDataAsync();

                msg = "checking if private configuration is needed";
                await Logging.LogAsync(_progressPercentage, msg + "...", true);
                if (!AreConnectionOptionsComplete())
                {
                    using (var frm = new OptionForm("The LyricsFinder is not configured yet", LyricsFinderData))
                    {
                        frm.ShowDialog(this);
                    }
                }

                msg = "initializing the key events";
                await Logging.LogAsync(_progressPercentage, msg + "...", true);
                InitKeyDownEvent();

                msg = "loading the form settings";
                await Logging.LogAsync(_progressPercentage, msg + "...", true);
                LoadFormSettings();

                msg = "initializing the shortcuts";
                await Logging.LogAsync(_progressPercentage, msg + "...", true);
                ShowShortcuts(_isStandAlone);

                msg = "initializing the start/stop button delegates";
                await Logging.LogAsync(_progressPercentage, msg + "...", true);
                SearchAllStartStopButton.SetRunningState(false);
                SearchAllStartStopButton.Starting += SearchAllStartStopButton_StartingAsync;
                SearchAllStartStopButton.Stopping += SearchAllStartStopButton_StoppingAsync;
                ToolsSearchAllStartStopButton.SetRunningState(false);
                ToolsSearchAllStartStopButton.Starting += ToolsSearchAllStartStopButton_StartingAsync;
                ToolsSearchAllStartStopButton.Stopping += ToolsSearchAllStartStopButton_StoppingAsync;
                ToolsPlayStartStopButton.SetRunningState(false);
                ToolsPlayStartStopButton.Starting += ToolsPlayStartStopButton_StartingAsync;
                ToolsPlayStartStopButton.Stopping += ToolsPlayStartStopButton_StoppingAsync;

                msg = "initializing the Media Center MCWS connection parameters";
                await Logging.LogAsync(_progressPercentage, msg + "...", true);
                if (AreConnectionOptionsComplete())
                {
                    _mcRestServiceClient.Init(
                        LyricsFinderData.MainData.McAccessKey,
                        LyricsFinderData.MainData.McWsUrl,
                        LyricsFinderData.MainData.McWsUsername,
                        LyricsFinderData.MainData.McWsPassword);
                    _isConnectionInitialized = true;
                }

                msg = "initializing the update check";
                await Logging.LogAsync(_progressPercentage, msg + "...", true);
                UpdateCheckTimer.Start();

                MainGridView.Select();

                _progressPercentage = 0;

                EnableOrDisableToolStripItems(true);
                await ReloadPlaylistAsync(true);
            }
            catch (Exception ex)
            {
                EnableOrDisableToolStripItems(true);
                await StatusMessageAsync($"Error {msg} during initialization.", true, true);
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex, msg);
            }
        }


        /// <summary>
        /// Are all the options needed for the connection to the Media Center filled in?
        /// </summary>
        /// <returns><c>true</c> if they are; else <c>false</c>.</returns>
        private bool AreConnectionOptionsComplete()
        {
            var data = LyricsFinderData.MainData;

            return (data != null)
                && !data.McAccessKey.IsNullOrEmptyTrimmed()
                && !data.McWsUrl.IsNullOrEmptyTrimmed()
                && !data.McWsUsername.IsNullOrEmptyTrimmed()
                && !data.McWsPassword.IsNullOrEmptyTrimmed();
        }


        /// <summary>
        /// Disables the menu items and buttons that need a playlist from the Media Center.
        /// </summary>
        private void DisablePlaylistItems()
        {
            EnableOrDisableToolStripItems(false, FileSelectPlaylistMenuItem, FileSaveMenuItem, ToolsItemInfoMenuItem, ToolsPlayStartStopButton, ToolsSearchAllStartStopButton, SearchAllStartStopButton
                , ToolsPlayJumpAheadLargeMenuItem, ToolsPlayJumpAheadSmallMenuItem, ToolsPlayJumpBackLargeMenuItem, ToolsPlayJumpBackSmallMenuItem);
        }


        /// <summary>
        /// Reloads the playlist.
        /// </summary>
        /// <param name="isReconnect">if set to <c>true</c> reconnect to MediaCenter; else do not.</param>
        /// <param name="menuItemName">Name of the menu item.</param>
        private async Task ReloadPlaylistAsync(bool isReconnect = false, string menuItemName = null)
        {
            var msg = "connecting to the Media Center and/or loading the playlist";

            try
            {
                // The connection options were incomplete at the start
                if (!_isConnectionInitialized)
                {
                    EnableOrDisableToolStripItems(true);
                    DisablePlaylistItems();
                    await StatusMessageAsync("Not connected to the Media Center: fill in the connection options in Tools > Options, and restart "
                        + (_isStandAlone ? "LyricsFinder." : "the Media Center."), true, true);
                    return;
                }

                EnableOrDisableToolStripItems(false, FileMenuItem, ToolsItemInfoMenuItem, ToolsPlayStartStopButton, ToolsSearchAllStartStopButton, SearchAllStartStopButton
                    , ToolsPlayJumpAheadLargeMenuItem, ToolsPlayJumpAheadSmallMenuItem, ToolsPlayJumpBackLargeMenuItem, ToolsPlayJumpBackSmallMenuItem);

                if (IsDataChanged)
                {
                    var result = MessageBox.Show("Data is changed and the changes will be lost if you continue." + Constants.NewLine
                        + "Do you want to continue anyway?"
                        , "Data changed", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);

                    if (result == DialogResult.No)
                    {
                        EnableOrDisableToolStripItems(true);
                        return;
                    }

                    if (result == DialogResult.Yes)
                        IsDataChanged = false;
                }

                if (!_isConnectedToMc || isReconnect)
                    await ConnectAsync();

                if (menuItemName.IsNullOrEmptyTrimmed())
                {
                    _currentMcPlaylist = await LoadPlaylistAsync();
                    _currentLyricsFinderPlaylist = _currentMcPlaylist.Clone(); // Don't just make a reference to _currentMcPlaylist, use a copy
                }
                else
                    _currentLyricsFinderPlaylist = await LoadPlaylistAsync(menuItemName);

                await FillDataGridAsync();

                PrepareItemStatesBeforeSearch();
                EnableOrDisableToolStripItems(true);

                _ = IsDataChanged; // Force disabling the save menu item
            }
            catch (Exception ex)
            {
                EnableOrDisableToolStripItems(true);
                DisablePlaylistItems();

                await StatusMessageAsync($"Error {msg}.", true, true);
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex, msg);
            }
        }


        /// <summary>
        /// Tries to Find lyrics for all items in the current playlist.
        /// </summary>
        /// <returns></returns>
        /// <remarks>
        /// <para>This routine gets the first (if any) search results for each song from the lyric services.</para>
        /// <para>A failing service does not stop the search, see <see cref="SearchFailures"/>. The search only stops early when
        /// there are no services left to ask. Services that dropped out are shown in one message at the end, so that the
        /// search can run unattended.</para>
        /// </remarks>
        private async Task SearchAllProcessAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken == null) throw new ArgumentNullException(nameof(cancellationToken));

            var isCanceled = false;
            var isOk = false;
            var foundItemIndices = new List<int>();
            var searchItemIndices = new List<int>();
            var queue = new Queue<int>(Enumerable.Range(0, _currentLyricsFinderPlaylist.Items.Count));
            var workers = new List<Task>();
            var failures = new SearchFailures();
            var lyricCounts = new ServiceLyricCounts();
            var oldStatistics = LyricsFinderData.LyricServices.ToDictionary(s => s, s => s.GetRequestStatistics());
            var oldSuspendedServices = LyricsFinderData.LyricServices.Where(s => s.IsSuspended).ToList();
            var begin = DateTime.Now;

            try
            {
                _progressPercentage = 0;
                _loggedProgressTenth = 0;
                EnableOrDisableToolStripItems(false, FileMenuItem);
                await StatusMessageAsync($"Finding lyrics for the current playlist with {_currentLyricsFinderPlaylist.Items.Count} items...", true, true);
                PrepareItemStatesBeforeSearch();

                // Rebuilt on every run, so a change in the options takes effect without a restart
                _noLyricsSearchList.Clear();
                _noLyricsSearchList.AddRange(LyricsFinderData.MainData.NoLyricsSearchFilter.SplitToTrimmedList(',', ';'));

                // Add the set of workers
                for (var i = 0; i < LyricsFinderData.MainData.MaxQueueLength; i++)
                {
                    workers.Add(SearchAllProcessWorkerAsync(i, queue, searchItemIndices, foundItemIndices, failures, lyricCounts, cancellationToken));
                }

                // Run the search on the set of workers
                await Task.WhenAll(workers);

                isCanceled = cancellationToken.IsCancellationRequested;
                isOk = true;
            }
            catch (Exception ex)
            {
                isOk = false;
                throw new Exception("Automatic search all failed.", ex);
            }
            finally
            {
                EnableOrDisableToolStripItems(true, FileMenuItem);
                SearchAllStartStopButton.SetRunningState(false);
                ToolsSearchAllStartStopButton.SetRunningState(false);

                var processedCount = (queue.Count > 0)
                    ? queue.Peek() + 1
                    : _currentLyricsFinderPlaylist.Items.Count;

                var isStopped = isOk && !isCanceled && (queue.Count > 0); // No services left to ask

                var result = !isOk ? "failed"
                    : isCanceled ? "was canceled"
                    : isStopped ? "stopped, no lyric services are available"
                    : "completed";

                var failureText = (failures.FailureCount > 0) ? $", {failures.FailureCount} failed requests (see the log)" : string.Empty;

                var duration = DateTime.Now - begin;

                _progressPercentage = Convert.ToInt32(100 * processedCount / _currentLyricsFinderPlaylist.Items.Count);
                await StatusMessageAsync($"Search all {result}{failureText}: {processedCount} items processed, {searchItemIndices.Count} items searched "
                    + $"and {foundItemIndices.Count} lyrics found in {duration:h\\:mm\\:ss}."
                    , true, true);

                await LogRequestStatisticsAsync(oldStatistics, lyricCounts);

                if (isOk)
                    await ShowDroppedServicesAsync(failures, oldSuspendedServices, isStopped);
            }
        }


        /// <summary>
        /// Gets the active lyric services that are skipped in the searches, as they lack a setting, e.g. the API key.
        /// </summary>
        private List<AbstractLyricService> GetSkippedServices()
        {
            return LyricsFinderData.ActiveLyricServices.Where(s => s.MissingSettingText != null).ToList();
        }


        /// <summary>
        /// Asks whether to search without the active lyric services that lack a setting, if there are any.
        /// </summary>
        /// <returns><c>true</c> if the search should start; otherwise, <c>false</c>.</returns>
        private bool ConfirmSkippedServices()
        {
            var services = GetSkippedServices();

            if (services.Count == 0)
                return true;

            var msg = "These lyric services are active, but will be skipped:" + Constants.DoubleNewLine
                + string.Join(Constants.NewLine, services.Select(s => $"- {s.Credit.ServiceName}: {s.MissingSettingText}")) + Constants.DoubleNewLine
                + "Enter what is missing in Tools > Lyric Services, or deactivate the service there to avoid this message." + Constants.DoubleNewLine
                + "Do you want to search without them?";

            return MessageBox.Show(this, msg, "Skipped lyric services", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }


        /// <summary>
        /// Logs the number of requests to each lyric service during the automatic search, and the time spent on them,
        /// and which active services were skipped.
        /// </summary>
        /// <param name="oldStatistics">The statistics of each service before the search.</param>
        /// <param name="lyricCounts">The lyrics each service found during the search, and how many of them were used.</param>
        private async Task LogRequestStatisticsAsync(Dictionary<AbstractLyricService, RequestStatistics> oldStatistics, ServiceLyricCounts lyricCounts)
        {
            var lines = new List<string>();

            foreach (var item in oldStatistics)
            {
                var statistics = item.Key.GetRequestStatistics().Since(item.Value);

                if ((statistics.RequestCount == 0) && (statistics.WaitTime == TimeSpan.Zero)) continue;

                var average = statistics.RequestTime.TotalSeconds / Math.Max(1, statistics.RequestCount);

                var name = item.Key.Credit.ServiceName;

                lines.Add($"{name}: {statistics.RequestCount} requests, {lyricCounts.Found(name)} lyrics found, {lyricCounts.Used(name)} used, {average:0.0} s on average, "
                    + $"asked us to wait {statistics.WaitCount} times, {statistics.WaitTime.TotalSeconds:0} s in total.");
            }

            foreach (var service in GetSkippedServices())
                lines.Add($"{service.Credit.ServiceName}: skipped, as {service.MissingSettingText}.");

            if (lines.Count > 0)
                await Logging.LogAsync(_progressPercentage, "Requests to the lyric services:" + Constants.NewLine + string.Join(Constants.NewLine, lines));
        }


        /// <summary>
        /// Shows and logs the lyric services that dropped out of the automatic search, if any.
        /// </summary>
        /// <param name="failures">The failures during the search.</param>
        /// <param name="oldSuspendedServices">The services that were suspended before the search.</param>
        /// <param name="isStopped">if set to <c>true</c> the search stopped early, as no services were available.</param>
        /// <remarks>
        /// A service that is skipped because it lacks a setting is included, but does not cause the message by itself.
        /// </remarks>
        private async Task ShowDroppedServicesAsync(SearchFailures failures, List<AbstractLyricService> oldSuspendedServices, bool isStopped)
        {
            var leftOut = failures.LeftOutServices;
            var lines = new List<string>();

            foreach (var service in LyricsFinderData.LyricServices.Where(s => s.IsSuspended && !oldSuspendedServices.Contains(s)))
                lines.Add($"{service.Credit.ServiceName} is suspended for this session: {service.SuspendedReason}");

            foreach (var item in leftOut.Where(i => !i.Key.IsSuspended))
                lines.Add($"{item.Key.Credit.ServiceName} was left out after {SearchFailures.MaxFailuresInARow} failures in a row. Last error: {item.Value}");

            if ((lines.Count == 0) && !isStopped)
                return;

            foreach (var service in GetSkippedServices())
                lines.Add($"{service.Credit.ServiceName} was skipped, as {service.MissingSettingText}.");

            if (isStopped)
            {
                lines.Insert(0, "The search stopped, as there are no lyric services left to ask. The remaining items are not processed.");

                if (oldSuspendedServices.Any(s => s.IsSuspended))
                    lines.Add("Suspended already before this search: " + string.Join(", ", oldSuspendedServices.Where(s => s.IsSuspended).Select(s => s.Credit.ServiceName)) + ".");

                lines.Add("Check the network connection and the services in Tools > Lyric Services.");
            }

            var msg = string.Join(Constants.DoubleNewLine, lines);

            await Logging.LogAsync(_progressPercentage, msg);

            MessageBox.Show(this, msg, "Lyric services in the automatic search", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }


        /// <summary>
        /// Asynchronous processes worker .
        /// </summary>
        /// <param name="workerNumber">The worker number.</param>
        /// <param name="queue">The queue.</param>
        /// <param name="searchItemIndices">The search item indices.</param>
        /// <param name="foundItemIndices">The found item indices.</param>
        /// <param name="failures">The failures of the lyric services during this search, shared by all the workers.</param>
        /// <param name="lyricCounts">The lyrics found and used for each service, shared by all the workers.</param>
        /// <param name="cancellationToken">The cancellation token source.</param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException">queue
        /// or
        /// foundItemIndices
        /// or
        /// foundItemIndices</exception>
        /// <exception cref="Exception">Process worker failed at item {i}, Artist \"{artist}\", Album \"{album}\" and Title \"{title}\": {ex.Message}</exception>
        /// <exception cref="System.ArgumentNullException">queue
        /// or
        /// foundItemIndices
        /// or
        /// cancellationTokenSource</exception>
        /// <exception cref="System.Exception"></exception>
        /// <exception cref="LyricServiceCommunicationException"></exception>
        private async Task SearchAllProcessWorkerAsync(int workerNumber, Queue<int> queue, List<int> searchItemIndices, List<int> foundItemIndices, SearchFailures failures, ServiceLyricCounts lyricCounts, CancellationToken cancellationToken)
        {
            if (queue == null) throw new ArgumentNullException(nameof(queue));
            if (searchItemIndices == null) throw new ArgumentNullException(nameof(searchItemIndices));
            if (foundItemIndices == null) throw new ArgumentNullException(nameof(foundItemIndices));
            if (failures == null) throw new ArgumentNullException(nameof(failures));
            if (cancellationToken == null) throw new ArgumentNullException(nameof(cancellationToken));

            var i = 0;
            var row = MainGridView.Rows[0];
            var msg = $"Process worker {workerNumber} failed. ";
            var lyricCell = row.Cells[(int)GridColumnEnum.Lyrics];
            var statusCell = row.Cells[(int)GridColumnEnum.Status];

            try
            {
                // Stop when there are no services left to ask; the remaining items then stay unprocessed
                while ((queue.Count > 0) && (LyricSearch.AvailableServices(LyricsFinderData, failures).Count > 0))
                {
                    i = queue.Dequeue();

                    var lyricExceptions = new List<Exception>();

                    row = MainGridView.Rows[i];
                    msg = $"Process worker {workerNumber} failed at item {i + 1}. ";

                    if (!int.TryParse(row.Cells[(int)GridColumnEnum.Key].Value?.ToString(), out var key))
                        throw new Exception($"{row.Cells[(int)GridColumnEnum.Key].Value} could not be parsed as an integer.");
#if DEBUG
                    var artist = row.Cells[(int)GridColumnEnum.Artist].Value?.ToString() ?? string.Empty;
                    var album = row.Cells[(int)GridColumnEnum.Album].Value?.ToString() ?? string.Empty;
                    var title = row.Cells[(int)GridColumnEnum.Title].Value?.ToString() ?? string.Empty;
#endif
                    lyricCell = row.Cells[(int)GridColumnEnum.Lyrics];
                    statusCell = row.Cells[(int)GridColumnEnum.Status];

                    var oldLyric = lyricCell.Value?.ToString() ?? string.Empty;
                    var oldStatus = statusCell.Value.ToString().ToLyricResultEnum();

                    if (cancellationToken.IsCancellationRequested)
                    {
                        if (oldStatus == LyricsResultEnum.Processing)
                            statusCell.Value = LyricsResultEnum.Canceled.ResultText();

                        break;
                    }

                    // Do we need to search this item?
                    if ((oldStatus == LyricsResultEnum.NotProcessedYet)
                        && (OverwriteExistingLyricsMenuItem.Checked || oldLyric.IsNullOrEmptyTrimmed() || oldLyric.Contains(_noLyricsSearchList)))
                    {
                        statusCell.Value = $"{LyricsResultEnum.Processing.ResultText()}...";

                        // Try to get the first search hit
                        var resultServices = await LyricSearch.SearchAsync(LyricsFinderData, _currentLyricsFinderPlaylist.Items[key], lyricExceptions, cancellationToken, false, failures);

                        // Source: https://blog.cdemi.io/async-waiting-inside-c-sharp-locks/
                        await _semaphoreSlim.WaitAsync();

                        try
                        {
                            searchItemIndices.Add(i);
                        }
                        finally
                        {
                            _semaphoreSlim.Release();
                        }

                        // Process the results
                        foreach (var service in resultServices.Where(s => (s.LyricResult == LyricsResultEnum.Found) && !s.FoundLyricList.IsNullOrEmpty()))
                            lyricCounts.AddFound(service.Credit.ServiceName);

                        // The first lyric found by any service is used for each item
                        foreach (var service in resultServices)
                        {

                            if (service.LyricResult != LyricsResultEnum.Found) continue;
                            if (!service.FoundLyricList.IsNullOrEmpty())
                            {
                                // Source: https://blog.cdemi.io/async-waiting-inside-c-sharp-locks/
                                await _semaphoreSlim.WaitAsync();

                                try
                                {
                                    foundItemIndices.Add(i);
                                }
                                finally
                                {
                                    _semaphoreSlim.Release();
                                }

                                var newLyric = service.FoundLyricList.First().ToString();

                                lyricCounts.AddUsed(service.Credit.ServiceName);

                                lyricCell.Value = newLyric;
                                IsDataChanged = true;
                                break;
                            }
                        }

                        var processedCount = (queue.Count > 0)
                            ? queue.Peek() + 1
                            : _currentLyricsFinderPlaylist.Items.Count;

                        _progressPercentage = Convert.ToInt32(100 * processedCount / _currentLyricsFinderPlaylist.Items.Count);

                        // The status line shows every item, but the log only gets one line for each 10%
                        var isLogged = (_progressPercentage / 10) > _loggedProgressTenth;

                        if (isLogged)
                            _loggedProgressTenth = _progressPercentage / 10;

                        await StatusMessageAsync($"Processed {processedCount} items, searched {searchItemIndices.Count} items and "
                            + $"found {foundItemIndices.Count} lyrics for the current playlist with {_currentLyricsFinderPlaylist.Items.Count} items..."
                            , true, isLogged);

                        statusCell.Value = LyricSearch.ItemResult(resultServices, cancellationToken.IsCancellationRequested).ResultText();

                        // A failing service does not stop the search, see SearchFailures
                        foreach (var lyricException in lyricExceptions)
                        {
                            await ErrorHandling.ErrorLogAsync($"A lyric service failed at item {i + 1}.", lyricException, _progressPercentage);
                        }
                    }
                    else if (!OverwriteExistingLyricsMenuItem.Checked
                        && !oldLyric.IsNullOrEmptyTrimmed())
                        statusCell.Value = LyricsResultEnum.SkippedOldLyrics.ResultText();
                }
            }
            catch (Exception ex)
            {
                statusCell.Value = LyricsResultEnum.Error.ResultText();
                throw new Exception(msg, ex);
            }
        }


        /// <summary>
        /// The lyrics found and used for each lyric service during one automatic search, shared by the workers.
        /// </summary>
        private sealed class ServiceLyricCounts
        {
            private readonly ConcurrentDictionary<string, int> _found = new ConcurrentDictionary<string, int>();
            private readonly ConcurrentDictionary<string, int> _used = new ConcurrentDictionary<string, int>();

            /// <summary>Counts a lyric found by the service, whether or not it was used.</summary>
            public void AddFound(string serviceName) => _found.AddOrUpdate(serviceName, 1, (_, n) => n + 1);

            /// <summary>Counts a lyric by the service that was put in the playlist.</summary>
            public void AddUsed(string serviceName) => _used.AddOrUpdate(serviceName, 1, (_, n) => n + 1);

            /// <summary>Gets the number of lyrics the service found.</summary>
            public int Found(string serviceName) => _found.TryGetValue(serviceName, out var n) ? n : 0;

            /// <summary>Gets the number of lyrics by the service that were used.</summary>
            public int Used(string serviceName) => _used.TryGetValue(serviceName, out var n) ? n : 0;
        }
    }

}