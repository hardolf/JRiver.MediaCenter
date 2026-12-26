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
using MediaCenter.LyricsFinder.Model.LyricServices;
using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder.Forms
{

    /// <summary>
    /// Form to show the lyric services.
    /// </summary>
    /// <seealso cref="System.Windows.Forms.Form" />
    internal partial class LyricServiceForm : Form
    {

        /***********************************/
        /******* Private class-wide   ******/
        /***** constants and variables *****/
        /***********************************/

        private bool _isListReady = false;
        private readonly Size _minimumSizeAtLogicalDpi;
        private readonly Size _maximumSizeAtLogicalDpi;

        /// <summary>
        /// The row whose check box was clicked while the row was not yet selected, or -1.
        /// </summary>
        private int _pendingToggleRowIndex = -1;

        private string _initialText = string.Empty;

        private readonly LyricsFinderDataType _lyricsFinderData = null;

        /// <summary>
        /// The callback function.
        /// </summary>
        private readonly Action<LyricServiceForm> _callback;


        /**********************/
        /***** Properties *****/
        /**********************/

        public LyricsFinderCore OwnerLyricsFinderCore { get; set; }


        /************************/
        /***** Constructors *****/
        /************************/

        /// <summary>
        /// Initializes a new instance of the <see cref="LyricServiceForm"/> class.
        /// </summary>
        public LyricServiceForm()
        {
            InitializeComponent();
            this.SetFontExplicitly(); // Lets the font follow a move to a display with another scale (2b2i4)

            // net48 DPI workaround: created on a display with the expected scale, and placed in OnLoad (1a15)
            this.PlaceOnOwnDpiDisplay();

            // net48 DPI workaround: an auto-sized form grows at each DPI change, and its docked main panel then keeps
            // the width it once had, so the form is fitted to its details by FitToDetails instead (1a25, 1a30)
            AutoSize = false;

            // net48 DPI workaround: the size limits at 100 %, scaled to each new DPI in OnDpiChanged (1a8m)
            _minimumSizeAtLogicalDpi = MinimumSize.ScaleForDpi(DeviceDpi, SharedComponents.Utility.LogicalDpi);
            _maximumSizeAtLogicalDpi = MaximumSize.ScaleForDpi(DeviceDpi, SharedComponents.Utility.LogicalDpi);

            AllowTransparency = false;
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="LyricServiceForm" /> class.
        /// </summary>
        /// <param name="ownerLyricsFinderCore">The owner lyrics finder core.</param>
        /// <param name="callback">The callback.</param>
        /// <exception cref="ArgumentNullException">callback
        /// or
        /// ownerLyricsFinderCore</exception>
        public LyricServiceForm(LyricsFinderCore ownerLyricsFinderCore, Action<LyricServiceForm> callback)
            : this()
        {
            _callback = callback ?? throw new ArgumentNullException(nameof(callback));

            _isListReady = false;
            OwnerLyricsFinderCore = ownerLyricsFinderCore ?? throw new ArgumentNullException(nameof(ownerLyricsFinderCore));
            _lyricsFinderData = ownerLyricsFinderCore.LyricsFinderData ?? throw new ArgumentNullException(nameof(ownerLyricsFinderCore));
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
        /// Handles the Click event of the LyricServicesContainer_RightToolStripPanel control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void LyricServicesContainer_RightPanelButton_ClickAsync(object sender, EventArgs e)
        {
            var dgv = LyricServiceListDataGridView;

            try
            {
                if (dgv.SelectedRows.Count == 0) return;

                var row = dgv.SelectedRows[0];
                var rowIdxBefore = row.Index;
                var serviceIdx = -1;
                var service = GetSelectedService(out serviceIdx);

                if (service == null)
                    return;

                if (serviceIdx < 0)
                    throw new Exception($"No service matching \"{service.Credit.ServiceName}\" found in service list.");

                dgv.SuspendLayout();

                if (sender == MoveDownButton)
                {
                    if (row.Index == dgv.Rows.Count - 1) return;

                    _isListReady = false;
                    dgv.Rows.RemoveAt(rowIdxBefore);
                    _isListReady = true;
                    dgv.Rows.Insert(rowIdxBefore + 1, row);

                    _lyricsFinderData.LyricServices.RemoveAt(serviceIdx);
                    _lyricsFinderData.LyricServices.Insert(serviceIdx + 1, service);
                }
                else if (sender == MoveUpButton)
                {
                    if (row.Index == 0) return;

                    _isListReady = false;
                    dgv.Rows.RemoveAt(rowIdxBefore);
                    _isListReady = true;
                    dgv.Rows.Insert(rowIdxBefore - 1, row);

                    _lyricsFinderData.LyricServices.RemoveAt(serviceIdx);
                    _lyricsFinderData.LyricServices.Insert(serviceIdx - 1, service);
                }

                row.Selected = true;

                dgv.ResumeLayout();
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the FormClosing event of the LyricServiceForm control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="FormClosingEventArgs"/> instance containing the event data.</param>
        private async void LyricServiceForm_FormClosingAsync(object sender, FormClosingEventArgs e)
        {
            try
            {
                // Validate the service details
                e.Cancel = await IsValidateCancelAsync();

                if (e.Cancel)
                    return;

                // Store the visual rows with the data, i.e. the IsActive service property
                foreach (DataGridViewRow row in LyricServiceListDataGridView.Rows)
                {
                    var cellChk = row.Cells[0];
                    var cellName = row.Cells[1];
                    var isChecked = (cellChk.Value == null) || (bool)cellChk.Value;
                    var serviceName = (cellName.Value == null) ? string.Empty : (string)cellName.Value;
                    var service = _lyricsFinderData.LyricServices.First(s => s.Credit.ServiceName
                        .Equals(serviceName, StringComparison.InvariantCultureIgnoreCase));

                    if (service.IsSuspended)
                    {
                        // A suspended service is shown unchecked. Ticking it resumes the service, while an untouched row
                        // leaves both the suspension and the saved IsActive as they are.
                        if (isChecked)
                        {
                            service.SuspendedReason = null;
                            service.IsActive = true;
                        }
                    }
                    else
                        service.IsActive = isChecked;
                }

                _callback(this);
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <inheritdoc />
        /// <remarks>Centres the window on LyricsFinder again at its scaled size, after the Load handler moved it there from
        /// the display it was created on (1a15, 1a19).</remarks>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            // net48 DPI workaround: the Load handler moved the window from the display it was created on (1a15); the
            // labels measure their text again with the scaled font, and the window is centred again at its scaled size,
            // which also keeps it inside the working area (1a19)
            this.RefreshTextMeasurement();
            CenterFormInParent();

            // net48 DPI workaround: fitted to its details now that it is scaled, and centred again at that size (1a30)
            FitToDetails();
            CenterFormInParent();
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

            LyricServiceListDataGridView.ScaleColumnsForDpi(e.DeviceDpiOld, e.DeviceDpiNew);
            LyricServiceListDataGridView.ScaleCellStyleFontsForDpi(e.DeviceDpiOld, e.DeviceDpiNew); // net48 DPI workaround (1a23)
            SharedComponents.Utility.ScaleToolStripItemFontsForDpi(this, e.DeviceDpiOld, e.DeviceDpiNew);

            // net48 DPI workaround: Windows Forms sets the size Windows suggests after this method, so the form is fitted
            // to its details once that is done (1a30)
            if (IsHandleCreated)
                BeginInvoke(new Action(FitToDetails));
        }


        /// <summary>
        /// Fits the form to the list's row and the size its details want, as an auto-sized form keeps a width it once
        /// had (point 1a30, 2026-12-24).
        /// </summary>
        // net48 DPI workaround: replaces AutoSize, which keeps the docked main panel's width after a DPI change
        private void FitToDetails()
        {
            var main = LyricServiceMainTableLayoutPanel;
            var details = LyricServiceDetailsTableLayoutPanel;
            var detailsSize = details.GetPreferredSize(Size.Empty);
            var rowHeights = main.GetRowHeights();
            var listHeight = (rowHeights.Length > 0) ? rowHeights[0] : 0;
            var nonClient = Size - ClientSize;

            var width = Math.Max(MinimumSize.Width - nonClient.Width,
                detailsSize.Width + details.Margin.Horizontal + main.Padding.Horizontal);
            var height = Math.Max(MinimumSize.Height - nonClient.Height,
                listHeight + detailsSize.Height + details.Margin.Vertical + main.Padding.Vertical);

            ClientSize = new Size(width, height);
        }


        /// <summary>
        /// Handles the LoadAsync event of the LyricServiceForm control (the grid columns are scaled first).
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void LyricServiceForm_LoadAsync(object sender, EventArgs e)
        {
            var dgv = LyricServiceListDataGridView;

            dgv.ScaleColumnsForDpi(SharedComponents.Utility.LogicalDpi, DeviceDpi); // The designer's column widths are at 100 %

            // Fill the datagrid
            try
            {
                foreach (var service in _lyricsFinderData.LyricServices)
                {
                    if (service.IsImplemented)
                    {
                        var isChecked = service.IsActive && !service.IsSuspended;

                        dgv.Rows.Add(isChecked, service.Credit.ServiceName, service.RequestCountToday, service.RequestCountTotal, service.HitCountToday, service.HitCountTotal);
                        ShowServiceStatus(dgv.Rows[dgv.Rows.Count - 1], service);
                    }
                }

                // Start at the first service that lacks a setting, so that e.g. an API key is not entered for another service
                var incompleteRow = dgv.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => r.Cells[1].ErrorText.Length > 0);

                if (incompleteRow != null)
                    dgv.CurrentCell = incompleteRow.Cells[1];

                _isListReady = true;

                // Adjust the form height
                var height = 65;

                foreach (DataGridViewRow dr in dgv.Rows)
                {
                    height += dr.Height;
                }

                Height = height;

                ShowDetails();
                CenterFormInParent();
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the KeyDown event of the LyricServiceListForm control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="KeyEventArgs"/> instance containing the event data.</param>
        private async void LyricServiceForm_KeyDownAsync(object sender, KeyEventArgs e)
        {
            try
            {
                // A keyboard selection change must not complete a pending check box click
                _pendingToggleRowIndex = -1;

                if (ActiveControl is TextBox)
                {
                    e.Handled = false;
                    return;
                }

                e.Handled = true;

                var dgv = LyricServiceListDataGridView;

                // The list is empty when no lyric service DLLs were found
                if (dgv.SelectedRows.Count == 0)
                {
                    if (e.KeyCode == Keys.Escape)
                        Close();
                    else
                        e.Handled = false;

                    return;
                }

                var row = dgv.SelectedRows[0];
                var serviceIdx = -1;
                var service = GetSelectedService(out serviceIdx);

                switch (e.KeyCode)
                {
                    case Keys.Down:
                        if (row.Index >= dgv.RowCount - 1) return;
                        if (await IsValidateCancelAsync()) return;
                        dgv.Rows[row.Index + 1].Selected = true;
                        break;

                    case Keys.End:
                        if (row.Index >= dgv.RowCount - 1)
                            return;
                        else
                            dgv.Rows[dgv.RowCount - 1].Selected = true;
                        break;

                    case Keys.Escape:
                        Close();
                        break;

                    case Keys.Home:
                        if (row.Index <= 0)
                            return;
                        else
                            dgv.Rows[0].Selected = true;
                        break;

                    case Keys.PageDown:
                        if (row.Index + dgv.DisplayedRowCount(false) >= dgv.RowCount - 1)
                            dgv.Rows[dgv.RowCount - 1].Selected = true;
                        else
                            dgv.Rows[row.Index + dgv.DisplayedRowCount(false)].Selected = true;
                        break;

                    case Keys.PageUp:
                        if (row.Index - dgv.DisplayedRowCount(false) <= 0)
                            dgv.Rows[0].Selected = true;
                        else
                            dgv.Rows[row.Index - dgv.DisplayedRowCount(false)].Selected = true;
                        break;

                    case Keys.Space:
                        if (row.Index < 0)
                            return;
                        else
                        {
                            ToggleActive(row.Index);
                        }
                        break;

                    case Keys.Tab:
                        var tlp = LyricServiceDetailsTableLayoutPanel;
                        foreach (var ctl in tlp.Controls)
                        {
                            if (ctl is TextBox txt)
                            {
                                txt.Select();
                                break;
                            }
                        }
                        break;

                    case Keys.Up:
                        if (row.Index <= 0) return;
                        if (await IsValidateCancelAsync()) return;
                        dgv.Rows[row.Index - 1].Selected = true;
                        break;

                    default:
                        e.Handled = false;
                        break;
                }

                // Scroll to bring the selected row into view
                dgv.FirstDisplayedScrollingRowIndex = (dgv.SelectedRows[0].Index > 0)
                    ? dgv.SelectedRows[0].Index - 1
                    : dgv.SelectedRows[0].Index;
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the CellMouseDown event of the LyricServiceListDataGridView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="DataGridViewCellMouseEventArgs"/> instance containing the event data.</param>
        /// <remarks>
        /// A click on the check box of a row that is not yet selected must both select the row and toggle the box.
        /// <c>CellClick</c> cannot do that: selecting the row rebuilds the details panel, moves the focus and may
        /// move the form, so the mouse-up never completes a click on the cell. Instead, the mouse-down toggles at
        /// once if the row is already the current one, and otherwise leaves the toggle pending for
        /// <see cref="LyricServiceListDataGridView_SelectionChangedAsync"/>. If the selection is refused - Cancel
        /// in the "Values are changed" question - no selection change follows, and the box is left alone.
        /// </remarks>
        private async void LyricServiceListDataGridView_CellMouseDownAsync(object sender, DataGridViewCellMouseEventArgs e)
        {
            try
            {
                _pendingToggleRowIndex = -1;

                if (!_isListReady) return;
                if (e.Button != MouseButtons.Left) return;
                if (e.ColumnIndex != 0) return; // We only look at the checkbox column here
                if (e.RowIndex < 0) return; // Ignore the header row

                if (LyricServiceListDataGridView.CurrentRow?.Index == e.RowIndex)
                    ToggleActive(e.RowIndex);
                else
                    _pendingToggleRowIndex = e.RowIndex;
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the RowValidating event of the LyricServiceListDataGridView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="DataGridViewCellCancelEventArgs"/> instance containing the event data.</param>
        private async void LyricServiceListDataGridView_RowValidatingAsync(object sender, DataGridViewCellCancelEventArgs e)
        {
            try
            {
                e.Cancel = await IsValidateCancelAsync();
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the SelectionChanged event of the LyricServiceFormDataGridView control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void LyricServiceListDataGridView_SelectionChangedAsync(object sender, EventArgs e)
        {
            try
            {
                if (!_isListReady) return;

                var row = LyricServiceListDataGridView.CurrentRow;
                var pendingToggleRowIndex = _pendingToggleRowIndex;

                _pendingToggleRowIndex = -1;

                // A check box click that selected this row also toggles it, see LyricServiceListDataGridView_CellMouseDownAsync
                if (row.Index == pendingToggleRowIndex)
                    ToggleActive(row.Index);
                else
                    ShowDetails((bool?)row.Cells[0].Value);
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /**************************/
        /***** Misc. routines *****/
        /**************************/

        private void CenterFormInParent()
        {
            // The screen of LyricsFinder, which need not be the primary one
            var wa = Screen.FromControl(OwnerLyricsFinderCore).WorkingArea;
            var location = OwnerLyricsFinderCore.PointToScreen(Point.Empty);

            // Calculate the parent's center point
            location.Offset(OwnerLyricsFinderCore.Width / 2, OwnerLyricsFinderCore.Height / 2);

            // Calculate this form's location, so that it has the same center point as the parent
            location.Offset(-Width / 2, -Height / 2);

            // Adjust for out-of-screen-bounds form location
            if (location.X < wa.Left)
                location.X = wa.Left;
            if (location.Y < wa.Top)
                location.Y = wa.Top;
            if (location.X + Width > wa.Right)
                location.X = wa.Right - Width;
            if (location.Y + Height > wa.Bottom)
                location.Y = wa.Bottom - Height;

            Location = location;
        }


        /// <summary>
        /// Moves the form just enough to keep it inside the working area of its screen, and not at all if it fits.
        /// </summary>
        private void KeepFormOnScreen()
        {
            var wa = Screen.FromControl(this).WorkingArea;
            var location = Location;

            if (location.X + Width > wa.Right)
                location.X = wa.Right - Width;
            if (location.Y + Height > wa.Bottom)
                location.Y = wa.Bottom - Height;
            if (location.X < wa.Left)
                location.X = wa.Left;
            if (location.Y < wa.Top)
                location.Y = wa.Top;

            if (location != Location)
                Location = location;
        }


        /// <summary>
        /// Fills the row.
        /// </summary>
        /// <param name="propertyName">Name of the property.</param>
        /// <param name="caption">The caption.</param>
        /// <param name="value">The value.</param>
        /// <param name="isEditAllowed">if set to <c>true</c> value edit is allowed; else it is read-only.</param>
        /// <param name="toolTip">The tooltip.</param>
        private void FillRow(string propertyName, string caption, string value, bool isEditAllowed = false, string toolTip = "")
        {
            var tlp = LyricServiceDetailsTableLayoutPanel;

            tlp.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlp.RowCount++;

            var rowIdx = tlp.RowCount - 1;
            var lblPropertyName = new Label();
            var lblCaption = new Label();
            var txtValue = new TextBox();

            lblPropertyName.AutoSize = true;
            lblPropertyName.Name = $"PropertyNameLabel{rowIdx}";
            lblPropertyName.Text = propertyName ?? string.Empty;
            lblPropertyName.Visible = false;

            lblCaption.AutoSize = true;
            lblCaption.Name = $"CaptionLabel{rowIdx}";
            lblCaption.Text = caption;

            txtValue.AutoSize = true;
            txtValue.BorderStyle = (isEditAllowed) ? BorderStyle.FixedSingle : BorderStyle.None;
            txtValue.MinimumSize = LogicalToDeviceUnits(new Size(250, 20));
            txtValue.Multiline = true;
            txtValue.Name = $"ValueTextbox{rowIdx}";
            txtValue.ReadOnly = !isEditAllowed;
            txtValue.ScrollBars = ScrollBars.None;
            txtValue.TabIndex = rowIdx;
            txtValue.TabStop = true;
            txtValue.WordWrap = true;
            txtValue.Text = (value.IsNullOrEmptyTrimmed()) ? " " : value; // Set to space if empty value, so that the text box resize will work

            toolTip = (toolTip ?? string.Empty).Trim().TrimEnd('.');

            if (!toolTip.IsNullOrEmptyTrimmed())
            {
                LyricServiceFormToolTip.SetToolTip(lblCaption, toolTip);
                LyricServiceFormToolTip.SetToolTip(txtValue, toolTip);
            }

            //if (isEditAllowed)
            //    LyricServiceFormToolTip.SetToolTip(txtValue, $"{toolTip}. You can edit the value".TrimStart('.', ' '));

            // net48 DPI workaround: an inherited font is not redrawn in a text box after a change of display scale,
            // so it gets its own, as SetFontExplicitly gives the designer's text boxes (1a23)
            txtValue.Font = new Font(Font, Font.Style); // The form's font, as the text box has no parent yet

            txtValue.AutoSizeTextBox(new Padding(0, 0, LogicalToDeviceUnits(50), 0));
            txtValue.Text = value; // Do this after the text box resize to remove the space from above

            tlp.Controls.Add(lblPropertyName, 0, rowIdx);
            tlp.Controls.Add(lblCaption, 1, rowIdx);
            tlp.Controls.Add(txtValue, 2, rowIdx);

            tlp.RowStyles.Clear();
            tlp.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            if (tlp.Controls.Count > 0)
                tlp.Controls[0].Select();
        }


        /// <summary>
        /// Gets the service.
        /// </summary>
        /// <returns>The selected service object.</returns>
        private AbstractLyricService GetSelectedService(out int selectedIndex)
        {
            AbstractLyricService ret = null;
            var dgv = LyricServiceListDataGridView;

            selectedIndex = -1;

            if ((dgv.SelectedRows == null) || (dgv.SelectedRows.Count == 0)) return ret;

            var row = dgv.SelectedRows[0];
            var tmp = row.Cells[1].Value;

            if (tmp == null)
                return ret;

            var serviceName = tmp.ToString();

            for (int i = 0; i < _lyricsFinderData.LyricServices.Count; i++)
            {
                var service = _lyricsFinderData.LyricServices[i];

                if (service.Credit.ServiceName.Equals(serviceName, StringComparison.InvariantCultureIgnoreCase))
                {
                    ret = service;
                    selectedIndex = i;
                    break;
                }
            }

            return ret;
        }


        /// <summary>
        /// Validates the details panel and determines whether data is changed.
        /// If they are, the user is asked whether to save, and if so, save the data.
        /// </summary>
        /// <returns>
        ///   <c>true</c> if the row change should be canceled; otherwise, <c>false</c>.
        /// </returns>
        private async Task<bool> IsValidateCancelAsync()
        {
            if (!_isListReady) return false;

            // No services, so no details were shown and nothing can be saved
            if (LyricServiceListDataGridView.Rows.Count == 0) return false;

            var newText = LyricServiceDetailsTableLayoutPanel.GetAllControlText();
            var question = "Do you want to use the new values?";
            var result = DialogResult.No;
            var ret = false;

            if (newText != _initialText)
                result = MessageBox.Show(this, question, "Values are changed", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

            switch (result)
            {
                case DialogResult.Cancel:
                    ret = true;
                    break;

                case DialogResult.No:
                    ret = false;
                    break;

                case DialogResult.Yes:
                    // Save the changes
                    try
                    {
                        SaveSelectedService();
                    }
                    catch (Exception ex)
                    {
                        await ErrorHandling.ShowErrorHandlerAsync(ex.Message);
                        _initialText = string.Empty; // Force a save request
                        ret = true;
                    }
                    break;

                default:
                    break;
            }

            return ret;
        }


        /// <summary>
        /// Saves the selected service.
        /// </summary>
        private void SaveSelectedService()
        {
            var tlp = LyricServiceDetailsTableLayoutPanel;
            AbstractLyricService service = GetSelectedService(out _);

            if (service == null) return;

            for (int i = 0; i < tlp.Controls.Count; i++)
            {
                var ctl = tlp.Controls[i];

                if (ctl is TextBox txt)
                {
                    var lbl = tlp.Controls[i - 2]; // There is always a hidden label before the caption label and the value text box

                    if (txt.ReadOnly) continue;

                    if (service.DisplayProperties.TryGetValue(lbl.Text, out var dp))
                    {
                        if (!dp.IsEditAllowed) continue;

                        dp.Value = txt.Text;
                        dp.SetPropertyValue(service, true);
                    }

                    if (service.Credit.DisplayProperties.TryGetValue(lbl.Text, out var dpc))
                    {
                        if (!dpc.IsEditAllowed) continue;

                        dpc.Value = txt.Text;
                        dpc.SetPropertyValue(service.Credit, true);
                    }
                }
            }

            service.ValidateDisplayProperties();

            // A missing setting may have been filled in
            ShowServiceStatus(LyricServiceListDataGridView.SelectedRows[0], service);
        }


        /// <summary>
        /// Toggles the Active check box of the specified row and shows the details with the new state.
        /// </summary>
        /// <param name="rowIndex">The row index.</param>
        private void ToggleActive(int rowIndex)
        {
            var row = LyricServiceListDataGridView.Rows[rowIndex];
            var isChecked = (row.Cells[0].Value == null) || !((bool)row.Cells[0].Value);

            row.Cells[0].Value = isChecked;
            ShowServiceStatus(row);
            ShowDetails(isChecked);
        }


        /// <summary>
        /// Shows whether the service of the specified row is suspended for this session: a grey row with the reason
        /// as tooltip, as long as its check box is not ticked. Otherwise a normal row with the service comment.
        /// A ticked service that lacks a setting, e.g. its API key, is shown in red with an error icon, as it is skipped.
        /// </summary>
        /// <param name="row">The service list row.</param>
        /// <param name="service">The service in the row; looked up by the service name in the row if <c>null</c>.</param>
        private void ShowServiceStatus(DataGridViewRow row, AbstractLyricService service = null)
        {
            var serviceName = row.Cells[1].Value as string ?? string.Empty;

            service ??= _lyricsFinderData.LyricServices.FirstOrDefault(s => s.Credit.ServiceName
                .Equals(serviceName, StringComparison.InvariantCultureIgnoreCase));

            if (service == null)
                return;

            var isChecked = (row.Cells[0].Value == null) || (bool)row.Cells[0].Value;
            var isSuspendedShown = service.IsSuspended && !isChecked;
            var status = isSuspendedShown
                ? $"Suspended for this session: {service.SuspendedReason}{Constants.DoubleNewLine}"
                    + "Tick the check box to resume the service now. Otherwise it is active again when LyricsFinder restarts."
                : string.Empty;

            var missingText = isChecked ? service.MissingSettingText : null;

            if (missingText != null)
                status = $"This service is skipped in the searches, as {missingText}.";

            row.DefaultCellStyle.ForeColor = (missingText != null) ? Color.Firebrick
                : isSuspendedShown ? SystemColors.GrayText
                : Color.Empty;
            row.Cells[1].ErrorText = (missingText != null) ? status : string.Empty;

            foreach (DataGridViewCell cell in row.Cells)
            {
                cell.ToolTipText = status;
            }

            row.Cells[1].ToolTipText = service.Comment.IsNullOrEmptyTrimmed()
                ? status
                : ((status.Length > 0) ? status + Constants.DoubleNewLine : string.Empty) + service.Comment;
        }


        /// <summary>
        /// Shows the details.
        /// </summary>
        private void ShowDetails(bool? isChecked = null)
        {
            if (!_isListReady) return;

            AbstractLyricService service = null;
            var dgv = LyricServiceListDataGridView;

            // The list is empty when no lyric service DLLs were found
            if (dgv.SelectedRows.Count == 0)
            {
                MoveDownButton.Enabled = false;
                MoveUpButton.Enabled = false;
                return;
            }

            var row = dgv.SelectedRows[0];
            var serviceIdx = -1;
            var tlp = LyricServiceDetailsTableLayoutPanel;

            // Start the layout
            _isListReady = false;
            tlp.SuspendLayout();

            try
            {
                service = GetSelectedService(out serviceIdx);

                if (service == null)
                    return;

                // Clear the detail rows except the first
                tlp.Controls.Clear();
                tlp.RowStyles.Clear();
                tlp.RowCount = 0;

                if (isChecked == null)
                    isChecked = service.IsActive;

                foreach (var dp in service.Credit.DisplayProperties)
                {
                    FillRow(dp.Key, dp.Value.Caption, dp.Value.Value?.ToString() ?? string.Empty, dp.Value.IsEditAllowed, dp.Value.ToolTips);
                }

                foreach (var dp in service.DisplayProperties)
                {
                    FillRow(dp.Key, dp.Value.Caption, dp.Value.Value?.ToString() ?? string.Empty, dp.Value.IsEditAllowed, dp.Value.ToolTips);
                }

                tlp.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                tlp.RowCount++;

                var btnClose = new Button
                {
                    Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                    Margin = new Padding(LogicalToDeviceUnits(3), LogicalToDeviceUnits(15), LogicalToDeviceUnits(3), LogicalToDeviceUnits(3)),
                    Name = "CloseButton",
                    Size = LogicalToDeviceUnits(new Size(75, 23)), // net48 DPI workaround: a new button is not scaled (1a30)
                    TabStop = true,
                    Text = "&Close (Esc)",
                };

                btnClose.Click += CloseButton_ClickAsync;
                LyricServiceFormToolTip.SetToolTip(btnClose, "Close the window (Esc)");

                tlp.Controls.Add(btnClose, 2, tlp.RowCount - 1);

                AcceptButton = btnClose;
                CancelButton = btnClose;

                // Enable or disable the move-buttons and do auto-scroll
                MoveDownButton.Enabled = false;
                MoveUpButton.Enabled = false;

                if (dgv.RowCount > 0)
                {
                    if (row.Index < dgv.RowCount - 1)
                        MoveDownButton.Enabled = true;

                    if (row.Index > 0)
                        MoveUpButton.Enabled = true;

                    if (row.Index < dgv.FirstDisplayedScrollingRowIndex)
                        dgv.FirstDisplayedScrollingRowIndex--;

                    if (row.Index > dgv.FirstDisplayedScrollingRowIndex + dgv.DisplayedRowCount(false) - 1)
                        dgv.FirstDisplayedScrollingRowIndex++;
                }

                // Finished the layout
                tlp.Select();
                Refresh();
            }
            finally
            {
                tlp.ResumeLayout(true);

                // Also on the early return, otherwise every later list event would be ignored
                _isListReady = true;
            }

            _initialText = tlp.GetAllControlText();

            FitToDetails(); // net48 DPI workaround: in place of AutoSize (1a30)

            // Centered once on load; after that the form stays put unless the new height pushes it off screen
            KeepFormOnScreen();
        }

    }

}
