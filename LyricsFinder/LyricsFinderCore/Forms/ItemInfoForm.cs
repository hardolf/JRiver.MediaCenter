// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

using MediaCenter.LyricsFinder.Model;
using MediaCenter.LyricsFinder.Model.Helpers;
using MediaCenter.McWs;
using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder.Forms
{

    /// <summary>
    /// Item information form.
    /// </summary>
    /// <seealso cref="System.Windows.Forms.Form" />
    public partial class ItemInfoForm : Form
    {

        private bool _isDataReady = false;
        private readonly Size _minimumSizeAtLogicalDpi;
        private readonly Size _maximumSizeAtLogicalDpi;

        const string _emptyPlayListCollection = "<Not collected yet, try again later...>";

        private readonly int _mcItemKey = -1;

        private readonly IMcReadService _mcReadService;

        private readonly Dictionary<string, string> _itemFields = new Dictionary<string, string>();
        private readonly Dictionary<string, string> _itemFieldsFull = new Dictionary<string, string>();


        /**********************/
        /***** Properties *****/
        /**********************/

        private LyricsFinderCore LyricsFinderCore { get; set; }


        /************************/
        /***** Constructors *****/
        /************************/

        /// <summary>
        /// Initializes a new instance of the <see cref="ItemInfoForm"/> class.
        /// </summary>
        public ItemInfoForm()
        {
            InitializeComponent();
            this.SetFontExplicitly(); // Lets the font follow a move to a display with another scale (2b2i4)

            // The background is painted with the rest in WM_PAINT: in the plug-in, Media Center's skinning of the window
            // swallows WM_ERASEBKGND, so the room between the controls was never painted (2026-12-26)
            DoubleBuffered = true;

            // net48 DPI workaround: created on a display with the expected scale, and placed in OnLoad (1a15)
            this.PlaceOnOwnDpiDisplay();

            // net48 DPI workaround: the size limits at 100 %, scaled to each new DPI in OnDpiChanged (1a8m)
            _minimumSizeAtLogicalDpi = MinimumSize.ScaleForDpi(DeviceDpi, SharedComponents.Utility.LogicalDpi);
            _maximumSizeAtLogicalDpi = MaximumSize.ScaleForDpi(DeviceDpi, SharedComponents.Utility.LogicalDpi);

            // net48 workaround: the form's size grip reads the mouse position unsigned, so on a display left of or above
            // the primary one the whole bottom border resizes like the bottom-right corner (1a8t)
            SizeGripStyle = SizeGripStyle.Hide;
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="ItemInfoForm" /> class.
        /// </summary>
        /// <param name="lyricsFinderCore">The lyrics finder core.</param>
        /// <param name="mcItemKey">The Media Center item key.</param>
        public ItemInfoForm(LyricsFinderCore lyricsFinderCore, int mcItemKey)
            : this()
        {
            LyricsFinderCore = lyricsFinderCore;
            _mcReadService = lyricsFinderCore.McService;
            _mcItemKey = mcItemKey;
        }


        /*********************/
        /***** Delegates *****/
        /*********************/

        /// <summary>
        /// Handles the ClickAsync event of the CloseButton control.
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
        /// Handles the CheckedChanged event of the IncludeCalculatedCheckBox control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void IncludeCalculatedCheckBox_CheckedChangedAsync(object sender, EventArgs e)
        {
            try
            {
                // Setting the saved check mark in the load event comes here too, before the fields are fetched
                if (!_isDataReady) return;

                await FillData();
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the FormClosing event of the ItemInfoForm control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="FormClosingEventArgs"/> instance containing the event data.</param>
        private async void ItemInfoForm_FormClosingAsync(object sender, FormClosingEventArgs e)
        {
            try
            {
                LyricsFinderCore.LyricsFinderData.MainData.ItemInfoFormShowCalculatedProperties = IncludeCalculatedCheckBox.Checked;
                LyricsFinderCore.LyricsFinderData.MainData.ItemInfoFormLocation = Location;
                LyricsFinderCore.LyricsFinderData.MainData.ItemInfoFormSize = Size.ScaleForDpi(DeviceDpi, SharedComponents.Utility.LogicalDpi); // Saved at 100 %
                await LyricsFinderCore.LyricsFinderData.SaveAsync();
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the LoadAsync event of the ItemInfoForm control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void ItemInfoForm_LoadAsync(object sender, EventArgs e)
        {
            try
            {
                // The size is saved at 100 %, and the designer's column width too
                MainDataGridView.ScaleColumnsForDpi(SharedComponents.Utility.LogicalDpi, DeviceDpi);
                PlaceForm(LyricsFinderCore.LyricsFinderData.MainData.ItemInfoFormLocation,
                    LyricsFinderCore.LyricsFinderData.MainData.ItemInfoFormSize.ScaleForDpi(SharedComponents.Utility.LogicalDpi, DeviceDpi));

                IncludeCalculatedCheckBox.Checked = LyricsFinderCore.LyricsFinderData.MainData.ItemInfoFormShowCalculatedProperties;

                // Populate the 2 item field dictionaries
                for (int i = 0; i < 2; i++)
                {
                    var mcMplInfo = (i == 0)
                        ? await _mcReadService.GetInfoAsync(_mcItemKey.ToString(CultureInfo.InvariantCulture), false)
                        : await _mcReadService.GetInfoAsync(_mcItemKey.ToString(CultureInfo.InvariantCulture), true);

                    foreach (var itemkvp in mcMplInfo.Items)
                    {
                        foreach (var fldKvp in itemkvp.Value.Fields)
                        {
                            var value = fldKvp.Value;
                            var valueText = value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

                            if (i == 0)
                                _itemFields.Add(fldKvp.Key, valueText);
                            else
                                _itemFieldsFull.Add(fldKvp.Key, valueText);
                        }
                    }
                }

                if (_itemFields.TryGetValue("Name", out var text))
                    Text = text;

                _isDataReady = true;

                await FillData();
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the CellFormatting event of the MainDataGridView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="DataGridViewCellFormattingEventArgs"/> instance containing the event data.</param>
        private async void MainDataGridView_CellFormattingAsync(object sender, DataGridViewCellFormattingEventArgs e)
        {
            try
            {
                if ((e.ColumnIndex == MainDataGridView.Columns[nameof(ItemValueColumn)].Index)
                    && e.Value.ToString().Equals(_emptyPlayListCollection, StringComparison.InvariantCultureIgnoreCase))
                {
                    var cell = MainDataGridView.Rows[e.RowIndex].Cells[e.ColumnIndex];

                    cell.ToolTipText = "The collection of the playlists for the current items in LyricsFinder may take a couple of minutes.";
                }
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /**************************/
        /***** Misc. routines *****/
        /**************************/

        /// <inheritdoc />
        /// <remarks>Places the window again with its saved size at its scaled DPI, after the Load handler moved it there
        /// from the display it was created on (1a15, 1a19).</remarks>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            // net48 DPI workaround: the Load handler moved the window from the display it was created on (1a15); the
            // labels measure their text again with the scaled font, and the window is placed again with its saved size at
            // the scaled DPI, inside the working area (1a19)
            this.RefreshTextMeasurement();
            SetRowFontFromGrid();
            PlaceForm(LyricsFinderCore.LyricsFinderData.MainData.ItemInfoFormLocation,
                LyricsFinderCore.LyricsFinderData.MainData.ItemInfoFormSize.ScaleForDpi(SharedComponents.Utility.LogicalDpi, DeviceDpi));
        }


        /// <summary>
        /// Gives the rows the grid's own font.
        /// </summary>
        /// <remarks>Opened on a display with another scale, the window changes scale several times while it is placed, and
        /// the grid's default cell style can end a change behind, as both Windows Forms and ScaleCellStyleFontsForDpi scale
        /// it; the grid's font always follows the window (2026-12-26).</remarks>
        // net48 DPI workaround: the rows' font does not reliably follow a DPI change
        private void SetRowFontFromGrid()
        {
            if (!Equals(MainDataGridView.DefaultCellStyle.Font, MainDataGridView.Font))
                MainDataGridView.DefaultCellStyle.Font = MainDataGridView.Font;
        }


        /// <inheritdoc />
        /// <remarks>Scales the size limits, the grid's columns and the fonts, which Windows Forms leaves out, to the new display.</remarks>
        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));

            // net48 DPI workaround: the size limits, before and after Windows Forms' own handling (1a8m)
            this.ScaleSizeLimitsForDpi(_minimumSizeAtLogicalDpi, _maximumSizeAtLogicalDpi, e.DeviceDpiNew);

            base.OnDpiChanged(e);

            this.ScaleSizeLimitsForDpi(_minimumSizeAtLogicalDpi, _maximumSizeAtLogicalDpi, e.DeviceDpiNew);

            MainDataGridView.ScaleColumnsForDpi(e.DeviceDpiOld, e.DeviceDpiNew);
            MainDataGridView.ScaleCellStyleFontsForDpi(e.DeviceDpiOld, e.DeviceDpiNew); // net48 DPI workaround (1a23)
            SharedComponents.Utility.ScaleToolStripItemFontsForDpi(this, e.DeviceDpiOld, e.DeviceDpiNew);
            SetRowFontFromGrid();
        }


        /// <summary>
        /// Places the form where it was the last time, if that is on the screen of LyricsFinder.
        /// Otherwise the form is centered over LyricsFinder, inside the working area of its screen.
        /// </summary>
        /// <param name="savedLocation">The saved location.</param>
        /// <param name="savedSize">The saved size.</param>
        private void PlaceForm(Point savedLocation, Size savedSize)
        {
            var ownerBounds = LyricsFinderCore.RectangleToScreen(LyricsFinderCore.ClientRectangle);
            var ownerScreen = Screen.FromRectangle(ownerBounds);
            var savedBounds = new Rectangle(savedLocation, savedSize);

            if (Screen.FromRectangle(savedBounds).Equals(ownerScreen))
            {
                // Move the form first, so that SetFormLocationAndSize checks it against the right screen
                Location = savedLocation;
                this.SetFormLocationAndSize(savedLocation, savedSize);
                return;
            }

            var wa = ownerScreen.WorkingArea;

            if (!savedSize.IsEmpty
                && (savedSize.Width >= MinimumSize.Width) && (savedSize.Height >= MinimumSize.Height))
                Size = new Size(Math.Min(savedSize.Width, wa.Width), Math.Min(savedSize.Height, wa.Height));

            var x = ownerBounds.Left + ((ownerBounds.Width - Width) / 2);
            var y = ownerBounds.Top + ((ownerBounds.Height - Height) / 2);

            x = Math.Max(wa.Left, Math.Min(x, wa.Right - Width));
            y = Math.Max(wa.Top, Math.Min(y, wa.Bottom - Height));

            Location = new Point(x, y);
        }


        /// <summary>
        /// Fills the data.
        /// </summary>
        private async Task FillData()
        {
            var dgv = MainDataGridView;
            var fields = (IncludeCalculatedCheckBox.Checked) ? _itemFieldsFull : _itemFields;
            var sortCol = dgv.SortedColumn;
            var sortOrder = dgv.SortOrder;
            var id = -1;

            if (fields.TryGetValue("Key", out var idTxt))
                id = int.Parse(idTxt, CultureInfo.InvariantCulture);
            else
                id = -1;

            dgv.Rows.Clear();

            // Populate the data grid
            // First, get the item's playlists IDs
            var playListIds = new List<int>();

            if (LyricsFinderCore.McVersion?.Major >= 28)
            {
                var playLists = await _mcReadService.GetPlayListsForItemAsync(id);

                // Join the item's playlist names
                if ((playLists != null) && (playLists.Items.Count > 0))
                {
                    var firstValue = playLists.Items.First().Value;
                    var idNamePairs = firstValue.Split(';');

                    foreach (var s in idNamePairs)
                    {
                        playListIds.Add(int.Parse(s.Split(':').First(), CultureInfo.InvariantCulture));
                    }
                }
            }
            else if (LyricsFinderCore.ItemsPlayListIds != null)
                LyricsFinderCore.ItemsPlayListIds.TryGetValue(id, out playListIds);

            // Next, concatenate the item's playlists text from the playlists' IDs
            var playListsText = string.Empty;

            if (playListIds.IsNullOrEmpty())
                playListsText = _emptyPlayListCollection;
            else
            {
                // Create a new list of playlist names
                var playLists = new Dictionary<int, string>();

                foreach (var playListId in playListIds)
                {
                    var playList = LyricsFinderCore.CurrentSortedMcPlaylists.Values
                        .Where(p => p.Id == playListId.ToString(CultureInfo.InvariantCulture))
                        .FirstOrDefault();

                    playLists.Add(playListId, playList?.Name ?? "?");
                }

                // Join the item's playlist names
                foreach (var playList in playLists.OrderBy(p => p.Value))
                {
                    if (!playListsText.IsNullOrEmptyTrimmed())
                        playListsText += ", ";

                    playListsText += playList.Value;
                }
            }

            dgv.Rows.Add("*", "PlayLists", playListsText);

            // Now, add the remaining properties
            foreach (var fldKvp in fields)
            {
                var calc = (_itemFields.ContainsKey(fldKvp.Key)) ? string.Empty : "*";

                dgv.Rows.Add(calc, fldKvp.Key, McMplItem.FieldToString(fldKvp.Key, fldKvp.Value));
            }

            dgv.Columns[0].Visible = true; // IncludeCalculatedCheckBox.Checked;

            // Sorting
            if ((sortCol is null) || (sortOrder == SortOrder.None))
            {
                // First sort after form opening
                // Special handling to get the playlists on top from start
                // and the remaining columns sorted by name

                // Sort by name first
                sortCol = dgv.Columns[1];
                sortOrder = SortOrder.Ascending;

                dgv.Sort(sortCol, (sortOrder == SortOrder.Ascending) ? ListSortDirection.Ascending : ListSortDirection.Descending);

                // Now sort by the Calc column, if calculated properties are not shown
                if (!IncludeCalculatedCheckBox.Checked)
                {
                    sortCol = dgv.Columns[0];
                    sortOrder = SortOrder.Descending;

                    dgv.Sort(sortCol, (sortOrder == SortOrder.Ascending) ? ListSortDirection.Ascending : ListSortDirection.Descending);
                }
            }
            else
            {
                // Restore the previous sorting
                dgv.Sort(sortCol, (sortOrder == SortOrder.Ascending) ? ListSortDirection.Ascending : ListSortDirection.Descending);
            }
        }

    }

}
