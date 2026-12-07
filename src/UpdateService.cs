using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;

namespace DynamicIsland
{
    public class UpdateInfo
    {
        public bool HasUpdate { get; set; }
        public string CurrentVersion { get; set; }
        public string LatestVersion { get; set; }
        public string DownloadUrl { get; set; }
        public string AssetName { get; set; }
        public string Error { get; set; }
    }

    public static class UpdateService
    {
        public const string CurrentVersion = "2.1.0";
        // Ganti dengan "username/nama-repo" GitHub Anda
        public const string GitHubRepo = "icangbillabong/NekoBar";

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

                        string fallbackUrl = dict.ContainsKey("html_url") && dict["html_url"] != null ? dict["html_url"].ToString() : "";
                        string exeUrl = "";
                        string exeName = "";
                        string setupUrl = "";
                        string setupName = "";

                        if (dict.ContainsKey("assets") && dict["assets"] is object[])
                        {
                            foreach (var aObj in (object[])dict["assets"])
                            {
                                var asset = aObj as Dictionary<string, object>;
                                if (asset == null) continue;
                                string name = asset.ContainsKey("name") && asset["name"] != null ? asset["name"].ToString() : "";
                                string bUrl = asset.ContainsKey("browser_download_url") && asset["browser_download_url"] != null ? asset["browser_download_url"].ToString() : "";
                                if (string.IsNullOrEmpty(bUrl)) continue;

                                if (name.Equals("NekoBar.exe", StringComparison.OrdinalIgnoreCase))
                                {
                                    exeUrl = bUrl;
                                    exeName = name;
                                }
                                else if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(setupUrl))
                                {
                                    setupUrl = bUrl;
                                    setupName = name;
                                }
                            }
                        }

                        if (!string.IsNullOrEmpty(exeUrl))
                        {
                            info.DownloadUrl = exeUrl;
                            info.AssetName = exeName;
                        }
                        else if (!string.IsNullOrEmpty(setupUrl))
                        {
                            info.DownloadUrl = setupUrl;
                            info.AssetName = setupName;
                        }
                        else
                        {
                            info.DownloadUrl = fallbackUrl;
                            info.AssetName = "";
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                info.Error = ex.Message;
            }

            return info;
        }

        public static void DownloadAndUpgradeInApp(string url, string assetName, Action<int> onProgress, Action<string> onError)
        {
            if (string.IsNullOrEmpty(url))
            {
                if (onError != null) onError("URL unduhan tidak tersedia.");
                return;
            }

            if (!url.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                try { Process.Start(url); } catch { }
                return;
            }

            try
            {
                bool isSetup = !string.IsNullOrEmpty(assetName) && assetName.IndexOf("Setup", StringComparison.OrdinalIgnoreCase) >= 0;
                string tempFile = Path.Combine(Path.GetTempPath(), isSetup ? "NekoBarSetup_Update.exe" : "NekoBar_Update.exe");
                if (File.Exists(tempFile)) { try { File.Delete(tempFile); } catch { } }

                var wc = new WebClient();
                wc.Headers.Add("User-Agent", "NekoBar-Updater/2.0");
                wc.DownloadProgressChanged += (s, e) =>
                {
                    if (onProgress != null) onProgress(e.ProgressPercentage);
                };
                wc.DownloadFileCompleted += (s, e) =>
                {
                    wc.Dispose();
                    if (e.Error != null)
                    {
                        if (onError != null) onError(e.Error.Message);
                        return;
                    }

                    try
                    {
                        string currentExe = Assembly.GetExecutingAssembly().Location;
                        string currentDir = Path.GetDirectoryName(currentExe);

                        if (isSetup)
                        {
                            Process.Start(tempFile, "--silent \"" + currentDir + "\"");
                        }
                        else
                        {
                            string batPath = Path.Combine(Path.GetTempPath(), "nekobar_self_update.bat");
                            string bat =
                                "@echo off\r\n" +
                                "timeout /t 1 /nobreak >nul\r\n" +
                                "taskkill /F /IM NekoBar.exe >nul 2>&1\r\n" +
                                "copy /Y \"" + tempFile + "\" \"" + currentExe + "\" >nul\r\n" +
                                "start \"\" \"" + currentExe + "\"\r\n" +
                                "del \"" + tempFile + "\" >nul 2>&1\r\n" +
                                "del \"%~f0\" >nul 2>&1\r\n";
                            File.WriteAllText(batPath, bat);
                            Process.Start(new ProcessStartInfo
                            {
                                FileName = batPath,
                                WindowStyle = ProcessWindowStyle.Hidden,
                                CreateNoWindow = true
                            });
                        }

                        Application.Current.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            Application.Current.Shutdown();
                        }));
                    }
                    catch (Exception ex)
                    {
                        if (onError != null) onError(ex.Message);
                    }
                };
                wc.DownloadFileAsync(new Uri(url), tempFile);
            }
            catch (Exception ex)
            {
                if (onError != null) onError(ex.Message);
            }
        }
    }
}
