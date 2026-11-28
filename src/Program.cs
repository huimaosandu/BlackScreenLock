using System;
using System.Threading;
using System.Windows.Forms;

namespace BlackScreenLock
{
    internal static class Program
    {
        private const string MutexName = "Local\\BlackScreenLock.SingleInstance.v1";
        internal const string HiddenWindowTitle = "BlackScreenLock.HiddenWindow";

        [STAThread]
        private static void Main(string[] args)
        {
            bool lockNow = false;
            bool unlockNow = false;
            bool resumeNow = false;
            int pauseSeconds = -1; // >=0 表示请求暂停保护
            bool selfTest = false;

            string[] list = args ?? new string[0];
            for (int i = 0; i < list.Length; i++)
            {
                string arg = (list[i] ?? string.Empty).Trim().ToLowerInvariant();
                if (arg == "--lock" || arg == "-lock" || arg == "/lock") lockNow = true;
                else if (arg == "--unlock" || arg == "-unlock" || arg == "/unlock") unlockNow = true;
                else if (arg == "--resume" || arg == "-resume" || arg == "/resume") resumeNow = true;
                else if (arg == "--selftest" || arg == "-selftest" || arg == "/selftest") selfTest = true;
                else if (arg.StartsWith("--pause=") || arg.StartsWith("-pause=") || arg.StartsWith("/pause="))
                {
                    // 写法：--pause=30
                    int parsed;
                    if (int.TryParse(arg.Substring(arg.IndexOf('=') + 1), out parsed) && parsed > 0)
                        pauseSeconds = parsed;
                    else
                        pauseSeconds = 30;
                }
                else if (arg == "--pause" || arg == "-pause" || arg == "/pause")
                {
                    // 写法：--pause 30（秒数可省略，默认 30）
                    pauseSeconds = 30;
                    if (i + 1 < list.Length)
                    {
                        int parsed;
                        if (int.TryParse(list[i + 1], out parsed) && parsed > 0)
                        {
                            pauseSeconds = parsed;
                            i++;
                        }
                    }
                }
            }

            if (pauseSeconds > 7200) pauseSeconds = 7200;

            if (selfTest)
            {
                Environment.ExitCode = SelfTest.Run();
                return;
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    IntPtr existing = NativeMethods.FindWindow(null, HiddenWindowTitle);
                    if (existing != IntPtr.Zero && lockNow)
                    {
                        NativeMethods.PostMessage(existing, MessageWindow.WM_APP_TOGGLE, IntPtr.Zero, IntPtr.Zero);
                    }
                    else if (existing != IntPtr.Zero && unlockNow)
                    {
                        NativeMethods.PostMessage(existing, MessageWindow.WM_APP_FORCE_UNLOCK, IntPtr.Zero, IntPtr.Zero);
                    }
                    else if (existing != IntPtr.Zero && pauseSeconds >= 0)
                    {
                        NativeMethods.PostMessage(existing, MessageWindow.WM_APP_PAUSE, (IntPtr)pauseSeconds, IntPtr.Zero);
                    }
                    else if (existing != IntPtr.Zero && resumeNow)
                    {
                        NativeMethods.PostMessage(existing, MessageWindow.WM_APP_RESUME, IntPtr.Zero, IntPtr.Zero);
                    }
                    else if (!lockNow && !unlockNow && pauseSeconds < 0 && !resumeNow)
                    {
                        MessageBox.Show(
                            "黑屏锁已经在运行。\n请使用任务栏通知区域的托盘图标操作，或直接按快捷键锁定。",
                            "黑屏锁", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try { NativeMethods.SetProcessDPIAware(); } catch { }

                App app = new App();
                if (!app.Ready)
                {
                    Log.Write("初始化未完成，进程结束");
                    return;
                }

                Application.Run(app);
                GC.KeepAlive(mutex);
            }
        }
    }
}
