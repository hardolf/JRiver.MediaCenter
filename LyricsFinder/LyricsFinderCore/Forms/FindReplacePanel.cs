// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder.Forms
{

    /// <summary>
    /// The find and replace panel of the lyrics window, shown below the item fields when it is needed, as in Visual Studio
    /// Code and the Windows 11 Notepad (2026-12-25).
    /// </summary>
    /// <remarks>
    /// It replaces the earlier find/replace dialog. Being part of the lyrics window, it scales with it, so it needs none of
    /// the net48 DPI workarounds of a window of its own. Its rows and columns size to their content, and no size in it is
    /// a fixed number of pixels.
    /// </remarks>
    internal class FindReplacePanel : UserControl
    {

        // Segoe MDL2 Assets glyphs, see https://learn.microsoft.com/windows/apps/design/style/segoe-ui-symbol-font
        private const string IconFontName = "Segoe MDL2 Assets";
        private const string ChevronUpGlyph = "\uE70E";
        private const string ChevronDownGlyph = "\uE70D";
        private const string CancelGlyph = "\uE711";

        private static readonly bool _isIconFontInstalled = IsFontInstalled(IconFontName);

        private readonly TableLayoutPanel _layoutPanel = new TableLayoutPanel();
        private readonly Label _findLabel = new Label();
        private readonly Label _replaceLabel = new Label();
        private readonly TextBox _findTextBox = new TextBox { Name = "FindTextBox" };
        private readonly TextBox _replaceTextBox = new TextBox { Name = "ReplaceTextBox" };
        private readonly CheckBox _matchCaseCheckBox = new CheckBox();
        private readonly Button _findPreviousButton = new Button();
        private readonly Button _findNextButton = new Button();
        private readonly Button _closeButton = new Button();
        private readonly Button _replaceButton = new Button();
        private readonly Button _replaceAllButton = new Button();
        private readonly ToolTip _toolTip = new ToolTip();

        private Font _textFont; // Made by ApplyFonts
        private Font _iconFont;


        /// <summary>
        /// Initializes a new instance of the <see cref="FindReplacePanel"/> class.
        /// </summary>
        public FindReplacePanel()
        {
            SuspendLayout();
            _layoutPanel.SuspendLayout();

            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Visible = false;

            _layoutPanel.AutoSize = true;
            _layoutPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _layoutPanel.Dock = DockStyle.Fill;
            _layoutPanel.ColumnCount = 6;
            _layoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _layoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            _layoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _layoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _layoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _layoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _layoutPanel.RowCount = 2;
            _layoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _layoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            InitializeLabel(_findLabel, "Find");
            InitializeLabel(_replaceLabel, "Replace");

            InitializeTextBox(_findTextBox, "Text to find (Enter: next, Shift+Enter: previous)");
            InitializeTextBox(_replaceTextBox, "Replacement text (Enter: replace)");

            _matchCaseCheckBox.Appearance = Appearance.Button;
            _matchCaseCheckBox.AutoSize = true;
            _matchCaseCheckBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            _matchCaseCheckBox.Text = "Aa";
            _matchCaseCheckBox.TextAlign = ContentAlignment.MiddleCenter;
            _matchCaseCheckBox.UseVisualStyleBackColor = true;
            _toolTip.SetToolTip(_matchCaseCheckBox, "Match case");

            InitializeIconButton(_findPreviousButton, ChevronUpGlyph, "\u25B2", "Find previous (Shift+F3)", (s, e) => FindNext(false));
            InitializeIconButton(_findNextButton, ChevronDownGlyph, "\u25BC", "Find next (F3)", (s, e) => FindNext(true));
            InitializeIconButton(_closeButton, CancelGlyph, "\u00D7", "Close (Esc)", (s, e) => HidePanel());

            InitializeTextButton(_replaceButton, "Replace", "Replace this occurrence and find the next", (s, e) => ReplaceNext());
            InitializeTextButton(_replaceAllButton, "All", "Replace all occurrences in the lyric", (s, e) => ReplaceAll());

            _layoutPanel.Controls.Add(_findLabel, 0, 0);
            _layoutPanel.Controls.Add(_findTextBox, 1, 0);
            _layoutPanel.Controls.Add(_matchCaseCheckBox, 2, 0);
            _layoutPanel.Controls.Add(_findPreviousButton, 3, 0);
            _layoutPanel.Controls.Add(_findNextButton, 4, 0);
            _layoutPanel.Controls.Add(_closeButton, 5, 0);
            _layoutPanel.Controls.Add(_replaceLabel, 0, 1);
            _layoutPanel.Controls.Add(_replaceTextBox, 1, 1);
            _layoutPanel.Controls.Add(_replaceButton, 2, 1);
            _layoutPanel.SetColumnSpan(_replaceButton, 2);
            _layoutPanel.Controls.Add(_replaceAllButton, 4, 1);
            _layoutPanel.SetColumnSpan(_replaceAllButton, 2);

            _findTextBox.KeyDown += FindTextBox_KeyDown;
            _replaceTextBox.KeyDown += ReplaceTextBox_KeyDown;

            Controls.Add(_layoutPanel);
            ApplyFonts();

            _layoutPanel.ResumeLayout(false);
            _layoutPanel.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }


        /// <summary>
        /// Occurs when the panel has a message for the user, e.g. that the text is not found.
        /// </summary>
        public event EventHandler<string> StatusMessage;


        /// <summary>
        /// Gets or sets the lyric text box that this panel searches.
        /// </summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public SpellBox Target { get; set; }


        /// <summary>
        /// Puts the cursor in the find text.
        /// </summary>
        public void FocusFindText()
        {
            _findTextBox.Focus();
            _findTextBox.SelectAll();
        }


        /// <summary>
        /// Shows the panel, with the replace row if <paramref name="isReplace"/> is set, and puts the cursor in the find
        /// text, which becomes the text selected in the lyric if it is on one line.
        /// </summary>
        /// <param name="isReplace">if set to <c>true</c> the replace row is shown too; else only the find row.</param>
        public void ShowPanel(bool isReplace)
        {
            var isReplaceAllowed = isReplace && !(Target?.ReadOnly ?? true);

            _replaceLabel.Visible = isReplaceAllowed;
            _replaceTextBox.Visible = isReplaceAllowed;
            _replaceButton.Visible = isReplaceAllowed;
            _replaceAllButton.Visible = isReplaceAllowed;

            var selectedText = Target?.SelectedText ?? string.Empty;

            if ((selectedText.Length > 0) && (selectedText.IndexOfAny(new[] { '\r', '\n' }) < 0))
                _findTextBox.Text = selectedText;

            Visible = true;

            // Windows Forms scales the panel's font to another display without OnFontChanged, also while it is hidden (1g16)
            ApplyFonts();

            _findTextBox.Focus();
            _findTextBox.SelectAll();
        }


        /// <summary>
        /// Hides the panel and returns the cursor to the lyric.
        /// </summary>
        public void HidePanel()
        {
            Visible = false;
            Target?.Focus();
        }


        /// <summary>
        /// Finds the next or previous occurrence of the find text, starting over at the other end of the lyric if needed.
        /// If there is nothing to find yet, the panel is shown instead.
        /// </summary>
        /// <param name="isForward">if set to <c>true</c> searches forward; else backward.</param>
        /// <returns><c>true</c> if the text is found; else <c>false</c>.</returns>
        public bool FindNext(bool isForward)
        {
            if (Target == null) return false;

            var findText = _findTextBox.Text;

            if (findText.Length == 0)
            {
                ShowPanel(_replaceTextBox.Visible);
                return false;
            }

            var text = Target.Text ?? string.Empty;
            var idx = isForward
                ? TextSearch.FindNext(text, findText, Target.SelectionStart + Target.SelectionLength, _matchCaseCheckBox.Checked)
                : TextSearch.FindPrevious(text, findText, Target.SelectionStart, _matchCaseCheckBox.Checked);

            if (idx < 0)
            {
                OnStatusMessage($"Cannot find \"{findText}\"");
                return false;
            }

            // The lyric, a WPF text box, shows its selection without the focus only if it lost the focus with a selection, so
            // Ctrl+F, a text and Enter in a newly opened lyrics window selected the text invisibly. So when the cursor is in
            // the panel, the lyric gets the focus while it is selected, and the cursor goes back where it was (1c4). The host
            // is selected first, as the WPF text box can only take the focus when its host has the Windows focus.
            var panelControl = ContainsFocus ? ActiveControl : null;

            if (panelControl != null)
            {
                Target.Select();
                Target.Focus();
            }

            Target.Select(idx, findText.Length);
            Target.ScrollToCaret();

            panelControl?.Focus();

            OnStatusMessage(string.Empty);

            return true;
        }


        /// <summary>
        /// Replaces the selected occurrence of the find text, if it is selected, and finds the next one, as in Notepad.
        /// </summary>
        private void ReplaceNext()
        {
            if ((Target == null) || Target.ReadOnly || (_findTextBox.Text.Length == 0)) return;

            if (TextSearch.IsMatch(Target.SelectedText, _findTextBox.Text, _matchCaseCheckBox.Checked))
                Target.ReplaceSelection(_replaceTextBox.Text);

            FindNext(true);
        }


        /// <summary>
        /// Replaces all occurrences of the find text in the whole lyric, as one step that a single undo takes back.
        /// </summary>
        private void ReplaceAll()
        {
            if ((Target == null) || Target.ReadOnly || (_findTextBox.Text.Length == 0)) return;

            var findText = _findTextBox.Text;
            var replaceText = _replaceTextBox.Text;
            var indexes = TextSearch.FindAll(Target.Text ?? string.Empty, findText, _matchCaseCheckBox.Checked);

            if (indexes.Count == 0)
            {
                OnStatusMessage($"Cannot find \"{findText}\"");
                return;
            }

            Target.BeginChange();

            try
            {
                // From the end, so that the indexes before each replacement stay valid
                foreach (var idx in indexes.Reverse())
                {
                    Target.Select(idx, findText.Length);
                    Target.ReplaceSelection(replaceText);
                }
            }
            finally
            {
                Target.EndChange();
            }

            OnStatusMessage((indexes.Count == 1) ? "1 occurrence replaced" : $"{indexes.Count} occurrences replaced");
        }


        private void FindTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;

            e.SuppressKeyPress = true; // No beep
            FindNext(!e.Shift);
        }


        private void ReplaceTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;

            e.SuppressKeyPress = true; // No beep
            ReplaceNext();
        }


        private void OnStatusMessage(string message)
        {
            StatusMessage?.Invoke(this, message);
        }


        private static void InitializeLabel(Label label, string text)
        {
            label.Anchor = AnchorStyles.Left;
            label.AutoSize = true;
            label.Text = text;
        }


        private void InitializeTextBox(TextBox textBox, string toolTip)
        {
            textBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            _toolTip.SetToolTip(textBox, toolTip); // Its font is set by ApplyFonts
        }


        private void InitializeIconButton(Button button, string glyph, string fallbackText, string toolTip, EventHandler click)
        {
            button.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            button.AutoSize = true;
            button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button.UseVisualStyleBackColor = true;

            // The icon font is set by ApplyFonts
            button.Text = _isIconFontInstalled ? glyph : fallbackText;

            _toolTip.SetToolTip(button, toolTip);
            button.Click += click;
        }


        /// <summary>
        /// Gives the text boxes and the icon buttons fonts made from the panel's font, as it is now.
        /// </summary>
        /// <remarks>
        /// The text boxes need a font of their own: a text box that inherits a font scaled to a display with another scale
        /// goes on showing its text in the old size (see Utility.SetFontExplicitly, which leaves a user control alone). Made
        /// once, in the constructor, the fonts were those of the default font at 100 %, as the panel was not in the window
        /// yet, and they stayed so on a display at 150 % (1g7, 2026-12-25). So they are made again whenever the panel's
        /// font changes: when the panel is put into the window, and when the window's font is scaled to another display.
        /// </remarks>
        private void ApplyFonts()
        {
            // A font equal to the one a control has is not taken: Control.Font keeps its old object then, so an equal font
            // is never made, and the old one is disposed only when none of the controls has it any more, else a text box
            // created later fails with "Parameter is not valid" (1g9, 2026-12-25)
            var textFont = new Font(Font, Font.Style);

            if (textFont.Equals(_textFont))
                textFont.Dispose();
            else
            {
                var oldTextFont = _textFont;

                _textFont = textFont;
                _findTextBox.Font = _textFont;
                _replaceTextBox.Font = _textFont;
                DisposeIfUnused(oldTextFont);
            }

            // The icons are sized from the panel's font, so they scale with the rest of the window
            if (_isIconFontInstalled)
            {
                var iconFont = new Font(IconFontName, Font.SizeInPoints, FontStyle.Regular, GraphicsUnit.Point);

                if (iconFont.Equals(_iconFont))
                    iconFont.Dispose();
                else
                {
                    var oldIconFont = _iconFont;

                    _iconFont = iconFont;
                    _findPreviousButton.Font = _iconFont;
                    _findNextButton.Font = _iconFont;
                    _closeButton.Font = _iconFont;
                    DisposeIfUnused(oldIconFont);
                }
            }
        }


        private void DisposeIfUnused(Font font)
        {
            if (font == null) return;

            var controls = new Control[] { _findTextBox, _replaceTextBox, _findPreviousButton, _findNextButton, _closeButton };

            if (!controls.Any(c => ReferenceEquals(c.Font, font)))
                font.Dispose();
        }


        /// <inheritdoc />
        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            ApplyFonts();
        }


        /// <inheritdoc />
        /// <remarks>Windows Forms scales the panel's font to another display without OnFontChanged (1g16).</remarks>
        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            ApplyFonts();

            // The labels can keep their text measured at the old font after a move to another display, which cut "Replace"
            // off at 150 % (1h5w, 2026-12-26)
            this.RefreshTextMeasurement();
        }


        private void InitializeTextButton(Button button, string text, string toolTip, EventHandler click)
        {
            button.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            button.AutoSize = true;
            button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button.Text = text;
            button.UseVisualStyleBackColor = true;

            _toolTip.SetToolTip(button, toolTip);
            button.Click += click;
        }


        private static bool IsFontInstalled(string fontName)
        {
            using (var fonts = new InstalledFontCollection())
            {
                return fonts.Families.Any(f => string.Equals(f.Name, fontName, StringComparison.OrdinalIgnoreCase));
            }
        }


        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            // The controls would be disposed with the Controls collection anyway; named here for the analyzer (CA2213)
            if (disposing)
            {
                _toolTip.Dispose();
                _findLabel.Dispose();
                _replaceLabel.Dispose();
                _findTextBox.Dispose();
                _replaceTextBox.Dispose();
                _matchCaseCheckBox.Dispose();
                _findPreviousButton.Dispose();
                _findNextButton.Dispose();
                _closeButton.Dispose();
                _replaceButton.Dispose();
                _replaceAllButton.Dispose();
                _layoutPanel.Dispose();
                _textFont?.Dispose();
                _iconFont?.Dispose();
            }

            base.Dispose(disposing);
        }

    }

}
