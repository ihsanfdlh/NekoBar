using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace DynamicIsland
{
    internal static class NativeMethods
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_APPWINDOW = 0x00040000;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const byte VK_VOLUME_MUTE = 0xAD;
        public const byte VK_VOLUME_DOWN = 0xAE;
        public const byte VK_VOLUME_UP = 0xAF;
        public const byte VK_MEDIA_NEXT_TRACK = 0xB0;
        public const byte VK_MEDIA_PREV_TRACK = 0xB1;
        public const byte VK_MEDIA_PLAY_PAUSE = 0xB3;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        public static void EnsureTopmost(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                // HWND_TOPMOST = -1, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE
                SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
            }
            catch { }
        }

        public static void PlaceWindowBehind(IntPtr hwndBehind, IntPtr hwndFront)
        {
            if (hwndBehind == IntPtr.Zero || hwndFront == IntPtr.Zero) return;
            try
            {
                // 0x0001 = SWP_NOSIZE, 0x0002 = SWP_NOMOVE, 0x0010 = SWP_NOACTIVATE
                SetWindowPos(hwndBehind, hwndFront, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
            }
            catch { }
        }

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int nLeftRect, int nTopRect, int nRightRect, int nBottomRect, int nWidthEllipse, int nHeightEllipse);

        [DllImport("user32.dll")]
        private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteObject(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AccentPolicy
        {
            public int AccentState;
            public int AccentFlags;
            public uint GradientColor;
            public int AnimationId;
        }

        public static void SetWindowBlur(IntPtr hwnd, bool enable)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                var accent = new AccentPolicy
                {
                    AccentState = enable ? 3 : 0, // 3 = ACCENT_ENABLE_BLURBEHIND, 0 = DISABLED
                    AccentFlags = enable ? 2 : 0,
                    GradientColor = 0
                };
                int size = Marshal.SizeOf(accent);
                IntPtr ptr = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(accent, ptr, false);
                    var data = new WindowCompositionAttributeData
                    {
                        Attribute = 19, // WCA_ACCENT_POLICY
                        Data = ptr,
                        SizeOfData = size
                    };
                    SetWindowCompositionAttribute(hwnd, ref data);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            catch { }
        }

        public static void SetRoundedRegion(IntPtr hwnd, int x1, int y1, int x2, int y2, int diameter)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                IntPtr hrgn = CreateRoundRectRgn(x1, y1, x2, y2, diameter, diameter);
                if (hrgn != IntPtr.Zero)
                {
                    if (SetWindowRgn(hwnd, hrgn, true) == 0)
                        DeleteObject(hrgn);
                }
            }
            catch { }
        }

        public static void ClearRoundedRegion(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try { SetWindowRgn(hwnd, IntPtr.Zero, true); } catch { }
        }

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;
            public ulong ToUInt64() { return ((ulong)dwHighDateTime << 32) | dwLowDateTime; }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        private static ulong _prevIdle, _prevKernel, _prevUser;
        private static bool _cpuPrimed = false;

        public static void ApplyToolWindow(IntPtr hwnd, bool clickThrough = false)
        {
            try
            {
                int style = GetWindowLong(hwnd, GWL_EXSTYLE);
                style = (style | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
                if (clickThrough) style |= (WS_EX_TRANSPARENT | WS_EX_NOACTIVATE);
                SetWindowLong(hwnd, GWL_EXSTYLE, style);
            }
            catch { }
        }

        public static void SendMediaKey(byte vk)
        {
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        public static double GetCpuUsagePercent()
        {
            FILETIME idle, kernel, user;
            if (!GetSystemTimes(out idle, out kernel, out user)) return 0;

            ulong i = idle.ToUInt64();
            ulong k = kernel.ToUInt64();
            ulong u = user.ToUInt64();

            if (!_cpuPrimed)
            {
                _prevIdle = i; _prevKernel = k; _prevUser = u;
                _cpuPrimed = true;
                return 0;
            }

            ulong idleDiff = i - _prevIdle;
            ulong totalDiff = (k - _prevKernel) + (u - _prevUser);
            _prevIdle = i; _prevKernel = k; _prevUser = u;

            if (totalDiff == 0) return 0;
            double usage = (1.0 - ((double)idleDiff / totalDiff)) * 100.0;
            return Math.Max(0, Math.Min(100, usage));
        }

        public static double GetRamUsagePercent()
        {
            MEMORYSTATUSEX mem = new MEMORYSTATUSEX();
            mem.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            if (GlobalMemoryStatusEx(ref mem))
            {
                return mem.dwMemoryLoad;
            }
            return 0;
        }

        public static bool IsForegroundFullscreen(IntPtr ownHwnd)
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == ownHwnd) return false;

                StringBuilder cls = new StringBuilder(128);
                GetClassName(fg, cls, cls.Capacity);
                string c = cls.ToString();
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" ||
                    c == "Shell_SecondaryTrayWnd" || c == "Windows.UI.Core.CoreWindow")
                    return false;

                RECT r;
                if (!GetWindowRect(fg, out r)) return false;

                IntPtr hMon = MonitorFromWindow(fg, 2); // MONITOR_DEFAULTTONEAREST
                MONITORINFO mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (hMon != IntPtr.Zero && GetMonitorInfo(hMon, ref mi))
                {
                    return r.Left <= mi.rcMonitor.Left && r.Top <= mi.rcMonitor.Top &&
                           r.Right >= mi.rcMonitor.Right && r.Bottom >= mi.rcMonitor.Bottom;
                }

                int sw = GetSystemMetrics(0);
                int sh = GetSystemMetrics(1);
                return r.Left <= 0 && r.Top <= 0 && r.Right >= sw && r.Bottom >= sh;
            }
            catch
            {
                return false;
            }
        }

        public static void DetectActiveMedia(out string source, out string title)
        {
            string dedicatedSource = null, dedicatedTitle = null;
            string browserSource = null, browserTitle = null;

            EnumWindows((hwnd, lParam) =>
            {
                if (!IsWindowVisible(hwnd)) return true;
                StringBuilder sb = new StringBuilder(256);
                int len = GetWindowText(hwnd, sb, sb.Capacity);
                if (len <= 0) return true;
                string winTitle = sb.ToString();

                uint pid;
                GetWindowThreadProcessId(hwnd, out pid);
                string procName;
                try
                {
                    procName = Process.GetProcessById((int)pid).ProcessName.ToLowerInvariant();
                }
                catch
                {
                    return true;
                }

                if (procName == "spotify")
                {
                    if (winTitle.StartsWith("Spotify", StringComparison.OrdinalIgnoreCase))
                    {
                        if (dedicatedSource == null) { dedicatedSource = "Spotify"; dedicatedTitle = "Paused / Ready"; }
                    }
                    else
                    {
                        dedicatedSource = "Spotify";
                        dedicatedTitle = winTitle;
                        return false;
                    }
                }
                else if (procName == "vlc")
                {
                    dedicatedSource = "VLC";
                    dedicatedTitle = winTitle.Replace(" - VLC media player", "").Trim();
                    return false;
                }
                else if (procName == "potplayermini64" || procName == "potplayermini")
                {
                    dedicatedSource = "PotPlayer";
                    dedicatedTitle = winTitle;
                    return false;
                }
                else if (procName == "chrome" || procName == "msedge" || procName == "firefox" ||
                         procName == "brave" || procName == "opera")
                {
                    if (browserSource == null)
                    {
                        string low = winTitle.ToLowerInvariant();
                        if (low.Contains("youtube") || low.Contains("spotify") ||
                            low.Contains("soundcloud") || low.Contains("twitch") || low.Contains("netflix"))
                        {
                            browserSource = low.Contains("youtube") ? "YouTube" : "Browser Media";
                            browserTitle = CleanBrowserTitle(winTitle);
                        }
                    }
                }
                return true;
            }, IntPtr.Zero);

            if (dedicatedSource != null)
            {
                source = dedicatedSource;
                title = dedicatedTitle;
            }
            else
            {
                source = browserSource;
                title = browserTitle;
            }
        }

        private static string CleanBrowserTitle(string t)
        {
            string[] browserSuffixes = {
                " - Google Chrome", " - Microsoft Edge", " - Mozilla Firefox",
                " — Mozilla Firefox", " - Brave", " - Opera"
            };
            foreach (string s in browserSuffixes)
            {
                if (t.EndsWith(s, StringComparison.OrdinalIgnoreCase))
                {
                    t = t.Substring(0, t.Length - s.Length);
                    break;
                }
            }
            string[] mediaSuffixes = { " - YouTube Music", " - YouTube", " - SoundCloud", " - Twitch" };
            foreach (string s in mediaSuffixes)
            {
                if (t.EndsWith(s, StringComparison.OrdinalIgnoreCase))
                {
                    t = t.Substring(0, t.Length - s.Length);
                    break;
                }
            }
            return t.Trim();
        }
    }
}
