
using System;


namespace MediaCenter.LyricsFinder
{

    partial class LyricsFinderCore
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;


        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing"><c>true</c> if managed resources should be disposed; else <c>false</c>.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { _currentLyricsFinderPlaylist = null; } catch { /* Ignore */ }
                try { _currentMcPlaylist = null; } catch { /* Ignore */ }
                try { _currentUnsortedMcPlaylistsResponse = null; } catch { /* Ignore */ }
                try { if (_bitmapForm != null) _bitmapForm.Close(); } catch { /* Ignore */ }
                try { if (_lyricForm != null) _lyricForm.Close(); } catch { /* Ignore */ }
                try { if (McPlayControl != null) McPlayControl.Dispose(); } catch { /* Ignore */ }
                try { if (_mainMcPlayControl != null) _mainMcPlayControl.Dispose(); } catch { /* Ignore */ }
                try { if (_noLyricsSearchList != null) _noLyricsSearchList.Clear(); } catch { /* Ignore */ }
                try { if (CurrentSortedMcPlaylists != null) CurrentSortedMcPlaylists.Clear(); } catch { /* Ignore */ }
                try { if (_cancellationTokenSource != null) _cancellationTokenSource.Dispose(); } catch { /* Ignore */ }
                try { if (_emptyCoverImage != null) _emptyCoverImage.Dispose(); } catch { /* Ignore */ }
                try { if (_emptyPlayPauseImage != null) _emptyPlayPauseImage.Dispose(); } catch { /* Ignore */ }
                try { DisposeContextPlayImages(); } catch { /* Ignore */ }
                try { if (_dataChangedFont != null) _dataChangedFont.Dispose(); } catch { /* Ignore */ }

                try
                {
                    if (_itemBitmaps != null)
                    {
                        for (int i = _itemBitmaps.Count - 1; i >= 0; i--)
                        {
                            _itemBitmaps[i].Dispose();
                        }

                        _itemBitmaps.Clear();
                    }
                } catch { /* Ignore */ }

