// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.Design;


namespace MediaCenter.LyricsFinder
{

    /// <summary>
    /// A check box on a tool strip or menu bar.
    /// </summary>
    /// <seealso cref="System.Windows.Forms.ToolStripControlHost" />
    [ToolStripItemDesignerAvailability(ToolStripItemDesignerAvailability.ToolStrip | ToolStripItemDesignerAvailability.MenuStrip | ToolStripItemDesignerAvailability.StatusStrip)]
    [DefaultEvent(nameof(CheckedChanged))]
    public class CheckBoxToolStripItem : ToolStripControlHost
    {

        /// <summary>
        /// Occurs when the check box is checked or unchecked.
        /// </summary>
        public event EventHandler CheckedChanged;


        /// <summary>
        /// Initializes a new instance of the <see cref="CheckBoxToolStripItem"/> class.
        /// </summary>
        public CheckBoxToolStripItem()
            : base(CreateCheckBox())
        {
            CheckBox.CheckedChanged += (s, e) => CheckedChanged?.Invoke(this, e);
        }


        /// <summary>
        /// Gets the hosted check box.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public CheckBox CheckBox => (CheckBox)Control;


        /// <summary>
        /// Gets or sets a value indicating whether the check box is checked.
        /// </summary>
        [DefaultValue(false)]
        public bool Checked
        {
            get => CheckBox.Checked;
            set => CheckBox.Checked = value;
        }


        /// <inheritdoc />
        /// <remarks>
        /// As high as its text, not as the check box's own preferred size, which with Segoe UI 9 is 22 pixels at 100 %
        /// and made the menu bar 5 pixels higher than the menu items need.
        /// </remarks>
        public override Size GetPreferredSize(Size constrainingSize)
        {
            var width = CheckBox.GetPreferredSize(Size.Empty).Width;
            var height = TextRenderer.MeasureText("Ag", CheckBox.Font).Height + 2;

            return new Size(width + Padding.Horizontal, height + Padding.Vertical);
        }


        /// <summary>
        /// Creates the hosted check box, sized to its text on the strip's background.
        /// </summary>
        private static CheckBox CreateCheckBox()
        {
            return new CheckBox
            {
                AutoSize = false, // Sized by GetPreferredSize, see there
                BackColor = Color.Transparent,
                Padding = new Padding(0),
                UseMnemonic = false,
            };
        }

    } // class CheckBoxToolStripItem

}
