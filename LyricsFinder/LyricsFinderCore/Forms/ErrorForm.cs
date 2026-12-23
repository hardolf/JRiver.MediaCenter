// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

using MediaCenter.LyricsFinder.Model.Helpers;
using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder.Forms
{
    /// <summary>
    /// Error form.
    /// </summary>
    /// <seealso cref="System.Windows.Forms.Form" />
    /// <remarks>
    /// Used instead of the <see cref="MessageBox"/> which does not show properly when used as a JRiver Media Center plug-in.
    /// </remarks>
    public partial class ErrorForm : Form
    {

        /// <summary>
        /// Initializes a new instance of the <see cref="ErrorForm" /> class.
        /// </summary>
        private ErrorForm()
        {
            InitializeComponent();
            this.SetFontExplicitly(); // Lets the font follow a move to a display with another scale (2b2i4)

            AllowTransparency = false;
            ErrorTextBox.SizeChanged += (sender, e) => UpdateScrollBars();
        }


        /// <summary>
        /// The flags used to measure the text the way the text box draws it.
        /// </summary>
        private const TextFormatFlags TextMeasureFlags = TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;

        /// <summary>
        /// Room for the text box's own left and right margins and the caret, which <see cref="TextRenderer"/> does not count.
        /// </summary>
        private static readonly Size TextSlack = new Size(8, 2);


        /// <summary>
        /// Gets the space the whole message needs inside the text box, without scroll bars.
        /// </summary>
        private Size TextSize
        {
            get
            {
                var size = TextRenderer.MeasureText(ErrorTextBox.Text, ErrorTextBox.Font, new Size(int.MaxValue, int.MaxValue), TextMeasureFlags);

                return size + LogicalToDeviceUnits(TextSlack);
            }
        }


        /// <summary>
        /// Sizes the form to show the whole message, but not larger than the specified size or the screen.
        /// </summary>
        /// <param name="maxWindowSize">The largest initial window size. An empty size means the screen's working area.</param>
        /// <remarks>
        /// This only sets the initial size; the user may resize the form freely afterwards, down to its
        /// <see cref="Form.MinimumSize"/>. A dimension that has to be cut short gets room for its scroll bar in the
        /// other dimension.
        /// </remarks>
        private void SizeToText(Size maxWindowSize)
        {
            var workingArea = Screen.FromPoint(Cursor.Position).WorkingArea.Size;
            var maxWidth = ((maxWindowSize.Width > 0) && (maxWindowSize.Width < workingArea.Width)) ? maxWindowSize.Width : workingArea.Width;
            var maxHeight = ((maxWindowSize.Height > 0) && (maxWindowSize.Height < workingArea.Height)) ? maxWindowSize.Height : workingArea.Height;

            // Everything in the client area that is not the text box: margins and the button row
            var overhead = ClientSize - ErrorTextBox.Size;
            var size = SizeFromClientSize(TextSize + overhead);

            if (size.Width > maxWidth)
                size.Height += SystemInformation.HorizontalScrollBarHeight;

            if (size.Height > maxHeight)
                size.Width += SystemInformation.VerticalScrollBarWidth;

            Size = new Size(Math.Min(size.Width, maxWidth), Math.Min(size.Height, maxHeight));
        }


        /// <summary>
        /// Shows each scroll bar only when the message does not fit in that direction.
        /// </summary>
        /// <remarks>
        /// Called on every resize of the text box, so the bars come and go as the user resizes the form.
        /// A bar in one direction takes room from the other, which may in turn make that bar necessary too.
        /// </remarks>
        private void UpdateScrollBars()
        {
            var textSize = TextSize;
            var area = ErrorTextBox.Size; // No border, so the size is the area the text and scroll bars share
            var isHorizontal = textSize.Width > area.Width;
            var isVertical = textSize.Height > area.Height;

            if (isHorizontal && !isVertical)
                isVertical = textSize.Height > area.Height - SystemInformation.HorizontalScrollBarHeight;

            if (isVertical && !isHorizontal)
                isHorizontal = textSize.Width > area.Width - SystemInformation.VerticalScrollBarWidth;

            var scrollBars = (isHorizontal && isVertical) ? ScrollBars.Both
                : isHorizontal ? ScrollBars.Horizontal
                : isVertical ? ScrollBars.Vertical
                : ScrollBars.None;

            if (ErrorTextBox.ScrollBars != scrollBars)
                ErrorTextBox.ScrollBars = scrollBars;
        }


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
        /// Handles the Click event of the CopyToClipboardButton control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs" /> instance containing the event data.</param>
        private async void CopyToClipboardButton_ClickAsync(object sender, EventArgs e)
        {
            try
            {
                Clipboard.SetText(ErrorTextBox.Text);
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Shows the specified message.
        /// </summary>
        /// <param name="message">The message.</param>
        /// <param name="maxWindowSize">Maximum size of the window.</param>
        public static async Task ShowAsync(string message, Size maxWindowSize)
        {
            try
            {
                await ShowAsync(null, message, maxWindowSize);
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Shows the specified message.
        /// </summary>
        /// <param name="owner">The owner window.</param>
        /// <param name="message">The message.</param>
        /// <param name="maxWindowSize">Maximum size of the window.</param>
        public static async Task ShowAsync(IWin32Window owner, string message, Size maxWindowSize)
        {
            try
            {
                await ShowAsync(owner, null, message, maxWindowSize);
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Shows the specified message.
        /// </summary>
        /// <param name="owner">The owner.</param>
        /// <param name="title">The title.</param>
        /// <param name="message">The message.</param>
        /// <param name="maxWindowSize">Maximum size of the window.</param>
        public static async Task ShowAsync(IWin32Window owner, string title, string message, Size maxWindowSize)
        {
            try
            {
                using (var frm = new ErrorForm())
                {
                    frm.StartPosition = FormStartPosition.CenterParent;

                    if (!title.IsNullOrEmptyTrimmed())
                        frm.Text = title;

                    frm.ErrorTextBox.Text = message;
                    frm.ErrorTextBox.Select(0, 0);

                    frm.SizeToText(maxWindowSize);
                    frm.UpdateScrollBars();

                    frm.ShowDialog(owner);
                }
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event..", ex);
            }
        }


        /// <inheritdoc />
        /// <remarks>Scales the window to its display, if it was created on one with another scale (point 5).</remarks>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            this.ApplyDisplayDpi();
        }


        /// <inheritdoc />
        /// <remarks>Scales the fonts that Windows Forms leaves out on a move to another display.</remarks>
        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            var fonts = SharedComponents.Utility.GetFontsForDpiChange(this);

            base.OnDpiChanged(e);

            Logging.ScaleFontsAfterDpiChange(this, fonts, e);
        }

    }

}
