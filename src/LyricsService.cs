using System;
using System.Collections.Generic;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace DynamicIsland
{
    public class LyricLine
    {
        public TimeSpan Time { get; set; }
        public string Text { get; set; }
    }

    public class LyricsResult
    {
        public bool Found { get; set; }
        public bool IsSynced { get; set; }
        public List<LyricLine> Lines { get; set; }
        public string PlainText { get; set; }

        public LyricsResult()
        {
            Lines = new List<LyricLine>();
            PlainText = "";
        }
    }

    public class LyricsService
    {
        private readonly Dictionary<string, LyricsResult> _cache = new Dictionary<string, LyricsResult>();
        private readonly HashSet<string> _inFlight = new HashSet<string>();
        private readonly object _lock = new object();

        static LyricsService()
        {
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            }
            catch { }
        }

        public LyricsResult GetOrFetch(string artist, string title, Action onReady)
        {
            if (string.IsNullOrWhiteSpace(title)) return null;
            string key = (artist ?? "").Trim().ToLowerInvariant() + "|" + title.Trim().ToLowerInvariant();

            lock (_lock)
            {
                LyricsResult cached;
                if (_cache.TryGetValue(key, out cached)) return cached;
                if (_inFlight.Contains(key)) return null;
                _inFlight.Add(key);
            }

            var t = new Thread(() =>
            {
                LyricsResult res = FetchFromLrcLib(artist, title);
                lock (_lock)
                {
                    _cache[key] = res;
                    _inFlight.Remove(key);
                }
                if (onReady != null) onReady();
            })
            { IsBackground = true };
            t.Start();

            return null;
        }

        private static string CleanTitle(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string s = Regex.Replace(raw, @"\s*[\(\[](official|lyric|lyrics|audio|video|mv|hd|4k|live|visualizer|remastered)[^\)\]]*[\)\]]", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s*(ft\.|feat\.|featuring)\s+.*$", "", RegexOptions.IgnoreCase);
            return s.Trim();
        }

        private static string CleanArtist(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            return raw.Replace(" - Topic", "").Replace("VEVO", "").Trim();
        }

        private static LyricsResult FetchFromLrcLib(string artist, string title)
        {
            string cleanTitle = CleanTitle(title);
            string cleanArtist = CleanArtist(artist);

            // Handle "Artist - Title" combined in title (common on YouTube)
            if (string.IsNullOrEmpty(cleanArtist) && cleanTitle.Contains(" - "))
            {
                int idx = cleanTitle.IndexOf(" - ");
                cleanArtist = cleanTitle.Substring(0, idx).Trim();
                cleanTitle = cleanTitle.Substring(idx + 3).Trim();
            }

            try
            {
                using (var wc = new WebClient())
                {
                    wc.Encoding = System.Text.Encoding.UTF8;
                    wc.Headers.Add("User-Agent", "DynamicIslandWindows/1.0");

                    if (!string.IsNullOrEmpty(cleanArtist))
                    {
                        string url = "https://lrclib.net/api/get?artist_name=" +
                                     Uri.EscapeDataString(cleanArtist) +
                                     "&track_name=" + Uri.EscapeDataString(cleanTitle);
                        try
                        {
                            string json = wc.DownloadString(url);
                            var parsed = ParseTrackJson(json);
                            if (parsed.Found) return parsed;
                        }
                        catch { }
                    }

                    // Fallback to search endpoint (prefer synced lyrics among results)
                    string q = string.IsNullOrEmpty(cleanArtist) ? cleanTitle : (cleanArtist + " " + cleanTitle);
                    string searchUrl = "https://lrclib.net/api/search?q=" + Uri.EscapeDataString(q);
                    string searchJson = wc.DownloadString(searchUrl);
                    var serializer = new JavaScriptSerializer();
                    var arr = serializer.Deserialize<object[]>(searchJson);
                    LyricsResult plainFallback = null;
                    if (arr != null && arr.Length > 0)
                    {
                        int limit = Math.Min(arr.Length, 12);
                        for (int i = 0; i < limit; i++)
                        {
                            var item = arr[i] as Dictionary<string, object>;
                            if (item == null) continue;
                            var res = ParseTrackDict(item);
                            if (res.Found)
                            {
                                if (res.IsSynced) return res;
                                if (plainFallback == null) plainFallback = res;
                            }
                        }
                    }
                    if (plainFallback != null) return plainFallback;
                }
            }
            catch { }

            return new LyricsResult { Found = false };
        }

        private static LyricsResult ParseTrackJson(string json)
        {
            var serializer = new JavaScriptSerializer();
            var dict = serializer.Deserialize<Dictionary<string, object>>(json);
            return dict != null ? ParseTrackDict(dict) : new LyricsResult { Found = false };
        }

        private static LyricsResult ParseTrackDict(Dictionary<string, object> dict)
        {
            string synced = dict.ContainsKey("syncedLyrics") && dict["syncedLyrics"] != null ? dict["syncedLyrics"].ToString() : "";
            string plain = dict.ContainsKey("plainLyrics") && dict["plainLyrics"] != null ? dict["plainLyrics"].ToString() : "";

            if (!string.IsNullOrWhiteSpace(synced))
            {
                var lines = ParseLrc(synced);
                if (lines.Count > 0)
                {
                    return new LyricsResult { Found = true, IsSynced = true, Lines = lines, PlainText = plain };
                }
            }
            if (!string.IsNullOrWhiteSpace(plain))
            {
                return new LyricsResult { Found = true, IsSynced = false, PlainText = plain.Trim() };
            }
            return new LyricsResult { Found = false };
        }

        private static List<LyricLine> ParseLrc(string lrc)
        {
            var list = new List<LyricLine>();
            var rx = new Regex(@"\[(\d{1,2}):(\d{2})(?:\.(\d{1,3}))?\]\s*(.*)");
            foreach (string rawLine in lrc.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var m = rx.Match(rawLine);
                if (!m.Success) continue;
                int mins = int.Parse(m.Groups[1].Value);
                int secs = int.Parse(m.Groups[2].Value);
                int ms = 0;
                if (m.Groups[3].Success)
                {
                    string frac = m.Groups[3].Value.PadRight(3, '0').Substring(0, 3);
                    ms = int.Parse(frac);
                }
                string text = m.Groups[4].Value.Trim();
                if (!string.IsNullOrEmpty(text))
                {
                    list.Add(new LyricLine { Time = new TimeSpan(0, 0, 0, secs, ms) + TimeSpan.FromMinutes(mins), Text = text });
                }
            }
            list.Sort((a, b) => a.Time.CompareTo(b.Time));
            return list;
        }
    }
}
