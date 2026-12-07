using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Web.Script.Serialization;
using System.Windows.Media;

namespace DynamicIsland
{
    public class ReminderItem
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public bool Enabled { get; set; }
        public string Mode { get; set; } // "Interval" or "Time"
        public int IntervalValue { get; set; }
        public string IntervalUnit { get; set; } // "Menit" or "Detik"
        public string TargetTime { get; set; } // "HH:mm"
        public string SoundType { get; set; } // "Chime", "Alert", "Ping", "Silent", "Custom"
        public string CustomSoundPath { get; set; }

        [ScriptIgnore]
        public DateTime NextTriggerUtc { get; set; }

        [ScriptIgnore]
        public string LastTriggeredDay { get; set; }

        public ReminderItem()
        {
            Id = Guid.NewGuid().ToString("N").Substring(0, 8);
            Title = "Pengingat";
            Enabled = true;
            Mode = "Interval";
            IntervalValue = 30;
            IntervalUnit = "Menit";
            TargetTime = "09:00";
            SoundType = "Chime";
            CustomSoundPath = "";
            LastTriggeredDay = "";
        }

        public void ResetSchedule()
        {
            if (Mode == "Interval")
            {
                bool isSeconds = string.Equals(IntervalUnit, "Detik", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(IntervalUnit, "Seconds", StringComparison.OrdinalIgnoreCase);
                int secs = Math.Max(1, IntervalValue) * (isSeconds ? 1 : 60);
                NextTriggerUtc = DateTime.UtcNow.AddSeconds(secs);
            }
        }

        public string GetScheduleSummary()
        {
            if (Mode == "Time") return "Setiap hari jam " + TargetTime;
            bool isSeconds = string.Equals(IntervalUnit, "Detik", StringComparison.OrdinalIgnoreCase)
                || string.Equals(IntervalUnit, "Seconds", StringComparison.OrdinalIgnoreCase);
            return "Setiap " + IntervalValue + " " + (isSeconds ? "detik" : "menit");
        }

        public string GetSoundSummary()
        {
            if (SoundType == "Custom" && !string.IsNullOrEmpty(CustomSoundPath))
                return "Audio: " + Path.GetFileName(CustomSoundPath);
            if (SoundType == "Silent") return "Senyap";
            return "Bawaan: " + SoundType;
        }
    }

    public class ReminderService
    {
        private readonly List<ReminderItem> _items = new List<ReminderItem>();
        private readonly object _lock = new object();
        private static MediaPlayer _player;
        private int _version = 0;

        public int Version
        {
            get { lock (_lock) return _version; }
        }

        private static string DataPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "reminders.json"); }
        }

        public ReminderService()
        {
            Load();
        }

        public List<ReminderItem> GetAll()
        {
            lock (_lock)
            {
                return new List<ReminderItem>(_items);
            }
        }

        public void Add(ReminderItem item)
        {
            item.ResetSchedule();
            lock (_lock)
            {
                _items.Add(item);
                SaveLocked();
            }
        }

        public void Remove(string id)
        {
            lock (_lock)
            {
                _items.RemoveAll(r => r.Id == id);
                SaveLocked();
            }
        }

        public void Toggle(string id)
        {
            lock (_lock)
            {
                var found = _items.Find(r => r.Id == id);
                if (found != null)
                {
                    found.Enabled = !found.Enabled;
                    if (found.Enabled) found.ResetSchedule();
                    SaveLocked();
                }
            }
        }

        private void Load()
        {
            try
            {
                if (File.Exists(DataPath))
                {
                    var ser = new JavaScriptSerializer();
                    var list = ser.Deserialize<List<ReminderItem>>(File.ReadAllText(DataPath));
                    if (list != null)
                    {
                        lock (_lock)
                        {
                            _items.Clear();
                            foreach (var r in list)
                            {
                                r.ResetSchedule();
                                _items.Add(r);
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private void SaveLocked()
        {
            _version++;
            try
            {
                var ser = new JavaScriptSerializer();
                File.WriteAllText(DataPath, ser.Serialize(_items));
            }
            catch { }
        }

        public void Tick(Action<ReminderItem> onTrigger)
        {
            DateTime nowUtc = DateTime.UtcNow;
            DateTime nowLocal = DateTime.Now;
            string today = nowLocal.ToString("yyyy-MM-dd");
            string hhmm = nowLocal.ToString("HH:mm");

            List<ReminderItem> due = new List<ReminderItem>();
            lock (_lock)
            {
                foreach (var r in _items)
                {
                    if (!r.Enabled) continue;
                    if (r.Mode == "Interval")
                    {
                        if (r.NextTriggerUtc == DateTime.MinValue) r.ResetSchedule();
                        if (nowUtc >= r.NextTriggerUtc)
                        {
                            r.ResetSchedule();
                            due.Add(r);
                        }
                    }
                    else if (r.Mode == "Time")
                    {
                        if (r.TargetTime == hhmm && r.LastTriggeredDay != today)
                        {
                            r.LastTriggeredDay = today;
                            due.Add(r);
                        }
                    }
                }
            }

            foreach (var item in due)
            {
                PlaySound(item.SoundType, item.CustomSoundPath);
                if (onTrigger != null) onTrigger(item);
            }
        }

        public static void PlaySound(string soundType, string customPath)
        {
            try
            {
                if (soundType == "Silent") return;
                if (soundType == "Custom" && !string.IsNullOrEmpty(customPath) && File.Exists(customPath))
                {
                    if (_player == null) _player = new MediaPlayer();
                    _player.Stop();
                    _player.Open(new Uri(customPath));
                    _player.Volume = 1.0;
                    _player.Play();
                    return;
                }
                if (soundType == "Alert") SystemSounds.Exclamation.Play();
                else if (soundType == "Ping") SystemSounds.Beep.Play();
                else SystemSounds.Asterisk.Play();
            }
            catch
            {
                try { SystemSounds.Asterisk.Play(); } catch { }
            }
        }
    }
}
