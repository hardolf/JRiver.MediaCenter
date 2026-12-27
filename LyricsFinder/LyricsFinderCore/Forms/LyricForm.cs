using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

using MediaCenter.LyricsFinder.Model;
using MediaCenter.LyricsFinder.Model.Helpers;
using MediaCenter.LyricsFinder.Model.LyricServices;
using MediaCenter.McWs;
using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder.Forms
{

    /// <summary>
    /// Form to show the lyrics.
    /// </summary>
    /// <seealso cref="System.Windows.Forms.Form" />
    internal partial class LyricForm : Form
    {

        /***********************************/
        /******* Private class-wide   ******/
        /***** constants and variables *****/
        /***********************************/

        private readonly Action<LyricForm> _callback;
        private CancellationTokenSource _cancellationTokenSource = new CancellationTokenSource();
        private readonly string _initLyric = string.Empty;
        private readonly bool _isSearch = false;
        private readonly bool _isMovedWhenShown;
        private readonly Point _preferredLocation;
        private readonly Size _minimumSizeAtLogicalDpi;
        private readonly Size _maximumSizeAtLogicalDpi;
        private string _undoneTextBoxName; // The name of the text box of the last undo, and its text after it, for redo
        private string _undoneText;
        private string _finalLyric = string.Empty;
        private LyricForm _searchForm = null;
        private readonly List<FoundLyricType> _foundLyricList = new List<FoundLyricType>();
        private readonly McMplItem _mcItem = null;
        private readonly Dictionary<string, int> _serviceCounts = new Dictionary<string, int>();
        private readonly Dictionary<string, TimeSpan> _serviceDurations = new Dictionary<string, TimeSpan>();
        private readonly CultureInfo _initialCulture = Thread.CurrentThread.CurrentCulture;


        /**********************/
        /***** Properties *****/
        /**********************/

        /// <summary>
        /// Gets the lyric.
        /// </summary>
        /// <value>
        /// The lyric.
        /// </value>
        public string Lyric { get; private set; }

        /// <summary>
        /// Gets the lyric cell.
        /// </summary>
        /// <value>
        /// The lyric cell.
        /// </value>
        public DataGridViewTextBoxCell LyricCell { get; private set; }

        private LyricsFinderCore LyricsFinderCore { get; set; }

        private LyricsFinderDataType LyricsFinderData { get; set; }

        private Form OwnerForm { get; set; }

        /// <summary>
        /// Gets the dialog result.
        /// </summary>
        /// <value>
        /// The result.
        /// </value>
        public DialogResult Result { get; private set; }


        /************************/
        /***** Constructors *****/
        /************************/

        /// <summary>
        /// Initializes a new instance of the <see cref="LyricForm"/> class.
        /// </summary>
        protected LyricForm()
        {
            InitializeComponent();
            FlatBars.Apply(LyricFormToolStripContainer); // One flat background colour, as the play control's (Bent, 2026-12-27)
            this.SetFontExplicitly(); // Lets the font follow a move to a display with another scale (2b2i4)

            // net48 DPI workaround: the size limits at 100 %, scaled to each new DPI in OnDpiChanged (1a8m)
            _minimumSizeAtLogicalDpi = MinimumSize.ScaleForDpi(DeviceDpi, SharedComponents.Utility.LogicalDpi);
            _maximumSizeAtLogicalDpi = MaximumSize.ScaleForDpi(DeviceDpi, SharedComponents.Utility.LogicalDpi);

            // net48 workaround: the form's size grip reads the mouse position unsigned, so on a display left of or above
            // the primary one the whole bottom border resizes like the bottom-right corner (1a8t)
            SizeGripStyle = SizeGripStyle.Hide;

            AllowTransparency = false;

            // The window is laid out by docking, from the back of LyricFormPanel's controls to the front: the buttons at
            // the bottom, the item fields at the top, the find panel below them when it is shown, and the lyric in the rest.
            // The first row of the item fields is the room below the menu for Media Center's play control, see
            // PositionAndResizeMcPlayControl (2026-12-25).
            FindReplacePanel.Target = LyricTextBox;
            FindReplacePanel.StatusMessage += FindReplacePanel_StatusMessage;
            FindReplacePanel.Enter += NonSpellChecBox_EnterAsync;
            FindReplacePanel.Leave += NonSpellChecBox_LeaveAsync;

            // The play control is placed from the Help menu item, so it is placed again whenever the menu has been laid out;
            // when the window opens, the menu is laid out only after the first placement (4n2g, 2026-12-25)
            LyricFormMenuStrip.Layout += (s, e) => PositionAndResizeMcPlayControl();
        }


        private static readonly TimeSpan EscapeBounceTime = TimeSpan.FromMilliseconds(500);

        private DateTime _escapeIgnoredUntil = DateTime.MinValue;
        private string _findStatusText = string.Empty;


        /// <summary>
        /// Shows the find panel's messages in the status line, and clears only a message of its own.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="message">The message; empty to clear the last one.</param>
        private void FindReplacePanel_StatusMessage(object sender, string message)
        {
            if ((message.Length > 0) || (LyricFormStatusLabel.Text == _findStatusText))
                LyricFormStatusLabel.Text = message;

            _findStatusText = message;
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="LyricForm" /> class.
        /// </summary>
        /// <param name="ownerForm">The owner form.</param>
        /// <param name="lyricCell">The lyric cell.</param>
        /// <param name="location">The location.</param>
        /// <param name="size">The size.</param>
        /// <param name="callback">The callback.</param>
        /// <param name="lyricsFinderData">The lyrics finder data.</param>
        /// <param name="lyricsFinderCore">The lyrics finder core.</param>
        /// <param name="isSearch">if set to <c>true</c> [is search].</param>
        /// <param name="artist">The artist, only used for search.</param>
        /// <param name="album">The album, only used for search.</param>
        /// <param name="track">The track, only used for search.</param>
        /// <exception cref="ArgumentNullException">lyricCell
        /// or
        /// callback
        /// or
        /// lyricsFinderData</exception>
        internal LyricForm(Form ownerForm, DataGridViewTextBoxCell lyricCell, Point location, Size? size, Action<LyricForm> callback, LyricsFinderDataType lyricsFinderData, LyricsFinderCore lyricsFinderCore, bool isSearch = false, string artist = null, string album = null, string track = null)
            : this()
        {
#pragma warning disable IDE0016 // Use 'throw' expression
            if (lyricCell == null) throw new ArgumentNullException(nameof(lyricCell));
            if (callback == null) throw new ArgumentNullException(nameof(callback));
            if (lyricsFinderData == null) throw new ArgumentNullException(nameof(lyricsFinderData));
#pragma warning restore IDE0016 // Use 'throw' expression

            var lyric = (lyricCell.Value as string)?.LfToCrLf() ?? string.Empty;

            _callback = callback;
            _initLyric = lyric?.Trim() ?? string.Empty;
            _finalLyric = _initLyric;
            _isSearch = isSearch;
            LyricsFinderData = lyricsFinderData;
            LyricsFinderCore = lyricsFinderCore;
            OwnerForm = ownerForm;

            if (size != null)
                Size = size.Value;

            if (isSearch)
                location.Offset(-Size.Width + 10, 0);

            // Before anything below can create the window: on a display with another scale than the one Windows Forms
            // expects, the window is created elsewhere and moved there when it is shown (1a)
            _preferredLocation = location;
            _isMovedWhenShown = this.PlaceForDisplayDpi(location);

            // Create a pseudo MC playlist item for the search
            var row = lyricCell.OwningRow;

            if (isSearch)
            {
                ArtistTextBox.ReadOnly = true;
                AlbumTextBox.ReadOnly = true;
                TrackTextBox.ReadOnly = true;
                LyricTextBox.ReadOnly = true;
                LyricTextBox.BackColor = SystemColors.ControlDark;
                LyricFormTrackBar.Enabled = true;
                LyricFormTrackBar.Visible = true;
                LyricFormTrackBar.Select();
                SearchButton.Enabled = false;
                SearchButton.Visible = false;

                _mcItem = new McMplItem
                {
                    Artist = artist,
                    Album = album,
                    Name = track
                };
            }
            else
            {
                // location.Offset(-Size.Width - 10, -Convert.ToInt32(Size.Height / 2));
                ArtistTextBox.ReadOnly = false;
                AlbumTextBox.ReadOnly = false;
                TrackTextBox.ReadOnly = false;
                LyricTextBox.ReadOnly = false;
                LyricTextBox.Text = _initLyric;
                LyricTextBox.Select();
                LyricFormTrackBar.Enabled = false;
                LyricFormTrackBar.Visible = false;
                SearchButton.Enabled = true;
                SearchButton.Visible = true;

                _mcItem = new McMplItem
                {
                    Artist = row.Cells[(int)GridColumnEnum.Artist].Value as string,
                    Album = row.Cells[(int)GridColumnEnum.Album].Value as string,
                    Name = row.Cells[(int)GridColumnEnum.Title].Value as string
                };

                SetPlayingState(false);

                ToolsPlayStartStopButton.Starting += ToolsPlayStartStopButton_StartingAsync;
                ToolsPlayStartStopButton.Stopping += ToolsPlayStartStopButton_StoppingAsync;

                var installedCultures = LyricTextBox.InstalledCultures;

                foreach (var culture in installedCultures)
                {
                    var name = $"{culture.EnglishName} ({culture.Name})";
                    var item = new ToolStripMenuItem(name, null, MenuItemLanguage_ClickAsync);

                    EditSpellCheckLanguageMenuItem.DropDownItems.Add(item);
                }
            }

            ArtistTextBox.Text = _mcItem.Artist;
            AlbumTextBox.Text = _mcItem.Album;
            TrackTextBox.Text = _mcItem.Name;

            LyricCell = lyricCell;
            LyricTextBox.SelectionStart = 0;
            LyricTextBox.SelectionLength = 0;
            Text = lyricCell.OwningRow.Cells[(int)GridColumnEnum.Title].Value as string;
        }


        /*********************/
        /***** Delegates *****/
        /*********************/

        /// <summary>
        /// Handles the Click event of the CloseButton control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void CloseButton_ClickAsync(object sender, EventArgs e)
        {
            try
            {
                Close();
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the FormClosing event of the LyricForm control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="FormClosingEventArgs"/> instance containing the event data.</param>
        private async void LyricForm_FormClosingAsync(object sender, FormClosingEventArgs e)
        {
            try
            {
                e.Cancel = false;
                _finalLyric = LyricTextBox.Text.Trim();

                if (!_isSearch && (_searchForm != null))
                {
                    _searchForm.Close();
                    _searchForm = null;
                    LyricTextBox.Focus();
                }

                var question = (_isSearch)
                    ? "Selected lyric is different from the old lyric" + Constants.NewLine + "Do you want to use the new selected lyric?"
                    : "Lyric is changed" + Constants.NewLine + "Do you want to use the new lyric?";

                if (_finalLyric == _initLyric)
                    Result = DialogResult.No;
                else if (_isSearch && _finalLyric.IsNullOrEmptyTrimmed())
                    Result = DialogResult.No;
                else
                {
                    Result = MessageBox.Show(this, question, "Lyric changed", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

                    switch (Result)
                    {
                        case DialogResult.Cancel:
                            e.Cancel = true;
                            break;

                        case DialogResult.No:
                            Lyric = _initLyric;
                            break;

                        case DialogResult.Yes:
                            Lyric = _finalLyric;
                            break;

                        default:
                            break;
                    }

                    Thread.CurrentThread.CurrentCulture = _initialCulture;
                    Thread.CurrentThread.CurrentUICulture = _initialCulture;
                    System.Windows.Input.InputLanguageManager.Current.CurrentInputLanguage = _initialCulture;
                }

                _callback(this);

                LyricsFinderData.MainData.LyricFormSize = Size.ScaleForDpi(DeviceDpi, SharedComponents.Utility.LogicalDpi); // Saved at 100 %
                await LyricsFinderData.SaveAsync();
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the KeyDown event of the LyricForm control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="KeyEventArgs"/> instance containing the event data.</param>
        /// <remarks>
        /// Some of the logic compensates for the oddities of the TrackBar (Tab key).
        /// </remarks>
        private async void LyricForm_KeyDownAsync(object sender, KeyEventArgs e)
        {
            try
            {
                e.Handled = false;

                switch (e.KeyCode)
                {
                    case Keys.End:
                        if (LyricsFinderCore.McPlayControl?.Focused ?? false)
                        {
                            await LyricsFinderCore.McPlayControl?.JumpEndAsync();
                            e.Handled = true;
                        }
                        break;

                    case Keys.Escape:
                        _cancellationTokenSource.Cancel();
                        e.Handled = true;

                        // After Esc has hidden the find panel, a bouncing key, a double press or a held key must not also
                        // close the window: Esc is ignored until it has not come for a moment (2026-12-25)
                        var now = DateTime.UtcNow;

                        if (now < _escapeIgnoredUntil)
                        {
                            e.SuppressKeyPress = true;
                            _escapeIgnoredUntil = now + EscapeBounceTime; // A held key keeps repeating
                        }
                        else if (FindReplacePanel.Visible && FindReplacePanel.ContainsFocus)
                        {
                            e.SuppressKeyPress = true; // No beep from the find text box
                            FindReplacePanel.HidePanel();
                            _escapeIgnoredUntil = now + EscapeBounceTime;
                        }
                        else if (_searchForm?.Visible ?? false)
                            _searchForm.Close();
                        else
                            Close();
                        break;

                    case Keys.F3:
                        if (!_isSearch && !e.Control && !e.Alt)
                        {
                            FindReplacePanel.FindNext(!e.Shift);
                            e.Handled = true;
                        }
                        break;

                    case Keys.Home:
                        if (LyricsFinderCore.McPlayControl?.Focused ?? false)
                        {
                            await LyricsFinderCore.McPlayControl?.JumpBeginningAsync();
                            e.Handled = true;
                        }
                        break;

                    case Keys.Left:
                        if (LyricsFinderCore.McPlayControl?.Focused ?? false)
                        {
                            await LyricsFinderCore.McPlayControl?.JumpAsync(true, e.Control);
                            e.Handled = true;
                        }
                        break;

                    case Keys.P:
                        if (e.Control)
                        {
                            if (_isSearch && (OwnerForm is LyricForm ownerForm))
                                ownerForm.ToolsPlayStartStopButton.PerformClick();
                            else
                                ToolsPlayStartStopButton.PerformClick();
                            e.Handled = true;
                        }
                        break;

                    case Keys.Right:
                        if (LyricsFinderCore.McPlayControl?.Focused ?? false)
                        {
                            await LyricsFinderCore.McPlayControl?.JumpAsync(false, e.Control);
                            e.Handled = true;
                        }
                        break;

                    case Keys.Space:
                        if (LyricsFinderCore.McPlayControl?.Focused ?? false)
                        {
                            ToolsPlayStartStopButton.PerformClick();
                            e.Handled = true;
                        }
                        break;

                    case Keys.Tab:
                        if (e.Control)
                        {
                            if (FindReplacePanel.Visible)
                            {
                                if (FindReplacePanel.ContainsFocus)
                                    LyricTextBox.Focus();
                                else
                                    FindReplacePanel.FocusFindText();
                                e.Handled = true;
                            }
                            else if ((_searchForm != null) && _searchForm.CanFocus)
                            {
                                _searchForm.Focus();
                                e.Handled = true;
                            }
                            else if ((OwnerForm != null) && OwnerForm.CanFocus)
                            {
                                OwnerForm.Focus();
                                e.Handled = true;
                            }
                        }
                        else if (_isSearch && ArtistTextBox.Focused && e.Shift)
                        {
                            CloseButton.Focus();
                            e.Handled = true;
                        }
                        else if (_isSearch && CloseButton.Focused && !e.Shift)
                        {
                            ArtistTextBox.Focus();
                            e.Handled = true;
                        }
                        else if (_isSearch && LyricFormTrackBar.Focused)
                        {
                            if (e.Shift)
                            {
                                LyricTextBox.Focus();
                                e.Handled = true;
                            }
                            else
                            {
                                CloseButton.Focus();
                                e.Handled = true;
                            }
                        }
                        else if (!_isSearch && LyricsFinderCore.McPlayControl.Focused)
                        {
                            if (e.Shift)
                            {
                                CloseButton.Focus();
                                e.Handled = true;
                            }
                            else
                            {
                                ArtistTextBox.Focus();
                                e.Handled = true;
                            }
                        }
                        break; // case Keys.Tab end

                    default:
                        break;
                }
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Logs where the window is and whether it is visible, at debug level.
        /// </summary>
        /// <param name="what">What happened to the window, e.g. "shown".</param>
        /// <remarks>Added for a lyrics window that opened invisibly in the plug-in (1.4.1).</remarks>
        private async Task LogWindowStateAsync(string what)
        {
            try
            {
                var screen = Screen.FromControl(this);
                var ownerHandle = (Owner != null) ? Owner.Handle : IntPtr.Zero;

                await Logging.LogAsync(0, $"Lyrics window {what}: bounds {Bounds}, visible {Visible}, state {WindowState}, "
                    + $"start position {StartPosition}, opacity {Opacity}, DPI {DeviceDpi}, screen {screen.DeviceName} {screen.Bounds}, "
                    + $"owner form {Owner?.Name ?? "none"} 0x{ownerHandle.ToInt64():X}, handle 0x{Handle.ToInt64():X}, "
                    + $"thread {Thread.CurrentThread.ManagedThreadId} ({Thread.CurrentThread.GetApartmentState()}), "
                    + $"sync context {SynchronizationContext.Current?.GetType().Name ?? "none"}.", true);
            }
            catch (Exception ex)
            {
                await Logging.LogAsync(0, $"Lyrics window {what}: the state could not be logged: {ex.Message}", true);
            }
        }


        /// <inheritdoc />
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            // net48 DPI workaround: hidden before it is destroyed, as a dialog is, since a visible window shows the DPI
            // changes it gets while its WPF part is torn down, a flicker of wrong sizes (1a7g)
            Hide();

            base.OnFormClosed(e);
        }


        /// <summary>
        /// Handles the Load event of the LyricForm control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void LyricForm_LoadAsync(object sender, EventArgs e)
        {
            var msg = string.Empty;

            try
            {
                msg = $"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event. ";

                ButtonIcons.Apply(ToolsPlayStartStopButton, ButtonIcons.Kind.Play, ButtonIcons.Kind.Pause, DeviceDpi);

                // The saved size is at 100 %; now the window knows the DPI of the display it is on (point 5)
                if (!_isSearch)
                    Size = LyricsFinderData.MainData.LyricFormSize.ScaleForDpi(SharedComponents.Utility.LogicalDpi, DeviceDpi);
                else if (_isMovedWhenShown && (OwnerForm != null))
                    Size = OwnerForm.Size.ScaleForDpi(OwnerForm.DeviceDpi, DeviceDpi); // Until the move scales it back (1a10a)

                var requestedBounds = new Rectangle(_preferredLocation, Size);

                if (!_isMovedWhenShown)
                    PlaceWindow();

                BringToFront();
                await LogWindowStateAsync($"loaded, requested {requestedBounds}, moved when shown: {_isMovedWhenShown}");
                Shown += async (s, ev) => await LogWindowStateAsync("shown");

                if (_isSearch)
                {
                    UseWaitCursor = true;
                    LyricTextBox.UseWaitCursor = true;
                    LyricFormStatusLabel.Text = "Searching...";

                    // LyricFormTimer.Start();
                    try
                    {
                        await SearchAsync();
                    }
                    finally
                    {
                        if (LyricFormTrackBar.CanFocus)
                            LyricFormTrackBar.Focus();
                    }
                }
                else
                {
                    LyricsFinderCore.ShowMcPlayControl(this);

                    if (LyricTextBox.CanFocus)
                        LyricTextBox.Focus();
                }

                if (_cancellationTokenSource.IsCancellationRequested)
                    LyricFormStatusLabel.Text = "Search canceled.";

                SetMenuStates();
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogDetailedErrorHandlerAsync(msg, ex);
                Close();
            }
            finally
            {
                UseWaitCursor = false;
                LyricTextBox.UseWaitCursor = false;
            }
        }


        /// <summary>
        /// Handles the MouseEnterAsync event of some of the LyricForm controls.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void LyricForm_MouseEnterAsync(object sender, EventArgs e)
        {
            try
            {
                this.Focus();
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the PreviewKeyDownAsync event of the LyricFormTrackBar control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="PreviewKeyDownEventArgs"/> instance containing the event data.</param>
        private async void LyricFormTrackBar_PreviewKeyDownAsync(object sender, PreviewKeyDownEventArgs e)
        {
            try
            {
                switch (e.KeyCode)
                {
                    case Keys.Tab:
                        e.IsInputKey = true;
                        break;
                }
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the Scroll event of the LyricTrackBar control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void LyricFormTrackBar_ScrollAsync(object sender, EventArgs e)
        {
            try
            {
                if (_foundLyricList.Count == 0) return;

                var foundLyric = _foundLyricList[LyricFormTrackBar.Value];
                var serviceName = foundLyric.Service.Credit.ServiceName;

                LyricTextBox.Text = foundLyric.ToString();
                LyricTextBox.Select(0, 0);
                LyricTextBox.SelectionLength = 0;

                Lyric = LyricTextBox.Text;
                LyricFormFoundStatusLabel.Text = GetServiceText(serviceName, foundLyric.IsOtherArtist);
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the KeyDown event of the LyricTextBox control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="KeyEventArgs"/> instance containing the event data.</param>
        private async void LyricTextBox_KeyDownAsync(object sender, KeyEventArgs e)
        {
            try
            {
                e.Handled = false;

                if (e.Control)
                {
                    switch (e.KeyCode)
                    {
                        case Keys.A:
                            EditSelectAllMenuItem.PerformClick();
                            e.Handled = true;
                            break;

                        case Keys.C:
                        case Keys.V:
                        case Keys.X:
                        case Keys.Y:
                        case Keys.Z:
                            e.Handled = true;
                            break;

                        default:
                            OnKeyDown(e);
                            break;
                    }
                }
                else if (e.KeyCode == Keys.Delete)
                {
                    e.Handled = true;
                    //EditDeleteMenuItem.PerformClick();
                }
                else
                    OnKeyDown(e);
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the Click event of the MenuItem control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void MenuItem_ClickAsync(object sender, EventArgs e)
        {
            var menuName = "Undefined menu";

            try
            {
                if (sender is ToolStripMenuItem menuItem)
                    menuName = menuItem.Name;
                else
                    throw new Exception($"Unknown sender: \"{sender}\".");

                // Edit menu

                if (menuName.StartsWith("Edit", StringComparison.InvariantCultureIgnoreCase))
                {
                    var focusedControl = SharedComponents.Utility.GetFocusedControl(this);

                    if ((menuName == nameof(EditFindMenuItem)) || (menuName == nameof(EditReplaceMenuItem)))
                    {
                        FindReplacePanel.ShowPanel(menuName == nameof(EditReplaceMenuItem));
                    }
                    else if (((menuName == nameof(EditUndoMenuItem)) || (menuName == nameof(EditRedoMenuItem)))
                        && FindReplacePanel.ContainsFocus && !(focusedControl is TextBox))
                    {
                        // With a button of the find panel focused, e.g. "Replace", undo and redo work in the lyric, as in
                        // Visual Studio Code; in the panel's text boxes undo and redo work on their own typing, as below
                        // (2026-12-25)
                        if (menuName == nameof(EditUndoMenuItem))
                        {
                            if (LyricTextBox.CanUndo)
                                LyricTextBox.Undo();
                        }
                        else if (LyricTextBox.CanRedo)
                            LyricTextBox.Redo();
                    }
                    else if (focusedControl is TextBox)
                    {
                        var txt = focusedControl as TextBox;

                        switch (menuName)
                        {
                            case nameof(EditMenuItem):
                                break;

                            case nameof(EditCopyMenuItem):
                                txt.Copy();
                                break;

                            case nameof(EditCutMenuItem):
                                txt.Cut();
                                break;

                            case nameof(EditDeleteMenuItem):
                                if (txt.SelectionLength < 1)
                                    txt.SelectionLength = 1;
                                txt.Cut();
                                break;

                            case nameof(EditPasteMenuItem):
                                // Determine if there is any text in the Clipboard to paste into the text box.
                                if (Clipboard.GetDataObject().GetDataPresent(DataFormats.Text) == true)
                                    txt.Paste();
                                break;

                            case nameof(EditRedoMenuItem):
                                // A Windows Forms text box has no redo, but after an undo its buffer holds the undone
                                // change, so one more undo redoes it; only while the text is as the undo left it (2026-12-26)
                                if ((txt.Name == _undoneTextBoxName) && (txt.Text == _undoneText) && txt.CanUndo)
                                {
                                    txt.Undo();
                                    _undoneTextBoxName = null;
                                }
                                break;

                            case nameof(EditSelectAllMenuItem):
                                txt.SelectAll();
                                break;

                            case nameof(EditTrimMenuItem):
                                txt.Text = txt.Text.Trim();
                                break;

                            case nameof(EditUndoMenuItem):
                                // A second undo does nothing, as before; the buffer is kept for redo (2026-12-26)
                                if (txt.CanUndo && !((txt.Name == _undoneTextBoxName) && (txt.Text == _undoneText)))
                                {
                                    txt.Undo();
                                    _undoneTextBoxName = txt.Name;
                                    _undoneText = txt.Text;
                                }
                                break;

                            default:
                                throw new Exception($"Unknown menu item: \"{menuName}\".");
                        }
                    }
                    else if (focusedControl is SpellBox)
                    {
                        var txt = LyricTextBox;

                        // Store the state
                        var selectionLength = txt.SelectionLength;
                        var selectionStart = txt.SelectionStart;

                        switch (menuName)
                        {
                            case nameof(EditMenuItem):
                                break;

                            case nameof(EditAmpersandCorrectionMenuItem):
                                if (DoTextOperationQuestion(true))
                                    txt.SetSelectionText(SelectionOperation.AmpersandCorrection);
                                break;

                            case nameof(EditCopyMenuItem):
                                txt.Copy();
                                break;

                            case nameof(EditCutMenuItem):
                                txt.Cut();
                                break;

                            case nameof(EditDeleteMenuItem):
                                txt.SetSelectionText(SelectionOperation.Cut);
                                break;

                            case nameof(EditLowerCaseMenuItem):
                                if (DoTextOperationQuestion(true))
                                    txt.SetSelectionText(SelectionOperation.LowerCase);
                                break;

                            case nameof(EditPasteMenuItem):
                                // Determine if there is any text in the Clipboard to paste into the text box.
                                if (Clipboard.GetDataObject().GetDataPresent(DataFormats.Text) == true)
                                    txt.Paste();
                                break;

                            case nameof(EditProperCaseMenuItem):
                                if (DoTextOperationQuestion(true))
                                    txt.SetSelectionText(SelectionOperation.ProperCase);
                                break;

                            case nameof(EditRemoveDoubleLineEndingsMenuItem):
                                if (DoTextOperationQuestion(true))
                                    txt.SetSelectionText(SelectionOperation.RemoveDoubleLineEndings);
                                break;

                            case nameof(EditRemoveExcessSpacesAndLineEndingsMenuItem):
                                if (DoTextOperationQuestion(true))
                                    txt.SetSelectionText(SelectionOperation.RemoveExcessSpacesAndLineEndings);
                                break;

                            case nameof(EditSelectAllMenuItem):
                                txt.SelectAll();
                                break;

                            case nameof(EditSentenceCaseMenuItem):
                                if (DoTextOperationQuestion(true))
                                    txt.SetSelectionText(SelectionOperation.SentenceCase);
                                break;

                            case nameof(EditTitleCaseMenuItem):
                                if (DoTextOperationQuestion(true))
                                    txt.SetSelectionText(SelectionOperation.TitleCase);
                                break;

                            case nameof(EditToggleSpellCheckMenuItem):
                                SetOrToggleSpellCheck();
                                break;

                            case nameof(EditTrimMenuItem):
                                if (DoTextOperationQuestion(true))
                                    txt.SetSelectionText(SelectionOperation.Trim);
                                break;

                            case nameof(EditUpperCaseMenuItem):
                                if (DoTextOperationQuestion(true))
                                    txt.SetSelectionText(SelectionOperation.UpperCase);
                                break;

                            case nameof(EditUndoMenuItem):
                                if (txt.CanUndo)
                                    txt.Undo();
                                break;

                            case nameof(EditRedoMenuItem):
                                if (txt.CanRedo)
                                    txt.Redo();
                                break;

                            default:
                                throw new Exception($"Unknown menu item: \"{menuName}\".");
                        }

                        // Restore the state
                        txt.SelectionStart = selectionStart;
                        txt.SelectionLength = selectionLength;
                    }
                }

                // Help and Tools menus

                else if (menuName.StartsWith("Help", StringComparison.InvariantCultureIgnoreCase)
                    || menuName.StartsWith("Tools", StringComparison.InvariantCultureIgnoreCase))
                {
                    switch (menuName)
                    {
                        case nameof(HelpMenuItem):
                        case nameof(ToolsMenuItem):
                            break;

                        // Help menu

                        case nameof(HelpHelpMenuItem):
                            System.Diagnostics.Process.Start("https://github.com/hardolf/JRiver.MediaCenter/wiki/Lyrics-Window");
                            break;

                        // Tools menu

                        case nameof(ToolsSearchMenuItem):
                            SearchButton.PerformClick();
                            break;

                        case nameof(ToolsItemInfoMenuItem):
                            LyricsFinderCore.ShowItemInfo();
                            break;

                        case nameof(ToolsPlayJumpAheadLargeMenuItem):
                            await LyricsFinderCore?.McPlayControl?.JumpAsync(false, true);
                            break;

                        case nameof(ToolsPlayJumpBackLargeMenuItem):
                            await LyricsFinderCore?.McPlayControl?.JumpAsync(true, true);
                            break;

                        default:
                            throw new Exception($"Unknown menu item: \"{menuName}\".");
                    }
                }
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the ClickAsync event of the MenuItem (Language) control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void MenuItemLanguage_ClickAsync(object sender, EventArgs e)
        {
            string itemText;

            try
            {
                if (!(sender is ToolStripMenuItem menuItem))
                    throw new Exception($"Unknown sender: \"{sender}\".");
                else
                    itemText = menuItem.Text;

                var idx1 = itemText.LastIndexOf('(');
                var idx2 = itemText.LastIndexOf(')');

                if ((idx1 < 0) || (idx2 <= idx1))
                    throw new Exception($"Improper format of language menu item \"{itemText}\".");

                var cultureName = itemText.Substring(idx1 + 1, idx2 - idx1 - 1);
                var culture = new CultureInfo(cultureName, true);

                Thread.CurrentThread.CurrentCulture = culture;
                Thread.CurrentThread.CurrentUICulture = culture;
                System.Windows.Input.InputLanguageManager.Current.CurrentInputLanguage = culture;

                SetOrToggleSpellCheck(true);
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the Enter event of the controls other than the SpellBox.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void NonSpellChecBox_EnterAsync(object sender, EventArgs e)
        {
            try
            {
                SetMenuStates();
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the Leave event of the controls other than the SpellBox.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void NonSpellChecBox_LeaveAsync(object sender, EventArgs e)
        {
            try
            {
                SetMenuStates();
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the Click event of the SearchButton control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void SearchButton_ClickAsync(object sender, EventArgs e)
        {
            try
            {
                // No search window opens when no lyric service can be used
                var unusableText = LyricSearch.UnusableServicesText(LyricsFinderData);

                if (unusableText != null)
                {
                    MessageBox.Show(this, unusableText, "No lyric service to search", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                // Create a pseudo MC playlist item for the search
                var row = LyricCell.OwningRow;

                if (_searchForm != null)
                    _searchForm.Close();

                _searchForm = new LyricForm(this, LyricCell, Location, Size, SearchLyricCallbackAsync, LyricsFinderData, LyricsFinderCore, true, ArtistTextBox.Text, AlbumTextBox.Text, TrackTextBox.Text);
                _searchForm.Show(this);
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Lyric search callback routine.
        /// </summary>
        /// <param name="lyricForm">The lyric form.</param>
        /// <exception cref="Exception">Unknown DialogResult: \"{lyricForm.Result}\".</exception>
        private async void SearchLyricCallbackAsync(LyricForm lyricForm)
        {
            try
            {
                if (!_isSearch && (_searchForm != null))
                {
                    LyricTextBox.Select();

                    switch (lyricForm.Result)
                    {
                        case DialogResult.Cancel:
                        case DialogResult.No:
                            break;

                        case DialogResult.Yes:
                            LyricTextBox.Text = _searchForm.Lyric;
                            break;

                        default:
                            LyricTextBox.Select();
                            throw new Exception($"Unknown DialogResult: \"{lyricForm.Result}\".");
                    }

                    _searchForm = null;
                }
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the Starting event of the ToolsPlayStartStopButton control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="StartStopButtonEventArgs"/> instance containing the event data.</param>
        /// <exception cref="NotImplementedException"></exception>
        private async void ToolsPlayStartStopButton_StartingAsync(object sender, StartStopButtonEventArgs e)
        {
            try
            {
                await LyricsFinderCore.PlayOrPauseAsync();
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the Stopping event of the ToolsPlayStartStopButton control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="StartStopButtonEventArgs"/> instance containing the event data.</param>
        /// <exception cref="NotImplementedException"></exception>
        private async void ToolsPlayStartStopButton_StoppingAsync(object sender, StartStopButtonEventArgs e)
        {
            try
            {
                await LyricsFinderCore.PlayOrPauseAsync();
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /**************************/
        /***** Misc. routines *****/
        /**************************/

        /// <summary>
        /// If the text box selection is empty, asks the user if the operation should be done on all text.
        /// </summary>
        /// <param name="isAllTextAsked">if set to <c>true</c> and the selected text is empty, all-text question should be asked; else it is not asked.</param>
        /// <returns>
        ///   <c>true</c>, if the operation should be done; else <c>false</c>.
        /// </returns>
        private bool DoTextOperationQuestion(bool isAllTextAsked = false)
        {
            var ret = (LyricTextBox.SelectedText.Length > 0);

            if (!ret && isAllTextAsked)
            {
                ret = (DialogResult.Yes == MessageBox.Show(this, "No text is selected." + Constants.NewLine
                    + "Do you want to do this on all text?"
                    , "No text is selected", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1));

                if (ret)
                    LyricTextBox.SelectAll();
            }

            return ret;
        }


        /// <summary>
        /// Gets a duration as whole seconds, "1 second" in the singular and "seconds" otherwise, also for 0.
        /// </summary>
        /// <param name="duration">The duration.</param>
        /// <returns>The duration text, e.g. "2 seconds".</returns>
        private static string GetSecondsText(TimeSpan duration)
        {
            // Round as the number is shown, so the form agrees with it: 0.6 seconds is "1 second"
            var seconds = Math.Round(duration.TotalSeconds, MidpointRounding.AwayFromZero);
            var secondStr = (seconds == 1) ? "second" : "seconds";

            return $"{seconds:###,##0} {secondStr}";
        }


        /// <summary>
        /// Gets the service count.
        /// </summary>
        /// <param name="serviceName">Name of the service.</param>
        /// <param name="isOtherArtist">if set to <c>true</c> the lyric shown is by another artist, which the text says, as
        /// the lyrics by the right artist come first, from all the services, and then those by other artists.</param>
        /// <returns>Hit count of the specified service.</returns>
        private string GetServiceText(string serviceName, bool isOtherArtist)
        {
            var count = _serviceCounts.First(s => s.Key == serviceName).Value;
            var lyricStr = (count == 1) ? "lyric" : "lyrics";
            var duration = _serviceDurations.First(s => s.Key == serviceName).Value;
            var otherArtistStr = isOtherArtist ? " - other artist" : string.Empty;
            var ret = $"Source: {serviceName}{otherArtistStr} ({count} {lyricStr} found in {GetSecondsText(duration)})";

            return ret;
        }


        /// <summary>
        /// Places the search window beside its owner, the lyrics window, so that the old and the new lyric can be compared.
        /// Everything is placed on the owner's screen: to the left of the owner if there is room, else to the right;
        /// else the search window goes to the left edge and the owner is moved in beside it; and only when the screen
        /// is too narrow for both, the search window is centered on the screen.
        /// </summary>
        private void PlaceBesideOwner()
        {
            // The windows overlap a little, as before, because of their invisible borders
            const int overlap = 10;

            var owner = OwnerForm.Bounds;
            var wa = Screen.FromControl(OwnerForm).WorkingArea;
            var top = Math.Max(wa.Top, Math.Min(owner.Top, wa.Bottom - Height));
            var leftX = owner.Left - Width + overlap;
            var rightX = owner.Right - overlap;

            if (leftX >= wa.Left)
                Location = new Point(leftX, top);
            else if (rightX + Width <= wa.Right)
                Location = new Point(rightX, top);
            else if (Width + owner.Width - overlap <= wa.Width)
            {
                Location = new Point(wa.Left, top);
                OwnerForm.Left = wa.Left + Width - overlap;
            }
            else
                Location = new Point(wa.Left + ((wa.Width - Width) / 2), wa.Top + ((wa.Height - Height) / 2));
        }


        /// <summary>
        /// Places the window where it was the last time, or the search window beside its owner, the same size.
        /// </summary>
        private void PlaceWindow()
        {
            if (_isSearch && (OwnerForm != null))
            {
                Size = OwnerForm.Size; // Both windows the same size (1a10b)
                PlaceBesideOwner();
            }
            else
                this.SetFormLocationAndSize(Location, Size);
        }


        /// <inheritdoc />
        /// <remarks>
        /// A window created on another display than its own is moved there now, when it is visible: Windows then sends the
        /// real DPI messages, and Windows Forms and WPF scale it (1a).
        /// </remarks>
        // net48 DPI workaround: the window is moved to its display when it is visible, see PlaceForDisplayDpi
        protected override void OnShown(EventArgs e)
        {
            if (_isMovedWhenShown)
            {
                Location = _preferredLocation;

                // The saved size again, as the scaling on the move may be a pixel or two off
                if (!_isSearch)
                    Size = LyricsFinderData.MainData.LyricFormSize.ScaleForDpi(SharedComponents.Utility.LogicalDpi, DeviceDpi);

                PlaceWindow();
            }

            base.OnShown(e);
        }


        /// <inheritdoc />
        /// <remarks>
        /// Scales the size limits before Windows Forms sets the new size, as it does not scale them itself (1a8),
        /// and places the play control again after Windows Forms has scaled the window to the new display.
        /// </remarks>
        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));

            // Every font and size change during a DPI change lays out the window and its panels again, which took over a
            // second with the docked, content-sized layout: so the layout waits until the change is done, and the window
            // and then each panel inside it are laid out once (1h5, 2026-12-26)
            var containers = GetLayoutContainers(this);

            foreach (var container in containers)
                container.SuspendLayout();

            try
            {
                OnDpiChangedCore(e);
            }
            finally
            {
                // Outer first: each panel then lays itself out once, in its final size
                foreach (var container in containers)
                    container.ResumeLayout(true);
            }
        }


        /// <summary>
        /// Gets a control and each control inside it that holds other controls, outer ones before the controls inside them.
        /// </summary>
        /// <param name="root">The control.</param>
        /// <returns>The containers, the root first.</returns>
        private static List<Control> GetLayoutContainers(Control root)
        {
            var ret = new List<Control>();
            var queue = new Queue<Control>();

            queue.Enqueue(root);

            while (queue.Count > 0)
            {
                var control = queue.Dequeue();

                if ((control == root) || (control.Controls.Count > 0))
                    ret.Add(control);

                foreach (Control child in control.Controls)
                    queue.Enqueue(child);
            }

            return ret;
        }


        private void OnDpiChangedCore(DpiChangedEventArgs e)
        {
            // net48 DPI workaround: the size limits, before and after Windows Forms' own handling (1a8m)
            this.ScaleSizeLimitsForDpi(_minimumSizeAtLogicalDpi, _maximumSizeAtLogicalDpi, e.DeviceDpiNew);

            base.OnDpiChanged(e);

            this.ScaleSizeLimitsForDpi(_minimumSizeAtLogicalDpi, _maximumSizeAtLogicalDpi, e.DeviceDpiNew);

            SharedComponents.Utility.ScaleToolStripItemFontsForDpi(this, e.DeviceDpiOld, e.DeviceDpiNew);

            // net48 DPI workaround: the play menu item has a fixed size, which Windows Forms does not scale (1a25)
            ToolsPlayStartStopButton.Size = ToolsPlayStartStopButton.Size.ScaleForDpi(e.DeviceDpiOld, e.DeviceDpiNew);
            ButtonIcons.Apply(ToolsPlayStartStopButton, ButtonIcons.Kind.Play, ButtonIcons.Kind.Pause, e.DeviceDpiNew);

            PositionAndResizeMcPlayControl();

            // Once more after the menu has been laid out with its new font
            if (IsHandleCreated)
                BeginInvoke(new Action(PositionAndResizeMcPlayControl));
        }


        /// <summary>
        /// Resizes the Media Center play control.
        /// </summary>
        public void PositionAndResizeMcPlayControl()
        {
            // Only this window's own play control; a search window has none, and LyricsFinderCore is not set before the
            // constructor with parameters has run
            if ((LyricsFinderCore?.McPlayControl == null) || (LyricsFinderCore.McPlayControl.Parent != this)) return;

            var margin = LogicalToDeviceUnits(4);

            var refCtl = HelpMenuItem;
            // var refScreenLocation = refCtl.PointToScreen(refCtl.Location);
            var leftOffset = refCtl.Bounds.Right + margin; // From the right edge, which follows the font of the menu
            //var left = refScreenLocation.X + leftOffset;
            //var top = refScreenLocation.Y;
            var left = leftOffset;
            var top = refCtl.Bounds.Y;
            var width = LyricFormMenuStrip.Width - leftOffset;
            var height = LyricFormMenuStrip.Height + (int)LyricParmsPanel.RowStyles[0].Height;

            // MessageBox.Show($"left={left} top={top} width={width} height={height}", "Test");

            LyricsFinderCore.McPlayControl.Left = left;
            LyricsFinderCore.McPlayControl.Top = top;
            LyricsFinderCore.McPlayControl.Width = width;
            LyricsFinderCore.McPlayControl.Height = height;
            LyricsFinderCore.McPlayControl.TabIndex = 2;
            LyricsFinderCore.McPlayControl.TabStop = false;
        }


        /// <summary>
        /// Searches this instance.
        /// </summary>
        /// <returns></returns>
        private async Task SearchAsync()
        {
            var begin = DateTime.Now;
            var lyricExceptions = new List<Exception>();

            // Clear list and search for all the lyrics in each lyric service
            _foundLyricList.Clear();

            // The page each service is fetching, in the order they first reported. Progress<T> calls back on the UI thread,
            // as it is created there; a report still queued when the search is over is ignored, so it cannot hide the result.
            var pageProgresses = new List<LyricPageProgress>();
            var isSearching = true;
            var pageProgress = new Progress<LyricPageProgress>(p =>
            {
                if (!isSearching) return;

                var index = pageProgresses.FindIndex(x => x.ServiceName == p.ServiceName);

                if (index < 0)
                    pageProgresses.Add(p);
                else
                    pageProgresses[index] = p;

                LyricFormStatusLabel.Text = LyricPageProgress.Text(pageProgresses);
            });

            _cancellationTokenSource = new CancellationTokenSource();
            List<AbstractLyricService> resultServices;

            try
            {
                resultServices = await LyricSearch.SearchAsync(LyricsFinderData, _mcItem, lyricExceptions, _cancellationTokenSource.Token, true, null, pageProgress).ConfigureAwait(true);
            }
            finally
            {
                isSearching = false;
            }

            // Process the results
            foreach (var service in resultServices)
            {
                if (service.LyricResult != LyricsResultEnum.Found) continue;

                _serviceCounts.Add(service.Credit.ServiceName, service.FoundLyricList.Count);
                _serviceDurations.Add(service.Credit.ServiceName, (service.LastSearchStop - service.LastSearchStart));

                foreach (var foundLyric in service.FoundLyricList)
                {
                    _foundLyricList.Add(foundLyric);
                }
            }

            // The lyrics by the right artist first, otherwise in the order of the services
            var sortedLyrics = _foundLyricList.OrderBy(l => l.IsOtherArtist).ToList();

            _foundLyricList.Clear();
            _foundLyricList.AddRange(sortedLyrics);

            // Set the trackbar and call the Scroll event handler to initialize the text box
            LyricFormTrackBar.Maximum = _foundLyricList.Count - 1;
            LyricFormTrackBar_ScrollAsync(this, new EventArgs());

            var end = DateTime.Now;
            var lyricStr = (_foundLyricList.Count == 1) ? "lyric" : "lyrics";

            LyricFormStatusLabel.Text = $"{_foundLyricList.Count} {lyricStr} found total in {GetSecondsText(end - begin)}";

            foreach (var service in LyricsFinderData.ActiveLyricServices.Where(s => s.MissingSettingText != null))
            {
                LyricFormStatusLabel.Text += $" - {service.Credit.ServiceName} skipped, {service.MissingSettingText}";
            }

            if (lyricExceptions.Count > 0)
            {
                // All the failures are shown, not just the first one.
                var lyricException = (lyricExceptions.Count == 1)
                    ? lyricExceptions.First()
                    : new AggregateException(lyricExceptions);

                await ErrorHandling.ShowAndLogDetailedErrorHandlerAsync("A lyric service failed.", lyricException);
            }
        }


        /// <summary>
        /// Set or toggle the spell checking feature on or off.
        /// </summary>
        /// <param name="enable">if set to null, toggle the state on/off; else set it to the <c>enable</c> state.</param>
        private void SetOrToggleSpellCheck(bool? enable = null)
        {
            try
            {
                SuspendLayout();

                var txt = LyricTextBox.Text;

                LyricTextBox.Text = string.Empty;
                LyricTextBox.SpellCheckEnabled = enable ?? !LyricTextBox.SpellCheckEnabled;

                LyricTextBox.SpellCheckEnabled = !LyricTextBox.SpellCheckEnabled;
                LyricTextBox.SpellCheckEnabled = !LyricTextBox.SpellCheckEnabled;

                LyricTextBox.Text = txt;
            }
            finally
            {
                ResumeLayout();
            }
        }


        /// <summary>
        /// Sets the menu states.
        /// </summary>
        private void SetMenuStates()
        {
            var focusedControl = SharedComponents.Utility.GetFocusedControl(this);

            SharedComponents.Utility.EnableOrDisableToolStripMenuItems(EditMenuItem, !_isSearch);
            SharedComponents.Utility.EnableOrDisableToolStripMenuItems(HelpMenuItem, true);
            SharedComponents.Utility.EnableOrDisableToolStripMenuItems(ToolsMenuItem, !_isSearch);

            // Allowed menu items in search form
            SharedComponents.Utility.EnableOrDisableToolStripMenuItems(ToolsItemInfoMenuItem, true);

            SharedComponents.Utility.EnableOrDisableToolStripItems((focusedControl is SpellBox),
                EditAmpersandCorrectionMenuItem, EditProperCaseMenuItem, EditSentenceCaseMenuItem, EditTitleCaseMenuItem, EditLowerCaseMenuItem, EditUpperCaseMenuItem,
                EditRemoveExcessSpacesAndLineEndingsMenuItem, EditTrimMenuItem,
                EditToggleSpellCheckMenuItem, EditSpellCheckLanguageMenuItem);

            // Find and replace also from the find panel, e.g. Ctrl+H to show its replace row
            SharedComponents.Utility.EnableOrDisableToolStripItems(!_isSearch && ((focusedControl is SpellBox) || FindReplacePanel.ContainsFocus),
                EditFindMenuItem, EditReplaceMenuItem);

            // Redo also from the find panel, where a button passes it on to the lyric
            SharedComponents.Utility.EnableOrDisableToolStripItems((focusedControl is SpellBox) || FindReplacePanel.ContainsFocus,
                EditRedoMenuItem);

            ToolsPlayJumpAheadLargeMenuItem.ShowShortcutKeys = !_isSearch && !(focusedControl is SpellBox);
            ToolsPlayJumpBackLargeMenuItem.ShowShortcutKeys = !_isSearch && !(focusedControl is SpellBox);
        }


        /// <summary>
        /// Sets the playing state.
        /// </summary>
        /// <param name="isPlaying">if set to <c>true</c> the Media Center is playing; else <c>false</c>.</param>
        internal void SetPlayingState(bool isPlaying)
        {
            ToolsPlayStartStopButton.SetRunningState(isPlaying);
        }

    }

}
