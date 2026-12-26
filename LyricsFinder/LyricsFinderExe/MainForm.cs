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

using MediaCenter.LyricsFinder;
using MediaCenter.SharedComponents;

namespace MediaCenter.LyricsFinder
{

    /// <summary>
    /// Main form for standalone LyricsFinder for JRiver Media Center.
    /// </summary>
    /// <seealso cref="System.Windows.Forms.Form" />
    public partial class MainForm : Form
    {

        /***********************************/
        /******* Private class-wide   ******/
        /***** constants and variables *****/
        /***********************************/

        private readonly bool _isDesignTime = false;
        private readonly Size _minimumSizeAtLogicalDpi;
        private readonly Size _maximumSizeAtLogicalDpi;


        /************************/
        /***** Constructors *****/
        /************************/

        /// <summary>
        /// Initializes a new instance of the <see cref="MainForm"/> class.
        /// </summary>
        public MainForm()
        {
            // Upgrade User Settings from previous version the first time
            if (Properties.Settings.Default.UpgradeSettings)
            {
                Properties.Settings.Default.Upgrade();
                Properties.Settings.Default.UpgradeSettings = false;
            }

            InitializeComponent();
            this.SetFontExplicitly(); // Lets the font follow a move to a display with another scale (2b2i4)

            // net48 DPI workaround: the size limits at 100 %, scaled to each new DPI in OnDpiChanged (1a8m)
            _minimumSizeAtLogicalDpi = MinimumSize.ScaleForDpi(DeviceDpi, SharedComponents.Utility.LogicalDpi);
            _maximumSizeAtLogicalDpi = MaximumSize.ScaleForDpi(DeviceDpi, SharedComponents.Utility.LogicalDpi);

            // net48 workaround: the form's size grip reads the mouse position unsigned, so on a display left of or above
            // the primary one the whole bottom border resizes like the bottom-right corner (1a8t)
            SizeGripStyle = SizeGripStyle.Hide;

            _isDesignTime = (LicenseManager.UsageMode == LicenseUsageMode.Designtime);

            // The same multi-size icon as the exe (ApplicationIcon); the designer's icon is 32 px only
            using (var iconStream = typeof(MainForm).Assembly.GetManifestResourceStream("MediaCenter.LyricsFinder.Resource.Guitar.ico"))
            {
                if (iconStream != null)
                    Icon = new Icon(iconStream);
            }
        }


        /*********************/
        /***** Delegates *****/
        /*********************/

        /// <summary>
        /// Handles the Click event of the ExitButton control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void ExitButton_Click(object sender, EventArgs e)
        {
            try
            {
                Close();
            }
            catch (Exception ex)
            {
                ErrorHandler(ex);
            }
        }


        /// <summary>
        /// Handles the FormClosing event of the MainForm control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="FormClosingEventArgs"/> instance containing the event data.</param>
        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_isDesignTime) return;

            try
            {
                if ((LyricsFinderCore != null) && LyricsFinderCore.IsDataChanged)
                {
                    var result = MessageBox.Show("Data is changed and will be lost if you close.\nDo you want to close anyway?"
                        , "Data changed", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);

                    switch (result)
                    {
                        case DialogResult.Yes:
                            e.Cancel = false;
                            break;

                        case DialogResult.No:
                            e.Cancel = true;
                            break;

                        default:
                            break;
                    }
                }

                Properties.Settings.Default.MainFormLocation = Location;
                Properties.Settings.Default.MainFormSize = Size.ScaleForDpi(DeviceDpi, SharedComponents.Utility.LogicalDpi); // Saved at 100 %
                Properties.Settings.Default.Save();
            }
            catch (Exception ex)
            {
                ErrorHandler(ex);
            }
        }


        /// <summary>
        /// Handles the Load event of the MainForm control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void MainForm_Load(object sender, EventArgs e)
        {
            if (_isDesignTime) return;

            try
            {
                var assy = Assembly.GetExecutingAssembly();
                var ver = assy.GetName().Version;

                PlaceForm();

                RotButton.Visible = Properties.Settings.Default.ShowRotButton;
                Text = $"{Text} v{ver}";
            }
            catch (Exception ex)
            {
                ErrorHandler(ex);
            }
        }


        /// <summary>
        /// Handles the Shown event of the MainForm control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void MainForm_ShownAsync(object sender, EventArgs e)
        {
            if (_isDesignTime) return;

            try
            {
                await LyricsFinderCore.InitCoreAsync();
            }
            catch (Exception ex)
            {
                ErrorHandler(ex);
            }
        }


        /// <summary>
        /// Handles the Click event of the RotButton control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private void RotButton_Click(object sender, EventArgs e)
        {
            try
            {
                var rot = ExamineRot.GetRotText();

                using (var textForm = new TextForm("Running Object Table (ROT)", rot))
                {
                    textForm.ShowDialog(this); 
                }
            }
            catch (Exception ex)
            {
                ErrorHandler(ex);
            }
        }


        /**************************/
        /***** Misc. routines *****/
        /**************************/

        /// <summary>
        /// Places the form where it was the last time, with its saved size at the scale of that display.
        /// </summary>
        private void PlaceForm()
        {
            var location = Properties.Settings.Default.MainFormLocation;

            // net48 DPI workaround: moved first, as a move to a display with another scale changes DeviceDpi, and only
            // then is the saved size scaled to it (1a13)
            Location = location;

            this.SetFormLocationAndSize(location,
                Properties.Settings.Default.MainFormSize.ScaleForDpi(SharedComponents.Utility.LogicalDpi, DeviceDpi));
        }


        /// <summary>
        /// Error handler.
        /// </summary>
        /// <param name="ex">The exeption.</param>
        private void ErrorHandler(Exception ex)
        {
            var msg = $"A Fatal error occurred: {Constants.NewLine}{ex}";

            MessageBox.Show(msg, "Fatal error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }


        /// <inheritdoc />
        /// <remarks>Scales the size limits and the fonts that Windows Forms leaves out on a move to another display.</remarks>
        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));

            // net48 DPI workaround: the size limits, before and after Windows Forms' own handling (1a8m)
            this.ScaleSizeLimitsForDpi(_minimumSizeAtLogicalDpi, _maximumSizeAtLogicalDpi, e.DeviceDpiNew);

            base.OnDpiChanged(e);

            this.ScaleSizeLimitsForDpi(_minimumSizeAtLogicalDpi, _maximumSizeAtLogicalDpi, e.DeviceDpiNew);

            SharedComponents.Utility.ScaleToolStripItemFontsForDpi(this, e.DeviceDpiOld, e.DeviceDpiNew);
        }

    }

}
