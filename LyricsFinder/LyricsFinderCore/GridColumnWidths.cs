// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder
{

    /// <summary>
    /// Converts the column widths of a grid to and from the text saved in the data file.
    /// </summary>
    /// <remarks>
    /// A column with <see cref="DataGridViewAutoSizeColumnMode.Fill"/> follows the width of the window, so its share of the
    /// space is saved instead of its width. The share is a number like a width, so widths saved by earlier versions can
    /// be read as shares, and it does not change when the window is resized. A fixed width is saved at 100 % display scale
    /// (<see cref="Utility.LogicalDpi"/>), so it fits whatever display the window opens on; widths saved by earlier
    /// versions were mostly saved at 100 %.
    /// </remarks>
    [ComVisible(false)]
    public static class GridColumnWidths
    {

        /// <summary>
        /// Gets the text with the widths and shares of the grid's columns.
        /// </summary>
        /// <param name="grid">The grid.</param>
        /// <param name="dpi">The DPI of the display the grid is on; the widths are saved at <see cref="Utility.LogicalDpi"/>.</param>
        /// <returns>The comma separated numbers, one for each column.</returns>
        /// <exception cref="ArgumentNullException">grid</exception>
        public static string ToText(DataGridView grid, int dpi = Utility.LogicalDpi)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));

            var ret = new List<string>();

            foreach (DataGridViewColumn column in grid.Columns)
            {
                var number = (column.AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill)
                    ? Math.Max(1, (int)Math.Round(column.FillWeight))
                    : Utility.ScaleForDpi(column.Width, dpi, Utility.LogicalDpi);

                ret.Add(number.ToString(CultureInfo.InvariantCulture));
            }

            return string.Join(",", ret);
        }


        /// <summary>
        /// Sets the widths and shares of the grid's columns.
        /// </summary>
        /// <param name="grid">The grid.</param>
        /// <param name="text">The text from <see cref="ToText"/>. A number that cannot be used leaves its column as it is.</param>
        /// <param name="dpi">The DPI of the display the grid is on; the saved widths are at <see cref="Utility.LogicalDpi"/>.</param>
        /// <exception cref="ArgumentNullException">grid</exception>
        public static void Restore(DataGridView grid, string text, int dpi = Utility.LogicalDpi)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (text.IsNullOrEmptyTrimmed()) return;

            var numbers = text.Split(',');

            for (var i = 0; i < Math.Min(numbers.Length, grid.Columns.Count); i++)
            {
                if (!int.TryParse(numbers[i], NumberStyles.None, CultureInfo.InvariantCulture, out var number) || (number <= 0))
                    continue;

                var column = grid.Columns[i];

                if (column.AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill)
                    column.FillWeight = number;
                else
                    column.Width = Math.Max(Utility.ScaleForDpi(number, Utility.LogicalDpi, dpi), column.MinimumWidth);
            }
        }

    }

}
