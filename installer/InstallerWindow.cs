using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace NekoBarInstaller
{
    public class InstallerWindow : Window
    {
        private static readonly Color ColBg = Color.FromRgb(255, 255, 255);
        private static readonly Color ColSidebar = Color.FromRgb(249, 250, 251);
        private static readonly Color ColCard = Color.FromRgb(244, 245, 247);
        private static readonly Color ColBorder = Color.FromRgb(229, 231, 235);
        private static readonly Color ColText = Color.FromRgb(17, 24, 39);
        private static readonly Color ColSub = Color.FromRgb(107, 114, 128);
        private static readonly Color ColIndigo = Color.FromRgb(88, 101, 242);
        private static readonly Color ColGreen = Color.FromRgb(16, 185, 129);
        private static readonly Color ColRed = Color.FromRgb(239, 68, 68);

        private int _step = 0; // 0:Welcome, 1:License, 2:Directory, 3:Installing, 4:Finish
        private readonly Grid[] _pages = new Grid[5];
        private readonly TextBlock[] _stepLabels = new TextBlock[5];
        private readonly Ellipse[] _stepDots = new Ellipse[5];

        private System.Windows.Controls.Button _btnBack, _btnNext, _btnCancel;
        private System.Windows.Controls.RadioButton _rbAgree, _rbDisagree;
        private System.Windows.Controls.TextBox _txtDir;
        private TextBlock _lblSpace;
        private System.Windows.Controls.CheckBox _chkDesktop, _chkStartMenu, _chkStartup, _chkLaunchNow;
        private System.Windows.Controls.ProgressBar _progBar;
        private TextBlock _lblStatus;
        private System.Windows.Controls.TextBox _txtLog;
        private TextBlock _lblFinishPath;

        [STAThread]
        public static void Main(string[] args)
        {
            if (args != null && args.Length >= 2 && string.Equals(args[0], "--silent", StringComparison.OrdinalIgnoreCase))
            {
                RunSilentUpgrade(args[1].Trim('"'));
                return;
            }

            var app = new System.Windows.Application();
            var win = new InstallerWindow();
            app.MainWindow = win;
            win.Show();
            app.Run();
        }

        private static void RunSilentUpgrade(string targetDir)
        {
            try
            {
                Thread.Sleep(500);
                foreach (var p in Process.GetProcessesByName("NekoBar"))
                {
                    try { p.Kill(); p.WaitForExit(1500); } catch { }
                }
                Thread.Sleep(250);
                Directory.CreateDirectory(targetDir);
                string exeDest = System.IO.Path.Combine(targetDir, "NekoBar.exe");
                using (Stream res = Assembly.GetExecutingAssembly().GetManifestResourceStream("NekoBar.exe"))
                {
                    if (res != null)
                    {
                        using (FileStream fs = new FileStream(exeDest, FileMode.Create, FileAccess.Write))
                            res.CopyTo(fs);
                    }
                }
                if (File.Exists(exeDest))
                    Process.Start(exeDest);
            }
            catch { }
        }

        public InstallerWindow()
        {
            Title = "NekoBar Setup v2.0";
            Width = 660;
            Height = 470;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.CanMinimize;
            Background = Brush(ColBg);

            try
            {
                var ico = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
                if (ico != null)
                {
                    Icon = Imaging.CreateBitmapSourceFromHIcon(
                        ico.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                }
            }
            catch { }

            Content = BuildUI();
            GoToStep(0);
        }

        private static SolidColorBrush Brush(Color c) { return new SolidColorBrush(c); }

        private UIElement BuildUI()
        {
            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(195) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left Wizard Sidebar
            var sidebar = new Border
            {
                Background = Brush(ColSidebar),
                BorderBrush = Brush(ColBorder),
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(18, 22, 16, 18)
            };
            var sideStack = new StackPanel();
            sideStack.Children.Add(BuildCatMascot());
            sideStack.Children.Add(new TextBlock { Text = "NekoBar Setup", Foreground = Brush(ColText), FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 10, 0, 2) });
            sideStack.Children.Add(new TextBlock { Text = "Versi 2.0.0", Foreground = Brush(ColSub), FontSize = 11.5, Margin = new Thickness(0, 0, 0, 22) });

            string[] steps = { "Selamat Datang", "Lisensi", "Lokasi & Opsi", "Instalasi", "Selesai" };
            for (int i = 0; i < steps.Length; i++)
            {
                var row = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
                _stepDots[i] = new Ellipse { Width = 8, Height = 8, Fill = Brush(ColBorder), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
                _stepLabels[i] = new TextBlock { Text = steps[i], Foreground = Brush(ColSub), FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
                row.Children.Add(_stepDots[i]);
                row.Children.Add(_stepLabels[i]);
                sideStack.Children.Add(row);
            }
            sidebar.Child = sideStack;
            Grid.SetColumn(sidebar, 0);
            root.Children.Add(sidebar);

            // Right Content + Footer
            var rightGrid = new Grid { Margin = new Thickness(24, 22, 24, 18) };
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var pageHost = new Grid();
            _pages[0] = BuildPageWelcome();
            _pages[1] = BuildPageLicense();
            _pages[2] = BuildPageDirectory();
            _pages[3] = BuildPageInstalling();
            _pages[4] = BuildPageFinish();
            foreach (var p in _pages) pageHost.Children.Add(p);
            Grid.SetRow(pageHost, 0);
            rightGrid.Children.Add(pageHost);

            // Footer Buttons
            var footer = new Border { BorderBrush = Brush(ColBorder), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 14, 0, 0), Margin = new Thickness(0, 12, 0, 0) };
            var fGrid = new Grid();
            _btnCancel = MakeBtn("Batal", false, () => Close());
            _btnCancel.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;

            var rightBtns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
            _btnBack = MakeBtn("← Kembali", false, () => GoToStep(_step - 1));
            _btnBack.Margin = new Thickness(0, 0, 8, 0);
            _btnNext = MakeBtn("Lanjut →", true, OnNextClick);
            rightBtns.Children.Add(_btnBack);
            rightBtns.Children.Add(_btnNext);

            fGrid.Children.Add(_btnCancel);
            fGrid.Children.Add(rightBtns);
            footer.Child = fGrid;
            Grid.SetRow(footer, 1);
            rightGrid.Children.Add(footer);

            Grid.SetColumn(rightGrid, 1);
            root.Children.Add(rightGrid);
            return root;
        }

        private System.Windows.Controls.Button MakeBtn(string text, bool primary, Action onClick)
        {
            var b = new System.Windows.Controls.Button
            {
                Content = text,
                MinWidth = 96,
                Height = 32,
                Padding = new Thickness(14, 0, 14, 0),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Cursor = System.Windows.Input.Cursors.Hand,
                Background = Brush(primary ? ColIndigo : ColCard),
                Foreground = Brush(primary ? Colors.White : ColText),
                BorderBrush = Brush(primary ? ColIndigo : ColBorder),
                BorderThickness = new Thickness(1)
            };
            b.Click += (s, e) => onClick();
            return b;
        }

        private Canvas BuildCatMascot()
        {
            var c = new Canvas { Width = 62, Height = 58, HorizontalAlignment = System.Windows.HorizontalAlignment.Left };
            var fur = new LinearGradientBrush(Color.FromRgb(255, 198, 140), Color.FromRgb(255, 165, 95), 90);
            var ear = Brush(Color.FromRgb(255, 160, 88));
            var inner = Brush(Color.FromRgb(255, 198, 200));
            Action<UIElement, double, double> add = (el, x, y) => { Canvas.SetLeft(el, x); Canvas.SetTop(el, y); c.Children.Add(el); };

            c.Children.Add(new Polygon { Fill = ear, Points = new PointCollection { new Point(9, 27), new Point(12, 5), new Point(26, 15) } });
            c.Children.Add(new Polygon { Fill = ear, Points = new PointCollection { new Point(53, 27), new Point(50, 5), new Point(36, 15) } });
            c.Children.Add(new Polygon { Fill = inner, Points = new PointCollection { new Point(13, 24), new Point(14, 10), new Point(23, 16) } });
            c.Children.Add(new Polygon { Fill = inner, Points = new PointCollection { new Point(49, 24), new Point(48, 10), new Point(39, 16) } });
            add(new Ellipse { Width = 48, Height = 41, Fill = fur }, 7, 12);
            add(new Ellipse { Width = 5.5, Height = 6.5, Fill = Brush(ColText) }, 20, 27);
            add(new Ellipse { Width = 5.5, Height = 6.5, Fill = Brush(ColText) }, 36.5, 27);
            c.Children.Add(new Polygon { Fill = Brush(Color.FromRgb(244, 114, 132)), Points = new PointCollection { new Point(29, 34), new Point(33, 34), new Point(31, 37) } });
            return c;
        }

        // ------------------------------------------------------------------
        // Wizard Pages
        // ------------------------------------------------------------------
        private Grid BuildPageWelcome()
        {
            var g = new Grid();
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = "Selamat Datang di NekoBar Setup", Foreground = Brush(ColText), FontSize = 19, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) });
            sp.Children.Add(new TextBlock
            {
                Text = "Wizard ini akan memasang NekoBar v2.0 ke komputer Anda. NekoBar adalah bilah asisten cerdas di tepi layar laptop Anda.",
                Foreground = Brush(ColSub), FontSize = 12.5, TextWrapping = TextWrapping.Wrap, LineHeight = 19, Margin = new Thickness(0, 0, 0, 16)
            });

            var infoCard = new Border { Background = Brush(ColCard), BorderBrush = Brush(ColBorder), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 14, 16, 14) };
            var iStack = new StackPanel();
            iStack.Children.Add(new TextBlock { Text = "Informasi Aplikasi", Foreground = Brush(ColText), FontSize = 13, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) });
            iStack.Children.Add(MakeInfoRow("Nama Aplikasi", "NekoBar"));
            iStack.Children.Add(MakeInfoRow("Versi", "2.0.0 (Windows 10 / 11)"));
            iStack.Children.Add(MakeInfoRow("Fitur Utama", "Musik & Lirik, Audio Mixer, Screen Time, Notifikasi"));
            iStack.Children.Add(MakeInfoRow("Ukuran Instalasi", "< 1 MB (Ringan & Native WPF)"));
            infoCard.Child = iStack;
            sp.Children.Add(infoCard);

            sp.Children.Add(new TextBlock { Text = "Klik 'Lanjut' untuk membaca persetujuan lisensi dan memilih folder instalasi.", Foreground = Brush(ColSub), FontSize = 11.5, Margin = new Thickness(0, 16, 0, 0) });
            g.Children.Add(sp);
            return g;
        }

        private Grid MakeInfoRow(string k, string v)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.Children.Add(new TextBlock { Text = k, Foreground = Brush(ColSub), FontSize = 11.5 });
            var val = new TextBlock { Text = v, Foreground = Brush(ColText), FontSize = 11.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(val, 1);
            g.Children.Add(val);
            return g;
        }

        private Grid BuildPageLicense()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var hdr = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            hdr.Children.Add(new TextBlock { Text = "Persetujuan Lisensi", Foreground = Brush(ColText), FontSize = 18, FontWeight = FontWeights.Bold });
            hdr.Children.Add(new TextBlock { Text = "Harap baca syarat penggunaan berikut sebelum melanjutkan instalasi.", Foreground = Brush(ColSub), FontSize = 12 });
            Grid.SetRow(hdr, 0);
            g.Children.Add(hdr);

            var licBox = new System.Windows.Controls.TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = Brush(ColCard),
                BorderBrush = Brush(ColBorder),
                Foreground = Brush(ColText),
                FontSize = 11.5,
                Padding = new Thickness(12),
                Text =
                    "PERJANJIAN LISENSI PENGGUNA AKHIR (EULA) - NEKOBAR v2.0\r\n\r\n" +
                    "1. HAK PENGGUNAAN\r\n" +
                    "NekoBar disediakan secara gratis (Freeware) untuk penggunaan pribadi maupun produktivitas pada sistem operasi Windows 10 dan Windows 11.\r\n\r\n" +
                    "2. PRIVASI & DATA LOKAL\r\n" +
                    "Seluruh data pengaturan (settings.json) dan catatan waktu layar (screentime.json) disimpan secara lokal di perangkat Anda. Aplikasi tidak mengirim data pribadi ke server eksternal. Koneksi internet hanya digunakan saat mencari lirik lagu melalui layanan publik LRCLIB.\r\n\r\n" +
                    "3. PENYANGKALAN (DISCLAIMER)\r\n" +
                    "Perangkat lunak ini disediakan 'sebagaimana adanya' tanpa jaminan dalam bentuk apa pun. Anda dapat menghapus aplikasi kapan saja melalui skrip Uninstall yang disertakan."
            };
            Grid.SetRow(licBox, 1);
            g.Children.Add(licBox);

            var choiceStack = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            _rbAgree = new System.Windows.Controls.RadioButton { Content = "Saya setuju dengan syarat & ketentuan di atas (I Agree)", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brush(ColText), Margin = new Thickness(0, 0, 0, 6) };
            _rbDisagree = new System.Windows.Controls.RadioButton { Content = "Saya tidak setuju (I Do Not Agree)", FontSize = 12, Foreground = Brush(ColSub), IsChecked = true };
            _rbAgree.Checked += (s, e) => UpdateButtons();
            _rbDisagree.Checked += (s, e) => UpdateButtons();
            choiceStack.Children.Add(_rbAgree);
            choiceStack.Children.Add(_rbDisagree);
            Grid.SetRow(choiceStack, 2);
            g.Children.Add(choiceStack);

            return g;
        }

        private Grid BuildPageDirectory()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = "Lokasi & Opsi Instalasi", Foreground = Brush(ColText), FontSize = 18, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) });
            sp.Children.Add(new TextBlock { Text = "Pilih direktori tujuan penyimpanan NekoBar dan opsi tambahan.", Foreground = Brush(ColSub), FontSize = 12, Margin = new Thickness(0, 0, 0, 14) });

            sp.Children.Add(new TextBlock { Text = "Direktori Tujuan:", Foreground = Brush(ColText), FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
            var dirRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            string defaultDir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NekoBar");
            _txtDir = new System.Windows.Controls.TextBox { Text = defaultDir, Height = 30, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(8, 0, 8, 0), FontSize = 12, BorderBrush = Brush(ColBorder) };
            _txtDir.TextChanged += (s, e) => UpdateDiskSpace();
            var bBrowse = MakeBtn("Browse...", false, BrowseDirectory);
            bBrowse.Height = 30;
            Grid.SetColumn(_txtDir, 0); Grid.SetColumn(bBrowse, 2);
            dirRow.Children.Add(_txtDir); dirRow.Children.Add(bBrowse);
            sp.Children.Add(dirRow);

            _lblSpace = new TextBlock { Text = "Ruang tersedia: -", Foreground = Brush(ColSub), FontSize = 11, Margin = new Thickness(0, 0, 0, 16) };
            sp.Children.Add(_lblSpace);
            UpdateDiskSpace();

            var optCard = new Border { Background = Brush(ColCard), BorderBrush = Brush(ColBorder), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 12, 14, 12) };
            var optStack = new StackPanel();
            optStack.Children.Add(new TextBlock { Text = "Opsi Tambahan", Foreground = Brush(ColText), FontSize = 12.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) });
            _chkDesktop = new System.Windows.Controls.CheckBox { Content = "Buat shortcut di Desktop", IsChecked = true, FontSize = 12, Margin = new Thickness(0, 0, 0, 6) };
            _chkStartMenu = new System.Windows.Controls.CheckBox { Content = "Buat shortcut di Start Menu", IsChecked = true, FontSize = 12, Margin = new Thickness(0, 0, 0, 6) };
            _chkStartup = new System.Windows.Controls.CheckBox { Content = "Jalankan NekoBar otomatis saat Windows Start", IsChecked = false, FontSize = 12 };
            optStack.Children.Add(_chkDesktop);
            optStack.Children.Add(_chkStartMenu);
            optStack.Children.Add(_chkStartup);
            optCard.Child = optStack;
            sp.Children.Add(optCard);

            g.Children.Add(sp);
            return g;
        }

        private Grid BuildPageInstalling()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = "Memasang NekoBar...", Foreground = Brush(ColText), FontSize = 18, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 6) });
            _lblStatus = new TextBlock { Text = "Menyiapkan instalasi...", Foreground = Brush(ColSub), FontSize = 12, Margin = new Thickness(0, 0, 0, 12) };
            sp.Children.Add(_lblStatus);

            _progBar = new System.Windows.Controls.ProgressBar { Minimum = 0, Maximum = 100, Height = 16, Foreground = Brush(ColIndigo), Margin = new Thickness(0, 0, 0, 14) };
            sp.Children.Add(_progBar);

            _txtLog = new System.Windows.Controls.TextBox
            {
                IsReadOnly = true, Height = 190, FontFamily = new FontFamily("Consolas"), FontSize = 11,
                Background = Brush(ColCard), BorderBrush = Brush(ColBorder), Foreground = Brush(ColText),
                Padding = new Thickness(10), VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            sp.Children.Add(_txtLog);
            g.Children.Add(sp);
            return g;
        }

        private Grid BuildPageFinish()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            var sp = new StackPanel();
            var badge = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(22), Background = Brush(Color.FromRgb(236, 253, 245)), HorizontalAlignment = System.Windows.HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 12), Child = new TextBlock { Text = "✓", Foreground = Brush(ColGreen), FontSize = 22, FontWeight = FontWeights.Bold, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            sp.Children.Add(badge);

            sp.Children.Add(new TextBlock { Text = "Instalasi Selesai!", Foreground = Brush(ColText), FontSize = 20, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 6) });
            _lblFinishPath = new TextBlock { Text = "NekoBar berhasil dipasang.", Foreground = Brush(ColSub), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 18) };
            sp.Children.Add(_lblFinishPath);

            _chkLaunchNow = new System.Windows.Controls.CheckBox { Content = "Jalankan NekoBar sekarang", IsChecked = true, FontSize = 12.5, FontWeight = FontWeights.SemiBold };
            sp.Children.Add(_chkLaunchNow);
            g.Children.Add(sp);
            return g;
        }

        // ------------------------------------------------------------------
        // Navigation & Installation Logic
        // ------------------------------------------------------------------
        private void GoToStep(int step)
        {
            _step = Math.Max(0, Math.Min(4, step));
            for (int i = 0; i < 5; i++)
            {
                _pages[i].Visibility = i == _step ? Visibility.Visible : Visibility.Collapsed;
                _stepDots[i].Fill = Brush(i < _step ? ColGreen : (i == _step ? ColIndigo : ColBorder));
                _stepLabels[i].Foreground = Brush(i == _step ? ColText : ColSub);
            }
            UpdateButtons();
            if (_step == 3) RunInstall();
        }

        private void UpdateButtons()
        {
            _btnBack.IsEnabled = _step > 0 && _step < 3;
            _btnBack.Visibility = _step >= 3 ? Visibility.Collapsed : Visibility.Visible;
            _btnCancel.Visibility = _step == 4 ? Visibility.Collapsed : Visibility.Visible;
            _btnCancel.IsEnabled = _step != 3;

            if (_step == 0) { _btnNext.Content = "Lanjut →"; _btnNext.IsEnabled = true; }
            else if (_step == 1) { _btnNext.Content = "Lanjut →"; _btnNext.IsEnabled = _rbAgree.IsChecked == true; }
            else if (_step == 2) { _btnNext.Content = "Install"; _btnNext.IsEnabled = !string.IsNullOrWhiteSpace(_txtDir.Text); }
            else if (_step == 3) { _btnNext.Content = "Memasang..."; _btnNext.IsEnabled = false; }
            else if (_step == 4) { _btnNext.Content = "Selesai"; _btnNext.IsEnabled = true; }
        }

        private void OnNextClick()
        {
            if (_step < 4) GoToStep(_step + 1);
            else
            {
                if (_chkLaunchNow.IsChecked == true)
                {
                    string exePath = System.IO.Path.Combine(_txtDir.Text.Trim(), "NekoBar.exe");
                    if (File.Exists(exePath))
                    {
                        try { Process.Start(exePath); } catch { }
                    }
                }
                Close();
            }
        }

        private void BrowseDirectory()
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Pilih folder tujuan untuk memasang NekoBar";
                dlg.SelectedPath = _txtDir.Text;
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    string chosen = dlg.SelectedPath;
                    if (!chosen.EndsWith("NekoBar", StringComparison.OrdinalIgnoreCase))
                        chosen = System.IO.Path.Combine(chosen, "NekoBar");
                    _txtDir.Text = chosen;
                }
            }
        }

        private void UpdateDiskSpace()
        {
            try
            {
                string root = System.IO.Path.GetPathRoot(_txtDir.Text.Trim());
                if (!string.IsNullOrEmpty(root))
                {
                    var di = new DriveInfo(root);
                    double gb = di.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                    _lblSpace.Text = string.Format("Ruang tersedia di {0}: {1:0.0} GB  (Dibutuhkan: ~1 MB)", root, gb);
                }
            }
            catch { _lblSpace.Text = "Ruang dibutuhkan: ~1 MB"; }
            if (_btnNext != null && _step == 2) _btnNext.IsEnabled = !string.IsNullOrWhiteSpace(_txtDir.Text);
        }

        private void RunInstall()
        {
            string targetDir = _txtDir.Text.Trim();
            bool doDesktop = _chkDesktop.IsChecked == true;
            bool doStartMenu = _chkStartMenu.IsChecked == true;
            bool doStartup = _chkStartup.IsChecked == true;

            _txtLog.Clear();
            Action<int, string, string> report = (pct, status, logLine) =>
            {
                Dispatcher.Invoke(new Action(() =>
                {
                    _progBar.Value = pct;
                    _lblStatus.Text = status;
                    _txtLog.AppendText(logLine + "\r\n");
                    _txtLog.ScrollToEnd();
                }));
            };

            new Thread(() =>
            {
                try
                {
                    report(15, "Menghentikan proses lama...", "Memeriksa proses NekoBar yang berjalan...");
                    foreach (var p in Process.GetProcessesByName("NekoBar"))
                    {
                        try { p.Kill(); p.WaitForExit(1000); } catch { }
                    }
                    Thread.Sleep(250);

                    report(35, "Membuat direktori...", "Membuat folder: " + targetDir);
                    Directory.CreateDirectory(targetDir);
                    Thread.Sleep(200);

                    report(60, "Mengekstrak NekoBar.exe...", "Menyalin NekoBar.exe ke direktori tujuan...");
                    string exeDest = System.IO.Path.Combine(targetDir, "NekoBar.exe");
                    using (Stream res = Assembly.GetExecutingAssembly().GetManifestResourceStream("NekoBar.exe"))
                    {
                        if (res == null) throw new Exception("Resource NekoBar.exe tidak ditemukan di dalam installer.");
                        using (FileStream fs = new FileStream(exeDest, FileMode.Create, FileAccess.Write))
                        {
                            res.CopyTo(fs);
                        }
                    }

                    // Write simple Uninstall.bat
                    string uninstPath = System.IO.Path.Combine(targetDir, "Uninstall.bat");
                    File.WriteAllText(uninstPath,
                        "@echo off\r\n" +
                        "taskkill /F /IM NekoBar.exe >nul 2>&1\r\n" +
                        "reg delete \"HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run\" /v NekoBar /f >nul 2>&1\r\n" +
                        "del \"%USERPROFILE%\\Desktop\\NekoBar.lnk\" >nul 2>&1\r\n" +
                        "del \"%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\NekoBar.lnk\" >nul 2>&1\r\n" +
                        "echo NekoBar telah dihapus.\r\npause\r\n");
                    Thread.Sleep(200);

                    if (doDesktop)
                    {
                        report(75, "Membuat shortcut Desktop...", "Membuat shortcut Desktop...");
                        CreateShortcut(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "NekoBar.lnk"), exeDest, targetDir);
                    }
                    if (doStartMenu)
                    {
                        report(85, "Membuat shortcut Start Menu...", "Membuat shortcut Start Menu...");
                        CreateShortcut(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "NekoBar.lnk"), exeDest, targetDir);
                    }
                    if (doStartup)
                    {
                        report(92, "Mengatur Windows Startup...", "Menambahkan NekoBar ke startup Windows...");
                        using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                        {
                            if (rk != null) rk.SetValue("NekoBar", "\"" + exeDest + "\" --background");
                        }
                    }

                    Thread.Sleep(250);
                    report(100, "Instalasi berhasil!", "Selesai! NekoBar terpasang di " + targetDir);
                    Dispatcher.Invoke(new Action(() =>
                    {
                        _lblFinishPath.Text = "NekoBar berhasil dipasang di:\n" + targetDir;
                        GoToStep(4);
                    }));
                }
                catch (Exception ex)
                {
                    report(0, "Gagal memasang!", "ERROR: " + ex.Message);
                    Dispatcher.Invoke(new Action(() =>
                    {
                        System.Windows.MessageBox.Show("Instalasi gagal: " + ex.Message, "NekoBar Setup", MessageBoxButton.OK, MessageBoxImage.Error);
                        GoToStep(2);
                    }));
                }
            })
            { IsBackground = true }.Start();
        }

        private static void CreateShortcut(string lnkPath, string targetExe, string workDir)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(t);
                object shortcut = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type st = shortcut.GetType();
                st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetExe });
                st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workDir });
                st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { targetExe + ",0" });
                st.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            catch { }
        }
    }
}
