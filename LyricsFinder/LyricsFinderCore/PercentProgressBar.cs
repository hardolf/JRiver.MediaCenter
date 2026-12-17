// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;


namespace MediaCenter.LyricsFinder
{

    /// <summary>
    /// A progress bar for a status strip, showing the percentage as text in the bar.
    /// </summary>
    /// <remarks>
    /// The text is left out at 0, where nothing is in progress.
    /// </remarks>
    [ComVisible(false)]
    [DesignerCategory("Code")]
    public class PercentProgressBar : ToolStripControlHost
    {

        /// <summary>
        /// The bar, which draws itself, as Windows cannot draw a text in a standard progress bar.
        /// </summary>
        private sealed class Bar : Control
        {

            private int _value;

            public int Value
            {
                get => _value;
                set
                {
                    if (value == _value) return;

                    _value = value;
                    Invalidate();
                }
            }


            public Bar()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                    | ControlStyles.ResizeRedraw, true);
                SetStyle(ControlStyles.Selectable, false);
                TabStop = false;
            }


            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                var chunk = Rectangle.Inflate(ClientRectangle, -1, -1);

                chunk.Width = chunk.Width * Value / 100;

                if (ProgressBarRenderer.IsSupported)
                {
                    ProgressBarRenderer.DrawHorizontalBar(g, ClientRectangle);

                    if (chunk.Width > 0)
                        ProgressBarRenderer.DrawHorizontalChunks(g, chunk);
                }
                else
                {
                    g.FillRectangle(SystemBrushes.Control, ClientRectangle);
                    g.FillRectangle(SystemBrushes.Highlight, chunk);
                    ControlPaint.DrawBorder(g, ClientRectangle, SystemColors.ControlDark, ButtonBorderStyle.Solid);
                }

                if (Value > 0)
                {
                    // Light text on the filled part, dark text on the rest
                    DrawPercentage(g, chunk, Color.White);
                    DrawPercentage(g, Rectangle.FromLTRB(chunk.Right, 0, Width, Height), SystemColors.ControlText);
                }
            }


            private void DrawPercentage(Graphics g, Rectangle clip, Color color)
            {
                var state = g.Save();

                g.SetClip(clip);
                TextRenderer.DrawText(g, $"{Value}%", Font, ClientRectangle, color,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping);
                g.Restore(state);
            }

        }


        /// <summary>
        /// Initializes a new instance of the <see cref="PercentProgressBar"/> class.
        /// </summary>
        public PercentProgressBar()
            : base(new Bar())
        {
        }


        /// <inheritdoc />
        protected override Size DefaultSize => new Size(100, 16);


        /// <summary>
        /// Gets the size the bar asks for, which is fixed.
        /// </summary>
        /// <remarks>
        /// The bar is stretched when the status strip grows. Asking for that height would keep the strip from shrinking again.
        /// </remarks>
        /// <param name="constrainingSize">The available size, not used.</param>
        /// <returns>The default size.</returns>
        public override Size GetPreferredSize(Size constrainingSize) => DefaultSize;


        /// <summary>
        /// Gets or sets the progress in percent. A value outside 0-100 is set to the nearest limit.
        /// </summary>
        [DefaultValue(0)]
        public int Value
        {
            get => ((Bar)Control).Value;
            set => ((Bar)Control).Value = Math.Max(0, Math.Min(100, value));
        }

    }

}
