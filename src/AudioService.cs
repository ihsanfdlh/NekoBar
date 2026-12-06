using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;

namespace DynamicIsland
{
    public class AudioAppSession
    {
        public string Key { get; set; }
        public string AppName { get; set; }
        public float Volume { get; set; }
        public bool IsMuted { get; set; }
        public bool IsActive { get; set; }
        public BitmapImage Icon { get; set; }
    }

    public static class AudioService
    {
        private static readonly Guid CLSID_MMDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        private static readonly Guid IID_IAudioMeterInformation = new Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064");
        private static readonly Guid IID_IAudioEndpointVolume = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
        private static readonly Guid IID_IAudioSessionManager2 = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");

        private static IAudioMeterInformation _meter;
        private static IAudioEndpointVolume _volume;
        private static IAudioSessionManager2 _sessionMgr;
        private static DateTime _lastInitAttempt = DateTime.MinValue;
        private static readonly Dictionary<string, BitmapImage> _iconCache = new Dictionary<string, BitmapImage>();

        private static void EnsureInit()
        {
            if (_meter != null && _volume != null && _sessionMgr != null) return;
            if ((DateTime.UtcNow - _lastInitAttempt).TotalSeconds < 2.0) return;
            _lastInitAttempt = DateTime.UtcNow;

            try
            {
                Type enumType = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
                var enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(enumType);
                IMMDevice device;
                if (enumerator.GetDefaultAudioEndpoint(0, 1, out device) == 0 && device != null)
                {
                    object obj;
                    Guid gMeter = IID_IAudioMeterInformation;
                    if (device.Activate(ref gMeter, 1, IntPtr.Zero, out obj) == 0)
                        _meter = obj as IAudioMeterInformation;

                    Guid gVol = IID_IAudioEndpointVolume;
                    if (device.Activate(ref gVol, 1, IntPtr.Zero, out obj) == 0)
                        _volume = obj as IAudioEndpointVolume;

                    Guid gSess = IID_IAudioSessionManager2;
                    if (device.Activate(ref gSess, 1, IntPtr.Zero, out obj) == 0)
                        _sessionMgr = obj as IAudioSessionManager2;
                }
            }
            catch
            {
                _meter = null;
                _volume = null;
                _sessionMgr = null;
            }
        }

        public static float GetAudioPeak()
        {
            EnsureInit();
            if (_meter == null) return 0f;
            try
            {
                float peak;
                if (_meter.GetPeakValue(out peak) == 0)
                    return Math.Max(0f, Math.Min(1f, peak));
            }
            catch { _meter = null; }
            return 0f;
        }

        public static float GetMasterVolume()
        {
            EnsureInit();
            if (_volume == null) return 0.5f;
            try
            {
                float level;
                if (_volume.GetMasterVolumeLevelScalar(out level) == 0)
                    return Math.Max(0f, Math.Min(1f, level));
            }
            catch { _volume = null; }
            return 0.5f;
        }

        public static void SetMasterVolume(float level)
        {
            EnsureInit();
            if (_volume == null) return;
            try
            {
                level = Math.Max(0f, Math.Min(1f, level));
                Guid ctx = Guid.Empty;
                _volume.SetMasterVolumeLevelScalar(level, ref ctx);
            }
            catch { _volume = null; }
        }

        public static bool GetMute()
        {
            EnsureInit();
            if (_volume == null) return false;
            try
            {
                bool muted;
                if (_volume.GetMute(out muted) == 0) return muted;
            }
            catch { }
            return false;
        }

        public static void ToggleMute()
        {
            EnsureInit();
            if (_volume == null) return;
            try
            {
                bool muted = GetMute();
                Guid ctx = Guid.Empty;
                _volume.SetMute(!muted, ref ctx);
            }
            catch { }
        }

