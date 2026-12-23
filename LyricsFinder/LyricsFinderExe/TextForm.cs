using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder
{

    /// <summary>
    /// General text display form.
    /// </summary>
    /// <seealso cref="System.Windows.Forms.Form" />
    public partial class TextForm : Form
    {

        /// <summary>
        /// Gets or sets the caption (title) of the form.
        /// </summary>
        /// <value>
        /// The caption.
        /// </value>
        public string Caption { get; set; }

        /// <summary>
        /// Gets or sets the text content of the form.
        /// </summary>
        /// <value>
        /// The content of the text.
        /// </value>
        public string TextContent { get; set; }


        /// <summary>
        /// Initializes a new instance of the <see cref="TextForm"/> class.
        /// </summary>
        public TextForm()
        {
            InitializeComponent();
            this.SetFontExplicitly(); // Lets the font follow a move to a display with another scale (2b2i4)
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="TextForm" /> class.
        /// </summary>
        /// <param name="caption">The caption (title) of the form.</param>
        /// <param name="textContent">The text displayed by the control.</param>
        public TextForm(string caption, string textContent)
            : this()
        {
            Caption = caption;
            TextContent = textContent;

            Text = Caption;
            MainTextBox.Text = TextContent;
        }


        /// <summary>
        /// Handles the Click event of the CloseButton control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void CloseButton_Click(object sender, EventArgs e)
        {
            Close();
        }


        /// <inheritdoc />
        /// <remarks>Scales the window to its display, if it was created on one with another scale (point 5).</remarks>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            this.ApplyDisplayDpi();
        }


        /// <inheritdoc />
        /// <remarks>Scales the fonts that Windows Forms leaves out on a move to another display, and logs each font
        /// (temporary, 2b2i4).</remarks>
        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            var fonts = SharedComponents.Utility.GetFontsForDpiChange(this);

            base.OnDpiChanged(e);

            if (e == null) return;

            SharedComponents.Utility.ScaleToolStripItemFontsForDpi(this, e.DeviceDpiOld, e.DeviceDpiNew);

            var lines = SharedComponents.Utility.DescribeFontsAfterDpiChange(this, fonts);

            _ = LyricsFinder.Model.Helpers.Logging.LogAsync(0, $"DPI change of {Name} from {e.DeviceDpiOld} to {e.DeviceDpiNew} (temporary diagnosis):"
                + Environment.NewLine + "    " + string.Join(Environment.NewLine + "    ", lines), true);
        }

    }

}
