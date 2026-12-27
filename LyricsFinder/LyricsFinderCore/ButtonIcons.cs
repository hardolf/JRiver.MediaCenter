// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;


namespace MediaCenter.LyricsFinder
{

    /// <summary>
    /// The icons of the start/stop buttons, drawn at the size of the display's scale, so they are sharp at any scale.
    /// </summary>
    /// <remarks>
    /// Drawn with GDI+ instead of a symbol font, so they look the same on Windows 10 and 11 ("Segoe Fluent Icons" is only
    /// found in Windows 11). The bitmaps in the resource files stay as the designer's images and the fallback.
    /// </remarks>
    internal static class ButtonIcons
    {

        /// <summary>
        /// The icons.
        /// </summary>
        internal enum Kind
        {
            /// <summary>A magnifier with a small green play triangle.</summary>
            SearchAllStart,

            /// <summary>A magnifier with a small red stop square, while "Search all" runs.</summary>
            SearchAllStop,

            /// <summary>A green play triangle.</summary>
            Play,

            /// <summary>Two orange pause bars.</summary>
            Pause,

            /// <summary>A red stop square.</summary>
            Stop,

            /// <summary>A blue diskette.</summary>
            Save
        }


        private const int LogicalIconSize = 16;
        private const int LogicalButtonPadding = 4;

        private static readonly Color _playColor = Color.ForestGreen;
        private static readonly Color _pauseColor = Color.DarkOrange;
        private static readonly Color _stopColor = Color.Firebrick;
        private static readonly Color _searchColor = Color.SteelBlue;


        /// <summary>
        /// Gives a start/stop button its icons at the given DPI. If they cannot be drawn, the button keeps its images.
        /// </summary>
        /// <param name="button">The button.</param>
        /// <param name="start">The icon shown when the button can start.</param>
        /// <param name="stop">The icon shown while it runs.</param>
        /// <param name="dpi">The DPI of the display the button is on.</param>
        internal static void Apply(StartStopToolStripButton button, Kind start, Kind stop, int dpi)
        {
            if ((button == null) || (dpi <= 0)) return;

            var size = LogicalIconSize * dpi / SharedComponents.Utility.LogicalDpi;

            // A button with a fixed size must still hold the icon
            if (!button.AutoSize && (button.Height > 0))
                size = Math.Min(size, button.Height - (LogicalButtonPadding * dpi / SharedComponents.Utility.LogicalDpi));

            if (size < LogicalIconSize) size = LogicalIconSize;

            Bitmap imageStart = null;
            Bitmap imageStop = null;

            try
            {
                imageStart = Create(start, size);
                imageStop = Create(stop, size);
            }
            catch (ArgumentException)
            {
                imageStart?.Dispose();
                imageStop?.Dispose();
                return;
            }
            catch (ExternalException)
            {
                imageStart?.Dispose();
                imageStop?.Dispose();
                return;
            }

            button.SetImages(imageStart, imageStop);
        }


        /// <summary>
        /// Gives a tool-strip item, e.g. a button, its icon at the given DPI. If it cannot be drawn, the item keeps its image.
        /// </summary>
        /// <param name="item">The item, which then owns the icon; its old icon is disposed if it was drawn here.</param>
        /// <param name="kind">The icon.</param>
        /// <param name="dpi">The DPI of the display the item is on.</param>
        internal static void ApplyImage(ToolStripItem item, Kind kind, int dpi)
        {
            if ((item == null) || (dpi <= 0)) return;

            var size = Math.Max(LogicalIconSize, LogicalIconSize * dpi / SharedComponents.Utility.LogicalDpi);
            Bitmap image;

            try
            {
                image = Create(kind, size);
            }
            catch (ArgumentException)
            {
                return;
            }
            catch (ExternalException)
            {
                return;
            }

            var old = item.Image;

            item.ImageScaling = ToolStripItemImageScaling.None;
            item.Image = image;

            if ((old != null) && (old.Tag as string == nameof(ButtonIcons)))
                old.Dispose();

            image.Tag = nameof(ButtonIcons);
        }


        /// <summary>
        /// Draws an icon.
        /// </summary>
        /// <param name="kind">The icon.</param>
        /// <param name="size">The width and height in pixels.</param>
        /// <returns>The icon; the caller disposes it.</returns>
        internal static Bitmap Create(Kind kind, int size)
        {
            if (size <= 0) throw new ArgumentOutOfRangeException(nameof(size));

            var ret = new Bitmap(size, size);

            using (var g = Graphics.FromImage(ret))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                var full = new RectangleF(0, 0, size, size);

                switch (kind)
                {
                    case Kind.SearchAllStart:
                    case Kind.SearchAllStop:
                        DrawMagnifier(g, size);

                        // The badge in the lower left, so the handle of the magnifier is still seen
                        var badgeSize = size * 0.6F;
                        var badge = new RectangleF(0, size - badgeSize, badgeSize, badgeSize);
                        var isPlay = kind == Kind.SearchAllStart;

                        DrawBadgeHalo(g, badge, isPlay, size);

                        if (isPlay)
                            FillPlay(g, badge, _playColor);
                        else
                            FillStop(g, badge, _stopColor);
                        break;

                    case Kind.Play:
                        FillPlay(g, full, _playColor);
                        break;

                    case Kind.Pause:
                        FillPause(g, full, _pauseColor);
                        break;

                    case Kind.Stop:
                        FillStop(g, full, _stopColor);
                        break;

                    case Kind.Save:
                        DrawDiskette(g, size);
                        break;

                    default:
                        throw new ArgumentOutOfRangeException(nameof(kind));
                }
            }