        // ------------------------------------------------------------------
        // Per-Application Audio Sessions
        // ------------------------------------------------------------------
        public static List<AudioAppSession> GetAppSessions()
        {
            var result = new List<AudioAppSession>();
            var seen = new Dictionary<string, AudioAppSession>();
            EnsureInit();
            if (_sessionMgr == null) return result;

            try
            {
                IAudioSessionEnumerator enumerator;
                if (_sessionMgr.GetSessionEnumerator(out enumerator) != 0 || enumerator == null) return result;

                int count;
                enumerator.GetCount(out count);
                for (int i = 0; i < count; i++)
                {
                    IAudioSessionControl ctrl;
                    if (enumerator.GetSession(i, out ctrl) != 0 || ctrl == null) continue;

                    var ctrl2 = ctrl as IAudioSessionControl2;
                    var simpleVol = ctrl as ISimpleAudioVolume;
                    if (ctrl2 == null || simpleVol == null) continue;

                    int sessionState = 0;
                    ctrl.GetState(out sessionState);
                    if (sessionState == 2) continue; // Expired session

                    uint pid = 0;
                    ctrl2.GetProcessId(out pid);
                    bool isSys = ctrl2.IsSystemSoundsSession() == 0;

                    string key, appName, exePath = "";
                    if (isSys || pid == 0)
                    {
                        key = "__system__";
                        appName = "System Sounds";
                    }
                    else
                    {
                        try
                        {
                            using (var p = Process.GetProcessById((int)pid))
                            {
                                if (p.HasExited) continue;
                                if (p.ProcessName.Equals("NekoBar", StringComparison.OrdinalIgnoreCase) ||
                                    p.ProcessName.Equals("DynamicIsland", StringComparison.OrdinalIgnoreCase) ||
                                    p.ProcessName.Equals("svchost", StringComparison.OrdinalIgnoreCase) ||
                                    p.ProcessName.Equals("audiodg", StringComparison.OrdinalIgnoreCase)) continue;
                                key = p.ProcessName.ToLowerInvariant();
                                appName = FormatFriendlyName(p.ProcessName);
                                try { exePath = p.MainModule != null ? p.MainModule.FileName : ""; } catch { }
                            }
                        }
                        catch
                        {
                            continue;
                        }
                    }

                    float vol = 1.0f;
                    bool muted = false;
                    simpleVol.GetMasterVolume(out vol);
                    simpleVol.GetMute(out muted);

                    if (!seen.ContainsKey(key))
                    {
                        var item = new AudioAppSession
                        {
                            Key = key,
                            AppName = appName,
                            Volume = Math.Max(0f, Math.Min(1f, vol)),
                            IsMuted = muted,
                            IsActive = (sessionState == 1),
                            Icon = GetAppIcon(key, exePath)
                        };
                        seen[key] = item;
                        result.Add(item);
                    }
                    else if (sessionState == 1)
                    {
                        seen[key].IsActive = true;
                    }
                }
            }
            catch
            {
                _sessionMgr = null;
            }

            result.Sort((a, b) =>
            {
                if (a.Key == "__system__" && b.Key != "__system__") return 1;
                if (b.Key == "__system__" && a.Key != "__system__") return -1;
                if (a.IsActive != b.IsActive) return b.IsActive.CompareTo(a.IsActive);
                return string.Compare(a.AppName, b.AppName, StringComparison.OrdinalIgnoreCase);
            });

            return result;
        }

        public static void SetAppVolume(string targetKey, float level)
        {
            level = Math.Max(0f, Math.Min(1f, level));
            ForEachMatchingSession(targetKey, simpleVol =>
            {
                Guid ctx = Guid.Empty;
                simpleVol.SetMasterVolume(level, ref ctx);
            });
        }

        public static void ToggleAppMute(string targetKey)
        {
            ForEachMatchingSession(targetKey, simpleVol =>
            {
                bool muted;
                simpleVol.GetMute(out muted);
                Guid ctx = Guid.Empty;
                simpleVol.SetMute(!muted, ref ctx);
            });
        }

