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

            // net48 DPI workaround: created on a display with the expected scale, and placed in OnLoad (1a15)
            this.PlaceOnOwnDpiDisplay();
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
        /// <remarks>Centres the window on its owner, which also moves it to the owner's display before it is shown, so
        /// that Windows Forms scales it to that display, and centres it again at its scaled size (1a15, 1a19).</remarks>
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            // net48 DPI workaround: moved from the display it was created on, see PlaceOnOwnDpiDisplay (1a15)
            CenterToParent();

            // net48 DPI workaround: the labels measure their text again with the scaled font, and the window is placed
            // again at its scaled size, which also keeps it inside the working area (1a19)
            this.RefreshTextMeasurement();
            CenterToParent();
        }


        /// <inheritdoc />
        /// <remarks>Scales the fonts that Windows Forms leaves out on a move to another display.</remarks>
        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);

            if (e == null) return;

            SharedComponents.Utility.ScaleToolStripItemFontsForDpi(this, e.DeviceDpiOld, e.DeviceDpiNew);
        }

    }

}
