// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

using log4net;
using log4net.Appender;

using MediaCenter.SharedComponents;

namespace MediaCenter.LyricsFinder.Model.Helpers
{

    /// <summary>
    /// Logging routines.
    /// </summary>
    [ComVisible(false)]
    public static class Logging
    {

        private static ILog _log;


        /// <summary>
        /// Initializes the logger with the specified parameters.
        /// </summary>
        /// <param name="loggerName">Name of the logger.</param>
        /// <param name="xmlConfigfileInfo">The log4net XML configuration file information.</param>
        public static void Init(string loggerName, FileInfo xmlConfigfileInfo)
        {
            _log = LogManager.GetLogger(loggerName);
            log4net.Config.XmlConfigurator.ConfigureAndWatch(xmlConfigfileInfo);
        }


        /// <summary>
        /// Scales the fonts that Windows Forms left out when a window moved to a display with another scale, and logs
        /// what happened to each font as a debug line (the logging is temporary, point 5).
        /// </summary>
        /// <param name="root">The form or user control.</param>
        /// <param name="fonts">The fonts from <see cref="SharedComponents.Utility.GetFontsForDpiChange"/>, taken before the change.</param>
        /// <param name="fromDpi">The DPI before the change.</param>
        /// <param name="toDpi">The DPI after the change.</param>
        // net48 DPI workaround: scales what Windows Forms leaves out, and logs the fonts (temporary diagnosis)
        internal static void ScaleFontsAfterDpiChange(Control root, Dictionary<object, Font> fonts, int fromDpi, int toDpi)
        {
            if ((root == null) || (fonts == null)) return;

            SharedComponents.Utility.ScaleToolStripItemFontsForDpi(root, fromDpi, toDpi);

            var lines = SharedComponents.Utility.DescribeFontsAfterDpiChange(root, fonts);

            var handle = root.IsHandleCreated ? $" 0x{root.Handle.ToInt64():X}" : string.Empty; // 1a7b
            _ = LogAsync(0, $"DPI change of {root.Name}{handle} from {fromDpi} to {toDpi}, bounds {root.Bounds} (temporary diagnosis):"
                + Environment.NewLine + "    " + string.Join(Environment.NewLine + "    ", lines), true);
        }


        /// <inheritdoc cref="ScaleFontsAfterDpiChange(Control, Dictionary{object, Font}, int, int)"/>
        internal static void ScaleFontsAfterDpiChange(Control root, Dictionary<object, Font> fonts, DpiChangedEventArgs e)
        {
            if (e != null)
                ScaleFontsAfterDpiChange(root, fonts, e.DeviceDpiOld, e.DeviceDpiNew);
        }


        /// <summary>
        /// Logs the message.
        /// </summary>
        /// <param name="progressPercentage">The progress percentage.</param>
        /// <param name="message">The message.</param>
        /// <param name="isDebug">if set to <c>true</c> [is debug].</param>
        public static async Task LogAsync(int progressPercentage, string message = null, bool isDebug = false)
        {
            if (_log == null) return;

            message = (message.IsNullOrEmptyTrimmed())
                ? string.Empty
                : message.Substring(0, 1).ToUpperInvariant() + message.Remove(0, 1);

            if (progressPercentage > 0)
                message = $"{progressPercentage,3}% - {message}";

            if (isDebug && _log.IsDebugEnabled)
                await Task.Run(() => _log.Debug(message));

            if (!isDebug && _log.IsInfoEnabled)
                await Task.Run(() => _log.Info(message));
        }


        /// <summary>
        /// Logs the error message.
        /// </summary>
        /// <param name="progressPercentage">The progress percentage.</param>
        /// <param name="message">The message.</param>
        /// <param name="exception">The exception.</param>
        public static async Task LogAsync(int progressPercentage, string message, Exception exception)
        {
            if (exception == null) throw new ArgumentNullException(nameof(exception));
            if (_log == null) return;

            var msg = message ?? string.Empty;

            msg += " " + exception.Message + Constants.NewLine;
            msg = msg.TrimStart();

            if (progressPercentage >= 0)
                msg = $"{progressPercentage,3}% - {msg}";

            if (_log.IsErrorEnabled)
                await Task.Run(() => _log.Error(msg, exception));
        }


        /// <summary>
        /// Logs the error message synchronously.
        /// </summary>
        /// <param name="message">The message.</param>
        /// <param name="exception">The exception, if any.</param>
        /// <remarks>
        /// For the last-chance exception handlers, where awaiting is impossible or could deadlock.
        /// </remarks>
        public static void LogError(string message, Exception exception = null)
        {
            if ((_log == null) || !_log.IsErrorEnabled) return;

            var msg = (message ?? string.Empty).Trim();

            if (exception == null)
                _log.Error(msg);
            else
                _log.Error(msg, exception);
        }


        /// <summary>
        /// Gets the full paths of the active log files, as resolved by log4net.
        /// </summary>
        /// <returns>The log file paths; empty if logging is not initialized.</returns>
        public static IReadOnlyList<string> GetLogFiles()
        {
            if (_log == null) return Array.Empty<string>();

            return _log.Logger.Repository.GetAppenders()
                .OfType<FileAppender>()
                .Select(a => a.File)
                .Where(f => !string.IsNullOrEmpty(f))
                .ToList();
        }


        /// <summary>
        /// Shows the log folder.
        /// </summary>
        /// <exception cref="System.Exception">No active log4net file appenders.</exception>
        /// <exception cref="Exception">No active log4net file appenders.</exception>
        public static void ShowLogDir()
        {
            ShowLogDir(null);
        }


        /// <summary>
        /// Shows the log folder, in a dialog owned by <paramref name="owner"/>, so that it opens
        /// on the owner's screen rather than where Windows places it.
        /// </summary>
        /// <param name="owner">The window that owns the dialog, or <c>null</c> for none.</param>
        /// <exception cref="Exception">No active log4net file appenders.</exception>
        public static void ShowLogDir(IWin32Window owner)
        {
            var appenders = _log.Logger.Repository.GetAppenders();

            if (!(appenders.FirstOrDefault() is FileAppender appender))
                throw new Exception("No active log4net file appenders.");

            var file = appender.File;
            var dir = Path.GetDirectoryName(file);
            var ext = Path.GetExtension(file);

            using (var logFileDialog = new OpenFileDialog
            {
                CheckPathExists = true,
                DefaultExt = ext,
                InitialDirectory = dir
            })
            {
                var result = logFileDialog.ShowDialog(owner);

                if ((result == DialogResult.OK) && (!string.IsNullOrEmpty(logFileDialog.FileName)))
                    Process.Start(logFileDialog.FileName);
            }
        }

    }

}
