// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;


namespace MediaCenter.LyricsFinder
{

    /// <summary>
    /// A status label that wraps a long text and grows in height, instead of clipping the text.
    /// </summary>
    /// <remarks>
    /// Use it with <c>AutoSize</c> = <c>false</c> and <c>Spring</c> = <c>true</c>, in a status strip that sizes itself.
    /// </remarks>
    [ComVisible(false)]
    [DesignerCategory("Code")]
    public class WrappingStatusLabel : ToolStripStatusLabel
    {

        private const TextFormatFlags _textFormat = TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;

        private int _singleLineHeight;


        /// <inheritdoc />
        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            FitHeight();
        }


        /// <inheritdoc />
        protected override void OnBoundsChanged()
        {
            base.OnBoundsChanged();
            FitHeight();
        }


        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));

            if (Owner == null) return;

            Owner.Renderer.DrawToolStripStatusLabelBackground(new ToolStripItemRenderEventArgs(e.Graphics, this));

            var bounds = new Rectangle(Point.Empty, Size);
            var textHeight = TextHeight();

            if (textHeight < bounds.Height)
                bounds.Offset(0, (bounds.Height - textHeight) / 2);

            TextRenderer.DrawText(e.Graphics, Text, Font, bounds, ForeColor, _textFormat);
        }


        /// <summary>
        /// Gets the height of the text when it is wrapped to the width of the label.
        /// </summary>
        private int TextHeight()
        {
            return TextRenderer.MeasureText(Text, Font, new Size(Math.Max(Width, 1), int.MaxValue), _textFormat).Height;
        }


        /// <summary>
        /// Sets the height to fit the text, but never less than the height set in the designer.
        /// </summary>
        private void FitHeight()
        {
            if (AutoSize || (Owner == null) || (Width <= 0)) return;

            if (_singleLineHeight == 0)
                _singleLineHeight = Height;

            var height = Math.Max(_singleLineHeight, TextHeight());

            if (height != Height)
                Height = height;
        }

    }

}