            return ret;
        }


        private static void DrawDiskette(Graphics g, int size)
        {
            var s = (float)size;

            // The body, with the upper right corner cut off as on a 3.5" diskette
            var body = new[]
            {
                new PointF(s * 0.08F, s * 0.08F),
                new PointF(s * 0.76F, s * 0.08F),
                new PointF(s * 0.92F, s * 0.24F),
                new PointF(s * 0.92F, s * 0.92F),
                new PointF(s * 0.08F, s * 0.92F),
            };

            using (var bodyBrush = new SolidBrush(_searchColor))
            using (var shutterBrush = new SolidBrush(Color.Gainsboro))
            using (var slotBrush = new SolidBrush(_searchColor))
            using (var labelBrush = new SolidBrush(Color.White))
            {
                g.FillPolygon(bodyBrush, body);

                // The metal shutter at the top, with its slot, and the label below
                g.FillRectangle(shutterBrush, s * 0.26F, s * 0.08F, s * 0.44F, s * 0.30F);
                g.FillRectangle(slotBrush, s * 0.52F, s * 0.13F, s * 0.11F, s * 0.20F);
                g.FillRectangle(labelBrush, s * 0.20F, s * 0.52F, s * 0.60F, s * 0.34F);
            }
        }


        private static void DrawMagnifier(Graphics g, int size)
        {
            var lensWidth = Math.Max(1.5F, size / 9F);
            var handleWidth = Math.Max(2F, size / 6.5F);
            var radius = size * 0.27F;
            var center = new PointF(size * 0.56F, size * 0.40F);

            using (var lensPen = new Pen(_searchColor, lensWidth))
            using (var handlePen = new Pen(_searchColor, handleWidth) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawEllipse(lensPen, center.X - radius, center.Y - radius, radius * 2, radius * 2);

                // From the lens at 45 degrees down to the lower right corner
                var offset = radius * 0.7071F;
                g.DrawLine(handlePen, center.X + offset, center.Y + offset, size * 0.90F, size * 0.90F);
            }
        }


        private static void DrawBadgeHalo(Graphics g, RectangleF badge, bool isPlay, int size)
        {
            // A white edge around the badge separates it from the magnifier
            var haloWidth = Math.Max(1.5F, size / 10F);

            using (var path = isPlay ? GetPlayPath(badge) : GetStopPath(badge))
            using (var halo = new Pen(Color.White, haloWidth * 2) { LineJoin = LineJoin.Round })
            using (var brush = new SolidBrush(Color.White))
            {
                g.DrawPath(halo, path);
                g.FillPath(brush, path);
            }
        }


        private static void FillPlay(Graphics g, RectangleF area, Color color)
        {
            using (var path = GetPlayPath(area))
            using (var brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }


        private static void FillPause(Graphics g, RectangleF area, Color color)
        {
            var top = area.Top + (area.Height * 0.15F);
            var height = area.Height * 0.70F;
            var width = area.Width * 0.22F;

            using (var brush = new SolidBrush(color))
            {
                g.FillRectangle(brush, area.Left + (area.Width * 0.22F), top, width, height);
                g.FillRectangle(brush, area.Left + (area.Width * 0.56F), top, width, height);
            }
        }


        private static void FillStop(Graphics g, RectangleF area, Color color)
        {
            using (var path = GetStopPath(area))
            using (var brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }


        private static GraphicsPath GetPlayPath(RectangleF area)
        {
            var path = new GraphicsPath();

            path.AddPolygon(new[]
            {
                new PointF(area.Left + (area.Width * 0.22F), area.Top + (area.Height * 0.14F)),
                new PointF(area.Left + (area.Width * 0.86F), area.Top + (area.Height * 0.50F)),
                new PointF(area.Left + (area.Width * 0.22F), area.Top + (area.Height * 0.86F))
            });

            return path;
        }


        private static GraphicsPath GetStopPath(RectangleF area)
        {
            var path = new GraphicsPath();
            var square = RectangleF.Inflate(area, -area.Width * 0.18F, -area.Height * 0.18F);
            var corner = Math.Max(1F, square.Width * 0.25F);

            path.AddArc(square.Left, square.Top, corner, corner, 180, 90);
            path.AddArc(square.Right - corner, square.Top, corner, corner, 270, 90);
            path.AddArc(square.Right - corner, square.Bottom - corner, corner, corner, 0, 90);
            path.AddArc(square.Left, square.Bottom - corner, corner, corner, 90, 90);
            path.CloseFigure();

            return path;
        }

    }

}
