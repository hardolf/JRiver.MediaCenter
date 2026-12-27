// Authors: Bent, with Claude Opus 5.5 (Anthropic)
/*
Description: Lyrics finder for JRiver Media Center

Author: Hardolf

Core module creation date:
2018.04.12

Version Number:
1.2.0

Modified: 2019.05.25 by Hardolf.
Modified: 2019.07.01 by Hardolf.
*/


using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using MediaCenter;
using MediaCenter.LyricsFinder.Forms;
using MediaCenter.LyricsFinder.Model;
using MediaCenter.LyricsFinder.Model.Helpers;
using MediaCenter.LyricsFinder.Model.LyricServices;
using MediaCenter.McWs;
using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder
{

    /// <summary>
    /// Main interface type. 
    /// </summary>
    /// <seealso cref="System.Windows.Forms.UserControl" />
    [ProgId("MediaCenter.LyricsFinder.LyricsFinderCore")]
    [ComVisible(true)]
    public partial class LyricsFinderCore : UserControl
    {

        /**********************/
        /***** Properties *****/
        /**********************/

        /// <summary>
        /// Gets or sets the authentication.
        /// </summary>
        /// <value>
        /// The authentication.
        /// </value>
        private McAuthenticationResponse Authentication { get; set; }

        /// <summary>
        /// Gets the current sorted Media Center playlists.
        /// </summary>
        /// <value>
        /// The current sorted Media Center playlists.
        /// </value>
        internal SortedDictionary<string, McPlayListType> CurrentSortedMcPlaylists { get; private set; } = new SortedDictionary<string, McPlayListType>();

        /// <summary>
        /// Gets or sets the data directory.
        /// </summary>
        /// <value>
        /// The data directory.
        /// </value>
        public string DataDirectory { get; set; }

        /// <summary>
        /// Gets or sets the entry assembly.
        /// </summary>
        /// <value>
        /// The entry assembly.
        /// </value>
        public Assembly EntryAssembly { get; private set; }

        /// <summary>
        /// Gets or sets a value indicating whether the playlist data is changed.
        /// </summary>
        /// <value>
        ///   <c>true</c> if the playlist data is changed; otherwise, <c>false</c>.
        /// </value>
        /// <remarks>
        /// Do not change _isDataChanged, always change this property instead.
        /// </remarks>
        [ComVisible(false)]
        public bool IsDataChanged
        {
            get
            {
                if (_isDesignTime) return false;

                // No side effects: the setter, the only way to change the value, already shows it in the menu and the text box
                return _isGridDataChanged;
            }
            set
            {
                if (_isDesignTime) return;

                _isGridDataChanged = value;

                FileSaveMenuItem.Enabled = value;
                TopSaveButton.Enabled = value;
                DataChangedTextBox.Visible = value;
            }
        }

        /// <summary>
        /// Gets a value indicating whether this instance is playing.
        /// </summary>
        /// <value>
        ///   <c>true</c> if this instance is playing; otherwise, <c>false</c>.
        /// </value>
        internal bool IsPlaying
        {
            get => _playingIndex >= 0;
        }

        /// <summary>
        /// Gets the current items' playlists.
        /// </summary>
        /// <value>
        /// The current items' playlists.
        /// </value>
        internal Dictionary<int, List<int>> ItemsPlayListIds { get; private set; } = null;

        /// <summary>
        /// Gets the Media Center play control.
        /// </summary>
        /// <value>
        /// The Media Center play control.
        /// </value>
        internal McPlayControl McPlayControl { get; private set; }

        /// <summary>
        /// Gets the MediaCenter MCWS service: read, playback control and write.
        /// </summary>
        /// <remarks>
        /// Hand it on as the narrowest interface the receiver needs. <see cref="McRestServiceClient.Init"/>
        /// is reached through <see cref="_mcRestServiceClient"/> only, since it belongs to no interface.
        /// </remarks>
        /// <value>
        /// The MediaCenter MCWS service.
        /// </value>
        internal IMcRestService McService => _mcRestServiceClient;

        /// <summary>
        /// Gets the MediaCenter version.
        /// </summary>
        /// <value>
        /// The MediaCenter version.
        /// </value>
        internal Version McVersion { get; private set; } = null;

        /// <summary>
        /// The lyrics finder data.
        /// </summary>
        internal LyricsFinderDataType LyricsFinderData { get; private set; }

        private static readonly string[] playListPathFilters = new[] { "Recent Playing Now" };
        private static readonly string[] playListTypes = new[] { "Playlist" };


        /************************/
        /***** Constructors *****/
        /************************/


        /// <summary>
        /// Initializes a new instance of the <see cref="LyricsFinderCore"/> class.
        /// </summary>
        /// <remarks>
        /// This is the default constructor for the core.
        /// </remarks>
        public LyricsFinderCore()
            : this(true)
        {
            if (EntryAssembly == null)
                EntryAssembly = Assembly.GetEntryAssembly();
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="LyricsFinderCore" /> class.
        /// </summary>
        /// <param name="isStandAlone">if set to <c>true</c> <see cref="LyricsFinderCore" /> is called from stand alone EXE; else called from JRiver Media Center.</param>
        /// <param name="callingAssembly">The entry assembly.</param>
        /// <remarks>
        /// <para>
        /// This is the main constructor for the core.
        /// </para>
        /// <para>
        /// Source for the last two delegates is inspired by: https://stackify.com/csharp-catch-all-exceptions/
        /// </para>
        /// </remarks>
        public LyricsFinderCore(bool isStandAlone, Assembly callingAssembly = null)
            : base()
        {
            if ((EntryAssembly == null) && (callingAssembly != null))
                EntryAssembly = callingAssembly;

            _isStandAlone = isStandAlone;
            _isDesignTime = (LicenseManager.UsageMode == LicenseUsageMode.Designtime);

            InitializeComponent();
            PutMenuBarOnTop();

            // File > Exit closes the standalone window; in the plug-in, Media Center closes LyricsFinder
            FileSepMenuItem2.Visible = _isStandAlone;
            FileExitMenuItem.Visible = _isStandAlone;
            if (!_isStandAlone) RemoveAltKeysInPlugin();
            FlatBars.Apply(MainContainer); // One flat background colour, as the play control's (Bent, 2026-12-27)

            // The column headers follow the grid's font, which follows a move to a display with another scale; the
            // header style's own copy of the font did not (1a6b10)
            // net48 DPI workaround: the header style keeps its own unscaled copy of the font
            MainGridView.ColumnHeadersDefaultCellStyle.Font = null;

            if (!_isDesignTime)
                RegisterGlobalExceptionHandlers();
        }

        /// <summary>
        /// Creates the lyrics finder core object.
        /// </summary>
        /// <returns><see cref="LyricsFinderCore"/> object.</returns>
        [ComVisible(false)]
        public static LyricsFinderCore CreateLyricsFinderCore()
        {
            var ret = new LyricsFinderCore(true);

            return ret;
        }


        /*********************/
        /***** Delegates *****/
        /*********************/


        /// <summary>
        /// Registers the process-wide last-chance exception handlers, once per process.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The handlers are static and registered only once, as the events are process-wide: registering
        /// them per instance would stack one set per <see cref="LyricsFinderCore"/> created, show duplicate
        /// error dialogs and keep every earlier instance alive.
        /// </para>
        /// <para>
        /// In plugin mode the handlers also see errors from other .NET components in the Media Center process.
        /// That is accepted: without them .NET shows its generic dialog and nothing is logged.
        /// </para>
        /// </remarks>
        private static void RegisterGlobalExceptionHandlers()
        {
            if (Interlocked.Exchange(ref _globalExceptionHandlersRegistered, 1) != 0) return;

            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
            Application.ThreadException += Application_ThreadException;
            TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;
        }


        /// <summary>
        /// Handles the ThreadException event of the Application control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="ThreadExceptionEventArgs"/> instance containing the event data.</param>
        /// <remarks>
        /// <para>
        /// Runs on the UI thread, and WinForms continues the application afterwards. The error is therefore
        /// awaited, not waited for: blocking here would deadlock the awaits in the error handler, which
        /// need this very thread to continue.
        /// </para>
        /// <para>
        /// Source inspired by: https://stackify.com/csharp-catch-all-exceptions/
        /// </para>
        /// </remarks>
        private static async void Application_ThreadException(object sender, ThreadExceptionEventArgs e)
        {
            var ex = e.Exception;
            var msg = (ex?.Message == _zeroErrorMessage) ? $" with misleading 'OK' error message" : string.Empty;

            try
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Unexpected thread error{msg}:{Constants.NewLine}", ex);
            }
            catch (Exception reportEx)
            {
                // Last resort; an exception escaping an async void handler would come straight back here.
                Logging.LogError("Failed to report an unexpected thread error.", reportEx);
            }
        }


        /// <summary>
        /// Handles the UnhandledException event of the CurrentDomain control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="UnhandledExceptionEventArgs"/> instance containing the event data.</param>
        /// <remarks>
        /// <para>
        /// The process is terminating and this may run on any thread, so everything here is synchronous:
        /// the error is logged directly, and shown in a plain message box.
        /// </para>
        /// <para>
        /// Source inspired by: https://stackify.com/csharp-catch-all-exceptions/
        /// </para>
        /// </remarks>
        private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var ex = e.ExceptionObject as Exception;
            var msg = (ex?.Message == _zeroErrorMessage) ? $" with misleading 'OK' error message" : string.Empty;
            var text = $"Unexpected fatal unhandled error{msg}:";

            Logging.LogError(text, ex);

            if (e.IsTerminating)
                Logging.LogError(_exceptionLoggingTerminateMessage);

            try
            {
                var details = ex?.Message ?? e.ExceptionObject?.ToString() ?? "(no details)";

                MessageBox.Show($"{text}{Constants.NewLine}{Constants.NewLine}{details}{Constants.NewLine}{Constants.NewLine}"
                    + "The details are in the LyricsFinder error log.", "LyricsFinder", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception)
            {
                // Nothing more can be done; the error is already logged.
            }
        }


        /// <summary>
        /// Handles the UnobservedTaskException event of the TaskScheduler.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="UnobservedTaskExceptionEventArgs"/> instance containing the event data.</param>
        /// <remarks>
        /// Raised when a faulted task that nobody awaited is garbage collected, often long after the fault,
        /// so the error is only logged, not shown.
        /// </remarks>
        private static void TaskScheduler_UnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e)
        {
            Logging.LogError("Unobserved error in a background task:", e.Exception);
            e.SetObserved();
        }


        /// <summary>
        /// Handles the DropDownOpening event of the FileSelectPlaylistMenuItem control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void FileSelectPlaylistMenuItem_DropDownOpeningAsync(object sender, EventArgs e)
        {
            try
            {
                if (_isDesignTime) return;

                await LoadPlaylistMenusAsync();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Keeps the two "Overwrite" check boxes, on the menu bar and on the bottom bar, alike.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        /// <remarks>"Search all" reads <see cref="BottomOverwriteCheckBox"/>. Neither is saved: both start unchecked, so
        /// existing lyrics are never overwritten by mistake.</remarks>
        private void OverwriteCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            var isChecked = ((CheckBoxToolStripItem)sender).Checked;

            // CheckedChanged only fires on a change, so setting the other one ends here
            TopOverwriteCheckBox.Checked = isChecked;
            BottomOverwriteCheckBox.Checked = isChecked;
        }


        /// <inheritdoc />
        /// <remarks>In the plug-in, Media Center shows our window when "LyricsFinder" is selected under
        /// "Services &amp; Plug-ins", but leaves the keyboard focus where it was; see <see cref="FocusGridInPlugin"/>.</remarks>
        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);

            FocusGridInPlugin();
        }


        /// <inheritdoc />
        /// <remarks>Alt+E checks or unchecks "Overwrite" wherever the focus is, as the menu item it replaced did; only
        /// standalone, see <see cref="RemoveAltKeysInPlugin"/>. F5 is File > Reload current playlist besides Alt+R, as
        /// "refresh" in Windows; a menu item has only one shortcut key.</remarks>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!_isDesignTime && _isStandAlone && (keyData == (Keys.Alt | Keys.E)) && BottomOverwriteCheckBox.Enabled)
            {
                BottomOverwriteCheckBox.Checked = !BottomOverwriteCheckBox.Checked;
                return true;
            }

            if (!_isDesignTime && (keyData == Keys.F5) && FileMenuItem.Enabled && FileReloadMenuItem.Enabled)
            {
                FileReloadMenuItem.PerformClick();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }


        /// <summary>
        /// Handles the KeyDown event of the LyricsFinderCore control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="System.Windows.Forms.KeyEventArgs" /> instance containing the event data.</param>
        private async void LyricsFinderCore_KeyDownAsync(object sender, KeyEventArgs e)
        {
            try
            {
                if (_isDesignTime) return;

                if (e.Alt && (e.KeyCode == Keys.F4))
                {
                    e.Handled = false;
                    return;
                }
                else
                    e.Handled = true;

                var dgv = MainGridView;

                if (dgv.SelectedRows.Count < 1) return;

                var selectedRowIndex = (dgv.SelectedRows.Count > 0) ? dgv.SelectedRows[0].Index : -1;
                var colIdx = (int)GridColumnEnum.Lyrics;
                var rowIdx = dgv.SelectedRows[0].Index;

                if (e.KeyCode == Keys.Down)
                {
                    if (selectedRowIndex < dgv.RowCount - 1)
                    {
                        dgv.ClearSelection();
                        dgv.Rows[selectedRowIndex + 1].Selected = true;
                        ScrollDataGrid(dgv.SelectedRows[0].Index);
                    }
                }
                else if (e.KeyCode == Keys.End)
                {
                    dgv.ClearSelection();
                    dgv.Rows[dgv.Rows.Count - 1].Selected = true;
                    ScrollDataGrid(dgv.SelectedRows[0].Index);
                }
                else if (e.KeyCode == Keys.Enter)
                {
                    await PlayOrStopSelectedAsync();
                }
                else if (e.KeyCode == Keys.Home)
                {
                    dgv.ClearSelection();
                    dgv.Rows[0].Selected = true;
                    ScrollDataGrid(dgv.SelectedRows[0].Index);
                }
                else if (_isStandAlone && e.Alt && (e.KeyCode == Keys.L))
                {
                    // Else the menu bar gets Alt+L as an access key, finds none and beeps. The key press is only removed
                    // when this handler returns, so the modal lyrics window is opened afterwards; its message loop
                    // would otherwise pass the key press on first.
                    e.SuppressKeyPress = true;
                    BeginInvoke(new Action(() => ShowLyrics(colIdx, rowIdx)));
                }
                else if (e.KeyCode == Keys.Left)
                {
                    if (McPlayControl != null)
                        await McPlayControl.JumpAsync(true, e.Control);
                }
                else if (e.KeyCode == Keys.Right)
                {
                    if (McPlayControl != null)
                        await McPlayControl.JumpAsync(false, e.Control);
                }
                else if (e.Control && (e.KeyCode == Keys.S))
                {
                    await SaveAllAsync();
                }
                else if ((e.KeyCode == Keys.Space)
                    || (e.Control && (e.KeyCode == Keys.P)))
                {
                    await PlayOrPauseAsync();
                }
                else if (e.KeyCode == Keys.Up)
                {
                    if (selectedRowIndex > 0)
                    {
                        dgv.ClearSelection();
                        dgv.Rows[selectedRowIndex - 1].Selected = true;
                        ScrollDataGrid(dgv.SelectedRows[0].Index);
                    }
                }
                else
                    e.Handled = false;
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the Load event of the LyricsFinderCore control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void LyricsFinderCore_LoadAsync(object sender, EventArgs e)
        {
            try
            {
                if (_isDesignTime) return;

                ShowMcPlayControl(this);
                this.Focus();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the Move event of the LyricsFinderCore control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void LyricsFinderCore_LocationChangedAsync(object sender, EventArgs e)
        {
            try
            {
                if (_isDesignTime) return;

                // PositionAndResizeMcPlayControl();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the Resize event of the LyricsFinderCore control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void LyricsFinderCore_ResizeAsync(object sender, EventArgs e)
        {
            try
            {
                if (_isDesignTime) return;

                ErrorHandling.InitMaxWindowSize(this.Size);

                // PositionAndResizeMcPlayControl();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the ItemClicked event of the ContextMenu control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="ToolStripItemClickedEventArgs"/> instance containing the event data.</param>
        private async void MainContextMenu_ItemClickedAsync(object sender, ToolStripItemClickedEventArgs e)
        {
            try
            {
                if (_isDesignTime) return;

                var rows = MainGridView.SelectedRows;

                if (rows.Count < 1)
                    return;

                var colIdx = (int)GridColumnEnum.Lyrics;
                var rowIdx = rows[0].Index;

                switch (e.ClickedItem.Name)
                {
                    case nameof(ContextClearLyricMenuItem):
                        ClearLyrics(rowIdx);
                        break;

                    case nameof(ContextEditMenuItem):
                        ShowLyrics(colIdx, rowIdx);
                        break;

                    case nameof(ContextPlayPauseMenuItem):
                        await PlayOrPauseAsync();
                        ToolsPlayStartStopButton.SetRunningState(!ToolsPlayStartStopButton.IsRunning);
                        break;

                    case nameof(ContextPlayStopMenuItem):
                        ToolsPlayStartStopButton.Stop();
                        break;

                    case nameof(ContextItemInfoMenuItem):
                        ShowItemInfo();
                        break;

                    default:
                        throw new Exception($"Unknown context menu item \"{e.ClickedItem.Text}\".");
                }
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the Opening event of the ContextMenu control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="CancelEventArgs"/> instance containing the event data.</param>
        private async void MainContextMenu_OpeningAsync(object sender, CancelEventArgs e)
        {
            try
            {
                if (_isDesignTime) return;

                await SetPlayingImagesAndMenusAsync();

                if (MainGridView.SelectedRows.Count < 1)
                {
                    e.Cancel = true;
                    return;
                }
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the CellDoubleClick event of the MainGridView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="DataGridViewCellEventArgs"/> instance containing the event data.</param>
        private async void MainGridView_CellDoubleClickAsync(object sender, DataGridViewCellEventArgs e)
        {
            try
            {
                if (_isDesignTime) return;

                if (e.ColumnIndex != (int)GridColumnEnum.Lyrics)
                    await PlayOrStopSelectedAsync();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the CellFormatting event of the MainGridView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="DataGridViewCellFormattingEventArgs"/> instance containing the event data.</param>
        private async void MainGridView_CellFormattingAsync(object sender, DataGridViewCellFormattingEventArgs e)
        {
            try
            {
                if (_isDesignTime) return;
                if (e.ColumnIndex != (int)GridColumnEnum.Lyrics) return;

                var cell = MainGridView.Rows[e.RowIndex].Cells[e.ColumnIndex];
                var txt = e.Value?.ToString();

                if (txt.IsNullOrEmptyTrimmed()) return;

                if (txt.StringLineCount() > _maxLyricToolTipLines)
                    txt = txt.TruncateStringLines(_maxLyricToolTipLines).Trim() + Constants.NewLine + "...";

                cell.ToolTipText = txt;
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the CellMouseClick event of the MainGridView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="DataGridViewCellMouseEventArgs"/> instance containing the event data.</param>
        private async void MainGridView_CellMouseClickAsync(object sender, DataGridViewCellMouseEventArgs e)
        {
            try
            {
                if (_isDesignTime) return;
                if (LyricsFinderData?.MainData == null) return;
                if ((_lyricForm != null) && _lyricForm.Visible) return;
                if (e.RowIndex < 0) return;

                var rows = MainGridView.Rows;

                if (rows.Count > 1)
                    rows[e.RowIndex].Selected = true;

                if (e.Clicks > 1) return;

                if (e.Button == MouseButtons.Right)
                    MainContextMenu.Show(Cursor.Position, ToolStripDropDownDirection.Default);
                else
                {
                    switch (e.ColumnIndex)
                    {
                        case (int)GridColumnEnum.Artist:
                        case (int)GridColumnEnum.Album:
                        case (int)GridColumnEnum.Title:
                        case (int)GridColumnEnum.Cover:
                            break;

                        case (int)GridColumnEnum.Lyrics:
                            ShowLyrics(e.ColumnIndex, e.RowIndex);
                            break;

                        default:
                            break;
                    }
                }

                _currentMouseColumnIndex = e.ColumnIndex;
                _currentMouseRowIndex = e.RowIndex;
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the CellMouseMove event of the MainGridView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="DataGridViewCellMouseEventArgs"/> instance containing the event data.</param>
        private async void MainGridView_CellMouseMoveAsync(object sender, DataGridViewCellMouseEventArgs e)
        {
            try
            {
                if (_isDesignTime) return;
                if (LyricsFinderData?.MainData == null) return;
                if ((_lyricForm != null) && _lyricForm.Visible && !LyricsFinderData.MainData.MouseMoveOpenLyricsForm) return;
                if ((e.ColumnIndex == (int)GridColumnEnum.Lyrics) && !LyricsFinderData.MainData.MouseMoveOpenLyricsForm) return;
                if ((e.ColumnIndex == _currentMouseColumnIndex) && (e.RowIndex == _currentMouseRowIndex)) return;

                _bitmapForm?.Close();
                _bitmapForm = null;
                _lyricForm?.Close();
                _lyricForm = null;

                switch (e.ColumnIndex)
                {
                    case (int)GridColumnEnum.Artist:
                    case (int)GridColumnEnum.Album:
                    case (int)GridColumnEnum.Title:
                        break;

                    case (int)GridColumnEnum.Cover:
                        _bitmapForm = ShowBitmap(e.ColumnIndex, e.RowIndex);
                        break;

                    case (int)GridColumnEnum.Lyrics:
                        ShowLyrics(e.ColumnIndex, e.RowIndex, LyricsFinderData.MainData.MouseMoveOpenLyricsForm);
                        break;

                    default:
                        break;
                }

                _currentMouseColumnIndex = e.ColumnIndex;
                _currentMouseRowIndex = e.RowIndex;
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the ColumnDisplayIndexChanged event of the MainGridView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="DataGridViewColumnEventArgs"/> instance containing the event data.</param>
        private async void MainGridView_ColumnDisplayIndexChangedAsync(object sender, DataGridViewColumnEventArgs e)
        {
            try
            {
                // Save the columns' display indices
                var colDisplayIndices = new List<int>();

                foreach (DataGridViewColumn col in MainGridView.Columns)
                {
                    colDisplayIndices.Add(col.DisplayIndex);
                }

                LyricsFinderData.MainData.MainGridColumnDisplaySequence = string.Join(",", colDisplayIndices);
                await LyricsFinderData.SaveAsync();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the ColumnHeaderMouseClick event of the MainGridView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="DataGridViewCellMouseEventArgs"/> instance containing the event data.</param>
        private async void MainGridView_ColumnHeaderMouseClickAsync(object sender, DataGridViewCellMouseEventArgs e)
        {
            try
            {
                if (_isDesignTime) return;
                if (LyricsFinderData?.MainData == null) return;

                var rows = MainGridView.Rows;

                for (int i = 0; i < rows.Count; i++)
                {
                    var row = rows[i];
                    var keyCell = row.Cells[(int)GridColumnEnum.Key] as DataGridViewTextBoxCell;
                    var key = (int)(keyCell?.Value ?? -1);

                    if (key == _selectedKey)
                    {
                        row.Selected = true;
                        ScrollDataGrid(row.Index);
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the ColumnWidthChanged event of the MainGridView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="DataGridViewColumnEventArgs"/> instance containing the event data.</param>
        private async void MainGridView_ColumnWidthChangedAsync(object sender, DataGridViewColumnEventArgs e)
        {
            if (LyricsFinderData?.MainData is null) return;

            try
            {
                // Save the columns' widths, unless the columns only follow the width of the window
                var columnWidths = GridColumnWidths.ToText(MainGridView, DeviceDpi);

                if (columnWidths == LyricsFinderData.MainData.MainGridColumnWidths) return;

                LyricsFinderData.MainData.MainGridColumnWidths = columnWidths;
                await LyricsFinderData.SaveAsync();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the MouseEnter event of the MainGridView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void MainGridView_MouseEnterAsync(object sender, EventArgs e)
        {
            try
            {
                this.Focus();
                MainGridView.Focus();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the MouseLeave event of the MainGridView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void MainGridView_MouseLeaveAsync(object sender, EventArgs e)
        {
            try
            {
                if (_isDesignTime) return;
                if (LyricsFinderData?.MainData == null) return;
                if ((_lyricForm != null) && _lyricForm.Visible && !LyricsFinderData.MainData.MouseMoveOpenLyricsForm) return;

                var pt = Cursor.Position;
                var rect = MainGridView.RectangleToScreen(MainGridView.ClientRectangle);

                if (!rect.Contains(pt))
                {
                    _bitmapForm?.Close();
                    _bitmapForm = null;
                    _lyricForm?.Close();
                    _lyricForm = null;
                }
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the Resize event of the MainGridView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void MainGridView_ResizeAsync(object sender, EventArgs e)
        {
#pragma warning disable CS0219 // Variable is assigned but its value is never used
            const int fraction = 6;
#pragma warning restore CS0219 // Variable is assigned but its value is never used

            try
            {
                if (_isDesignTime) return;

                // Set the Artist, Album and Track columns' width to a 5th of the total width
                // The Lyrics column is set to "Fill", so it will adjust itself
                /* Omitted, as we now save the column widths, from v.1.3.3
                MainGridView.Columns[(int)GridColumnEnum.Artist].Width = (int)(MainGridView.Width / (1.5 * fraction));
                MainGridView.Columns[(int)GridColumnEnum.Album].Width = (int)(MainGridView.Width / (1 * fraction));
                MainGridView.Columns[(int)GridColumnEnum.Title].Width = (int)(MainGridView.Width / (1 * fraction));
                */
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the SelectionChanged event of the MainGridView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void MainGridView_SelectionChangedAsync(object sender, EventArgs e)
        {
            try
            {
                if (_isDesignTime) return;
                if ((MainGridView.SelectedRows == null) || (MainGridView.SelectedRows.Count == 0)) return;

                var row = MainGridView.SelectedRows[0];
                var selectedKeyCell = row.Cells[(int)GridColumnEnum.Key] as DataGridViewTextBoxCell;

                _selectedKey = (int)(selectedKeyCell?.Value ?? -1);
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the Tick event of the McStatusTimer control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        /// <remarks>The timer polls Media Center for the playing item, if any, and sets the PlayImage accordingly.</remarks>
        private async void McStatusTimer_TickAsync(object sender, EventArgs e)
        {
            try
            {
                McStatusTimer.Stop();

                if (_isDesignTime) return;

                await SetPlayingImagesAndMenusAsync();

                if (_isOnHandleDestroyedDone) return; // Closed while we waited for Media Center

                // Source: https://blog.cdemi.io/async-waiting-inside-c-sharp-locks/
                await _semaphoreSlim.WaitAsync();

                try
                {
                    var last = LyricsFinderData.MainData.LastMcStatusCheck;
                    var now = DateTime.Now;

                    // If this a new day (local time), we reset the services' daily counters
                    if (now.Date > last.Date)
                    {
                        foreach (var service in LyricsFinderData.LyricServices)
                        {
                            service.HitCountToday = 0;
                            service.RequestCountToday = 0;
                        }
                    }

                    LyricsFinderData.MainData.LastMcStatusCheck = now;
                }
                finally
                {
                    _semaphoreSlim.Release();
                }

                McStatusTimer.Interval = _mcStatusIntervalNormal;
            }
            catch (Exception ex)
            {
                if (_isOnHandleDestroyedDone) return; // Closed while we waited for Media Center

                // We don't bother the user with this error, since MC could just be shut down.
                // Instead we set up the timer interval and try again.
                // Also, we only log the first incident.

                if (McStatusTimer.Interval == _mcStatusIntervalNormal)
                    await ErrorHandling.ErrorLogAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex, _progressPercentage);

                await BlankPlayStatusBitmapsAsync();

                McStatusTimer.Interval = _mcStatusIntervalError;
            }
            finally
            {
                if (!_isOnHandleDestroyedDone)
                {
                    McStatusTimer.Start();

                    GC.Collect();
                }
            }
        }


        /// <summary>
        /// Handles the Click event of the ExitToolStripMenuItem control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void MenuItem_ClickAsync(object sender, EventArgs e)
        {
            var menuName = "Undefined menu";
            var msg = string.Empty;

            try
            {
                if (_isDesignTime) return;

                if (!(sender is ToolStripMenuItem menuItem))
                    throw new Exception($"Unknown sender: \"{sender}\".");
                else
                    menuName = menuItem.Name;

                // Special handling of the select playlist menu
                if (menuName.StartsWith(nameof(FileSelectPlaylistMenuItem), StringComparison.InvariantCultureIgnoreCase))
                {
                    // Ignore any "Select playlist "branch" menu and only accept the "leaf"
                    if (menuItem.DropDownItems.Count > 0)
                        return;

                    // Get the MC playlist and let LyricsFinder know about it
                    await ReloadPlaylistAsync(false, menuName);
                }
                else
                {
                    switch (menuName)
                    {
                        case nameof(FileExitMenuItem):
                            // Only shown standalone; the window's closing asks about unsaved data and saves its place
                            FindForm()?.Close();
                            break;

                        case nameof(FileReloadMenuItem):
                            await ReloadPlaylistAsync(true);
                            break;

                        case nameof(FileSaveMenuItem):
                            await SaveAllAsync();
                            break;

                        case nameof(HelpAboutMenuItem):
                            using (var about = new AboutBox(this))
                                about.ShowDialog(this);
                            break;

                        case nameof(HelpBugReportsMenuItem):
                            System.Diagnostics.Process.Start("https://github.com/hardolf/JRiver.MediaCenter/issues");
                            break;

                        case nameof(HelpReleaseNotesMenuItem):
                            ShowReleaseNotes();
                            break;

                        case nameof(HelpContentsMenuItem):
                            System.Diagnostics.Process.Start("https://github.com/hardolf/JRiver.MediaCenter/wiki/LyricsFinder-User-Manual");
                            break;

                        case nameof(HelpLookForUpdatesMenuItem):
                            await Model.Helpers.Utility.UpdateCheckWithRetriesAsync(EntryAssembly.GetName().Version, this.Size, true);
                            break;

                        case nameof(ToolsLyricServicesMenuItem):
                            using (var lyricsServiceForm = new LyricServiceForm(this, ShowServicesCallbackAsync))
                                lyricsServiceForm.ShowDialog(this);
                            break;

                        case nameof(ToolsOptionsMenuItem):
                            var oldConnectionOptions = GetConnectionOptions();

                            // The window asks whether to use changed values, and only then are they saved
                            using (var frm = new OptionForm("LyricsFinder Options",LyricsFinderData))
                                frm.ShowDialog(this);

                            if (!GetConnectionOptions().Equals(oldConnectionOptions))
                                await ApplyChangedConnectionOptionsAsync();
                            break;

                        case nameof(ToolsPlayJumpAheadLargeMenuItem):
                            await McPlayControl?.JumpAsync(false, true);
                            break;

                        case nameof(ToolsPlayJumpAheadSmallMenuItem):
                            await McPlayControl?.JumpAsync(false, false);
                            break;

                        case nameof(ToolsPlayJumpBackLargeMenuItem):
                            await McPlayControl?.JumpAsync(true, true);
                            break;

                        case nameof(ToolsPlayJumpBackSmallMenuItem):
                            await McPlayControl?.JumpAsync(true, false);
                            break;

                        case nameof(ToolsShowLogMenuItem):
                            Logging.ShowLogDir(this);
                            break;

                        case nameof(ToolsItemInfoMenuItem):
                            ShowItemInfo();
                            break;

                        case nameof(ToolsTestMenuItem):
                            // MessageBox.Show($"{Properties.Settings.Default.McWebServiceUser}", "Menu item selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            break;

                        default:
                            throw new Exception($"Unknown menu item: \"{menuName}\".");
                    }
                }
            }
            catch (Exception ex)
            {
                await StatusMessageAsync($"Error {(msg.IsNullOrEmptyTrimmed() ? msg : msg + " ")}in menu item \"{menuName}\".", true, true);
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex, $"{(msg.IsNullOrEmptyTrimmed() ? msg : msg + " ")}in menu item: \"{menuName}\"");
            }
        }


        /// <summary>
        /// Raises the <see cref="System.Windows.Forms.Control.HandleDestroyed" /> event.
        /// </summary>
        /// <param name="e">An <see cref="System.EventArgs" /> that contains the event data.</param>
        [ComVisible(false)]
        protected override void OnHandleDestroyed(EventArgs e)
        {
            try
            {
                if (!_isDesignTime && !_isOnHandleDestroyedDone)
                {
                    _isOnHandleDestroyedDone = true;

                    // Before anything is disposed. A timer event that is waiting for an answer checks the flag when it continues.
                    McStatusTimer.Stop();
                    ReadyTimer.Stop();
                    UpdateCheckTimer.Stop();

                    _progressPercentage = 0;
#pragma warning disable CS4014 // Because this call is not awaited, execution of the current method continues before the call is completed
                    StatusLogAsync("LyricsFinder for JRiver Media Center closed.");
                    StatusLogAsync(_logHeader + Constants.NewLine);
#pragma warning restore CS4014 // Because this call is not awaited, execution of the current method continues before the call is completed

                    Dispose(true);
                }

                base.OnHandleDestroyed(e);
            }
            catch // (Exception ex)
            {
                // Let's ignore this!
                // ErrorReport(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Stops the selected song if it is the one playing; else plays it, or resumes it if it is paused. Used by a
        /// double-click and Enter in the grid, so they switch to another song instead of only stopping the playing one.
        /// </summary>
        private async Task PlayOrStopSelectedAsync()
        {
            if (ToolsPlayStartStopButton.IsRunning && (_playingKey == _selectedKey))
                ToolsPlayStartStopButton.Stop();
            else
                await PlayOrPauseAsync();
        }


        /// <summary>
        /// Plays the item in the Playing Now list by the selected row index.
        /// </summary>
        public async Task PlayOrPauseAsync()
        {
            var rows = MainGridView.Rows;
            var selectedRows = MainGridView.SelectedRows;

            if (selectedRows.Count < 1)
                return;

            var rowIdx = selectedRows[0].Index;
            var selectedIndexCell = rows[rowIdx].Cells[(int)GridColumnEnum.Index] as DataGridViewTextBoxCell;
            var selectedIndex = (int)(selectedIndexCell?.Value ?? -1);

            // The index is the position in the LyricsFinder playlist, which is only the position in Media Center's
            // Playing Now when the two are the same list (Id 0). Another playlist therefore replaces Playing Now first,
            // so LyricsFinder always plays its own list; a song that is in both lists may sit at another position there.
            var isPlayingNowShown = (_currentLyricsFinderPlaylist == null) || (_currentLyricsFinderPlaylist.Id <= 0);

            if (selectedIndex == _playingIndex)
                await McService.PlayPauseAsync(); // The selected song is the one Media Center plays, found by its key
            else if (isPlayingNowShown)
                await McService.PlayByIndexAsync(selectedIndex);
            else
            {
                // Replace the MC Playing Now list with the current LyricsFinder playlist
                var rsp = await McService.PlayPlaylistAsync(_currentLyricsFinderPlaylist.Id);

                // Play the selected item
                if (rsp.IsOk)
                    await McService.PlayByIndexAsync(selectedIndex);
            }

            await SetPlayingImagesAndMenusAsync();
        }


        /// <summary>
        /// Handles the Tick event of the ReadyTimer control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void ReadyTimer_TickAsync(object sender, EventArgs e)
        {
            var begin = DateTime.Now;

            try
            {
                ReadyTimer.Stop();

                if (_isDesignTime) return;

                // Preload the Media Center playlists.
                await LoadPlaylistMenusAsync();

                var currentPlayListItemIds = new List<int>(_currentLyricsFinderPlaylist.Items.Keys);

                if (McVersion?.Major < 28)
                {
                    // Load all the items' playlist IDs.
                    // This is a long-running operation!
                    // First we clear any old list in order to minimize memory usage
                    ItemsPlayListIds?.Clear();
                    ItemsPlayListIds = null;
                    GC.Collect();

                    if ((!_isStandAlone && LyricsFinderData.MainData.CollectPlaylistInfoOnMcReconnectPlugin)
                        || (_isStandAlone && LyricsFinderData.MainData.CollectPlaylistInfoOnMcReconnectStandalone))
                        ItemsPlayListIds = await _currentUnsortedMcPlaylistsResponse.GetItemsPlaylistsAsync(currentPlayListItemIds, playListTypes, playListPathFilters); 
                }

                // We only use this timer once in each session, when the check is successful, so no need to start it again
                // ReadyTimer.Start();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
            finally
            {
                var duration = DateTime.Now - begin;

                if (!_isOnHandleDestroyedDone
                    && ((!_isStandAlone && LyricsFinderData.MainData.CollectPlaylistInfoOnMcReconnectPlugin)
                        || (_isStandAlone && LyricsFinderData.MainData.CollectPlaylistInfoOnMcReconnectStandalone)))
                    await StatusMessageAsync($"Collected playlists for the current items in {duration:m\\:ss}.", true, true, 10);
            }
        }


        /// <summary>
        /// Handles the Starting event of the StartStopToolStripButton control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="StartStopButtonEventArgs"/> instance containing the event data.</param>
        private async void SearchAllStartStopButton_StartingAsync(object sender, StartStopButtonEventArgs e)
        {
            string msg;

            try
            {
                if (_isDesignTime) return;

                // Checked and asked before the search starts, while the user is still there
                var unusableText = LyricSearch.UnusableServicesText(LyricsFinderData);

                if (unusableText != null)
                    MessageBox.Show(this, unusableText, "No lyric service to search", MessageBoxButtons.OK, MessageBoxIcon.Warning);

                if ((unusableText != null) || !ConfirmSkippedServices())
                {
                    SearchAllStartStopButton.SetRunningState(false);
                    ToolsSearchAllStartStopButton.SetRunningState(false);
                    TopSearchAllStartStopButton.SetRunningState(false);
                    return;
                }

                ToolsSearchAllStartStopButton.Start();
                TopSearchAllStartStopButton.Start();

                // Start the automatic search process job
                _cancellationTokenSource = new CancellationTokenSource();
                await SearchAllProcessAsync(_cancellationTokenSource.Token);
            }
            catch (Exception ex)
            {
                msg = $"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event. ";
                await ErrorHandling.ShowAndLogDetailedErrorHandlerAsync(msg, ex);
            }
            finally
            {
                // UseWaitCursor = false;
            }
        }


        /// <summary>
        /// Handles the Stopping event of the StartStopToolStripButton control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="StartStopButtonEventArgs"/> instance containing the event data.</param>
        private async void SearchAllStartStopButton_StoppingAsync(object sender, StartStopButtonEventArgs e)
        {
            try
            {
                if (_isDesignTime) return;

                ToolsSearchAllStartStopButton.Stop();
                TopSearchAllStartStopButton.Stop();

                _cancellationTokenSource.Cancel();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the Starting event of the ToolsPlayStartStopButton control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="StartStopButtonEventArgs"/> instance containing the event data.</param>
        private async void ToolsPlayStartStopButton_StartingAsync(object sender, StartStopButtonEventArgs e)
        {
            try
            {
                if (_isDesignTime) return;

                await PlayOrPauseAsync();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the Stopping event of the ToolsPlayStartStopButton control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="StartStopButtonEventArgs"/> instance containing the event data.</param>
        private async void ToolsPlayStartStopButton_StoppingAsync(object sender, StartStopButtonEventArgs e)
        {
            try
            {
                if (_isDesignTime) return;

                // Always only stops; a double-click or Enter on another song switches song by PlayOrStopSelectedAsync
                await PlayStopAsync();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the Click event of the Save button on the menu bar: the same as File > Save items to MediaCenter.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void TopSaveButton_Click(object sender, EventArgs e)
        {
            if (_isDesignTime) return;

            FileSaveMenuItem.PerformClick();
        }


        /// <summary>
        /// Handles the Starting event of the search-all button on the menu bar: starts the one at the bottom, which runs
        /// the search.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="StartStopButtonEventArgs"/> instance containing the event data.</param>
        private async void TopSearchAllStartStopButton_StartingAsync(object sender, StartStopButtonEventArgs e)
        {
            try
            {
                if (_isDesignTime) return;

                SearchAllStartStopButton.Start();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the Stopping event of the search-all button on the menu bar: stops the one at the bottom.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="StartStopButtonEventArgs"/> instance containing the event data.</param>
        private async void TopSearchAllStartStopButton_StoppingAsync(object sender, StartStopButtonEventArgs e)
        {
            try
            {
                if (_isDesignTime) return;

                SearchAllStartStopButton.Stop();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the Starting event of the ToolsSearchAllStartStopButton control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="StartStopButtonEventArgs"/> instance containing the event data.</param>
        private async void ToolsSearchAllStartStopButton_StartingAsync(object sender, StartStopButtonEventArgs e)
        {
            try
            {
                if (_isDesignTime) return;

                SearchAllStartStopButton.Start();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the Stopping event of the ToolsSearchAllStartStopButton control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="StartStopButtonEventArgs"/> instance containing the event data.</param>
        private async void ToolsSearchAllStartStopButton_StoppingAsync(object sender, StartStopButtonEventArgs e)
        {
            try
            {
                if (_isDesignTime) return;

                SearchAllStartStopButton.Stop();
            }
            catch (Exception ex)
            {
                await ErrorReportAsync(SharedComponents.Utility.GetActualAsyncMethodName(), ex);
            }
        }


        /// <summary>
        /// Handles the Tick event of the UpdateCheckTimer control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void UpdateCheckTimer_TickAsync(object sender, EventArgs e)
        {
            try
            {
                UpdateCheckTimer.Stop();

                if (_isDesignTime) return;

                // Is it about time for a check?
                var updIntervalDays = LyricsFinderData.MainData.UpdateCheckIntervalDays;
                var daysSinceLast = (DateTime.Now - _lastUpdateCheck).TotalDays;

                if ((updIntervalDays == 0)
                    || ((updIntervalDays > 0) && (daysSinceLast >= updIntervalDays)))
                {
                    var version = Assembly.GetExecutingAssembly().GetName().Version;
                    var isUpdated = await Model.Helpers.Utility.UpdateCheckWithRetriesAsync(version, this.Size);

                    if (!isUpdated)
                        await Model.Helpers.Utility.UpdateCheckWithRetriesAsync(version, this.Size, true);

                    _lastUpdateCheck = DateTime.Now;
                    LyricsFinderData.MainData.LastUpdateCheck = _lastUpdateCheck;
                    await LyricsFinderData.SaveAsync();
                }

                // We only use this timer once in each session, when the check is successful, so no need to start it again
                // UpdateCheckTimer.Start();
            }
            catch // (Exception ex)
            {
                // We ignore this exception for now
                // ErrorReport(SharedComponents.Utility.GetActualAsyncMethodName(), ex);

                if (_isOnHandleDestroyedDone) return;

                UpdateCheckTimer.Interval *= 10;
                UpdateCheckTimer.Start();
            }
        }

    }

}