                try { if (components != null) components.Dispose(); } catch { /* Ignore */ }
            }

            base.Dispose(disposing);
        }


        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify 
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(LyricsFinderCore));
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle1 = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle2 = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle3 = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle4 = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle5 = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle6 = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle7 = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle8 = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle9 = new System.Windows.Forms.DataGridViewCellStyle();
            this.MainContainer = new System.Windows.Forms.ToolStripContainer();
            this.BottomMenu = new System.Windows.Forms.MenuStrip();
            this.SearchAllStartStopButton = new MediaCenter.LyricsFinder.StartStopToolStripButton();
            this.DataChangedTextBox = new System.Windows.Forms.ToolStripTextBox();
            this.TestTextBox = new System.Windows.Forms.ToolStripTextBox();
            this.BottomOverwriteCheckBox = new MediaCenter.LyricsFinder.CheckBoxToolStripItem();
            this.MainStatusStrip = new System.Windows.Forms.StatusStrip();
            this.MainStatusLabel = new MediaCenter.LyricsFinder.WrappingStatusLabel();
            this.MainProgressBar = new MediaCenter.LyricsFinder.PercentProgressBar();
            this.NoticeStatusStrip = new System.Windows.Forms.StatusStrip();
            this.NoticeStatusLabel = new MediaCenter.LyricsFinder.WrappingStatusLabel();
            this.MainGridView = new System.Windows.Forms.DataGridView();
            this.PlayImage = new System.Windows.Forms.DataGridViewImageColumn();
            this.Index = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.Sequence = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.Key = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.Cover = new System.Windows.Forms.DataGridViewImageColumn();
            this.Artist = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.Album = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.Title = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.Lyrics = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.Status = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.TopMenu = new System.Windows.Forms.MenuStrip();
            this.FileMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.FileReloadMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.FileSelectPlaylistMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.dummyItemToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.FileSepMenuItem1 = new System.Windows.Forms.ToolStripSeparator();
            this.FileSaveMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.FileSepMenuItem2 = new System.Windows.Forms.ToolStripSeparator();
            this.FileExitMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ToolsMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ToolsSearchAllStartStopButton = new MediaCenter.LyricsFinder.StartStopToolStripButton();
            this.ToolsPlayStartStopButton = new MediaCenter.LyricsFinder.StartStopToolStripButton();
            this.ToolsPlayJumpAheadSmallMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ToolsPlayJumpBackSmallMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ToolsPlayJumpAheadLargeMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ToolsPlayJumpBackLargeMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ToolSepMenuItem1 = new System.Windows.Forms.ToolStripSeparator();
            this.ToolsItemInfoMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ToolSepMenuItem2 = new System.Windows.Forms.ToolStripSeparator();
            this.ToolsLyricServicesMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ToolsOptionsMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ToolSepMenuItem3 = new System.Windows.Forms.ToolStripSeparator();
            this.ToolsShowLogMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ToolSepMenuItem4 = new System.Windows.Forms.ToolStripSeparator();
            this.ToolsTestMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.HelpMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.TopSaveButton = new System.Windows.Forms.ToolStripButton();
            this.TopOverwriteCheckBox = new MediaCenter.LyricsFinder.CheckBoxToolStripItem();
            this.TopSearchAllStartStopButton = new MediaCenter.LyricsFinder.StartStopToolStripButton();
            this.HelpContentsMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.HelpReleaseNotesMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.HelpBugReportsMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.HelpSepMenuItem1 = new System.Windows.Forms.ToolStripSeparator();
            this.HelpLookForUpdatesMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.HelpSepMenuItem2 = new System.Windows.Forms.ToolStripSeparator();
            this.HelpAboutMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.TopSubMenu = new System.Windows.Forms.MenuStrip();
            this.TopSubMenuTextBox = new System.Windows.Forms.ToolStripLabel();
            this.MainContextMenu = new System.Windows.Forms.ContextMenuStrip(this.components);
            this.ContextClearLyricMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ContextEditMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ContextPlayPauseMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ContextPlayStopMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.ContextSepMenuItem1 = new System.Windows.Forms.ToolStripSeparator();
            this.ContextItemInfoMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.McStatusTimer = new System.Windows.Forms.Timer(this.components);
            this.UpdateCheckTimer = new System.Windows.Forms.Timer(this.components);
            this.ReadyTimer = new System.Windows.Forms.Timer(this.components);
            this.MainContainer.BottomToolStripPanel.SuspendLayout();
            this.MainContainer.ContentPanel.SuspendLayout();
            this.MainContainer.TopToolStripPanel.SuspendLayout();
            this.MainContainer.SuspendLayout();
            this.BottomMenu.SuspendLayout();
            this.MainStatusStrip.SuspendLayout();
            this.NoticeStatusStrip.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.MainGridView)).BeginInit();
            this.TopMenu.SuspendLayout();
            this.TopSubMenu.SuspendLayout();
            this.MainContextMenu.SuspendLayout();
            this.SuspendLayout();
            // 
            // MainContainer
            // 
            // 
            // MainContainer.BottomToolStripPanel
            // 
            this.MainContainer.BottomToolStripPanel.Controls.Add(this.BottomMenu);
            this.MainContainer.BottomToolStripPanel.Controls.Add(this.MainStatusStrip);
            this.MainContainer.BottomToolStripPanel.Controls.Add(this.NoticeStatusStrip);
            // 
            // MainContainer.ContentPanel
            // 
            this.MainContainer.ContentPanel.Controls.Add(this.MainGridView);
            this.MainContainer.ContentPanel.Size = new System.Drawing.Size(770, 103);
            this.MainContainer.Dock = System.Windows.Forms.DockStyle.Fill;
            // 
            // MainContainer.LeftToolStripPanel
            // 
            this.MainContainer.LeftToolStripPanel.Enabled = false;
            this.MainContainer.LeftToolStripPanelVisible = false;
            this.MainContainer.Location = new System.Drawing.Point(0, 0);
            this.MainContainer.Name = "MainContainer";
            // 
            // MainContainer.RightToolStripPanel
            // 
            this.MainContainer.RightToolStripPanel.Enabled = false;
            this.MainContainer.RightToolStripPanelVisible = false;
            this.MainContainer.Size = new System.Drawing.Size(770, 200);
            this.MainContainer.TabIndex = 0;
            this.MainContainer.Text = "toolStripContainer1";
            // 
            // MainContainer.TopToolStripPanel
            // 
            this.MainContainer.TopToolStripPanel.Controls.Add(this.TopMenu);
            this.MainContainer.TopToolStripPanel.Controls.Add(this.TopSubMenu);
            // 
            // BottomMenu
            // 
            this.BottomMenu.Dock = System.Windows.Forms.DockStyle.None;
            this.BottomMenu.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.SearchAllStartStopButton,
            this.DataChangedTextBox,
            this.TestTextBox,
            this.BottomOverwriteCheckBox});
            this.BottomMenu.Location = new System.Drawing.Point(0, 0);
            this.BottomMenu.Name = "BottomMenu";
            this.BottomMenu.Padding = new System.Windows.Forms.Padding(10, 2, 10, 2);
            this.BottomMenu.ShowItemToolTips = true;
            this.BottomMenu.Size = new System.Drawing.Size(770, 27);
            this.BottomMenu.TabIndex = 0;
            this.BottomMenu.Text = "menuStrip1";
            // 
            // SearchAllStartStopButton
            // 
            this.SearchAllStartStopButton.Alignment = System.Windows.Forms.ToolStripItemAlignment.Right;
            this.SearchAllStartStopButton.CheckOnClick = true;
            this.SearchAllStartStopButton.Clicked = false;
            this.SearchAllStartStopButton.Image = ((System.Drawing.Image)(resources.GetObject("SearchAllStartStopButton.Image")));
            this.SearchAllStartStopButton.ImageStart = ((System.Drawing.Bitmap)(resources.GetObject("SearchAllStartStopButton.ImageStart")));
            this.SearchAllStartStopButton.ImageStop = ((System.Drawing.Bitmap)(resources.GetObject("SearchAllStartStopButton.ImageStop")));
            this.SearchAllStartStopButton.ImageTransparentColor = System.Drawing.Color.Magenta;
            this.SearchAllStartStopButton.IsRunning = false;
            this.SearchAllStartStopButton.Margin = new System.Windows.Forms.Padding(2, 1, 4, 2);
            this.SearchAllStartStopButton.Name = "SearchAllStartStopButton";
            this.SearchAllStartStopButton.Size = new System.Drawing.Size(103, 20);
            this.SearchAllStartStopButton.Text = "Start search all";
            this.SearchAllStartStopButton.TextStart = "Start search all";
            this.SearchAllStartStopButton.TextStop = "Stop search all";
            this.SearchAllStartStopButton.ToolTipText = "Start / stop finding all the lyrics for the current playlist";
            // 
            // DataChangedTextBox
            // 
            this.DataChangedTextBox.AutoSize = false;
            this.DataChangedTextBox.AutoToolTip = true;
            this.DataChangedTextBox.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(192)))), ((int)(((byte)(255)))));
            this.DataChangedTextBox.BorderStyle = System.Windows.Forms.BorderStyle.None;
            this.DataChangedTextBox.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            this.DataChangedTextBox.Name = "DataChangedTextBox";
            this.DataChangedTextBox.ReadOnly = true;
            this.DataChangedTextBox.Size = new System.Drawing.Size(130, 16);
            this.DataChangedTextBox.Text = "Playlist data changed";
            this.DataChangedTextBox.TextBoxTextAlign = System.Windows.Forms.HorizontalAlignment.Center;
            this.DataChangedTextBox.ToolTipText = "Playlist data is changed and needs to be saved to the MediaCenter (use the File m" +
    "enu)";
            // 
            // TestTextBox
            // 
            this.TestTextBox.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.TestTextBox.Name = "TestTextBox";
            this.TestTextBox.Size = new System.Drawing.Size(100, 23);
            this.TestTextBox.Visible = false;
            // 
            // BottomOverwriteCheckBox
            // 
            this.BottomOverwriteCheckBox.Alignment = System.Windows.Forms.ToolStripItemAlignment.Right;
            this.BottomOverwriteCheckBox.Margin = new System.Windows.Forms.Padding(4, 1, 4, 2);
            this.BottomOverwriteCheckBox.Name = "BottomOverwriteCheckBox";
            this.BottomOverwriteCheckBox.Size = new System.Drawing.Size(80, 20);
            this.BottomOverwriteCheckBox.Text = "Overwrite";
            this.BottomOverwriteCheckBox.ToolTipText = "Overwrite existing lyrics (Alt+E)";
            this.BottomOverwriteCheckBox.CheckedChanged += new System.EventHandler(this.OverwriteCheckBox_CheckedChanged);
            // 
            // MainStatusStrip
            // 
            this.MainStatusStrip.Dock = System.Windows.Forms.DockStyle.None;
            this.MainStatusStrip.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.MainStatusLabel,
            this.MainProgressBar});
            this.MainStatusStrip.Location = new System.Drawing.Point(0, 27);
            this.MainStatusStrip.Name = "MainStatusStrip";
            this.MainStatusStrip.ShowItemToolTips = true;
            this.MainStatusStrip.Size = new System.Drawing.Size(770, 22);
            this.MainStatusStrip.SizingGrip = false;
            this.MainStatusStrip.TabIndex = 0;
            // 
            // MainStatusLabel
            // 
            this.MainStatusLabel.AutoSize = false;
            this.MainStatusLabel.AutoToolTip = true;
            this.MainStatusLabel.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text;
            this.MainStatusLabel.Name = "MainStatusLabel";
            this.MainStatusLabel.Size = new System.Drawing.Size(653, 17);
            this.MainStatusLabel.Spring = true;
            this.MainStatusLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // MainProgressBar
            // 
            this.MainProgressBar.Alignment = System.Windows.Forms.ToolStripItemAlignment.Right;
            this.MainProgressBar.AutoToolTip = true;
            this.MainProgressBar.Name = "MainProgressBar";
            this.MainProgressBar.Size = new System.Drawing.Size(100, 16);
            // 
            // NoticeStatusStrip
            // 
            this.NoticeStatusStrip.Dock = System.Windows.Forms.DockStyle.None;
            this.NoticeStatusStrip.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.NoticeStatusLabel});
            this.NoticeStatusStrip.Location = new System.Drawing.Point(0, 49);
            this.NoticeStatusStrip.Name = "NoticeStatusStrip";
            this.NoticeStatusStrip.ShowItemToolTips = true;
            this.NoticeStatusStrip.Size = new System.Drawing.Size(770, 22);
            this.NoticeStatusStrip.SizingGrip = false;
            this.NoticeStatusStrip.TabIndex = 1;
            this.NoticeStatusStrip.Visible = false;
            // 
            // NoticeStatusLabel
            // 
            this.NoticeStatusLabel.AutoSize = false;
            this.NoticeStatusLabel.AutoToolTip = true;
            this.NoticeStatusLabel.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold);
            this.NoticeStatusLabel.Name = "NoticeStatusLabel";
            this.NoticeStatusLabel.Size = new System.Drawing.Size(755, 17);
            this.NoticeStatusLabel.Spring = true;
            this.NoticeStatusLabel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // MainGridView
            // 
            this.MainGridView.AllowUserToAddRows = false;
            this.MainGridView.AllowUserToDeleteRows = false;
            this.MainGridView.AllowUserToOrderColumns = true;
            this.MainGridView.AllowUserToResizeRows = false;
            this.MainGridView.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            this.MainGridView.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] {
            this.PlayImage,
            this.Index,
            this.Sequence,
            this.Key,
            this.Cover,
            this.Artist,
            this.Album,
            this.Title,
            this.Lyrics,
            this.Status});
            dataGridViewCellStyle9.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle9.BackColor = System.Drawing.SystemColors.Window;
            dataGridViewCellStyle9.ForeColor = System.Drawing.SystemColors.WindowText;
            dataGridViewCellStyle9.SelectionBackColor = System.Drawing.SystemColors.Highlight;
            dataGridViewCellStyle9.SelectionForeColor = System.Drawing.SystemColors.HighlightText;
            dataGridViewCellStyle9.WrapMode = System.Windows.Forms.DataGridViewTriState.False;
            this.MainGridView.DefaultCellStyle = dataGridViewCellStyle9;
            this.MainGridView.Dock = System.Windows.Forms.DockStyle.Fill;
            this.MainGridView.Location = new System.Drawing.Point(0, 0);
            this.MainGridView.MultiSelect = false;
            this.MainGridView.Name = "MainGridView";
            this.MainGridView.ReadOnly = true;
            this.MainGridView.RowHeadersVisible = false;
            this.MainGridView.RowTemplate.Height = 30;
            this.MainGridView.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.MainGridView.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.MainGridView.Size = new System.Drawing.Size(770, 103);
            this.MainGridView.TabIndex = 3;
            this.MainGridView.CellDoubleClick += new System.Windows.Forms.DataGridViewCellEventHandler(this.MainGridView_CellDoubleClickAsync);
            this.MainGridView.CellFormatting += new System.Windows.Forms.DataGridViewCellFormattingEventHandler(this.MainGridView_CellFormattingAsync);
            this.MainGridView.CellMouseClick += new System.Windows.Forms.DataGridViewCellMouseEventHandler(this.MainGridView_CellMouseClickAsync);
            this.MainGridView.CellMouseMove += new System.Windows.Forms.DataGridViewCellMouseEventHandler(this.MainGridView_CellMouseMoveAsync);
            this.MainGridView.ColumnDisplayIndexChanged += new System.Windows.Forms.DataGridViewColumnEventHandler(this.MainGridView_ColumnDisplayIndexChangedAsync);
            this.MainGridView.ColumnHeaderMouseClick += new System.Windows.Forms.DataGridViewCellMouseEventHandler(this.MainGridView_ColumnHeaderMouseClickAsync);
            this.MainGridView.ColumnWidthChanged += new System.Windows.Forms.DataGridViewColumnEventHandler(this.MainGridView_ColumnWidthChangedAsync);
            this.MainGridView.SelectionChanged += new System.EventHandler(this.MainGridView_SelectionChangedAsync);
            this.MainGridView.MouseEnter += new System.EventHandler(this.MainGridView_MouseEnterAsync);
            this.MainGridView.MouseLeave += new System.EventHandler(this.MainGridView_MouseLeaveAsync);
            this.MainGridView.Resize += new System.EventHandler(this.MainGridView_ResizeAsync);
            // 
            // PlayImage
            // 
            this.PlayImage.HeaderText = "";
            this.PlayImage.MinimumWidth = 18;
            this.PlayImage.Name = "PlayImage";
            this.PlayImage.ReadOnly = true;
            this.PlayImage.Resizable = System.Windows.Forms.DataGridViewTriState.False;
            this.PlayImage.Width = 18;
            // 
            // Index
            // 
            dataGridViewCellStyle1.Alignment = System.Windows.Forms.DataGridViewContentAlignment.TopRight;
            this.Index.DefaultCellStyle = dataGridViewCellStyle1;
            this.Index.HeaderText = "Index";
            this.Index.Name = "Index";
            this.Index.ReadOnly = true;
            this.Index.Resizable = System.Windows.Forms.DataGridViewTriState.False;
            this.Index.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            this.Index.Visible = false;
            this.Index.Width = 40;
            // 
            // Sequence
            // 
            dataGridViewCellStyle2.Alignment = System.Windows.Forms.DataGridViewContentAlignment.TopRight;
            this.Sequence.DefaultCellStyle = dataGridViewCellStyle2;
            this.Sequence.HeaderText = "Seq";
            this.Sequence.Name = "Sequence";
            this.Sequence.ReadOnly = true;
            this.Sequence.Width = 40;
            // 
            // Key
            // 
            dataGridViewCellStyle3.Alignment = System.Windows.Forms.DataGridViewContentAlignment.TopRight;
            this.Key.DefaultCellStyle = dataGridViewCellStyle3;
            this.Key.HeaderText = "Key";
            this.Key.Name = "Key";
            this.Key.ReadOnly = true;
            this.Key.Resizable = System.Windows.Forms.DataGridViewTriState.False;
            this.Key.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            this.Key.Visible = false;
            this.Key.Width = 5;
            // 
            // Cover
            // 
            this.Cover.HeaderText = "Cover";
            this.Cover.ImageLayout = System.Windows.Forms.DataGridViewImageCellLayout.Zoom;
            this.Cover.Name = "Cover";
            this.Cover.ReadOnly = true;
            this.Cover.Width = 40;
            // 
            // Artist
            // 
            this.Artist.AutoSizeMode = System.Windows.Forms.DataGridViewAutoSizeColumnMode.Fill;
            dataGridViewCellStyle4.Alignment = System.Windows.Forms.DataGridViewContentAlignment.TopLeft;
            dataGridViewCellStyle4.Padding = new System.Windows.Forms.Padding(1);
            dataGridViewCellStyle4.WrapMode = System.Windows.Forms.DataGridViewTriState.True;
            this.Artist.DefaultCellStyle = dataGridViewCellStyle4;
            this.Artist.FillWeight = 150F;
            this.Artist.HeaderText = "Artist";
            this.Artist.MinimumWidth = 50;
            this.Artist.Name = "Artist";
            this.Artist.ReadOnly = true;
            // 
            // Album
            // 
            this.Album.AutoSizeMode = System.Windows.Forms.DataGridViewAutoSizeColumnMode.Fill;
            dataGridViewCellStyle5.Alignment = System.Windows.Forms.DataGridViewContentAlignment.TopLeft;
            dataGridViewCellStyle5.Padding = new System.Windows.Forms.Padding(1);
            dataGridViewCellStyle5.WrapMode = System.Windows.Forms.DataGridViewTriState.True;
            this.Album.DefaultCellStyle = dataGridViewCellStyle5;
            this.Album.FillWeight = 150F;
            this.Album.HeaderText = "Album";
            this.Album.MinimumWidth = 50;
            this.Album.Name = "Album";
            this.Album.ReadOnly = true;
            // 
            // Title
            // 
            this.Title.AutoSizeMode = System.Windows.Forms.DataGridViewAutoSizeColumnMode.Fill;
            dataGridViewCellStyle6.Alignment = System.Windows.Forms.DataGridViewContentAlignment.TopLeft;
            dataGridViewCellStyle6.Padding = new System.Windows.Forms.Padding(1);
            dataGridViewCellStyle6.WrapMode = System.Windows.Forms.DataGridViewTriState.True;
            this.Title.DefaultCellStyle = dataGridViewCellStyle6;
            this.Title.FillWeight = 150F;
            this.Title.HeaderText = "Title";
            this.Title.MinimumWidth = 50;
            this.Title.Name = "Title";
            this.Title.ReadOnly = true;
            // 
            // Lyrics
            // 
            this.Lyrics.AutoSizeMode = System.Windows.Forms.DataGridViewAutoSizeColumnMode.Fill;
            dataGridViewCellStyle7.Alignment = System.Windows.Forms.DataGridViewContentAlignment.TopLeft;
            dataGridViewCellStyle7.Padding = new System.Windows.Forms.Padding(1);
            dataGridViewCellStyle7.WrapMode = System.Windows.Forms.DataGridViewTriState.True;
            this.Lyrics.DefaultCellStyle = dataGridViewCellStyle7;
            this.Lyrics.FillWeight = 300F;
            this.Lyrics.HeaderText = "Lyrics";
            this.Lyrics.MinimumWidth = 50;
            this.Lyrics.Name = "Lyrics";
            this.Lyrics.ReadOnly = true;
            // 
            // Status
            // 
            dataGridViewCellStyle8.Alignment = System.Windows.Forms.DataGridViewContentAlignment.TopLeft;
            dataGridViewCellStyle8.Padding = new System.Windows.Forms.Padding(1);
            dataGridViewCellStyle8.WrapMode = System.Windows.Forms.DataGridViewTriState.True;
            this.Status.DefaultCellStyle = dataGridViewCellStyle8;
            this.Status.HeaderText = "Status";
            this.Status.Name = "Status";
            this.Status.ReadOnly = true;
            this.Status.Resizable = System.Windows.Forms.DataGridViewTriState.True;
            this.Status.Width = 150;
            // 
            // TopMenu
            // 
            this.TopMenu.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
            this.TopMenu.Dock = System.Windows.Forms.DockStyle.None;
            this.TopMenu.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.FileMenuItem,
            this.ToolsMenuItem,
            this.HelpMenuItem,
            this.TopSaveButton,
            this.TopOverwriteCheckBox,
            this.TopSearchAllStartStopButton});
            this.TopMenu.Location = new System.Drawing.Point(0, 0);
            this.TopMenu.Name = "TopMenu";
            this.TopMenu.ShowItemToolTips = true;
            this.TopMenu.Size = new System.Drawing.Size(770, 24);
            this.TopMenu.TabIndex = 0;
            this.TopMenu.TabStop = true;
            // 
            // FileMenuItem
            // 
            this.FileMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.FileReloadMenuItem,
            this.FileSelectPlaylistMenuItem,
            this.FileSepMenuItem1,
            this.FileSaveMenuItem,
            this.FileSepMenuItem2,
            this.FileExitMenuItem});
            this.FileMenuItem.Name = "FileMenuItem";
            this.FileMenuItem.Size = new System.Drawing.Size(37, 20);
            this.FileMenuItem.Text = "&File";
            // 
            // FileReloadMenuItem
            // 
            this.FileReloadMenuItem.Name = "FileReloadMenuItem";
            this.FileReloadMenuItem.ShortcutKeyDisplayString = "Alt+R, F5";
            this.FileReloadMenuItem.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Alt | System.Windows.Forms.Keys.R)));
            this.FileReloadMenuItem.Size = new System.Drawing.Size(255, 22);
            this.FileReloadMenuItem.Text = "&Reload current playlist";
            this.FileReloadMenuItem.ToolTipText = "Reload the Play Now list. \r\nAlso reconnects to the running Media Center, \r\nuseful" +
    " if the connect failed at startup of the standalone application.";
            this.FileReloadMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // FileSelectPlaylistMenuItem
            // 
            this.FileSelectPlaylistMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.dummyItemToolStripMenuItem});
            this.FileSelectPlaylistMenuItem.Name = "FileSelectPlaylistMenuItem";
            this.FileSelectPlaylistMenuItem.Size = new System.Drawing.Size(255, 22);
            this.FileSelectPlaylistMenuItem.Text = "Select playlist";
            this.FileSelectPlaylistMenuItem.DropDownOpening += new System.EventHandler(this.FileSelectPlaylistMenuItem_DropDownOpeningAsync);
            this.FileSelectPlaylistMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // dummyItemToolStripMenuItem
            // 
            this.dummyItemToolStripMenuItem.Name = "dummyItemToolStripMenuItem";
            this.dummyItemToolStripMenuItem.Size = new System.Drawing.Size(144, 22);
            this.dummyItemToolStripMenuItem.Text = "Dummy item";
            // 
            // FileSepMenuItem1
            // 
            this.FileSepMenuItem1.Name = "FileSepMenuItem1";
            this.FileSepMenuItem1.Size = new System.Drawing.Size(252, 6);
            // 
            // FileSaveMenuItem
            // 
            this.FileSaveMenuItem.Name = "FileSaveMenuItem";
            this.FileSaveMenuItem.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.S)));
            this.FileSaveMenuItem.Size = new System.Drawing.Size(255, 22);
            this.FileSaveMenuItem.Text = "&Save items to MediaCenter";
            this.FileSaveMenuItem.ToolTipText = "Save the found/changed lyrics to the song tags";
            this.FileSaveMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // FileSepMenuItem2
            // 
            this.FileSepMenuItem2.Name = "FileSepMenuItem2";
            this.FileSepMenuItem2.Size = new System.Drawing.Size(252, 6);
            this.FileSepMenuItem2.Visible = false;
            // 
            // FileExitMenuItem
            // 
            this.FileExitMenuItem.Name = "FileExitMenuItem";
            this.FileExitMenuItem.ShortcutKeyDisplayString = "Alt+F4";
            this.FileExitMenuItem.Size = new System.Drawing.Size(255, 22);
            this.FileExitMenuItem.Text = "E&xit";
            this.FileExitMenuItem.ToolTipText = "Close the Lyrics Finder standalone application";
            this.FileExitMenuItem.Visible = false;
            this.FileExitMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // ToolsMenuItem
            // 
            this.ToolsMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.ToolsSearchAllStartStopButton,
            this.ToolsPlayStartStopButton,
            this.ToolsPlayJumpAheadSmallMenuItem,
            this.ToolsPlayJumpBackSmallMenuItem,
            this.ToolsPlayJumpAheadLargeMenuItem,
            this.ToolsPlayJumpBackLargeMenuItem,
            this.ToolSepMenuItem1,
            this.ToolsItemInfoMenuItem,
            this.ToolSepMenuItem2,
            this.ToolsLyricServicesMenuItem,
            this.ToolsOptionsMenuItem,
            this.ToolSepMenuItem3,
            this.ToolsShowLogMenuItem,
            this.ToolSepMenuItem4,
            this.ToolsTestMenuItem});
            this.ToolsMenuItem.Name = "ToolsMenuItem";
            this.ToolsMenuItem.Size = new System.Drawing.Size(46, 20);
            this.ToolsMenuItem.Text = "&Tools";
            // 
            // ToolsSearchAllStartStopButton
            // 
            this.ToolsSearchAllStartStopButton.Clicked = false;
            this.ToolsSearchAllStartStopButton.Image = ((System.Drawing.Image)(resources.GetObject("ToolsSearchAllStartStopButton.Image")));
            this.ToolsSearchAllStartStopButton.ImageStart = ((System.Drawing.Bitmap)(resources.GetObject("ToolsSearchAllStartStopButton.ImageStart")));
            this.ToolsSearchAllStartStopButton.ImageStop = ((System.Drawing.Bitmap)(resources.GetObject("ToolsSearchAllStartStopButton.ImageStop")));
            this.ToolsSearchAllStartStopButton.ImageTransparentColor = System.Drawing.Color.Magenta;
            this.ToolsSearchAllStartStopButton.IsRunning = false;
            this.ToolsSearchAllStartStopButton.Name = "ToolsSearchAllStartStopButton";
            this.ToolsSearchAllStartStopButton.Size = new System.Drawing.Size(103, 20);
            this.ToolsSearchAllStartStopButton.Text = "&Stop search all";
            this.ToolsSearchAllStartStopButton.TextStart = "&Start search all";
            this.ToolsSearchAllStartStopButton.TextStop = "&Stop search all";
            this.ToolsSearchAllStartStopButton.ToolTipText = "Start / stop finding all the lyrics for the current playlist";
            // 
            // ToolsPlayStartStopButton
            // 
            this.ToolsPlayStartStopButton.Clicked = false;
            this.ToolsPlayStartStopButton.Image = ((System.Drawing.Image)(resources.GetObject("ToolsPlayStartStopButton.Image")));
            this.ToolsPlayStartStopButton.ImageStart = ((System.Drawing.Bitmap)(resources.GetObject("ToolsPlayStartStopButton.ImageStart")));
            this.ToolsPlayStartStopButton.ImageStop = ((System.Drawing.Bitmap)(resources.GetObject("ToolsPlayStartStopButton.ImageStop")));
            this.ToolsPlayStartStopButton.ImageTransparentColor = System.Drawing.Color.Magenta;
            this.ToolsPlayStartStopButton.IsRunning = false;
            this.ToolsPlayStartStopButton.Name = "ToolsPlayStartStopButton";
            this.ToolsPlayStartStopButton.Size = new System.Drawing.Size(76, 20);
            this.ToolsPlayStartStopButton.Text = "Stop play";
            this.ToolsPlayStartStopButton.TextStart = "Start play";
            this.ToolsPlayStartStopButton.TextStop = "Stop play";
            this.ToolsPlayStartStopButton.ToolTipText = "Start / stop play of the current item in the current playlist (Ctrl+P)";
            // 
            // ToolsPlayJumpAheadSmallMenuItem
            // 
            this.ToolsPlayJumpAheadSmallMenuItem.Name = "ToolsPlayJumpAheadSmallMenuItem";
            this.ToolsPlayJumpAheadSmallMenuItem.ShortcutKeyDisplayString = "Right";
            this.ToolsPlayJumpAheadSmallMenuItem.Size = new System.Drawing.Size(240, 22);
            this.ToolsPlayJumpAheadSmallMenuItem.Text = "Forward 5 seconds";
            this.ToolsPlayJumpAheadSmallMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // ToolsPlayJumpBackSmallMenuItem
            // 
            this.ToolsPlayJumpBackSmallMenuItem.Name = "ToolsPlayJumpBackSmallMenuItem";
            this.ToolsPlayJumpBackSmallMenuItem.ShortcutKeyDisplayString = "Left";
            this.ToolsPlayJumpBackSmallMenuItem.Size = new System.Drawing.Size(240, 22);
            this.ToolsPlayJumpBackSmallMenuItem.Text = "Rewind 5 seconds";
            this.ToolsPlayJumpBackSmallMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // ToolsPlayJumpAheadLargeMenuItem
            // 
            this.ToolsPlayJumpAheadLargeMenuItem.Name = "ToolsPlayJumpAheadLargeMenuItem";
            this.ToolsPlayJumpAheadLargeMenuItem.ShortcutKeyDisplayString = "Ctrl+Right";
            this.ToolsPlayJumpAheadLargeMenuItem.Size = new System.Drawing.Size(240, 22);
            this.ToolsPlayJumpAheadLargeMenuItem.Text = "Forward 10 seconds";
            this.ToolsPlayJumpAheadLargeMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // ToolsPlayJumpBackLargeMenuItem
            // 
            this.ToolsPlayJumpBackLargeMenuItem.Name = "ToolsPlayJumpBackLargeMenuItem";
            this.ToolsPlayJumpBackLargeMenuItem.ShortcutKeyDisplayString = "Ctrl+Left";
            this.ToolsPlayJumpBackLargeMenuItem.Size = new System.Drawing.Size(240, 22);
            this.ToolsPlayJumpBackLargeMenuItem.Text = "Rewind 10 seconds";
            this.ToolsPlayJumpBackLargeMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // ToolSepMenuItem1
            // 
            this.ToolSepMenuItem1.Name = "ToolSepMenuItem1";
            this.ToolSepMenuItem1.Size = new System.Drawing.Size(237, 6);
            // 
            // ToolsItemInfoMenuItem
            // 
            this.ToolsItemInfoMenuItem.Name = "ToolsItemInfoMenuItem";
            this.ToolsItemInfoMenuItem.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Alt | System.Windows.Forms.Keys.I)));
            this.ToolsItemInfoMenuItem.Size = new System.Drawing.Size(240, 22);
            this.ToolsItemInfoMenuItem.Text = "Item information";
            this.ToolsItemInfoMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // ToolSepMenuItem2
            // 
            this.ToolSepMenuItem2.Name = "ToolSepMenuItem2";
            this.ToolSepMenuItem2.Size = new System.Drawing.Size(237, 6);
            // 
            // ToolsLyricServicesMenuItem
            // 
            this.ToolsLyricServicesMenuItem.Name = "ToolsLyricServicesMenuItem";
            this.ToolsLyricServicesMenuItem.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Alt | System.Windows.Forms.Keys.Y)));
            this.ToolsLyricServicesMenuItem.Size = new System.Drawing.Size(240, 22);
            this.ToolsLyricServicesMenuItem.Text = "L&yric services...";
            this.ToolsLyricServicesMenuItem.ToolTipText = "Select the services to be used when searching for lyrics. \r\nYou can also change t" +
    "he search service order.";
            this.ToolsLyricServicesMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // ToolsOptionsMenuItem
            // 
            this.ToolsOptionsMenuItem.Name = "ToolsOptionsMenuItem";
            this.ToolsOptionsMenuItem.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Alt | System.Windows.Forms.Keys.O)));
            this.ToolsOptionsMenuItem.Size = new System.Drawing.Size(240, 22);
            this.ToolsOptionsMenuItem.Text = "&Options...";
            this.ToolsOptionsMenuItem.ToolTipText = "Configure connection to Media Center Network Service";
            this.ToolsOptionsMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // ToolSepMenuItem3
            // 
            this.ToolSepMenuItem3.Name = "ToolSepMenuItem3";
            this.ToolSepMenuItem3.Size = new System.Drawing.Size(237, 6);
            // 
            // ToolsShowLogMenuItem
            // 
            this.ToolsShowLogMenuItem.Name = "ToolsShowLogMenuItem";
            this.ToolsShowLogMenuItem.Size = new System.Drawing.Size(240, 22);
            this.ToolsShowLogMenuItem.Text = "Show &logs folder...";
            this.ToolsShowLogMenuItem.ToolTipText = "Open the folder where the logs are located";
            this.ToolsShowLogMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // ToolSepMenuItem4
            // 
            this.ToolSepMenuItem4.Name = "ToolSepMenuItem4";
            this.ToolSepMenuItem4.Size = new System.Drawing.Size(237, 6);
            this.ToolSepMenuItem4.Visible = false;
            // 
            // ToolsTestMenuItem
            // 
            this.ToolsTestMenuItem.Name = "ToolsTestMenuItem";
            this.ToolsTestMenuItem.Size = new System.Drawing.Size(240, 22);
            this.ToolsTestMenuItem.Text = "Test";
            this.ToolsTestMenuItem.Visible = false;
            this.ToolsTestMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // HelpMenuItem
            // 
            this.HelpMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.HelpContentsMenuItem,
            this.HelpReleaseNotesMenuItem,
            this.HelpBugReportsMenuItem,
            this.HelpSepMenuItem1,
            this.HelpLookForUpdatesMenuItem,
            this.HelpSepMenuItem2,
            this.HelpAboutMenuItem});
            this.HelpMenuItem.Name = "HelpMenuItem";
            this.HelpMenuItem.Size = new System.Drawing.Size(44, 20);
            this.HelpMenuItem.Text = "&Help";
            // 
            // HelpContentsMenuItem
            // 
            this.HelpContentsMenuItem.Name = "HelpContentsMenuItem";
            this.HelpContentsMenuItem.ShortcutKeys = System.Windows.Forms.Keys.F1;
            this.HelpContentsMenuItem.Size = new System.Drawing.Size(219, 22);
            this.HelpContentsMenuItem.Text = "&Help contents...";
            this.HelpContentsMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // HelpReleaseNotesMenuItem
            // 
            this.HelpReleaseNotesMenuItem.Name = "HelpReleaseNotesMenuItem";
            this.HelpReleaseNotesMenuItem.Size = new System.Drawing.Size(219, 22);
            this.HelpReleaseNotesMenuItem.Text = "&Release notes...";
            this.HelpReleaseNotesMenuItem.ToolTipText = "Show what is new and changed in each version of LyricsFinder";
            this.HelpReleaseNotesMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // HelpBugReportsMenuItem
            // 
            this.HelpBugReportsMenuItem.Name = "HelpBugReportsMenuItem";
            this.HelpBugReportsMenuItem.Size = new System.Drawing.Size(219, 22);
            this.HelpBugReportsMenuItem.Text = "Bug reports...";
            this.HelpBugReportsMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // HelpSepMenuItem1
            // 
            this.HelpSepMenuItem1.Name = "HelpSepMenuItem1";
            this.HelpSepMenuItem1.Size = new System.Drawing.Size(216, 6);
            // 
            // HelpLookForUpdatesMenuItem
            // 
            this.HelpLookForUpdatesMenuItem.Name = "HelpLookForUpdatesMenuItem";
            this.HelpLookForUpdatesMenuItem.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Alt | System.Windows.Forms.Keys.U)));
            this.HelpLookForUpdatesMenuItem.Size = new System.Drawing.Size(219, 22);
            this.HelpLookForUpdatesMenuItem.Text = "Look for updates...";
            this.HelpLookForUpdatesMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // HelpSepMenuItem2
            // 
            this.HelpSepMenuItem2.Name = "HelpSepMenuItem2";
            this.HelpSepMenuItem2.Size = new System.Drawing.Size(216, 6);
            // 
            // HelpAboutMenuItem
            // 
            this.HelpAboutMenuItem.Name = "HelpAboutMenuItem";
            this.HelpAboutMenuItem.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Alt | System.Windows.Forms.Keys.A)));
            this.HelpAboutMenuItem.Size = new System.Drawing.Size(219, 22);
            this.HelpAboutMenuItem.Text = "&About LyricsFinder...";
            this.HelpAboutMenuItem.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // TopSaveButton
            // 
            this.TopSaveButton.Enabled = false;
            this.TopSaveButton.Margin = new System.Windows.Forms.Padding(8, 0, 4, 0);
            this.TopSaveButton.Name = "TopSaveButton";
            this.TopSaveButton.Size = new System.Drawing.Size(51, 20);
            this.TopSaveButton.Text = "Save";
            this.TopSaveButton.ToolTipText = "Save the found/changed lyrics to the song tags (Ctrl+S)";
            this.TopSaveButton.Click += new System.EventHandler(this.TopSaveButton_Click);
            // 
            // TopOverwriteCheckBox
            // 
            this.TopOverwriteCheckBox.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.TopOverwriteCheckBox.Name = "TopOverwriteCheckBox";
            this.TopOverwriteCheckBox.Size = new System.Drawing.Size(80, 20);
            this.TopOverwriteCheckBox.Text = "Overwrite";
            this.TopOverwriteCheckBox.ToolTipText = "Overwrite existing lyrics (Alt+E)";
            this.TopOverwriteCheckBox.CheckedChanged += new System.EventHandler(this.OverwriteCheckBox_CheckedChanged);
            // 
            // TopSearchAllStartStopButton
            // 
            this.TopSearchAllStartStopButton.CheckOnClick = true;
            this.TopSearchAllStartStopButton.Clicked = false;
            this.TopSearchAllStartStopButton.IsRunning = false;
            this.TopSearchAllStartStopButton.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
            this.TopSearchAllStartStopButton.Name = "TopSearchAllStartStopButton";
            this.TopSearchAllStartStopButton.Size = new System.Drawing.Size(103, 20);
            this.TopSearchAllStartStopButton.Text = "Start search all";
            this.TopSearchAllStartStopButton.TextStart = "Start search all";
            this.TopSearchAllStartStopButton.TextStop = "Stop search all";
            this.TopSearchAllStartStopButton.ToolTipText = "Start / stop finding all the lyrics for the current playlist";
            // 
            // TopSubMenu
            // 
            this.TopSubMenu.BackgroundImageLayout = System.Windows.Forms.ImageLayout.None;
            this.TopSubMenu.Dock = System.Windows.Forms.DockStyle.None;
            this.TopSubMenu.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.TopSubMenuTextBox});
            this.TopSubMenu.Location = new System.Drawing.Point(0, 24);
            this.TopSubMenu.Name = "TopSubMenu";
            this.TopSubMenu.Size = new System.Drawing.Size(770, 24);
            this.TopSubMenu.TabIndex = 1;
            this.TopSubMenu.Text = "menuStrip1";
            // 
            // TopSubMenuTextBox
            // 
            this.TopSubMenuTextBox.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.TopSubMenuTextBox.Name = "TopSubMenuTextBox";
            this.TopSubMenuTextBox.Text = "Current playlist items";
            this.TopSubMenuTextBox.Click += new System.EventHandler(this.MenuItem_ClickAsync);
            // 
            // MainContextMenu
            // 
            this.MainContextMenu.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.ContextClearLyricMenuItem,
            this.ContextEditMenuItem,
            this.ContextPlayPauseMenuItem,
            this.ContextPlayStopMenuItem,
            this.ContextSepMenuItem1,
            this.ContextItemInfoMenuItem});
            this.MainContextMenu.Name = "ContextMenu";
            this.MainContextMenu.Size = new System.Drawing.Size(206, 120);
            this.MainContextMenu.Opening += new System.ComponentModel.CancelEventHandler(this.MainContextMenu_OpeningAsync);
            this.MainContextMenu.ItemClicked += new System.Windows.Forms.ToolStripItemClickedEventHandler(this.MainContextMenu_ItemClickedAsync);
            // 
            // ContextClearLyricMenuItem
            // 
            this.ContextClearLyricMenuItem.Name = "ContextClearLyricMenuItem";
            this.ContextClearLyricMenuItem.Size = new System.Drawing.Size(205, 22);
            this.ContextClearLyricMenuItem.Text = "Clear lyrics";
            // 
            // ContextEditMenuItem
            // 
            this.ContextEditMenuItem.Name = "ContextEditMenuItem";
            this.ContextEditMenuItem.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Alt | System.Windows.Forms.Keys.L)));
            this.ContextEditMenuItem.Size = new System.Drawing.Size(205, 22);
            this.ContextEditMenuItem.Text = "Edit / search lyrics";
            // 
            // ContextPlayPauseMenuItem
            // 
            this.ContextPlayPauseMenuItem.Name = "ContextPlayPauseMenuItem";
            this.ContextPlayPauseMenuItem.ShortcutKeyDisplayString = "Space";
            this.ContextPlayPauseMenuItem.Size = new System.Drawing.Size(205, 22);
            this.ContextPlayPauseMenuItem.Text = "Play / Pause";
            // 
            // ContextPlayStopMenuItem
            // 
            this.ContextPlayStopMenuItem.Name = "ContextPlayStopMenuItem";
            this.ContextPlayStopMenuItem.Size = new System.Drawing.Size(205, 22);
            this.ContextPlayStopMenuItem.Text = "Stop";
            // 
            // ContextSepMenuItem1
            // 
            this.ContextSepMenuItem1.Name = "ContextSepMenuItem1";
            this.ContextSepMenuItem1.Size = new System.Drawing.Size(202, 6);
            // 
            // ContextItemInfoMenuItem
            // 
            this.ContextItemInfoMenuItem.Name = "ContextItemInfoMenuItem";
            this.ContextItemInfoMenuItem.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Alt | System.Windows.Forms.Keys.I)));
            this.ContextItemInfoMenuItem.Size = new System.Drawing.Size(205, 22);
            this.ContextItemInfoMenuItem.Text = "Item information";
            // 
            // McStatusTimer
            // 
            this.McStatusTimer.Interval = 500;
            this.McStatusTimer.Tick += new System.EventHandler(this.McStatusTimer_TickAsync);
            // 
            // UpdateCheckTimer
            // 
            this.UpdateCheckTimer.Interval = 5000;
            this.UpdateCheckTimer.Tick += new System.EventHandler(this.UpdateCheckTimer_TickAsync);
            // 
            // ReadyTimer
            // 
            this.ReadyTimer.Tick += new System.EventHandler(this.ReadyTimer_TickAsync);
            // 
            // LyricsFinderCore
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.AutoSize = true;
            this.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink;
            this.BackColor = System.Drawing.SystemColors.Control;
            this.Controls.Add(this.MainContainer);
            this.ForeColor = System.Drawing.SystemColors.ControlText;
            this.MinimumSize = new System.Drawing.Size(700, 200);
            this.Name = "LyricsFinderCore";
            this.Size = new System.Drawing.Size(770, 200);
            this.Load += new System.EventHandler(this.LyricsFinderCore_LoadAsync);
            this.LocationChanged += new System.EventHandler(this.LyricsFinderCore_LocationChangedAsync);
            this.KeyDown += new System.Windows.Forms.KeyEventHandler(this.LyricsFinderCore_KeyDownAsync);
            this.Move += new System.EventHandler(this.LyricsFinderCore_LocationChangedAsync);
            this.Resize += new System.EventHandler(this.LyricsFinderCore_ResizeAsync);
            this.MainContainer.BottomToolStripPanel.ResumeLayout(false);
            this.MainContainer.BottomToolStripPanel.PerformLayout();
            this.MainContainer.ContentPanel.ResumeLayout(false);
            this.MainContainer.TopToolStripPanel.ResumeLayout(false);
            this.MainContainer.TopToolStripPanel.PerformLayout();
            this.MainContainer.ResumeLayout(false);
            this.MainContainer.PerformLayout();
            this.BottomMenu.ResumeLayout(false);
            this.BottomMenu.PerformLayout();
            this.MainStatusStrip.ResumeLayout(false);
            this.MainStatusStrip.PerformLayout();
            this.NoticeStatusStrip.ResumeLayout(false);
            this.NoticeStatusStrip.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.MainGridView)).EndInit();
            this.TopMenu.ResumeLayout(false);
            this.TopMenu.PerformLayout();
            this.TopSubMenu.ResumeLayout(false);
            this.TopSubMenu.PerformLayout();
            this.MainContextMenu.ResumeLayout(false);
            this.ResumeLayout(false);

        }

        #endregion


        private System.Windows.Forms.ToolStripContainer MainContainer;
        private System.Windows.Forms.StatusStrip MainStatusStrip;
        private WrappingStatusLabel MainStatusLabel;
        private System.Windows.Forms.MenuStrip TopMenu;
        private System.Windows.Forms.ToolStripMenuItem FileMenuItem;
        private System.Windows.Forms.ToolStripSeparator FileSepMenuItem2;
        private System.Windows.Forms.ToolStripMenuItem FileExitMenuItem;
        private System.Windows.Forms.ToolStripMenuItem ToolsMenuItem;
        private System.Windows.Forms.ToolStripMenuItem ToolsTestMenuItem;
        private System.Windows.Forms.MenuStrip BottomMenu;
        private StartStopToolStripButton SearchAllStartStopButton;
        private PercentProgressBar MainProgressBar;
        private System.Windows.Forms.StatusStrip NoticeStatusStrip;
        private WrappingStatusLabel NoticeStatusLabel;
        private System.Windows.Forms.DataGridView MainGridView;
        private System.Windows.Forms.ToolStripTextBox TestTextBox;
        private System.Windows.Forms.ToolStripMenuItem FileSaveMenuItem;
        private StartStopToolStripButton ToolsSearchAllStartStopButton;
        private System.Windows.Forms.ToolStripSeparator ToolSepMenuItem4;
        private System.Windows.Forms.MenuStrip TopSubMenu;
        private System.Windows.Forms.ToolStripLabel TopSubMenuTextBox;
        private System.Windows.Forms.ToolStripMenuItem ToolsLyricServicesMenuItem;
        private System.Windows.Forms.ToolStripMenuItem HelpMenuItem;
        private System.Windows.Forms.ToolStripMenuItem HelpAboutMenuItem;
        private System.Windows.Forms.ToolStripMenuItem ToolsShowLogMenuItem;
        private System.Windows.Forms.ToolStripMenuItem FileReloadMenuItem;
        private CheckBoxToolStripItem BottomOverwriteCheckBox;
        private CheckBoxToolStripItem TopOverwriteCheckBox;
        private System.Windows.Forms.ToolStripButton TopSaveButton;
        private StartStopToolStripButton TopSearchAllStartStopButton;
        private System.Windows.Forms.ToolStripMenuItem HelpContentsMenuItem;
        private System.Windows.Forms.ToolStripMenuItem HelpReleaseNotesMenuItem;
        private System.Windows.Forms.ToolStripSeparator HelpSepMenuItem1;
        private StartStopToolStripButton ToolsPlayStartStopButton;
        private System.Windows.Forms.ContextMenuStrip MainContextMenu;
        private System.Windows.Forms.ToolStripMenuItem ContextEditMenuItem;
        private System.Windows.Forms.ToolStripMenuItem ContextPlayPauseMenuItem;
        private System.Windows.Forms.ToolStripMenuItem ContextPlayStopMenuItem;
        private System.Windows.Forms.Timer McStatusTimer;
        private System.Windows.Forms.ToolStripMenuItem ToolsOptionsMenuItem;
        private System.Windows.Forms.ToolStripSeparator ToolSepMenuItem2;
        private System.Windows.Forms.ToolStripSeparator ToolSepMenuItem3;
        private System.Windows.Forms.ToolStripMenuItem HelpLookForUpdatesMenuItem;
        private System.Windows.Forms.ToolStripSeparator HelpSepMenuItem2;
        private System.Windows.Forms.Timer UpdateCheckTimer;
        private System.Windows.Forms.ToolStripSeparator FileSepMenuItem1;
        private System.Windows.Forms.ToolStripMenuItem FileSelectPlaylistMenuItem;
        private System.Windows.Forms.ToolStripMenuItem dummyItemToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem HelpBugReportsMenuItem;
        private System.Windows.Forms.ToolStripTextBox DataChangedTextBox;
        private System.Windows.Forms.ToolStripMenuItem ToolsPlayJumpAheadSmallMenuItem;
        private System.Windows.Forms.ToolStripMenuItem ToolsPlayJumpBackSmallMenuItem;
        private System.Windows.Forms.ToolStripMenuItem ToolsPlayJumpAheadLargeMenuItem;
        private System.Windows.Forms.ToolStripMenuItem ToolsPlayJumpBackLargeMenuItem;
        private System.Windows.Forms.ToolStripSeparator ToolSepMenuItem1;
        private System.Windows.Forms.ToolStripMenuItem ToolsItemInfoMenuItem;
        private System.Windows.Forms.ToolStripSeparator ContextSepMenuItem1;
        private System.Windows.Forms.ToolStripMenuItem ContextItemInfoMenuItem;
        private System.Windows.Forms.Timer ReadyTimer;
        private System.Windows.Forms.ToolStripMenuItem ContextClearLyricMenuItem;
        private System.Windows.Forms.DataGridViewImageColumn PlayImage;
        private System.Windows.Forms.DataGridViewTextBoxColumn Index;
        private System.Windows.Forms.DataGridViewTextBoxColumn Sequence;
        private System.Windows.Forms.DataGridViewTextBoxColumn Key;
        private System.Windows.Forms.DataGridViewImageColumn Cover;
        private System.Windows.Forms.DataGridViewTextBoxColumn Artist;
        private System.Windows.Forms.DataGridViewTextBoxColumn Album;
        private System.Windows.Forms.DataGridViewTextBoxColumn Title;
        private System.Windows.Forms.DataGridViewTextBoxColumn Lyrics;
        private System.Windows.Forms.DataGridViewTextBoxColumn Status;
    }

}
