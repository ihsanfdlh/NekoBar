using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows;
using System.Windows.Forms;

namespace DynamicIsland
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            CloseExistingInstances();

            bool startBackground = args != null && args.Any(a => string.Equals(a, "--background", StringComparison.OrdinalIgnoreCase));

            var app = new System.Windows.Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            var settings = IslandSettings.Load();
            var reminders = new ReminderService();
            var island = new DynamicIslandWindow(settings, reminders);
            var settingsWin = new SettingsWindow(settings, island, reminders);

            Action toggleSettings = () =>
            {
                if (settingsWin.IsVisible && settingsWin.WindowState != WindowState.Minimized)
                {
                    settingsWin.HideAnimated();
                }
                else
                {
                    settingsWin.ShowAnimated();
                }
            };

            Action showSettings = () => settingsWin.ShowAnimated();

            island.OpenSettingsRequested += showSettings;
            island.SettingsUpdated += () => settingsWin.SyncUI();

            // System Tray Icon (Cat Icon)
            NotifyIcon tray = new NotifyIcon();
            try
            {
                tray.Icon = Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
            }
            catch
            {
                tray.Icon = SystemIcons.Application;
            }
            tray.Text = "NekoBar";
            tray.Visible = true;

            var trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("Buka / Tutup NekoBar Settings", null, (s, e) => toggleSettings());
            trayMenu.Items.Add("Tampilkan / Sembunyikan Pil", null, (s, e) =>
            {
                settings.island_visible = !settings.island_visible;
                settings.Save();
                island.ApplySettingsFromWindow();
                settingsWin.SyncUI();
            });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Keluar", null, (s, e) => app.Shutdown());
            tray.ContextMenuStrip = trayMenu;
            tray.Click += (s, e) =>
            {
                var me = e as MouseEventArgs;
                if (me == null || me.Button == MouseButtons.Left) toggleSettings();
            };

            app.Exit += (s, e) =>
            {
                tray.Visible = false;
                tray.Dispose();
            };

            if (settings.island_visible)
                island.Show();

            if (!startBackground)
                settingsWin.Show();

            app.Run();
        }

        private static void CloseExistingInstances()
        {
            try
            {
                Process current = Process.GetCurrentProcess();
                string[] names = { current.ProcessName, "DynamicIsland", "NekoBar" };
                foreach (string name in names.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    foreach (Process p in Process.GetProcessesByName(name))
                    {
                        if (p.Id == current.Id) continue;
                        try
                        {
                            p.Kill();
                            p.WaitForExit(1500);
                        }
                        catch { }
                        finally
                        {
                            p.Dispose();
                        }
                    }
                }
            }
            catch { }
        }
    }
}
