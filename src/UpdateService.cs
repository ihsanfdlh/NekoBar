using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading;
using System.Web.Script.Serialization;

namespace DynamicIsland
{
    public class UpdateInfo
    {
        public bool HasUpdate { get; set; }
        public string CurrentVersion { get; set; }
        public string LatestVersion { get; set; }
        public string DownloadUrl { get; set; }
        public string Error { get; set; }
    }

    public static class UpdateService
    {
        public const string CurrentVersion = "2.0.0";
        // Ganti dengan "username/nama-repo" GitHub Anda setelah membuat repository
        public const string GitHubRepo = "ihsanfdlh/NekoBar";

        static UpdateService()
        {
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            }
            catch { }
        }

        public static void CheckAsync(Action<UpdateInfo> onComplete)
        {
            var t = new Thread(() =>
            {
                var res = CheckNow();
                if (onComplete != null) onComplete(res);
            })
            { IsBackground = true };
            t.Start();
        }

        public static UpdateInfo CheckNow()
        {
            var info = new UpdateInfo
            {
                CurrentVersion = CurrentVersion,
                LatestVersion = CurrentVersion,
                HasUpdate = false
            };

            try
            {
                string apiUrl = "https://api.github.com/repos/" + GitHubRepo + "/releases/latest";
                using (var wc = new WebClient())
                {
                    wc.Encoding = System.Text.Encoding.UTF8;
                    wc.Headers.Add("User-Agent", "NekoBar-Updater/2.0");
                    string json = wc.DownloadString(apiUrl);

                    var ser = new JavaScriptSerializer();
                    var dict = ser.Deserialize<Dictionary<string, object>>(json);
                    if (dict != null && dict.ContainsKey("tag_name") && dict["tag_name"] != null)
                    {
                        string tag = dict["tag_name"].ToString().Trim().TrimStart('v', 'V');
                        Version vLatest, vCur;
                        if (Version.TryParse(tag, out vLatest) && Version.TryParse(CurrentVersion, out vCur))
                        {
                            info.LatestVersion = vLatest.ToString();
                            info.HasUpdate = vLatest > vCur;
                        }

                        string dlUrl = dict.ContainsKey("html_url") && dict["html_url"] != null ? dict["html_url"].ToString() : "";
                        if (dict.ContainsKey("assets") && dict["assets"] is object[])
                        {
                            foreach (var aObj in (object[])dict["assets"])
                            {
                                var asset = aObj as Dictionary<string, object>;
                                if (asset == null) continue;
                                string name = asset.ContainsKey("name") && asset["name"] != null ? asset["name"].ToString() : "";
                                string bUrl = asset.ContainsKey("browser_download_url") && asset["browser_download_url"] != null ? asset["browser_download_url"].ToString() : "";
                                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(bUrl))
                                {
                                    dlUrl = bUrl;
                                    break;
                                }
                            }
                        }
                        info.DownloadUrl = dlUrl;
                    }
                }
            }
            catch (Exception ex)
            {
                info.Error = ex.Message;
            }

            return info;
        }

        public static void DownloadAndRunInstaller(string url, Action<string> onError)
        {
            if (string.IsNullOrEmpty(url)) return;
            var t = new Thread(() =>
            {
                try
                {
                    if (!url.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        Process.Start(url);
                        return;
                    }
                    string tempExe = Path.Combine(Path.GetTempPath(), "NekoBarSetup_Update.exe");
                    using (var wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "NekoBar-Updater/2.0");
                        wc.DownloadFile(url, tempExe);
                    }
                    Process.Start(tempExe);
                }
                catch (Exception ex)
                {
                    if (onError != null) onError(ex.Message);
                }
            })
            { IsBackground = true };
            t.Start();
        }
    }
}
