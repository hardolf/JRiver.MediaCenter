// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;


namespace MediaCenter.MCReporting
{

    /// <summary>
    /// What the user chose in the <see cref="PriceJobDialog"/>.
    /// </summary>
    internal enum PriceJobChoice
    {

        /// <summary>Leave the job as it is.</summary>
        Cancel,

        /// <summary>Pause the job.</summary>
        Pause,

        /// <summary>Resume the paused job.</summary>
        Resume,

        /// <summary>Stop the job.</summary>
        Stop,

    }


    /// <summary>
    /// Asks what to do with a running price job: <c>Pause</c> / <c>Stop</c> / <c>Cancel</c>, or while paused
    /// <c>Resume</c> / <c>Stop</c> / <c>Cancel</c>. In C#, as VBA's <c>MsgBox</c> cannot name its buttons.
    /// </summary>
    internal static class PriceJobDialog
    {

        /// <summary>
        /// Shows the dialog, modal to a window.
        /// </summary>
        /// <param name="owner">The owner window's handle, such as Excel's; <see cref="IntPtr.Zero"/> for none.</param>
        /// <param name="progress">The job's progress.</param>
        /// <returns>The choice; <see cref="PriceJobChoice.Cancel"/> if the dialog was closed.</returns>
        /// <exception cref="ArgumentNullException">progress</exception>
        public static PriceJobChoice Show(IntPtr owner, PriceJobProgress progress)
        {
            if (progress is null) throw new ArgumentNullException(nameof(progress));

            var paused = progress.State == PriceJobState.Paused;
            var ret = PriceJobChoice.Cancel;

            using (var form = new Form())
            using (var layout = new TableLayoutPanel())
            using (var text = new Label())
            using (var buttons = new FlowLayoutPanel())
            using (var first = new Button())
            using (var stop = new Button())
            using (var cancel = new Button())
            {
                form.Text = "Get Prices";
                form.Font = SystemFonts.MessageBoxFont;
                form.AutoScaleMode = AutoScaleMode.Font;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.MinimizeBox = false;
                form.MaximizeBox = false;
                form.ShowInTaskbar = false;
                form.StartPosition = (owner == IntPtr.Zero) ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent;
                form.AutoSize = true;
                form.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                form.Padding = new Padding(12);

                // Docked controls give an auto-sized form nothing to size itself by, so it shrank and the buttons
                // wrapped over the text: a table of two auto-sized rows, the text above the buttons, instead
                text.AutoSize = true;
                text.MaximumSize = new Size(420, 0);
                text.Margin = new Padding(0, 0, 0, 16);
                text.Text = Message(progress);

                Setup(first, paused ? "&Resume" : "&Pause", () => ret = paused ? PriceJobChoice.Resume : PriceJobChoice.Pause, form);
                Setup(stop, "&Stop", () => ret = PriceJobChoice.Stop, form);
                Setup(cancel, "Cancel", () => ret = PriceJobChoice.Cancel, form);

                buttons.FlowDirection = FlowDirection.RightToLeft;
                buttons.WrapContents = false;
                buttons.AutoSize = true;
                buttons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                buttons.Anchor = AnchorStyles.Right;
                buttons.Margin = Padding.Empty;
                buttons.Controls.AddRange(new Control[] { cancel, stop, first });

                layout.ColumnCount = 1;
                layout.RowCount = 2;
                layout.AutoSize = true;
                layout.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                layout.Location = new Point(form.Padding.Left, form.Padding.Top);
                layout.Controls.Add(text, 0, 0);
                layout.Controls.Add(buttons, 0, 1);

                form.Controls.Add(layout);
                form.AcceptButton = first;
                form.CancelButton = cancel;

                if (owner == IntPtr.Zero)
                    form.ShowDialog();
                else
                    form.ShowDialog(new OwnerWindow(owner));
            }

            return ret;
        }


        private static void Setup(Button button, string caption, Action choose, Form form)
        {
            button.Text = caption;
            button.AutoSize = true;
            button.MinimumSize = new Size(88, 0);
            button.Click += (s, e) =>
            {
                choose();
                form.Close();
            };
        }


        /// <summary>
        /// Gets the dialog's text: the progress of the whole job, and with several sites a line for each.
        /// </summary>
        internal static string Message(PriceJobProgress progress)
        {
            var nl = Environment.NewLine;
            var paused = progress.State == PriceJobState.Paused;
            var several = progress.Sites.Count > 1;
            var head = paused
                ? $"Getting prices is paused at {StripPaused(progress.Text)}"
                : $"Getting prices: {progress.Text}";
            var sites = several ? ":" + nl + string.Join(nl, progress.Sites.Select(s => s.Text)) : ".";
            var question = paused
                ? "Resume, or stop?"
                : several ? "Pause after the albums in progress, or stop?" : "Pause after the album in progress, or stop?";

            return head + sites + nl + nl + question + " What is fetched is kept, and the next Get Prices continues.";
        }


        private static string StripPaused(string text)
        {
            const string prefix = "Paused - ";

            return text.StartsWith(prefix, StringComparison.Ordinal) ? text.Substring(prefix.Length) : text;
        }


        /// <summary>
        /// A window known only by its handle, such as Excel's main window.
        /// </summary>
        private sealed class OwnerWindow : IWin32Window
        {

            public OwnerWindow(IntPtr handle)
            {
                Handle = handle;
            }


            public IntPtr Handle { get; }

        }

    }

}
