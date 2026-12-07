using System;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace DynamicIsland
{
    public class IslandSettings
    {
        public string position_x { get; set; }
        public string position_y { get; set; }
        public string island_mode { get; set; }
        public string theme { get; set; }
        public int edge_margin { get; set; }
        public int border_radius { get; set; }

        public int compact_width { get; set; }
        public int compact_height { get; set; }
        public int expanded_width { get; set; }
        public int expanded_height { get; set; }

        public bool island_visible { get; set; }
        public bool auto_hide_fullscreen { get; set; }
        public bool always_on_top { get; set; }
        public bool show_seconds { get; set; }
        public bool auto_collapse_idle { get; set; }
        public int idle_timeout_secs { get; set; }
        public bool open_on_hover { get; set; }

        public IslandSettings()
        {
            position_x = "center";
            position_y = "top";
            island_mode = "island";
            theme = "Modern";
            edge_margin = 12;
            border_radius = 26;

            compact_width = 232;
            compact_height = 36;
            expanded_width = 580;
            expanded_height = 218;

            island_visible = true;
            auto_hide_fullscreen = true;
            always_on_top = true;
            show_seconds = false;
            auto_collapse_idle = true;
            idle_timeout_secs = 10;
            open_on_hover = true;
        }

        private static string SettingsPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.json"); }
        }

        public static IslandSettings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    string json = File.ReadAllText(SettingsPath);
                    var serializer = new JavaScriptSerializer();
                    var loaded = serializer.Deserialize<IslandSettings>(json);
                    if (loaded != null)
                    {
                        loaded.Clamp();
                        return loaded;
                    }
                }
            }
            catch { }
            return new IslandSettings();
        }

        public void Clamp()
        {
            if (position_x != "left" && position_x != "center" && position_x != "right") position_x = "center";
            if (position_y != "top" && position_y != "bottom") position_y = "top";
            if (island_mode != "island" && island_mode != "notch") island_mode = "island";
            if (string.IsNullOrEmpty(theme)) theme = "Modern";
            edge_margin = Math.Max(0, Math.Min(80, edge_margin));
            border_radius = Math.Max(6, Math.Min(36, border_radius));
            compact_width = Math.Max(160, Math.Min(360, compact_width));
            compact_height = Math.Max(28, Math.Min(56, compact_height));
            if (idle_timeout_secs < 3 || idle_timeout_secs > 120) idle_timeout_secs = 10;
        }

        public void ResetLayout()
        {
            var d = new IslandSettings();
            position_x = d.position_x;
            position_y = d.position_y;
            island_mode = d.island_mode;
            edge_margin = d.edge_margin;
            border_radius = d.border_radius;
            compact_width = d.compact_width;
            compact_height = d.compact_height;
        }

        public void Save()
        {
            try
            {
                Clamp();
                var serializer = new JavaScriptSerializer();
                File.WriteAllText(SettingsPath, serializer.Serialize(this));
            }
            catch { }
        }

        // ------------------------------------------------------------------
        // Windows Startup Registry
        // ------------------------------------------------------------------
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRegName = "NekoBar";

        public static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(AppRegName);
                    return val != null && !string.IsNullOrWhiteSpace(val.ToString());
                }
            }
            catch { return false; }
        }

        public static void SetStartupEnabled(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exe = Assembly.GetExecutingAssembly().Location;
                        key.SetValue(AppRegName, "\"" + exe + "\" --background");
                    }
                    else
                    {
                        if (key.GetValue(AppRegName) != null)
                            key.DeleteValue(AppRegName, false);
                    }
                }
            }
            catch { }
        }
    }
}
