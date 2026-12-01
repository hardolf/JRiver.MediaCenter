// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MediaCenter.SharedComponents
{

    public static class AsyncUtility
    {

        private const int _sharingViolationHResult = unchecked((int)0x80070020); // ERROR_SHARING_VIOLATION

        private static readonly Random _random = new Random();
        private static readonly object _randomLock = new object();

        // These delegates enables asynchronous calls for setting
        // the control properties.

        public delegate bool GetControlEnabledCallback(Control control);
        public delegate string GetControlTextCallback(Control control);
        public delegate int GetProgressBarValueCallback(ProgressBar control);
        public delegate string GetToolStripItemTextCallback(ToolStripItem control);
        public delegate int GetToolStripProgressBarValueCallback(ToolStripProgressBar control);

        public delegate void SetControlEnabledCallback(Control control, bool enable);
        public delegate void SetControlTextCallback(Control control, string text);
        public delegate void SetProgressBarValueCallback(ProgressBar control, int value);
        public delegate void SetToolStripItemTextCallback(ToolStripItem control, string text);
        public delegate void SetToolStripProgressBarValueCallback(ToolStripProgressBar control, int value);

        // InvokeRequired required compares the thread ID of the
        // calling thread to the thread ID of the creating thread.
        // If these threads are different, it returns true.

        /// <summary>
        /// Appends the control text.
        /// </summary>
        /// <param name="control">The control.</param>
        /// <param name="text">The text.</param>
        /// <exception cref="ArgumentNullException">
        /// control
        /// or
        /// text
        /// </exception>
        public static void AppendControlText(this Control control, string text)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));
            if (text == null) throw new ArgumentNullException(nameof(text));

            if (control.InvokeRequired)
            {
                SetControlTextCallback d = new SetControlTextCallback(AppendControlText);
                control.Invoke(d, new object[] { control, text });
            }
            else
            {
                // TextBox method AppendText is limited in number of characters - hence this method...
                StringBuilder sb = new StringBuilder();

                control.SuspendLayout();

                sb.Append(control.Text);
                sb.Append(text);

                control.Text = sb.ToString();

                if (control is TextBoxBase)
                {
                    ((TextBoxBase)control).SelectionStart = sb.Length;
                    ((TextBoxBase)control).ScrollToCaret();
                }

                control.ResumeLayout();
            }
        }


        /// <summary>
        /// Gets the control enabled.
        /// </summary>
        /// <param name="control">The control.</param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException">control</exception>
        public static bool GetControlEnabled(this Control control)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));

            if (control.InvokeRequired)
            {
                GetControlEnabledCallback d = new GetControlEnabledCallback(GetControlEnabled);
                return (bool)control.Invoke(d, new object[] { control });
            }
            else
            {
                return control.Enabled;
            }
        }


        /// <summary>
        /// Gets the control text.
        /// </summary>
        /// <param name="control">The control.</param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException">control</exception>
        public static string GetControlText(this Control control)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));

            if (control.InvokeRequired)
            {
                GetControlTextCallback d = new GetControlTextCallback(GetControlText);
                return (string)control.Invoke(d, new object[] { control });
            }
            else
            {
                return control.Text;
            }
        }


        /// <summary>
        /// Gets the progress bar value.
        /// </summary>
        /// <param name="control">The control.</param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException">control</exception>
        public static int GetProgressBarValue(this ProgressBar control)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));

            if (control.InvokeRequired)
            {
                GetProgressBarValueCallback d = new GetProgressBarValueCallback(GetProgressBarValue);
                return (int)control.Invoke(d, new object[] { control });
            }
            else
            {
                return control.Value;
            }
        }


        /// <summary>
        /// Gets the tool strip item text.
        /// </summary>
        /// <param name="control">The control.</param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException">control</exception>
        public static string GetToolStripItemText(this ToolStripItem control)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));

            if (control.Owner.InvokeRequired)
            {
                GetToolStripItemTextCallback d = new GetToolStripItemTextCallback(GetToolStripItemText);
                return (string)control.Owner.Invoke(d, new object[] { control });
            }
            else
            {
                return control.Text;
            }
        }


        /// <summary>
        /// Gets the tool strip progress bar value.
        /// </summary>
        /// <param name="control">The control.</param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException">control</exception>
        public static int GetToolStripProgressBarValue(this ToolStripProgressBar control)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));

            if (control.Owner.InvokeRequired)
            {
                GetToolStripProgressBarValueCallback d = new GetToolStripProgressBarValueCallback(GetToolStripProgressBarValue);
                return (int)control.Owner.Invoke(d, new object[] { control });
            }
            else
            {
                return control.Value;
            }
        }


        /// <summary>
        /// Gets a randomized number of milliseconds, based on the standard delay.
        /// </summary>
        /// <param name="standardDelay">The standard delay in milliseconds; zero or negative gives no delay.</param>
        /// <returns>The randomized delay in milliseconds.</returns>
        /// <remarks>
        /// <para>
        /// Half of the standard delay is randomized, e.g. if standard delay is 4000 ms, the final delay may be somewhere between 2000 and 5999 ms.
        /// </para>
        /// <para>
        /// One shared <see cref="Random"/> is used: on .NET Framework a new instance is seeded from the system clock,
        /// so parallel searches starting within the same clock tick would all get the same delay.
        /// <see cref="Random"/> is not thread-safe, hence the lock.
        /// </para>
        /// </remarks>
        public static int GetRandomizedDelay(int standardDelay)
        {
            var standard = Math.Max(0, standardDelay);

            lock (_randomLock)
            {
                return _random.Next(standard / 2, (int)(standard * 1.5));
            }
        }


        /// <summary>
        /// Waits for a randomized number of milliseconds, based on the standard delay.
        /// </summary>
        /// <param name="standardDelay">The standard delay in milliseconds; zero or negative gives no delay.</param>
        /// <param name="cancellationToken">The cancellation token.</param>
        /// <remarks>
        /// See <see cref="GetRandomizedDelay(int)"/> for how the delay is randomized.
        /// </remarks>
        public static async Task RandomizedDelayAsync(int standardDelay, CancellationToken cancellationToken = default)
        {
            var delay = GetRandomizedDelay(standardDelay);

            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
        }


        /// <summary>
        /// Runs a file action, retrying as long as another process has the file open.
        /// </summary>
        /// <param name="fileAction">The file action.</param>
        /// <param name="maxAttempts">The maximum number of attempts.</param>
        /// <param name="delayMilliSeconds">The delay between the attempts in milliseconds.</param>
        /// <exception cref="ArgumentNullException">fileAction</exception>
        /// <exception cref="IOException">The file is still in use after the last attempt, or the action failed for another reason.</exception>
        /// <remarks>
        /// Background readers, such as a virus scanner or the Windows search indexer, may hold a file open for a moment.
        /// Only the sharing violation is retried, other failures are thrown at once.
        /// </remarks>
        public static async Task RetryOnSharingViolationAsync(Action fileAction, int maxAttempts = 5, int delayMilliSeconds = 200)
        {
            if (fileAction is null) throw new ArgumentNullException(nameof(fileAction));

            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    fileAction();

                    return;
                }
                catch (IOException ex) when ((ex.HResult == _sharingViolationHResult) && (attempt < maxAttempts))
                {
                    await Task.Delay(delayMilliSeconds).ConfigureAwait(false);
                }
            }
        }


        /// <summary>
        /// Sets the control enabled.
        /// </summary>
        /// <param name="control">The control.</param>
        /// <param name="enabled">if set to <c>true</c> [enabled].</param>
        /// <exception cref="ArgumentNullException">control</exception>
        public static void SetControlEnabled(this Control control, bool enabled)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));

            if (control.InvokeRequired)
            {
                SetControlEnabledCallback d = new SetControlEnabledCallback(SetControlEnabled);
                control.Invoke(d, new object[] { control, enabled });
            }
            else
            {
                control.Enabled = enabled;
                if (enabled && control.CanFocus)
                    control.Focus();
            }
        }


        /// <summary>
        /// Sets the control text.
        /// </summary>
        /// <param name="control">The control.</param>
        /// <param name="text">The text.</param>
        /// <exception cref="ArgumentNullException">
        /// control
        /// or
        /// text
        /// </exception>
        public static void SetControlText(this Control control, string text)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));
            if (text == null) throw new ArgumentNullException(nameof(text));

            if (control.InvokeRequired)
            {
                SetControlTextCallback d = new SetControlTextCallback(SetControlText);
                control.Invoke(d, new object[] { control, text });
            }
            else
            {
                control.SuspendLayout();

                control.Text = text;

                if (control is TextBoxBase)
                {
                    ((TextBoxBase)control).SelectionStart = text.Length;
                    ((TextBoxBase)control).ScrollToCaret();
                }

                control.ResumeLayout();
            }
        }


        /// <summary>
        /// Sets the progress bar value.
        /// </summary>
        /// <param name="control">The control.</param>
        /// <param name="value">The value.</param>
        /// <exception cref="ArgumentNullException">control</exception>
        public static void SetProgressBarValue(this ProgressBar control, int value)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));

            if (control.InvokeRequired)
            {
                SetProgressBarValueCallback d = new SetProgressBarValueCallback(SetProgressBarValue);
                control.Invoke(d, new object[] { control, value });
            }
            else
            {
                if (value < control.Minimum)
                    control.Value = control.Minimum;
                else if (value > control.Maximum)
                    control.Value = control.Maximum;
                else
                    control.Value = value;
            }
        }


        /// <summary>
        /// Sets the tool strip item text.
        /// </summary>
        /// <param name="control">The control.</param>
        /// <param name="text">The text.</param>
        /// <exception cref="ArgumentNullException">
        /// control
        /// or
        /// text
        /// </exception>
        public static void SetToolStripItemText(this ToolStripItem control, string text)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));
            if (text == null) throw new ArgumentNullException(nameof(text));

            if (control.Owner.InvokeRequired)
            {
                SetToolStripItemTextCallback d = new SetToolStripItemTextCallback(SetToolStripItemText);
                control.Owner.Invoke(d, new object[] { control, text });
            }
            else
            {
                control.Text = text;
            }
        }


        /// <summary>
        /// Sets the tool strip item tool tip text.
        /// </summary>
        /// <param name="control">The control.</param>
        /// <param name="text">The text.</param>
        /// <exception cref="ArgumentNullException">
        /// control
        /// or
        /// text
        /// </exception>
        public static void SetToolStripItemToolTipText(this ToolStripItem control, string text)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));
            if (text == null) throw new ArgumentNullException(nameof(text));

            if (control.Owner.InvokeRequired)
            {
                SetToolStripItemTextCallback d = new SetToolStripItemTextCallback(SetToolStripItemToolTipText);
                control.Owner.Invoke(d, new object[] { control, text });
            }
            else
            {
                control.Text = text;
            }
        }


        /// <summary>
        /// Sets the tool strip progress bar value.
        /// </summary>
        /// <param name="control">The control.</param>
        /// <param name="value">The value.</param>
        /// <exception cref="ArgumentNullException">control</exception>
        public static void SetToolStripProgressBarValue(this ToolStripProgressBar control, int value)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));

            if (control.Owner.InvokeRequired)
            {
                SetToolStripProgressBarValueCallback d = new SetToolStripProgressBarValueCallback(SetToolStripProgressBarValue);
                control.Owner.Invoke(d, new object[] { control, value });
            }
            else
            {
                control.Value = value;
            }
        }


        /// <summary>
        /// Wait for any task and return the task if the condition is met.
        /// Otherwise wait again for the other tasks until there is no more task to wait for.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="tasks">The tasks.</param>
        /// <param name="condition">The condition.</param>
        /// <returns>
        /// The result of the first task that finishes with a result that fulfills the condition;
        /// else the default value of the result type.
        /// </returns>
        /// <exception cref="ArgumentNullException">tasks
        /// or
        /// condition</exception>
        /// <remarks>
        /// <para>Inspired by Sir Rufo's answer in https://stackoverflow.com/questions/38289158/how-to-implement-task-whenany-with-a-predicate.</para>
        /// <para>The condition is tested on successfully completed tasks only. Reading <c>Result</c> on a faulted
        /// or canceled task throws an <see cref="AggregateException"/>, which would hide the original exception
        /// type from the caller. Faulted and canceled tasks are therefore skipped silently; use
        /// <see cref="CollectExceptions{T}(IEnumerable{Task{T}}, IList{Exception})"/> to inspect the failures.</para>
        /// </remarks>
        public static async Task<T> WhenAny<T>(this IEnumerable<Task<T>> tasks, Predicate<Task<T>> condition)
        {
            if (tasks is null) throw new ArgumentNullException(nameof(tasks));
            if (condition is null) throw new ArgumentNullException(nameof(condition));

            var taskList = tasks.ToList();

            while (taskList.Count > 0)
            {
                var task = await Task.WhenAny(taskList).ConfigureAwait(false);

                taskList.Remove(task);

                if ((task.Status == TaskStatus.RanToCompletion) && condition(task))
                    return task.Result;
            }

            return default;
        }


        /// <summary>
        /// Adds the exception of each faulted task to the exception list.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="tasks">The tasks.</param>
        /// <param name="exceptions">The exception list to add to.</param>
        /// <returns>The number of exceptions added.</returns>
        /// <exception cref="ArgumentNullException">tasks
        /// or
        /// exceptions</exception>
        /// <remarks>
        /// <para>Only completed tasks are inspected. Tasks that are still running are ignored, as are canceled
        /// tasks, which carry no exception.</para>
        /// <para>Each task's <see cref="AggregateException"/> is flattened and its inner exceptions are added
        /// individually, so the caller gets the original exception types with their own inner exception chains
        /// intact. Reading the exception also marks it as observed.</para>
        /// </remarks>
        public static int CollectExceptions<T>(this IEnumerable<Task<T>> tasks, IList<Exception> exceptions)
        {
            if (tasks is null) throw new ArgumentNullException(nameof(tasks));
            if (exceptions is null) throw new ArgumentNullException(nameof(exceptions));

            var ret = 0;

            foreach (var task in tasks)
            {
                if (!task.IsFaulted) continue;

                foreach (var exception in task.Exception.Flatten().InnerExceptions)
                {
                    if (exceptions.Contains(exception)) continue;

                    exceptions.Add(exception);
                    ret++;
                }
            }

            return ret;
        }


    }

}