        private static void ForEachMatchingSession(string targetKey, Action<ISimpleAudioVolume> action)
        {
            EnsureInit();
            if (_sessionMgr == null) return;
            try
            {
                IAudioSessionEnumerator enumerator;
                if (_sessionMgr.GetSessionEnumerator(out enumerator) != 0 || enumerator == null) return;
                int count;
                enumerator.GetCount(out count);
                for (int i = 0; i < count; i++)
                {
                    IAudioSessionControl ctrl;
                    if (enumerator.GetSession(i, out ctrl) != 0 || ctrl == null) continue;
                    var ctrl2 = ctrl as IAudioSessionControl2;
                    var simpleVol = ctrl as ISimpleAudioVolume;
                    if (ctrl2 == null || simpleVol == null) continue;

                    uint pid = 0;
                    ctrl2.GetProcessId(out pid);
                    bool isSys = ctrl2.IsSystemSoundsSession() == 0;
                    string key = "";
                    if (isSys || pid == 0) key = "__system__";
                    else
                    {
                        try { using (var p = Process.GetProcessById((int)pid)) key = p.ProcessName.ToLowerInvariant(); }
                        catch { continue; }
                    }

                    if (key == targetKey) action(simpleVol);
                }
            }
            catch { }
        }

        private static BitmapImage GetAppIcon(string key, string exePath)
        {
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
                                bmp.DecodePixelWidth = 40;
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
            if (low == "spotify") return "Spotify";
            if (low == "discord") return "Discord";
            if (low == "vlc") return "VLC Media Player";
            if (low == "whatsapp" || low == "whatsapp.root") return "WhatsApp";
            if (low == "telegram") return "Telegram";
            return char.ToUpper(proc[0]) + proc.Substring(1);
        }

        // ------------------------------------------------------------------
        // COM Interfaces
        // ------------------------------------------------------------------
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioMeterInformation
        {
            int GetPeakValue(out float pfPeak);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            int RegisterControlChangeNotify(IntPtr pNotify);
            int UnregisterControlChangeNotify(IntPtr pNotify);
            int GetChannelCount(out uint pnChannelCount);
            int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
            int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
            int GetMasterVolumeLevel(out float pfLevelDB);
            int GetMasterVolumeLevelScalar(out float pfLevel);
            int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
            int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
            int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
            int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        }

        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioSessionManager2
        {
            int GetAudioSessionControl(ref Guid AudioSessionGuid, uint StreamFlags, out IntPtr SessionControl);
            int GetSimpleAudioVolume(ref Guid AudioSessionGuid, uint StreamFlags, out IntPtr AudioVolume);
            int GetSessionEnumerator(out IAudioSessionEnumerator SessionEnum);
        }

        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioSessionEnumerator
        {
            int GetCount(out int SessionCount);
            int GetSession(int SessionCount, out IAudioSessionControl Session);
        }

        [ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioSessionControl
        {
            int GetState(out int pRetVal);
            int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
            int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
            int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
            int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
            int GetGroupingParam(out Guid pRetVal);
            int SetGroupingParam(ref Guid Override, ref Guid EventContext);
            int RegisterAudioSessionNotification(IntPtr NewNotifications);
            int UnregisterAudioSessionNotification(IntPtr NewNotifications);
        }

        [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioSessionControl2
        {
            int GetState(out int pRetVal);
            int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
            int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
            int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
            int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string Value, ref Guid EventContext);
            int GetGroupingParam(out Guid pRetVal);
            int SetGroupingParam(ref Guid Override, ref Guid EventContext);
            int RegisterAudioSessionNotification(IntPtr NewNotifications);
            int UnregisterAudioSessionNotification(IntPtr NewNotifications);
            int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
            int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
            int GetProcessId(out uint pRetVal);
            int IsSystemSoundsSession();
            int SetDuckingPreference(bool optOut);
        }

        [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ISimpleAudioVolume
        {
            int SetMasterVolume(float fLevel, ref Guid EventContext);
            int GetMasterVolume(out float pfLevel);
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid EventContext);
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        }
    }
}
