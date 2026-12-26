using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

using MediaCenter.LyricsFinder.Model.Helpers;
using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder.Forms
{

    /// <summary>
    /// Form to show the about box.
    /// </summary>
    /// <seealso cref="System.Windows.Forms.Form" />
    public partial class AboutBox : Form
    {

        private readonly Assembly _assembly = null;
        private readonly Size _maxWindowSize;

        private readonly string _extraDescription = Constants.NewLine + "The LyricsFinder looks for lyrics in public lyric web services." + Constants.DoubleNewLine
            + "Lookup is done for all - or just one at a time - of the current songs in the \"Playing Now\" list in the JRiver Media Center." + Constants.DoubleNewLine
            + "The LyricsFinder can be used as a standalone program and/or as a plug-in for the JRiver Media Center." + Constants.DoubleNewLine
            + "The found lyrics are saved in the songs' tags.";


        /// <summary>
        /// Initializes a new instance of the <see cref="AboutBox" /> class.
        /// </summary>
        /// <param name="lyricsFinderCore">The lyrics finder core.</param>
        /// <exception cref="ArgumentNullException">entryAssembly</exception>
        public AboutBox(LyricsFinderCore lyricsFinderCore)
        {
            if (lyricsFinderCore == null) throw new ArgumentNullException(nameof(lyricsFinderCore));

            InitializeComponent();
            this.SetFontExplicitly(); // Lets the font follow a move to a display with another scale (2b2i4)

            // net48 DPI workaround: created on a display with the expected scale, and placed in OnLoad (1a15)
            this.PlaceOnOwnDpiDisplay();

            AllowTransparency = false;

            _assembly = lyricsFinderCore.EntryAssembly;
            _maxWindowSize = lyricsFinderCore.Size;
        }


        /// <summary>
        /// Gets the assembly company.
        /// </summary>
        /// <value>
        /// The assembly company.
        /// </value>
        private string AssemblyCompany
        {
            get
            {
                object[] attributes = _assembly.GetCustomAttributes(typeof(AssemblyCompanyAttribute), false);

                if (attributes.Length == 0)
                    return "";

                return ((AssemblyCompanyAttribute)attributes.FirstOrDefault())?.Company;
            }
        }


        /// <summary>
        /// Gets the assembly copyright.
        /// </summary>
        /// <value>
        /// The assembly copyright.
        /// </value>
        private string AssemblyCopyright
        {
            get
            {
                object[] attributes = _assembly.GetCustomAttributes(typeof(AssemblyCopyrightAttribute), false);

                if (attributes.Length == 0)
                    return "";

                return ((AssemblyCopyrightAttribute)attributes.FirstOrDefault())?.Copyright;
            }
        }


        /// <summary>
        /// Gets the assembly build date.
        /// </summary>
        /// <value>
        /// The assembly build date.
        /// </value>
        private string AssemblyBuildDate
        {
            get
            {
                var buildTime = _assembly.GetLinkerTime();

                return buildTime.ToLongDateString();
            }
        }


        /// <summary>
        /// Gets the assembly description.
        /// </summary>
        /// <value>
        /// The assembly description.
        /// </value>
        private string AssemblyDescription
        {
            get
            {
                object[] attributes = _assembly.GetCustomAttributes(typeof(AssemblyDescriptionAttribute), false);

                if (attributes.Length == 0)
                    return "";

                return ((AssemblyDescriptionAttribute)attributes.FirstOrDefault())?.Description;
            }
        }


        /// <summary>
        /// Gets the assembly product.
        /// </summary>
        /// <value>
        /// The assembly product.
        /// </value>
        private string AssemblyProduct
        {
            get
            {
                object[] attributes = _assembly.GetCustomAttributes(typeof(AssemblyProductAttribute), false);

                if (attributes.Length == 0)
                    return "";

                return ((AssemblyProductAttribute)attributes.FirstOrDefault())?.Product;
            }
        }


        /// <summary>
        /// Gets the assembly title.
        /// </summary>
        /// <value>
        /// The assembly title.
        /// </value>
        private string AssemblyTitle
        {
            get
            {
                object[] attributes = _assembly.GetCustomAttributes(typeof(AssemblyTitleAttribute), false);

                if (attributes.Length > 0)
                {
                    AssemblyTitleAttribute titleAttribute = (AssemblyTitleAttribute)attributes.FirstOrDefault();

                    if (!titleAttribute.Title.IsNullOrEmptyTrimmed())
                        return titleAttribute.Title;
                }

                return System.IO.Path.GetFileNameWithoutExtension(_assembly.CodeBase);
            }
        }


        /// <summary>
        /// Gets the assembly version.
        /// </summary>
        /// <value>
        /// The assembly version.
        /// </value>
        private string AssemblyVersion
        {
            get
            {
                var version = _assembly.GetName().Version;

                return $"{version.Major}.{version.Minor}.{version.Build}";
            }
        }


        /// <summary>
        /// Handles the Load event of the AboutBox control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void AboutBox_LoadAsync(object sender, EventArgs e)
        {
            try
            {
                Text = $"About {AssemblyTitle}";
                ProductNameLabel.Text = AssemblyProduct;
                VersionLabel.Text = $"Version {AssemblyVersion}";
                CopyrightLabel.Text = AssemblyCopyright;
                CompanyNameLabel.Text = AssemblyCompany;
                BuildDateLabel.Text = $"Build date {AssemblyBuildDate}";
                DescriptionTextBox.Text = AssemblyDescription + Constants.NewLine + _extraDescription;
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the Click event of the CloseButton control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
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
        /// Handles the LinkClicked event of the ReleaseNotesLinkLabel control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="LinkLabelLinkClickedEventArgs"/> instance containing the event data.</param>
        private async void LinkLabel_LinkClickedAsync(object sender, LinkLabelLinkClickedEventArgs e)
        {
            try
            {
                var path = string.Empty;

                if (sender == ProjectLinkLabel)
                    path = Model.Helpers.Utility.RepositoryUrl.ToString();
                else if (sender == DownloadsLinkLabel)
                    path = Model.Helpers.Utility.DownloadsUrl.ToString();
                else if (sender == ReleaseNotesLinkLabel)
                    path = Path.Combine(Path.GetDirectoryName(_assembly.Location), "ReleaseNotes.html");

                // Navigate to a URL.
                System.Diagnostics.Process.Start(path);
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
        }


        /// <summary>
        /// Handles the Click event of the UpdateCheckButton control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs"/> instance containing the event data.</param>
        private async void UpdateCheckButton_ClickAsync(object sender, EventArgs e)
        {
            try
            {
                await Model.Helpers.Utility.UpdateCheckWithRetriesAsync(_assembly.GetName().Version, _maxWindowSize, true);
            }
            catch (Exception ex)
            {
                await ErrorHandling.ShowAndLogErrorHandlerAsync($"Error in {SharedComponents.Utility.GetActualAsyncMethodName()} event.", ex);
            }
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
            if (e is null) throw new ArgumentNullException(nameof(e));

            base.OnDpiChanged(e);

            SharedComponents.Utility.ScaleToolStripItemFontsForDpi(this, e.DeviceDpiOld, e.DeviceDpiNew);
        }

    }

}
