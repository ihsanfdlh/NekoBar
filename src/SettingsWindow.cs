using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace DynamicIsland
{
    public class SettingsWindow : Window
    {
        // Clean Light Palette
        private static readonly Color ColBg = Color.FromRgb(255, 255, 255);
        private static readonly Color ColSidebar = Color.FromRgb(249, 250, 251);
        private static readonly Color ColCard = Color.FromRgb(244, 245, 247);
        private static readonly Color ColBorder = Color.FromRgb(229, 231, 235);
        private static readonly Color ColText = Color.FromRgb(17, 24, 39);
        private static readonly Color ColSub = Color.FromRgb(107, 114, 128);
        private static readonly Color ColMuted = Color.FromRgb(156, 163, 175);
        private static readonly Color ColIndigo = Color.FromRgb(88, 101, 242);
        private static readonly Color ColIndigoSoft = Color.FromRgb(238, 240, 255);
        private static readonly Color ColTeal = Color.FromRgb(20, 184, 166);
        private static readonly Color ColGreen = Color.FromRgb(16, 185, 129);
        private static readonly Color ColRed = Color.FromRgb(239, 68, 68);
        private static readonly Color ColTrackOff = Color.FromRgb(209, 213, 219);

        private const string DonateUrl = "https://sociabuzz.com/icangbillabong/tribe";
        // Ganti URL di bawah dengan link Google Form pengaduan Anda
        private const string FeedbackFormUrl = "https://docs.google.com/forms/d/e/1FAIpQLSddsOtil8zv5KlWI_Xnny-8q9EdZtus1TlLCiZr5fyu7KWpmg/viewform?usp=header";

        private readonly IslandSettings _settings;
        private readonly DynamicIslandWindow _island;

        private Grid _rootGrid;
        private ScaleTransform _winScale;
        private Grid _contentHost;
        private bool _isClosingAnim = false;
        private WindowState _prevWindowState = WindowState.Normal;

        // Animated Navbar Indicator
        private Grid _navWrapGrid;
        private Border _navIndicator;
        private double _curNavX = 0, _curNavY = 0, _curNavW = 181, _curNavH = 31;
        private double _tgtNavX = 0, _tgtNavY = 0, _tgtNavW = 181, _tgtNavH = 31;
        private double _velNavX = 0, _velNavY = 0, _velNavW = 0, _velNavH = 0;
        private DateTime _lastRender = DateTime.UtcNow;

        private string _activeMenu = "Home";
        private readonly Border[] _navBtns = new Border[9];
        private readonly string[] _navKeys = { "Home", "DynamicIsland", "Notifications", "Layout", "Tema", "ScreenTime", "General", "WhatsNew", "Donate" };
        private TextBlock _sideIslandStatusTxt, _sideStartupStatusTxt;

        private Grid _pageHome, _pageIsland, _pageNotif, _pageLayout, _pageTema, _pageScreenTime, _pageGeneral, _pageWhatsNew, _pageDonate;
        private readonly System.Collections.Generic.List<Border> _themeCards = new System.Collections.Generic.List<Border>();

        private TextBlock _homeStatsTxt, _homeStartupDescTxt;
        private Border _homeIslandBtn, _homeStartupBtn;

        private Border _togVisible, _togStartup, _togHover, _togIdle, _togFs, _togTop, _togSec;
        private Ellipse _knobVisible, _knobStartup, _knobHover, _knobIdle, _knobFs, _knobTop, _knobSec;

        private readonly Border[] _posXBtns = new Border[3];
        private readonly Border[] _posYBtns = new Border[2];
        private Slider _slWidth, _slHeight, _slRadius, _slMargin;
        private TextBlock _lblWidth, _lblHeight, _lblRadius, _lblMargin;
        private bool _suppressEvents = false;

        public SettingsWindow(IslandSettings settings, DynamicIslandWindow island)
        {
            _settings = settings;
            _island = island;

            Title = "NekoBar";
            Width = 800;
            Height = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.SingleBorderWindow;
            Background = Brush(ColBg);
            ResizeMode = ResizeMode.CanMinimize;

            try
            {
                var ico = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
                if (ico != null)
                {
                    Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                        ico.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                }
            }
            catch { }

            Closing += (s, e) =>
            {
                e.Cancel = true;
                HideAnimated();
            };

            // Animate smoothly when restored from taskbar click!
            StateChanged += (s, e) =>
            {
                if (_prevWindowState == WindowState.Minimized && WindowState == WindowState.Normal)
                {
                    PlayOpenAnimation();
                }
                _prevWindowState = WindowState;
            };

            Loaded += (s, e) =>
            {
                UpdateNavIndicatorTarget();
                _curNavX = _tgtNavX; _curNavY = _tgtNavY; _curNavW = _tgtNavW; _curNavH = _tgtNavH;
                ApplyNavIndicatorGeometry();
                PlayOpenAnimation();
            };

            Content = BuildShell();
            SwitchMenu("Home");
            SyncUI();

            CompositionTarget.Rendering += OnRendering;
        }

        private static SolidColorBrush Brush(Color c) { return new SolidColorBrush(c); }

        public void ShowAnimated()
        {
            SyncUI();
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            PlayOpenAnimation();
        }

        public void HideAnimated()
        {
            if (_isClosingAnim || !IsVisible) return;
            _isClosingAnim = true;
            var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
            var dur = TimeSpan.FromMilliseconds(160);

            var opAnim = new DoubleAnimation(0, dur) { EasingFunction = ease };
            var sxAnim = new DoubleAnimation(0.94, dur) { EasingFunction = ease };
            var syAnim = new DoubleAnimation(0.90, dur) { EasingFunction = ease };
            opAnim.Completed += (s, e) =>
            {
                _isClosingAnim = false;
                Hide();
                _rootGrid.Opacity = 1;
                _winScale.ScaleX = 1;
                _winScale.ScaleY = 1;
            };

            _rootGrid.BeginAnimation(OpacityProperty, opAnim);
            _winScale.BeginAnimation(ScaleTransform.ScaleXProperty, sxAnim);
            _winScale.BeginAnimation(ScaleTransform.ScaleYProperty, syAnim);
        }

        private void PlayOpenAnimation()
        {
            _isClosingAnim = false;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var dur = TimeSpan.FromMilliseconds(220);

            _rootGrid.Opacity = 0;
            _winScale.ScaleX = 0.94;
            _winScale.ScaleY = 0.90;

            _rootGrid.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
            _winScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.94, 1.0, dur) { EasingFunction = ease });
            _winScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.90, 1.0, dur) { EasingFunction = ease });
        }

        private UIElement BuildShell()
        {
            _winScale = new ScaleTransform(1, 1);
            _rootGrid = new Grid
            {
                Background = Brush(ColBg),
                RenderTransformOrigin = new Point(0.5, 1.0),
                RenderTransform = _winScale
            };
            _rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
            _rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // --- Left Sidebar ---
            var sidebar = new Border
            {
                Background = Brush(ColSidebar),
                BorderBrush = Brush(ColBorder),
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(14, 16, 14, 14)
            };
            var sideGrid = new Grid();
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var brandRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 16) };
            brandRow.Children.Add(BuildMiniMascot(26));
            brandRow.Children.Add(new TextBlock { Text = "NekoBar", Foreground = Brush(ColText), FontSize = 15, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
            Grid.SetRow(brandRow, 0);
            sideGrid.Children.Add(brandRow);

            // Nav Wrap Grid with Animated Sliding Indicator behind items
            _navWrapGrid = new Grid();
            var navCanvas = new Canvas { IsHitTestVisible = false };
            _navIndicator = new Border
            {
                Background = Brush(ColBg),
                BorderBrush = Brush(ColBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Width = 181,
                Height = 31
            };
            navCanvas.Children.Add(_navIndicator);
            _navWrapGrid.Children.Add(navCanvas);

            var navStack = new StackPanel();
            navStack.Children.Add(MakeNavItem(0, "Home", Icons.Home, "Home", false));
            navStack.Children.Add(MakeNavItem(1, "DynamicIsland", Icons.ScreenTime, "NekoBar", out _sideIslandStatusTxt, false));

            var subWrap = new Border
            {
                BorderBrush = Brush(ColBorder),
                BorderThickness = new Thickness(1.5, 0, 0, 0),
                Margin = new Thickness(20, 2, 0, 4),
                Padding = new Thickness(10, 0, 0, 0)
            };
            var subStack = new StackPanel();
            subStack.Children.Add(MakeNavItem(2, "Notifications", null, "Notifications", true));
            subStack.Children.Add(MakeNavItem(3, "Layout", null, "Layout & Size", true));
            subStack.Children.Add(MakeNavItem(4, "Tema", null, "Tema & Gaya", true));
            subWrap.Child = subStack;
            navStack.Children.Add(subWrap);

            navStack.Children.Add(MakeNavItem(5, "ScreenTime", Icons.Timer, "Screen Time", out _sideStartupStatusTxt, false));
            navStack.Children.Add(MakeNavItem(6, "General", Icons.Settings, "General", false));
            navStack.Children.Add(MakeNavItem(7, "WhatsNew", Icons.Sparkles, "What's New", false));
            navStack.Children.Add(MakeNavItem(8, "Donate", Icons.Heart, "Donasi", false));

            _navWrapGrid.Children.Add(navStack);
            Grid.SetRow(_navWrapGrid, 1);
            sideGrid.Children.Add(_navWrapGrid);

            // Bottom Card (Version + Arrow + Latest Update + Exit)
            var botCard = new Border
            {
                Background = Brush(ColBg),
                BorderBrush = Brush(ColBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 10, 12, 10)
            };
            var botStack = new StackPanel();
            var botTitle = new TextBlock { Text = "Versi Aplikasi", Foreground = Brush(ColText), FontSize = 11.5, FontWeight = FontWeights.Bold };
            botStack.Children.Add(botTitle);

            var verRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 8) };
            verRow.Children.Add(new TextBlock { Text = "v" + UpdateService.CurrentVersion, Foreground = Brush(ColSub), FontSize = 11, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            verRow.Children.Add(new TextBlock { Text = " → ", Foreground = Brush(ColIndigo), FontSize = 11.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
            var verLatest = new TextBlock { Text = "v" + UpdateService.CurrentVersion + " (Terbaru)", Foreground = Brush(ColGreen), FontSize = 11, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            verRow.Children.Add(verLatest);
            botStack.Children.Add(verRow);

            var botBtns = new StackPanel { Orientation = Orientation.Horizontal };
            Border bCheck = null;
            string pendingDownloadUrl = "";
            bool updateAvailable = false;

            Action runUpdateCheck = () =>
            {
                ((TextBlock)bCheck.Child).Text = "Mengecek...";
                UpdateService.CheckAsync(info =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (info.HasUpdate)
                        {
                            updateAvailable = true;
                            pendingDownloadUrl = info.DownloadUrl;
                            botTitle.Text = "Ada versi baru";
                            verLatest.Text = "v" + info.LatestVersion;
                            verLatest.Foreground = Brush(ColIndigo);
                            bCheck.Background = Brush(ColIndigo);
                            ((TextBlock)bCheck.Child).Text = "Update sekarang";
                        }
                        else
                        {
                            updateAvailable = false;
                            botTitle.Text = "Versi Aplikasi";
                            verLatest.Text = "v" + UpdateService.CurrentVersion + " (Terbaru)";
                            verLatest.Foreground = Brush(ColGreen);
                            bCheck.Background = Brush(ColText);
                            ((TextBlock)bCheck.Child).Text = "Terbaru ✓";
                        }
                    }));
                });
            };

            bCheck = MakeBlackPill("Cek Update", () =>
            {
                if (updateAvailable && !string.IsNullOrEmpty(pendingDownloadUrl))
                {
                    ((TextBlock)bCheck.Child).Text = "Mengunduh...";
                    UpdateService.DownloadAndRunInstaller(pendingDownloadUrl, err =>
                    {
                        Dispatcher.BeginInvoke(new Action(() => { ((TextBlock)bCheck.Child).Text = "Gagal"; }));
                    });
                }
                else
                {
                    runUpdateCheck();
                }
            }, 10.5, 26, 10);

            var bExit = new TextBlock { Text = "Keluar", Foreground = Brush(ColRed), FontSize = 11, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Cursor = Cursors.Hand };
            bExit.MouseLeftButtonDown += (s, e) => { _settings.Save(); Application.Current.Shutdown(); };
            botBtns.Children.Add(bCheck);
            botBtns.Children.Add(bExit);
            botStack.Children.Add(botBtns);
            botCard.Child = botStack;

            // Auto-check GitHub Release once on startup
            runUpdateCheck();
            Grid.SetRow(botCard, 2);
            sideGrid.Children.Add(botCard);

            sidebar.Child = sideGrid;
            Grid.SetColumn(sidebar, 0);
            _rootGrid.Children.Add(sidebar);

            // --- Right Content Area ---
            _contentHost = new Grid { Margin = new Thickness(26, 20, 26, 20), Background = Brush(ColBg) };
            _pageHome = BuildPageHome();
            _pageIsland = BuildPageIsland();
            _pageNotif = BuildPageNotifications();
            _pageLayout = BuildPageLayout();
            _pageTema = BuildPageTema();
            _pageScreenTime = BuildPageScreenTime();
            _pageGeneral = BuildPageGeneral();
            _pageWhatsNew = BuildPageWhatsNew();
            _pageDonate = BuildPageDonate();

            _contentHost.Children.Add(_pageHome);
            _contentHost.Children.Add(_pageIsland);
            _contentHost.Children.Add(_pageNotif);
            _contentHost.Children.Add(_pageLayout);
            _contentHost.Children.Add(_pageTema);
            _contentHost.Children.Add(_pageScreenTime);
            _contentHost.Children.Add(_pageGeneral);
            _contentHost.Children.Add(_pageWhatsNew);
            _contentHost.Children.Add(_pageDonate);

            var rightScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Background = Brush(ColBg),
                Content = _contentHost
            };
            Grid.SetColumn(rightScroll, 1);
            _rootGrid.Children.Add(rightScroll);

            return _rootGrid;
        }

        private Border MakeNavItem(int idx, string key, string iconPath, string label, bool isSub)
        {
            TextBlock dummy;
            return MakeNavItem(idx, key, iconPath, label, out dummy, isSub);
        }

        private Border MakeNavItem(int idx, string key, string iconPath, string label, out TextBlock rightBadge, bool isSub)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (!string.IsNullOrEmpty(iconPath))
            {
                var p = Icons.MakeStrokeIcon(iconPath, ColSub, 14, 1.75);
                p.Margin = new Thickness(0, 0, 9, 0);
                Grid.SetColumn(p, 0);
                g.Children.Add(p);
            }

            var tb = new TextBlock
            {
                Text = label, Foreground = Brush(isSub ? ColSub : ColText),
                FontSize = isSub ? 12 : 12.5, FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(tb, 1);
            g.Children.Add(tb);

            rightBadge = new TextBlock { Text = "", Foreground = Brush(ColMuted), FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(rightBadge, 2);
            g.Children.Add(rightBadge);

            var b = new Border
            {
                Background = Brushes.Transparent,
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 1, 0, 1),
                Cursor = Cursors.Hand,
                Child = g
            };
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; SwitchMenu(key); };
            _navBtns[idx] = b;
            return b;
        }

        private Canvas BuildMiniMascot(double size)
        {
            var c = new Canvas { Width = size, Height = size };
            double s = size / 24.0;
            var fur = Brush(Color.FromRgb(255, 182, 118));
            var ear = Brush(Color.FromRgb(255, 162, 92));
            var inner = Brush(Color.FromRgb(255, 198, 198));
            Action<UIElement, double, double> add = (el, x, y) => { Canvas.SetLeft(el, x); Canvas.SetTop(el, y); c.Children.Add(el); };

            c.Children.Add(new Polygon { Fill = ear, Points = new PointCollection { new Point(3 * s, 11 * s), new Point(5 * s, 2 * s), new Point(11 * s, 7 * s) } });
            c.Children.Add(new Polygon { Fill = ear, Points = new PointCollection { new Point(21 * s, 11 * s), new Point(19 * s, 2 * s), new Point(13 * s, 7 * s) } });
            c.Children.Add(new Polygon { Fill = inner, Points = new PointCollection { new Point(5 * s, 10 * s), new Point(6 * s, 4.5 * s), new Point(9.5 * s, 7.5 * s) } });
            c.Children.Add(new Polygon { Fill = inner, Points = new PointCollection { new Point(19 * s, 10 * s), new Point(18 * s, 4.5 * s), new Point(14.5 * s, 7.5 * s) } });

            add(new Ellipse { Width = 19 * s, Height = 16 * s, Fill = fur }, 2.5 * s, 5.5 * s);
            add(new Ellipse { Width = 2.6 * s, Height = 3.2 * s, Fill = Brush(ColText) }, 8 * s, 11.5 * s);
            add(new Ellipse { Width = 2.6 * s, Height = 3.2 * s, Fill = Brush(ColText) }, 13.5 * s, 11.5 * s);
            add(new Ellipse { Width = 3 * s, Height = 2.2 * s, Fill = Brush(Color.FromRgb(244, 114, 132)) }, 10.5 * s, 14.5 * s);
            return c;
        }

        private Canvas BuildLargeMascot()
        {
            var c = new Canvas { Width = 88, Height = 84, VerticalAlignment = VerticalAlignment.Center };
            var fur = new LinearGradientBrush(Color.FromRgb(255, 198, 140), Color.FromRgb(255, 165, 95), 90);
            var ear = Brush(Color.FromRgb(255, 160, 88));
            var inner = Brush(Color.FromRgb(255, 198, 200));
            var stripe = Brush(Color.FromRgb(230, 128, 62));
            Action<UIElement, double, double> add = (el, x, y) => { Canvas.SetLeft(el, x); Canvas.SetTop(el, y); c.Children.Add(el); };

            add(new Ellipse { Width = 62, Height = 10, Fill = Brush(Color.FromRgb(226, 232, 240)) }, 13, 71);
            c.Children.Add(new Polygon { Fill = ear, Points = new PointCollection { new Point(14, 38), new Point(18, 8), new Point(38, 22) } });
            c.Children.Add(new Polygon { Fill = ear, Points = new PointCollection { new Point(74, 38), new Point(70, 8), new Point(50, 22) } });
            c.Children.Add(new Polygon { Fill = inner, Points = new PointCollection { new Point(19, 34), new Point(21, 15), new Point(33, 23) } });
            c.Children.Add(new Polygon { Fill = inner, Points = new PointCollection { new Point(69, 34), new Point(67, 15), new Point(55, 23) } });

            add(new Ellipse { Width = 68, Height = 58, Fill = fur }, 10, 17);
            add(new Rectangle { Width = 3, Height = 9, RadiusX = 1.5, RadiusY = 1.5, Fill = stripe }, 42.5, 19);
            add(new Rectangle { Width = 2.5, Height = 7, RadiusX = 1.2, RadiusY = 1.2, Fill = stripe }, 35, 21);
            add(new Rectangle { Width = 2.5, Height = 7, RadiusX = 1.2, RadiusY = 1.2, Fill = stripe }, 50.5, 21);

            add(new Ellipse { Width = 8, Height = 9.5, Fill = Brush(ColText) }, 28, 38);
            add(new Ellipse { Width = 8, Height = 9.5, Fill = Brush(ColText) }, 52, 38);
            add(new Ellipse { Width = 2.8, Height = 2.8, Fill = Brushes.White }, 30, 39.5);
            add(new Ellipse { Width = 2.8, Height = 2.8, Fill = Brushes.White }, 54, 39.5);

            add(new Ellipse { Width = 9, Height = 5, Fill = Brush(Color.FromArgb(140, 244, 114, 150)) }, 20, 49);
            add(new Ellipse { Width = 9, Height = 5, Fill = Brush(Color.FromArgb(140, 244, 114, 150)) }, 59, 49);

            c.Children.Add(new Polygon { Fill = Brush(Color.FromRgb(244, 114, 132)), Points = new PointCollection { new Point(41, 49), new Point(47, 49), new Point(44, 53) } });
            c.Children.Add(new Line { X1 = 6, Y1 = 48, X2 = 22, Y2 = 50, Stroke = Brush(Color.FromRgb(140, 95, 70)), StrokeThickness = 1.5 });
            c.Children.Add(new Line { X1 = 6, Y1 = 54, X2 = 22, Y2 = 53, Stroke = Brush(Color.FromRgb(140, 95, 70)), StrokeThickness = 1.5 });
            c.Children.Add(new Line { X1 = 82, Y1 = 48, X2 = 66, Y2 = 50, Stroke = Brush(Color.FromRgb(140, 95, 70)), StrokeThickness = 1.5 });
            c.Children.Add(new Line { X1 = 82, Y1 = 54, X2 = 66, Y2 = 53, Stroke = Brush(Color.FromRgb(140, 95, 70)), StrokeThickness = 1.5 });
            return c;
        }

        // ------------------------------------------------------------------
        // Pages
        // ------------------------------------------------------------------
        private Grid BuildPageHome()
        {
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var topGrid = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var mascot = BuildLargeMascot();
            Grid.SetColumn(mascot, 0);
            topGrid.Children.Add(mascot);

            var bubble = new Border { Background = Brush(ColCard), CornerRadius = new CornerRadius(16), Padding = new Thickness(20, 16, 20, 16) };
            var bStack = new StackPanel();
            bStack.Children.Add(new TextBlock { Text = "Hai, aku Neko!", Foreground = Brush(ColText), FontSize = 22, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 6) });
            bStack.Children.Add(new TextBlock
            {
                Text = "Aku tinggal di tepi layar laptopmu. Tugasku bikin harimu lebih praktis: kontrol musik & lirik, pantau screen time, atur volume per aplikasi, sampai tampilkan notifikasi masuk.",
                Foreground = Brush(ColSub), FontSize = 12, TextWrapping = TextWrapping.Wrap, LineHeight = 18
            });
            bubble.Child = bStack;
            Grid.SetColumn(bubble, 2);
            topGrid.Children.Add(bubble);
            Grid.SetRow(topGrid, 0);
            g.Children.Add(topGrid);

            var cardsGrid = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            cardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var leftCard = new Border { Background = Brush(ColCard), CornerRadius = new CornerRadius(16), Padding = new Thickness(18, 16, 18, 16) };
            var lStack = new StackPanel();
            var lIcon = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(10), Background = Brush(ColText), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10), Child = Icons.MakeStrokeIcon(Icons.ScreenTime, Colors.White, 16, 1.8) };
            lStack.Children.Add(lIcon);
            lStack.Children.Add(new TextBlock { Text = "NekoBar", Foreground = Brush(ColText), FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) });
            _homeStatsTxt = new TextBlock { Text = "Aktif di tepi layar", Foreground = Brush(ColSub), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
            lStack.Children.Add(_homeStatsTxt);
            _homeIslandBtn = MakeBlackPill("Matikan", () => { _settings.island_visible = !_settings.island_visible; SaveAndApply(); }, 11.5, 28, 14);
            _homeIslandBtn.HorizontalAlignment = HorizontalAlignment.Left;
            lStack.Children.Add(_homeIslandBtn);
            leftCard.Child = lStack;
            Grid.SetColumn(leftCard, 0);
            cardsGrid.Children.Add(leftCard);

            var rightCard = new Border { Background = Brush(ColCard), CornerRadius = new CornerRadius(16), Padding = new Thickness(18, 16, 18, 16) };
            var rStack = new StackPanel();
            var rIcon = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(10), Background = Brush(ColTeal), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 10), Child = Icons.MakeFillIcon(Icons.Bolt, Colors.White, 16) };
            rStack.Children.Add(rIcon);
            rStack.Children.Add(new TextBlock { Text = "Auto-Start Windows", Foreground = Brush(ColText), FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) });
            _homeStartupDescTxt = new TextBlock { Text = "Jalankan NekoBar otomatis saat laptop dinyalakan.", Foreground = Brush(ColSub), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
            rStack.Children.Add(_homeStartupDescTxt);
            _homeStartupBtn = MakeBlackPill("Nyalain", () => { IslandSettings.SetStartupEnabled(!IslandSettings.IsStartupEnabled()); SyncUI(); }, 11.5, 28, 14);
            _homeStartupBtn.HorizontalAlignment = HorizontalAlignment.Left;
            rStack.Children.Add(_homeStartupBtn);
            rightCard.Child = rStack;
            Grid.SetColumn(rightCard, 2);
            cardsGrid.Children.Add(rightCard);

            Grid.SetRow(cardsGrid, 1);
            g.Children.Add(cardsGrid);

            var banner = new Border { Background = Brush(ColIndigoSoft), CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 12, 14, 12) };
            var bGrid = new Grid();
            bGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var bIco = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(10), Background = Brush(ColIndigo), Margin = new Thickness(0, 0, 12, 0), Child = Icons.MakeStrokeIcon(Icons.Settings, Colors.White, 16, 1.8) };
            var bTxt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            bTxt.Children.Add(new TextBlock { Text = "Atur Tata Letak & Ukuran Pil", Foreground = Brush(ColText), FontSize = 12.5, FontWeight = FontWeights.Bold });
            bTxt.Children.Add(new TextBlock { Text = "Ubah lokasi kiri/tengah/kanan, atas/bawah, ukuran, dan radius border.", Foreground = Brush(ColSub), FontSize = 11 });

            var bGo = MakeColoredPill("Atur", () => SwitchMenu("Layout"), ColIndigo, Colors.White, 11.5, 28, 16);
            Grid.SetColumn(bIco, 0); Grid.SetColumn(bTxt, 1); Grid.SetColumn(bGo, 2);
            bGrid.Children.Add(bIco); bGrid.Children.Add(bTxt); bGrid.Children.Add(bGo);
            banner.Child = bGrid;
            Grid.SetRow(banner, 2);
            g.Children.Add(banner);

            return g;
        }

        private Grid BuildPageIsland()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            var sp = new StackPanel();
            sp.Children.Add(MakeHeader("NekoBar", "Kontrol visibilitas dan perilaku pil mengambang"));

            var card = MakeCard();
            var cStack = (StackPanel)card.Child;
            cStack.Children.Add(BuildToggleRow("Tampilkan NekoBar", "Matikan untuk menyembunyikan pil NekoBar dari layar", () => { _settings.island_visible = !_settings.island_visible; SaveAndApply(); }, out _togVisible, out _knobVisible));
            cStack.Children.Add(MakeDivider());
            cStack.Children.Add(BuildToggleRow("Buka menu otomatis saat di-hover", "Menu terbuka saat kursor diarahkan dan menutup saat kursor keluar", () => { _settings.open_on_hover = !_settings.open_on_hover; SaveAndApply(); }, out _togHover, out _knobHover));
            sp.Children.Add(card);


            g.Children.Add(sp);
            return g;
        }

        private Grid BuildPageNotifications()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            var sp = new StackPanel();
            sp.Children.Add(MakeHeader("Notifications", "Pengaturan notifikasi masuk dengan logo aplikasi"));

            var card = MakeCard();
            var cStack = (StackPanel)card.Child;
            cStack.Children.Add(new TextBlock { Text = "Notifikasi Windows & Sistem", Foreground = Brush(ColText), FontSize = 13, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) });
            cStack.Children.Add(new TextBlock { Text = "NekoBar otomatis menampilkan notifikasi charger, baterai lemah, timer selesai, serta toast Windows lengkap dengan logo aplikasi di kiri.", Foreground = Brush(ColSub), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });

            var bPerm = MakeBlackPill("Buka Izin Notifikasi Windows", () => { try { System.Diagnostics.Process.Start("ms-settings:privacy-notifications"); } catch { } }, 11.5, 30, 14);
            bPerm.HorizontalAlignment = HorizontalAlignment.Left;
            cStack.Children.Add(bPerm);

            sp.Children.Add(card);


            g.Children.Add(sp);
            return g;
        }

        private Grid BuildPageLayout()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            var sp = new StackPanel();
            sp.Children.Add(MakeHeader("Layout & Size", "Atur posisi, ukuran pil, radius border, dan jarak dari tepi layar"));

            var card = MakeCard();
            var cStack = (StackPanel)card.Child;

            var locGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            locGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            locGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            locGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var xStack = new Grid();
            for (int i = 0; i < 3; i++) xStack.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            string[] xLabels = { "Kiri", "Tengah", "Kanan" }, xVals = { "left", "center", "right" };
            for (int i = 0; i < 3; i++)
            {
                string v = xVals[i];
                _posXBtns[i] = MakeColoredPill(xLabels[i], () => { _settings.position_x = v; SaveAndApply(); }, ColBg, ColSub, 11.5, 28, 8);
                _posXBtns[i].Margin = new Thickness(i == 0 ? 0 : 2, 0, i == 2 ? 0 : 2, 0);
                Grid.SetColumn(_posXBtns[i], i); xStack.Children.Add(_posXBtns[i]);
            }
            Grid.SetColumn(xStack, 0); locGrid.Children.Add(xStack);

            var yStack = new Grid();
            for (int i = 0; i < 2; i++) yStack.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            string[] yLabels = { "Atas", "Bawah" }, yVals = { "top", "bottom" };
            for (int i = 0; i < 2; i++)
            {
                string v = yVals[i];
                _posYBtns[i] = MakeColoredPill(yLabels[i], () => { _settings.position_y = v; SaveAndApply(); }, ColBg, ColSub, 11.5, 28, 8);
                _posYBtns[i].Margin = new Thickness(i == 0 ? 0 : 2, 0, i == 1 ? 0 : 2, 0);
                Grid.SetColumn(_posYBtns[i], i); yStack.Children.Add(_posYBtns[i]);
            }
            Grid.SetColumn(yStack, 2); locGrid.Children.Add(yStack);
            cStack.Children.Add(locGrid);

            cStack.Children.Add(BuildSlider("Lebar Pil", 160, 360, _settings.compact_width, "px", out _slWidth, out _lblWidth, v => { _settings.compact_width = (int)Math.Round(v); _island.ApplySettingsFromWindow(); }));
            cStack.Children.Add(BuildSlider("Tinggi Pil", 28, 56, _settings.compact_height, "px", out _slHeight, out _lblHeight, v => { _settings.compact_height = (int)Math.Round(v); _island.ApplySettingsFromWindow(); }));
            cStack.Children.Add(BuildSlider("Radius Border", 6, 36, _settings.border_radius, "px", out _slRadius, out _lblRadius, v => { _settings.border_radius = (int)Math.Round(v); _island.ApplySettingsFromWindow(); }));
            cStack.Children.Add(BuildSlider("Jarak Tepi Layar", 0, 80, _settings.edge_margin, "px", out _slMargin, out _lblMargin, v => { _settings.edge_margin = (int)Math.Round(v); _island.ApplySettingsFromWindow(); }));

            sp.Children.Add(card);
            var bReset = MakeBlackPill("Reset Default", () => { _settings.ResetLayout(); SaveAndApply(); }, 11.5, 30, 16);
            bReset.HorizontalAlignment = HorizontalAlignment.Left;
            bReset.Margin = new Thickness(0, 10, 0, 0);
            sp.Children.Add(bReset);

            g.Children.Add(sp);
            return g;
        }

        private Grid BuildPageTema()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            var sp = new StackPanel();
            sp.Children.Add(MakeHeader("Tema & Gaya", "Pilih gaya tampilan NekoBar: Glasses, Modern, Simpel, Terminal, Retro, atau Warm Neko"));

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            int rows = (Themes.All.Count + 1) / 2;
            for (int r = 0; r < rows; r++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _themeCards.Clear();
            for (int i = 0; i < Themes.All.Count; i++)
            {
                var t = Themes.All[i];
                string tKey = t.Key;
                var card = new Border
                {
                    Background = Brush(ColCard),
                    BorderBrush = Brush(ColBorder),
                    BorderThickness = new Thickness(1.5),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(12, 10, 12, 10),
                    Margin = new Thickness(0, 0, 0, 10),
                    Cursor = Cursors.Hand,
                    Tag = tKey
                };

                var cStack = new StackPanel();
                // Mini Live Pill Preview
                var previewPill = new Border
                {
                    Height = 28,
                    CornerRadius = new CornerRadius(14),
                    Background = new LinearGradientBrush(t.BgTop, t.BgBot, 0),
                    BorderBrush = Brush(t.Border),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(10, 0, 10, 0),
                    Margin = new Thickness(0, 0, 0, 8)
                };
                var pGrid = new Grid();
                var pLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                pLeft.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = Brush(t.Accent2), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
                pLeft.Children.Add(new TextBlock { Text = "12:30", Foreground = Brushes.White, FontFamily = new FontFamily(t.FontName), FontSize = 10.5, FontWeight = FontWeights.Bold });
                var pRight = new Border { Width = 14, Height = 6, CornerRadius = new CornerRadius(3), Background = Brush(t.Accent), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                pGrid.Children.Add(pLeft); pGrid.Children.Add(pRight);
                previewPill.Child = pGrid;

                cStack.Children.Add(previewPill);
                cStack.Children.Add(new TextBlock { Text = t.Name, Foreground = Brush(ColText), FontSize = 13, FontWeight = FontWeights.Bold });
                cStack.Children.Add(new TextBlock { Text = t.Description, Foreground = Brush(ColSub), FontSize = 10.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
                card.Child = cStack;

                card.MouseLeftButtonDown += (s, e) =>
                {
                    e.Handled = true;
                    _settings.theme = tKey;
                    SaveAndApply();
                };

                Grid.SetRow(card, i / 2);
                Grid.SetColumn(card, (i % 2) * 2);
                grid.Children.Add(card);
                _themeCards.Add(card);
            }

            sp.Children.Add(grid);
            g.Children.Add(sp);
            return g;
        }

        private Grid BuildPageScreenTime()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            var sp = new StackPanel();
            sp.Children.Add(MakeHeader("Screen Time", "Pemantauan waktu layar total dan aplikasi aktif harian"));

            var card = MakeCard();
            var cStack = (StackPanel)card.Child;
            cStack.Children.Add(new TextBlock { Text = "Pelacakan Otomatis Aktif", Foreground = Brush(ColText), FontSize = 13, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) });
            cStack.Children.Add(new TextBlock { Text = "Waktu layar harian dicatat otomatis ke screentime.json dan dapat dilihat langsung pada tab ScreenTime di pil NekoBar.", Foreground = Brush(ColSub), FontSize = 11.5, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(card);


            g.Children.Add(sp);
            return g;
        }

        private Grid BuildPageGeneral()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            var sp = new StackPanel();
            sp.Children.Add(MakeHeader("General", "Pengaturan startup Windows, layar penuh, dan tampilan jam"));

            var card = MakeCard();
            var cStack = (StackPanel)card.Child;
            cStack.Children.Add(BuildToggleRow("Jalankan otomatis saat Windows Start", "NekoBar aktif otomatis di latar belakang saat laptop menyala", () => { IslandSettings.SetStartupEnabled(!IslandSettings.IsStartupEnabled()); SyncUI(); }, out _togStartup, out _knobStartup));
            cStack.Children.Add(MakeDivider());
            cStack.Children.Add(BuildToggleRow("Tutup otomatis jika diam 10 detik", "Menutup kartu menu jika tidak ada interaksi selama 10 detik", () => { _settings.auto_collapse_idle = !_settings.auto_collapse_idle; SaveAndApply(); }, out _togIdle, out _knobIdle));
            cStack.Children.Add(MakeDivider());
            cStack.Children.Add(BuildToggleRow("Auto-hide saat Fullscreen", "Sembunyi otomatis saat menonton video atau game layar penuh", () => { _settings.auto_hide_fullscreen = !_settings.auto_hide_fullscreen; SaveAndApply(); }, out _togFs, out _knobFs));
            cStack.Children.Add(MakeDivider());
            cStack.Children.Add(BuildToggleRow("Always on Top (Selalu di atas)", "Pertahankan NekoBar di atas jendela aplikasi lain", () => { _settings.always_on_top = !_settings.always_on_top; SaveAndApply(); }, out _togTop, out _knobTop));
            cStack.Children.Add(MakeDivider());
            cStack.Children.Add(BuildToggleRow("Tampilkan Detik pada Jam", "Format jam HH:mm:ss pada tampilan ringkas", () => { _settings.show_seconds = !_settings.show_seconds; SaveAndApply(); }, out _togSec, out _knobSec));

            sp.Children.Add(card);


            g.Children.Add(sp);
            return g;
        }

        private Grid BuildPageWhatsNew()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            var sp = new StackPanel();
            sp.Children.Add(MakeHeader("What's New", "Pembaruan terbaru pada NekoBar v2.0"));

            var card = MakeCard();
            var cStack = (StackPanel)card.Child;

            Action<string, string> addItem = (title, desc) =>
            {
                var item = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
                item.Children.Add(new TextBlock { Text = "• " + title, Foreground = Brush(ColText), FontSize = 12.5, FontWeight = FontWeights.Bold });
                item.Children.Add(new TextBlock { Text = desc, Foreground = Brush(ColSub), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 2, 0, 0) });
                cStack.Children.Add(item);
            };

            addItem("Deteksi Musik, Beat Equalizer & Lirik", "Otomatis mendeteksi Spotify, YouTube, dan VLC lengkap dengan animasi equalizer sesuai beat serta lirik tersinkronisasi.");
            addItem("Audio Mixer Per-Aplikasi", "Atur volume utama (Master) maupun volume masing-masing aplikasi yang sedang berjalan.");
            addItem("Screen Time & Notifikasi Logo Aplikasi", "Pantau durasi penggunaan tiap aplikasi dan lihat daftar notifikasi lengkap dengan logo aplikasinya.");
            addItem("Animasi Navbar & Buka/Tutup Halus", "Indikator navbar bergeser mulus, dan klik ikon NekoBar di taskbar menganimasikan jendela.");

            sp.Children.Add(card);


            g.Children.Add(sp);
            return g;
        }

        private Grid BuildPageDonate()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            var sp = new StackPanel();
            sp.Children.Add(MakeHeader("Donasi & Dukungan", "Bantu dukung pengembangan NekoBar agar terus lebih baik"));

            var card = MakeCard();
            var cStack = (StackPanel)card.Child;

            var topRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            var heartBadge = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(12), Background = Brush(Color.FromRgb(254, 226, 226)), Margin = new Thickness(0, 0, 12, 0), Child = Icons.MakeStrokeIcon(Icons.Heart, ColRed, 20, 2.0) };
            var txtWrap = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            txtWrap.Children.Add(new TextBlock { Text = "Traktir Kopi via SociaBuzz", Foreground = Brush(ColText), FontSize = 15, FontWeight = FontWeights.Bold });
            txtWrap.Children.Add(new TextBlock { Text = "https://sociabuzz.com/icangbillabong/tribe", Foreground = Brush(ColIndigo), FontSize = 11.5, FontWeight = FontWeights.SemiBold });
            topRow.Children.Add(heartBadge); topRow.Children.Add(txtWrap);
            cStack.Children.Add(topRow);

            cStack.Children.Add(new TextBlock
            {
                Text = "Terima kasih sudah menggunakan NekoBar! Dukunganmu sangat berarti untuk pengembangan fitur-fitur baru ke depannya.",
                Foreground = Brush(ColSub), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14)
            });

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal };
            var bDonate = MakeColoredPill("Donasi di SociaBuzz →", () =>
            {
                try { System.Diagnostics.Process.Start("https://sociabuzz.com/icangbillabong/tribe"); } catch { }
            }, ColIndigo, Colors.White, 12, 34, 18);
            bDonate.Margin = new Thickness(0, 0, 10, 0);

            Border bCopy = null;
            bCopy = MakeBlackPill("Salin Link", () =>
            {
                try
                {
                    Clipboard.SetText("https://sociabuzz.com/icangbillabong/tribe");
                    ((TextBlock)bCopy.Child).Text = "Tersalin ✓";
                }
                catch { }
            }, 12, 34, 16);

            btnRow.Children.Add(bDonate);
            btnRow.Children.Add(bCopy);
            cStack.Children.Add(btnRow);

            sp.Children.Add(card);

            // Card Pengaduan Bug & Saran
            var bugCard = MakeCard();
            bugCard.Margin = new Thickness(0, 12, 0, 0);
            var bStack = (StackPanel)bugCard.Child;
            bStack.Children.Add(new TextBlock { Text = "Pengaduan Bug & Saran", Foreground = Brush(ColText), FontSize = 14.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) });
            bStack.Children.Add(new TextBlock
            {
                Text = "Menemukan error, tampilan terpotong, atau punya ide fitur baru? Kirim laporanmu melalui Google Form.",
                Foreground = Brush(ColSub), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12)
            });
            var bReport = MakeBlackPill("Lapor Bug / Pengaduan →", () =>
            {
                try { System.Diagnostics.Process.Start(FeedbackFormUrl); } catch { }
            }, 12, 34, 18);
            bReport.HorizontalAlignment = HorizontalAlignment.Left;
            bStack.Children.Add(bReport);
            sp.Children.Add(bugCard);

            g.Children.Add(sp);
            return g;
        }

        // ------------------------------------------------------------------
        // Helpers & Animations
        // ------------------------------------------------------------------
        private StackPanel MakeHeader(string title, string sub)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            sp.Children.Add(new TextBlock { Text = title, Foreground = Brush(ColText), FontSize = 20, FontWeight = FontWeights.Bold });
            sp.Children.Add(new TextBlock { Text = sub, Foreground = Brush(ColSub), FontSize = 11.5, Margin = new Thickness(0, 2, 0, 0) });
            return sp;
        }

        private Border MakeCard()
        {
            return new Border { Background = Brush(ColCard), CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 14, 16, 14), Child = new StackPanel() };
        }

        private Border MakeDivider()
        {
            return new Border { Height = 1, Background = Brush(ColBorder), Margin = new Thickness(0, 10, 0, 10) };
        }

        private Border MakeBlackPill(string text, Action onClick, double fontSize, int height, int padH)
        {
            return MakeColoredPill(text, onClick, ColText, Colors.White, fontSize, height, padH);
        }

        private Border MakeColoredPill(string text, Action onClick, Color bg, Color fg, double fontSize, int height, int padH)
        {
            var tb = new TextBlock { Text = text, Foreground = Brush(fg), FontSize = fontSize, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var b = new Border { Background = Brush(bg), CornerRadius = new CornerRadius(8), Height = height, Padding = new Thickness(padH, 0, padH, 0), Cursor = Cursors.Hand, Child = tb };
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; onClick(); };
            return b;
        }

        private Grid BuildToggleRow(string title, string desc, Action onToggle, out Border track, out Ellipse knob)
        {
            var g = new Grid { Cursor = Cursors.Hand };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var txtStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            txtStack.Children.Add(new TextBlock { Text = title, Foreground = Brush(ColText), FontSize = 12.5, FontWeight = FontWeights.SemiBold });
            txtStack.Children.Add(new TextBlock { Text = desc, Foreground = Brush(ColSub), FontSize = 10.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 0) });

            track = new Border { Width = 40, Height = 22, CornerRadius = new CornerRadius(11), Background = Brush(ColTrackOff), VerticalAlignment = VerticalAlignment.Center };
            knob = new Ellipse { Width = 16, Height = 16, Fill = Brushes.White, Margin = new Thickness(3, 0, 3, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            track.Child = knob;

            Grid.SetColumn(txtStack, 0); Grid.SetColumn(track, 1);
            g.Children.Add(txtStack); g.Children.Add(track);
            g.MouseLeftButtonDown += (s, e) => { e.Handled = true; onToggle(); };
            return g;
        }

        private StackPanel BuildSlider(string title, double min, double max, double val, string unit, out Slider sl, out TextBlock lbl, Action<double> onChanged)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            var top = new Grid();
            top.Children.Add(new TextBlock { Text = title, Foreground = Brush(ColText), FontSize = 11.5, FontWeight = FontWeights.SemiBold });
            var valTxt = new TextBlock { Text = ((int)val) + unit, Foreground = Brush(ColIndigo), FontSize = 11.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Right };
            lbl = valTxt;
            top.Children.Add(valTxt);

            var slider = new Slider { Minimum = min, Maximum = max, Value = val, IsSnapToTickEnabled = true, TickFrequency = 1, Margin = new Thickness(0, 2, 0, 0), Cursor = Cursors.Hand };
            slider.ValueChanged += (s, e) => { if (_suppressEvents) return; valTxt.Text = ((int)Math.Round(e.NewValue)) + unit; onChanged(e.NewValue); };
            slider.PreviewMouseLeftButtonUp += (s, e) => _settings.Save();
            sl = slider;
            sp.Children.Add(top); sp.Children.Add(slider);
            return sp;
        }

        private void SwitchMenu(string key)
        {
            _activeMenu = key;
            _pageHome.Visibility = key == "Home" ? Visibility.Visible : Visibility.Collapsed;
            _pageIsland.Visibility = key == "DynamicIsland" ? Visibility.Visible : Visibility.Collapsed;
            _pageNotif.Visibility = key == "Notifications" ? Visibility.Visible : Visibility.Collapsed;
            _pageLayout.Visibility = key == "Layout" ? Visibility.Visible : Visibility.Collapsed;
            _pageTema.Visibility = key == "Tema" ? Visibility.Visible : Visibility.Collapsed;
            _pageScreenTime.Visibility = key == "ScreenTime" ? Visibility.Visible : Visibility.Collapsed;
            _pageGeneral.Visibility = key == "General" ? Visibility.Visible : Visibility.Collapsed;
            _pageWhatsNew.Visibility = key == "WhatsNew" ? Visibility.Visible : Visibility.Collapsed;
            _pageDonate.Visibility = key == "Donate" ? Visibility.Visible : Visibility.Collapsed;

            UpdateNavIndicatorTarget();

            if (_contentHost != null)
            {
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                _contentHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0.35, 1.0, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            }
        }

        private void UpdateNavIndicatorTarget()
        {
            int idx = Array.IndexOf(_navKeys, _activeMenu);
            if (idx < 0 || _navBtns[idx] == null || _navWrapGrid == null) return;
            try
            {
                if (_navBtns[idx].ActualHeight > 0)
                {
                    Point p = _navBtns[idx].TranslatePoint(new Point(0, 0), _navWrapGrid);
                    _tgtNavX = p.X;
                    _tgtNavY = p.Y;
                    _tgtNavW = _navBtns[idx].ActualWidth;
                    _tgtNavH = _navBtns[idx].ActualHeight;
                }
            }
            catch { }

            if (_activeMenu == "Donate")
            {
                _navIndicator.Background = Brush(Color.FromRgb(254, 242, 242));
                _navIndicator.BorderBrush = Brush(Color.FromRgb(254, 202, 202));
            }
            else
            {
                _navIndicator.Background = Brush(ColBg);
                _navIndicator.BorderBrush = Brush(ColBorder);
            }
        }

        private void ApplyNavIndicatorGeometry()
        {
            Canvas.SetLeft(_navIndicator, _curNavX);
            Canvas.SetTop(_navIndicator, _curNavY);
            _navIndicator.Width = Math.Max(20, _curNavW);
            _navIndicator.Height = Math.Max(20, _curNavH);
        }

        private void OnRendering(object sender, EventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            double dt = Math.Min(0.05, Math.Max(0.001, (now - _lastRender).TotalSeconds));
            _lastRender = now;

            _curNavX = SmoothDamp(_curNavX, _tgtNavX, ref _velNavX, 0.11, dt);
            _curNavY = SmoothDamp(_curNavY, _tgtNavY, ref _velNavY, 0.11, dt);
            _curNavW = SmoothDamp(_curNavW, _tgtNavW, ref _velNavW, 0.11, dt);
            _curNavH = SmoothDamp(_curNavH, _tgtNavH, ref _velNavH, 0.11, dt);
            ApplyNavIndicatorGeometry();
        }

        private static double SmoothDamp(double current, double target, ref double velocity, double smoothTime, double dt)
        {
            smoothTime = Math.Max(0.0001, smoothTime);
            double omega = 2.0 / smoothTime;
            double x = omega * dt;
            double exp = 1.0 / (1.0 + x + 0.48 * x * x + 0.235 * x * x * x);
            double change = current - target;
            double temp = (velocity + omega * change) * dt;
            velocity = (velocity - omega * temp) * exp;
            double output = target + (change + temp) * exp;
            if (Math.Abs(target - output) < 0.15 && Math.Abs(velocity) < 1.0)
            {
                output = target;
                velocity = 0;
            }
            return output;
        }

        private void SaveAndApply()
        {
            _settings.Save();
            _island.ApplySettingsFromWindow();
            SyncUI();
        }

        public void SyncUI()
        {
            bool vis = _settings.island_visible;
            bool startup = IslandSettings.IsStartupEnabled();

            _sideIslandStatusTxt.Text = vis ? "on" : "off";
            _sideIslandStatusTxt.Foreground = Brush(vis ? ColTeal : ColMuted);
            _sideStartupStatusTxt.Text = "on";
            _sideStartupStatusTxt.Foreground = Brush(ColTeal);

            _homeStatsTxt.Text = vis
                ? "NekoBar sedang aktif. Arahkan kursor ke tepi layar untuk membuka menu."
                : "NekoBar sedang disembunyikan.";
            ((TextBlock)_homeIslandBtn.Child).Text = vis ? "Matikan" : "Nyalain";

            _homeStartupDescTxt.Text = startup
                ? "Aktif otomatis setiap kali Windows dinyalakan."
                : "Jalankan otomatis saat Windows dinyalakan. Masih mati.";
            ((TextBlock)_homeStartupBtn.Child).Text = startup ? "Matikan" : "Nyalain";

            SyncToggle(_togVisible, _knobVisible, vis);
            SyncToggle(_togStartup, _knobStartup, startup);
            SyncToggle(_togHover, _knobHover, _settings.open_on_hover);
            SyncToggle(_togIdle, _knobIdle, _settings.auto_collapse_idle);
            SyncToggle(_togFs, _knobFs, _settings.auto_hide_fullscreen);
            SyncToggle(_togTop, _knobTop, _settings.always_on_top);
            SyncToggle(_togSec, _knobSec, _settings.show_seconds);

            string[] xVals = { "left", "center", "right" };
            for (int i = 0; i < 3; i++)
            {
                bool act = _settings.position_x == xVals[i];
                _posXBtns[i].Background = Brush(act ? ColText : ColBg);
                ((TextBlock)_posXBtns[i].Child).Foreground = Brush(act ? Colors.White : ColSub);
            }
            string[] yVals = { "top", "bottom" };
            for (int i = 0; i < 2; i++)
            {
                bool act = _settings.position_y == yVals[i];
                _posYBtns[i].Background = Brush(act ? ColText : ColBg);
                ((TextBlock)_posYBtns[i].Child).Foreground = Brush(act ? Colors.White : ColSub);
            }

            _suppressEvents = true;
            _slWidth.Value = _settings.compact_width; _lblWidth.Text = _settings.compact_width + "px";
            _slHeight.Value = _settings.compact_height; _lblHeight.Text = _settings.compact_height + "px";
            _slRadius.Value = _settings.border_radius; _lblRadius.Text = _settings.border_radius + "px";
            _slMargin.Value = _settings.edge_margin; _lblMargin.Text = _settings.edge_margin + "px";
            _suppressEvents = false;

            foreach (var card in _themeCards)
            {
                bool act = string.Equals(card.Tag as string, _settings.theme, StringComparison.OrdinalIgnoreCase);
                card.BorderBrush = Brush(act ? ColIndigo : ColBorder);
                card.Background = Brush(act ? ColIndigoSoft : ColCard);
            }
        }

        private void SyncToggle(Border track, Ellipse knob, bool on)
        {
            track.Background = Brush(on ? ColGreen : ColTrackOff);
            knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        }
    }
}
