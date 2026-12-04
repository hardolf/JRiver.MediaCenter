// Authors: Bent, with Claude Opus 5.5 (Anthropic)
/*
Description: Lyrics finder for JRiver Media Center

Author: Hardolf

Standalone program creation date:
2018.04.12

Version Number:
1.2.0

Modified: 2019.05.25 by Hardolf.
Modified: 2019.07.01 by Hardolf.
Modified: 2026.12.04: only one instance per user session.
*/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;


namespace MediaCenter.LyricsFinder
{

    static class Program
    {

        // "Local\" = one instance per user session; two instances would overwrite each other's LyricsFinder.xml
        private const string _singleInstanceMutexName = @"Local\MediaCenter.LyricsFinder.Standalone";


        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            using (var mutex = new Mutex(false, _singleInstanceMutexName, out var isFirstInstance))
            {
                if (!isFirstInstance)
                {
                    ActivateRunningInstance();
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                using (var mainForm = new MainForm())
                {
                    Application.Run(mainForm);
                }
            }
        }


        /// <summary>
        /// Brings the main window of the already running instance to the front, restoring it if minimized.
        /// </summary>
        private static void ActivateRunningInstance()
        {
            const int swRestore = 9;

            using (var current = Process.GetCurrentProcess())
            {
                foreach (var process in Process.GetProcessesByName(current.ProcessName))
                {
                    using (process)
                    {
                        if ((process.Id == current.Id) || (process.SessionId != current.SessionId))
                            continue;

                        var hWnd = process.MainWindowHandle;

                        // Still starting up: it has no window yet, so there is nothing to bring forward
                        if (hWnd == IntPtr.Zero)
                            continue;

                        if (NativeMethods.IsIconic(hWnd))
                            NativeMethods.ShowWindow(hWnd, swRestore);

                        NativeMethods.SetForegroundWindow(hWnd);
                        return;
                    }
                }
            }
        }

    }

}
