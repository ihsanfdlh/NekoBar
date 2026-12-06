using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Foundation;
using Windows.Storage.Streams;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace DynamicIsland
{
    public class NotificationItem
    {
        public uint ExternalId { get; set; }
        public string AppName { get; set; }
        public string Title { get; set; }
        public string Body { get; set; }
        public DateTime Time { get; set; }
        public BitmapImage AppLogo { get; set; }
        public Color ToneColor { get; set; }
    }

    public class NotificationService
    {
        private readonly List<NotificationItem> _history = new List<NotificationItem>();
        private readonly HashSet<uint> _seenIds = new HashSet<uint>();
        private readonly Dictionary<string, BitmapImage> _logoCache = new Dictionary<string, BitmapImage>();
        private readonly object _lock = new object();
        private UserNotificationListener _listener;
        private bool _running = true;
        private bool _seededInitial = false;

        public string AccessState { get; private set; }
        public event Action<NotificationItem> NotificationReceived;

        public NotificationService()
        {
            AccessState = "Checking...";
            var t = new Thread(WorkerLoop) { IsBackground = true };
            t.Start();
        }

        public void Stop() { _running = false; }

        public List<NotificationItem> GetHistory()
        {
            lock (_lock)
            {
                return _history.ToList();
            }
        }

        public void ClearHistory()
        {
            lock (_lock)
            {
                _history.Clear();
            }
        }

        public void AddInternalNotification(string appName, string title, string body, Color tone)
        {
            var item = new NotificationItem
            {
                ExternalId = 0,
                AppName = appName,
                Title = title,
                Body = body,
                Time = DateTime.Now,
                AppLogo = null,
                ToneColor = tone
            };
            lock (_lock)
            {
                _history.Insert(0, item);
                if (_history.Count > 40) _history.RemoveAt(_history.Count - 1);
            }
        }

        private static T AwaitWinRt<T>(IAsyncOperation<T> op)
        {
            if (op == null) return default(T);
            using (var ev = new ManualResetEventSlim(false))
            {
                op.Completed = (a, s) => ev.Set();
                ev.Wait(3000);
                if (op.Status == AsyncStatus.Completed) return op.GetResults();
                return default(T);
            }
        }

        private void WorkerLoop()
        {
            try
            {
                _listener = UserNotificationListener.Current;
                var status = AwaitWinRt(_listener.RequestAccessAsync());
                AccessState = status.ToString();
            }
            catch
            {
                AccessState = "Unavailable";
                _listener = null;
            }

            while (_running)
            {
                try
                {
                    if (_listener != null && AccessState == "Allowed")
                    {
                        PollWindowsNotifications();
                    }
                }
                catch { }
                Thread.Sleep(1200);
            }
        }

        private void PollWindowsNotifications()
        {
            var list = AwaitWinRt(_listener.GetNotificationsAsync(NotificationKinds.Toast));
            if (list == null) return;

            if (!_seededInitial)
            {
                _seededInitial = true;
                foreach (var n in list)
                {
                    _seenIds.Add(n.Id);
                }
                return;
            }

            foreach (var n in list)
            {
                if (_seenIds.Contains(n.Id)) continue;
                _seenIds.Add(n.Id);

                string appName = "Windows";
                BitmapImage logo = null;
                try
                {
                    if (n.AppInfo != null && n.AppInfo.DisplayInfo != null)
                    {
                        appName = n.AppInfo.DisplayInfo.DisplayName ?? "Windows";
                        string aumid = n.AppInfo.AppUserModelId ?? appName;
                        if (!_logoCache.TryGetValue(aumid, out logo))
                        {
                            var logoRef = n.AppInfo.DisplayInfo.GetLogo(new Size { Width = 64, Height = 64 });
                            logo = LoadLogo(logoRef);
                            _logoCache[aumid] = logo;
                        }
                    }
                }
                catch { }

                string title = appName;
                string body = "";
                try
                {
                    var binding = n.Notification != null && n.Notification.Visual != null
                        ? n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)
                        : null;
                    if (binding != null)
                    {
                        var elems = binding.GetTextElements();
                        if (elems != null && elems.Count > 0)
                        {
                            title = elems[0].Text ?? appName;
                            if (elems.Count > 1)
                            {
                                body = string.Join(" ", elems.Skip(1).Select(e => e.Text).Where(s => !string.IsNullOrWhiteSpace(s)));
                            }
                        }
                    }
                }
                catch { }

                var item = new NotificationItem
                {
                    ExternalId = n.Id,
                    AppName = appName,
                    Title = title,
                    Body = body,
                    Time = n.CreationTime.LocalDateTime,
                    AppLogo = logo,
                    ToneColor = Color.FromRgb(99, 102, 241)
                };

                lock (_lock)
                {
                    _history.Insert(0, item);
                    if (_history.Count > 40) _history.RemoveAt(_history.Count - 1);
                }

                var handler = NotificationReceived;
                if (handler != null) handler(item);
            }
        }

        private static BitmapImage LoadLogo(IRandomAccessStreamReference logoRef)
        {
            if (logoRef == null) return null;
            try
            {
                using (var stream = AwaitWinRt(logoRef.OpenReadAsync()))
                {
                    if (stream == null || stream.Size == 0) return null;
                    uint size = (uint)Math.Min(stream.Size, 1024 * 1024);
                    using (var reader = new DataReader(stream.GetInputStreamAt(0)))
                    {
                        var loadOp = reader.LoadAsync(size);
                        using (var ev = new ManualResetEventSlim(false))
                        {
                            loadOp.Completed = (a, s) => ev.Set();
                            ev.Wait(2000);
                        }
                        if (loadOp.Status != AsyncStatus.Completed) return null;
                        byte[] bytes = new byte[loadOp.GetResults()];
                        reader.ReadBytes(bytes);

                        using (var ms = new MemoryStream(bytes))
                        {
                            var bmp = new BitmapImage();
                            bmp.BeginInit();
                            bmp.CacheOption = BitmapCacheOption.OnLoad;
                            bmp.DecodePixelWidth = 64;
                            bmp.StreamSource = ms;
                            bmp.EndInit();
                            bmp.Freeze();
                            return bmp;
                        }
                    }
                }
            }
            catch { return null; }
        }
    }
}
