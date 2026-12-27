// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System.Drawing;
using System.Windows.Forms;


namespace MediaCenter.LyricsFinder
{

    /// <summary>
    /// Paints menu bars, tool bars, status bars and their panels in one flat colour instead of the gradient of the
    /// standard renderer, so the play control, which has a flat background, matches the bars around it.
    /// </summary>
    /// <remarks>
    /// Set on LyricsFinder's own bars only, not as <see cref="ToolStripManager.Renderer"/>: in the plug-in, LyricsFinder
    /// runs inside the Media Center process. Hover, selection and drop-down colours stay the standard ones.
    /// </remarks>
    internal static class FlatBars
    {

        private static readonly ToolStripProfessionalRenderer _renderer = new ToolStripProfessionalRenderer(new FlatBarColorTable());


        /// <summary>
        /// Gives the tool-strip panels of a container, and the bars in them, the flat renderer.
        /// </summary>
        /// <param name="container">The container.</param>
        internal static void Apply(ToolStripContainer container)
        {
            if (container == null) return;

            Apply(container.TopToolStripPanel);
            Apply(container.BottomToolStripPanel);
            Apply(container.LeftToolStripPanel);
            Apply(container.RightToolStripPanel);
        }


        /// <summary>
        /// Gives a tool-strip panel, and the bars in it, the flat renderer.
        /// </summary>
        /// <param name="panel">The panel.</param>
        internal static void Apply(ToolStripPanel panel)
        {
            if (panel == null) return;

            panel.Renderer = _renderer;

            foreach (Control control in panel.Controls)
            {
                if (control is ToolStrip strip)
                    strip.Renderer = _renderer;
            }
        }


        /// <summary>
        /// The standard colours, except for the backgrounds of the bars, which are all <see cref="SystemColors.Control"/>.
        /// </summary>
        private sealed class FlatBarColorTable : ProfessionalColorTable
        {
            public override Color MenuStripGradientBegin => SystemColors.Control;
            public override Color MenuStripGradientEnd => SystemColors.Control;
            public override Color ToolStripPanelGradientBegin => SystemColors.Control;
            public override Color ToolStripPanelGradientEnd => SystemColors.Control;
            public override Color ToolStripGradientBegin => SystemColors.Control;
            public override Color ToolStripGradientMiddle => SystemColors.Control;
            public override Color ToolStripGradientEnd => SystemColors.Control;
            public override Color StatusStripGradientBegin => SystemColors.Control;
            public override Color StatusStripGradientEnd => SystemColors.Control;
        }

    } // class FlatBars

}
