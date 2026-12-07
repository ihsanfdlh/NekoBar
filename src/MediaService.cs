using System;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Windows.Media.Imaging;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace DynamicIsland
{
    public class MediaInfo
    {
        public bool HasMedia { get; set; }
        public bool IsPlaying { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public string SourceApp { get; set; }
        public TimeSpan Position { get; set; }
        public TimeSpan Duration { get; set; }
        public BitmapImage Thumbnail { get; set; }

        public MediaInfo()
        {
            Title = "";
            Artist = "";
            SourceApp = "";
        }
    }

    public class MediaService
    {
        private GlobalSystemMediaTransportControlsSessionManager _manager;
        private MediaInfo _latest = new MediaInfo();
        private readonly object _lock = new object();
        private string _lastThumbKey = "";
        private BitmapImage _cachedThumb = null;
        private string _lastTrackKey = "";
        private TimeSpan _lastRawPosition = TimeSpan.Zero;
        private TimeSpan _estimatedPosition = TimeSpan.Zero;
        private DateTime _lastPollUtc = DateTime.UtcNow;
        private bool _running = true;

        public MediaService()
        {
            var t = new Thread(WorkerLoop) { IsBackground = true };
            t.Start();
        }

        public void Stop() { _running = false; }

        private static T AwaitWinRt<T>(IAsyncOperation<T> op)
        {
            if (op == null) return default(T);
            using (var ev = new ManualResetEventSlim(false))
            {
                op.Completed = (asyncInfo, status) => ev.Set();
                ev.Wait(3000);
                if (op.Status == AsyncStatus.Completed)
                {
                    return op.GetResults();
                }
                return default(T);
            }
        }

        public MediaInfo GetLatest()
        {
            lock (_lock)
            {
                var copy = new MediaInfo
                {
                    HasMedia = _latest.HasMedia,
                    IsPlaying = _latest.IsPlaying,
                    Title = _latest.Title,
                    Artist = _latest.Artist,
                    SourceApp = _latest.SourceApp,
                    Position = _latest.Position,
                    Duration = _latest.Duration,
                    Thumbnail = _latest.Thumbnail
                };
                if (copy.HasMedia && copy.IsPlaying)
                {
                    var extra = DateTime.UtcNow - _lastPollUtc;
                    var est = copy.Position + extra;
                    copy.Position = (copy.Duration > TimeSpan.Zero && est > copy.Duration) ? copy.Duration : est;
                }
                return copy;
            }
        }

        private void WorkerLoop()
        {
            try
            {
                _manager = AwaitWinRt(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            }
            catch { }

            while (_running)
            {
                try
                {
                    UpdateFromGsmtc();
                }
                catch { }
                Thread.Sleep(550);
            }
        }

        private void UpdateFromGsmtc()
        {
            MediaInfo info = new MediaInfo();

            if (_manager != null)
            {
                var session = _manager.GetCurrentSession();
                if (session != null)
                {
                    var playback = session.GetPlaybackInfo();
                    bool isPlaying = playback != null &&
                                     playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

                    var props = AwaitWinRt(session.TryGetMediaPropertiesAsync());
                    if (props != null && (!string.IsNullOrWhiteSpace(props.Title) || !string.IsNullOrWhiteSpace(props.Artist)))
                    {
                        info.HasMedia = true;
                        info.IsPlaying = isPlaying;
                        info.Title = (props.Title ?? "").Trim();
                        info.Artist = (props.Artist ?? "").Trim();
                        info.SourceApp = FormatAppName(session.SourceAppUserModelId);

                        var tl = session.GetTimelineProperties();
                        if (tl != null)
                        {
                            info.Position = tl.Position;
                            info.Duration = tl.EndTime > tl.StartTime ? (tl.EndTime - tl.StartTime) : TimeSpan.Zero;
                        }

                        string thumbKey = info.SourceApp + "|" + info.Artist + "|" + info.Title;
                        if (thumbKey != _lastThumbKey)
                        {
                            _lastThumbKey = thumbKey;
                            _cachedThumb = LoadThumbnail(props.Thumbnail);
                        }
                        info.Thumbnail = _cachedThumb;
                    }
                }
            }

            if (!info.HasMedia)
            {
                string src, ttl;
                NativeMethods.DetectActiveMedia(out src, out ttl);
                if (!string.IsNullOrEmpty(ttl))
                {
                    info.HasMedia = true;
                    info.IsPlaying = ttl != "Paused / Ready";
                    info.SourceApp = src ?? "Media";
                    info.Title = ttl;
                }
            }

            DateTime nowUtc = DateTime.UtcNow;
            if (info.HasMedia)
            {
                string trackKey = info.SourceApp + "|" + info.Artist + "|" + info.Title;
                if (trackKey != _lastTrackKey)
                {
                    _lastTrackKey = trackKey;
                    _lastRawPosition = info.Position;
                    _estimatedPosition = info.Position;
                }
                else if (info.Position != _lastRawPosition)
                {
                    _lastRawPosition = info.Position;
                    _estimatedPosition = info.Position;
                }
                else if (info.IsPlaying)
                {
                    var elapsed = nowUtc - _lastPollUtc;
                    if (elapsed > TimeSpan.Zero && elapsed < TimeSpan.FromSeconds(5))
                    {
                        _estimatedPosition += elapsed;
                        if (info.Duration > TimeSpan.Zero && _estimatedPosition > info.Duration)
                            _estimatedPosition = info.Duration;
                    }
                    info.Position = _estimatedPosition;
                }
                else
                {
                    info.Position = _estimatedPosition;
                }
            }
            else
            {
                _lastTrackKey = "";
                _lastRawPosition = TimeSpan.Zero;
                _estimatedPosition = TimeSpan.Zero;
            }

            lock (_lock)
            {
                _latest = info;
                _lastPollUtc = nowUtc;
            }
        }

        private static BitmapImage LoadThumbnail(IRandomAccessStreamReference thumbRef)
        {
            if (thumbRef == null) return null;
            try
            {
                using (var stream = AwaitWinRt(thumbRef.OpenReadAsync()))
                {
                    if (stream == null || stream.Size == 0) return null;
                    uint size = (uint)Math.Min(stream.Size, 2 * 1024 * 1024);
                    using (var reader = new DataReader(stream.GetInputStreamAt(0)))
                    {
                        var loadOp = reader.LoadAsync(size);
                        using (var ev = new ManualResetEventSlim(false))
                        {
                            loadOp.Completed = (a, s) => ev.Set();
                            ev.Wait(3000);
                        }
                        if (loadOp.Status != AsyncStatus.Completed) return null;
                        uint loaded = loadOp.GetResults();
                        byte[] bytes = new byte[loaded];
                        reader.ReadBytes(bytes);

                        using (var ms = new MemoryStream(bytes))
                        {
                            var bmp = new BitmapImage();
                            bmp.BeginInit();
                            bmp.CacheOption = BitmapCacheOption.OnLoad;
                            bmp.DecodePixelWidth = 128;
                            bmp.StreamSource = ms;
                            bmp.EndInit();
                            bmp.Freeze();
                            return bmp;
                        }
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private static string FormatAppName(string aumid)
        {
            if (string.IsNullOrEmpty(aumid)) return "Media";
            string low = aumid.ToLowerInvariant();
            if (low.Contains("spotify")) return "Spotify";
            if (low.Contains("chrome")) return "Chrome";
            if (low.Contains("msedge") || low.Contains("edge")) return "Edge";
            if (low.Contains("firefox")) return "Firefox";
            if (low.Contains("brave")) return "Brave";
            if (low.Contains("vlc")) return "VLC";
            if (low.Contains("applemusic")) return "Apple Music";
            if (low.Contains("zune") || low.Contains("mediaplayer")) return "Media Player";

            int bang = aumid.IndexOf('!');
            string name = bang > 0 ? aumid.Substring(0, bang) : aumid;
            int dot = name.LastIndexOf('.');
            if (dot >= 0 && dot < name.Length - 1) name = name.Substring(dot + 1);
            return string.IsNullOrEmpty(name) ? "Media" : name;
        }

        public void TogglePlayPause()
        {
            try
            {
                var s = _manager != null ? _manager.GetCurrentSession() : null;
                if (s != null) { var _ = s.TryTogglePlayPauseAsync(); return; }
            }
            catch { }
            NativeMethods.SendMediaKey(NativeMethods.VK_MEDIA_PLAY_PAUSE);
        }

        public void NextTrack()
        {
            try
            {
                var s = _manager != null ? _manager.GetCurrentSession() : null;
                if (s != null) { var _ = s.TrySkipNextAsync(); return; }
            }
            catch { }
            NativeMethods.SendMediaKey(NativeMethods.VK_MEDIA_NEXT_TRACK);
        }

        public void PrevTrack()
        {
            try
            {
                var s = _manager != null ? _manager.GetCurrentSession() : null;
                if (s != null) { var _ = s.TrySkipPreviousAsync(); return; }
            }
            catch { }
            NativeMethods.SendMediaKey(NativeMethods.VK_MEDIA_PREV_TRACK);
        }
    }
}
