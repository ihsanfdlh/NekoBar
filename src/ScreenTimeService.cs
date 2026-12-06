using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;

namespace DynamicIsland
{
    public class AppUsageRecord
    {
        public string AppName { get; set; }
        public string ProcessName { get; set; }
        public string ExePath { get; set; }
        public int Seconds { get; set; }
    }

    public class ScreenTimeData
    {
        public string Date { get; set; }
        public int TotalSeconds { get; set; }
        public Dictionary<string, AppUsageRecord> Apps { get; set; }

        public ScreenTimeData()
        {
            Date = DateTime.Now.ToString("yyyy-MM-dd");
            Apps = new Dictionary<string, AppUsageRecord>();
        }
    }

    public class AppUsageView
    {
        public string AppName { get; set; }
        public int Seconds { get; set; }
        public double Ratio { get; set; }
        public BitmapImage Icon { get; set; }
    }

    public class ScreenTimeService
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        private ScreenTimeData _data;
        private readonly Dictionary<string, BitmapImage> _iconCache = new Dictionary<string, BitmapImage>();
        private DateTime _lastTick = DateTime.UtcNow;
        private int _saveCounter = 0;

        private static string DataPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "screentime.json"); }
        }

        public ScreenTimeService()
        {
            Load();
        }

        private void Load()
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            try
            {
                if (File.Exists(DataPath))
                {
                    var ser = new JavaScriptSerializer();
                    var loaded = ser.Deserialize<ScreenTimeData>(File.ReadAllText(DataPath));
                    if (loaded != null && loaded.Date == today && loaded.Apps != null)
                    {
                        _data = loaded;
                        return;
                    }
                }
            }
            catch { }
            _data = new ScreenTimeData { Date = today };
        }

        public void Save()
        {
            try
            {
                var ser = new JavaScriptSerializer();
                File.WriteAllText(DataPath, ser.Serialize(_data));
            }
            catch { }
        }

        public void Tick()
        {
            DateTime now = DateTime.UtcNow;
            double dt = (now - _lastTick).TotalSeconds;
            if (dt < 0.95) return;
            int addSecs = Math.Min(5, (int)Math.Floor(dt));
            _lastTick = now;

            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (_data.Date != today)
            {
                _data = new ScreenTimeData { Date = today };
            }

            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return;
                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (pid == 0) return;

                using (var proc = Process.GetProcessById((int)pid))
                {
                    string procName = proc.ProcessName;
                    if (string.IsNullOrEmpty(procName) ||
                        procName.Equals("NekoBar", StringComparison.OrdinalIgnoreCase) ||
                        procName.Equals("DynamicIsland", StringComparison.OrdinalIgnoreCase) ||
                        procName.Equals("Idle", StringComparison.OrdinalIgnoreCase) ||
                        procName.Equals("LockApp", StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }

                    string key = procName.ToLowerInvariant();
                    string friendly = FormatFriendlyName(procName);
                    string exePath = "";
                    try { exePath = proc.MainModule != null ? proc.MainModule.FileName : ""; } catch { }

                    _data.TotalSeconds += addSecs;
                    AppUsageRecord rec;
                    if (!_data.Apps.TryGetValue(key, out rec))
                    {
                        rec = new AppUsageRecord { AppName = friendly, ProcessName = procName, ExePath = exePath, Seconds = 0 };
                        _data.Apps[key] = rec;
                    }
                    if (string.IsNullOrEmpty(rec.ExePath) && !string.IsNullOrEmpty(exePath))
                        rec.ExePath = exePath;
                    rec.Seconds += addSecs;
                }
            }
            catch { }

            _saveCounter++;
            if (_saveCounter >= 10)
            {
                _saveCounter = 0;
                Save();
            }
        }

        public int TotalSeconds { get { return _data.TotalSeconds; } }

        public List<AppUsageView> GetTopApps(int maxCount = 5)
        {
            int total = Math.Max(1, _data.TotalSeconds);
            return _data.Apps.Values
                .OrderByDescending(a => a.Seconds)
                .Take(maxCount)
                .Select(a => new AppUsageView
                {
                    AppName = a.AppName,
                    Seconds = a.Seconds,
                    Ratio = (double)a.Seconds / total,
                    Icon = GetAppIcon(a.ProcessName, a.ExePath)
                })
                .ToList();
        }

        private BitmapImage GetAppIcon(string procName, string exePath)
        {
            string key = (procName ?? "").ToLowerInvariant();
            BitmapImage cached;
            if (_iconCache.TryGetValue(key, out cached)) return cached;

            BitmapImage bmp = null;
            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                try
                {
                    using (Icon ico = Icon.ExtractAssociatedIcon(exePath))
                    {
                        if (ico != null)
                        {
                            using (Bitmap b = ico.ToBitmap())
                            using (var ms = new MemoryStream())
                            {
                                b.Save(ms, ImageFormat.Png);
                                ms.Position = 0;
                                bmp = new BitmapImage();
                                bmp.BeginInit();
                                bmp.CacheOption = BitmapCacheOption.OnLoad;
                                bmp.DecodePixelWidth = 48;
                                bmp.StreamSource = ms;
                                bmp.EndInit();
                                bmp.Freeze();
                            }
                        }
                    }
                }
                catch { bmp = null; }
            }
            _iconCache[key] = bmp;
            return bmp;
        }

        private static string FormatFriendlyName(string proc)
        {
            string low = proc.ToLowerInvariant();
            if (low == "chrome") return "Google Chrome";
            if (low == "msedge") return "Microsoft Edge";
            if (low == "firefox") return "Firefox";
            if (low == "code") return "VS Code";
            if (low == "explorer") return "File Explorer";
            if (low == "spotify") return "Spotify";
            if (low == "whatsapp" || low == "whatsapp.root") return "WhatsApp";
            if (low == "telegram") return "Telegram";
            if (low == "discord") return "Discord";
            return char.ToUpper(proc[0]) + proc.Substring(1);
        }

        public static string FormatDuration(int totalSeconds)
        {
            if (totalSeconds < 60) return totalSeconds + "d";
            int mins = totalSeconds / 60;
            int hrs = mins / 60;
            mins = mins % 60;
            if (hrs > 0) return hrs + "j " + mins + "m";
            return mins + "m";
        }
    }
}
