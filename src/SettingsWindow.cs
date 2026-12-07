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
        private readonly ReminderService _reminders;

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
        private readonly Border[] _navBtns = new Border[11];
        private readonly string[] _navKeys = { "Home", "DynamicIsland", "Notifications", "Reminders", "Layout", "Tema", "ScreenTime", "General", "WhatsNew", "Feedback", "Donate" };
        private TextBlock _sideIslandStatusTxt, _sideStartupStatusTxt;

        private Grid _pageHome, _pageIsland, _pageNotif, _pageReminders, _pageLayout, _pageTema, _pageScreenTime, _pageGeneral, _pageWhatsNew, _pageFeedback, _pageDonate;
        private StackPanel _remindersListStack;
        private readonly System.Collections.Generic.List<Border> _themeCards = new System.Collections.Generic.List<Border>();

        private TextBlock _homeStatsTxt, _homeStartupDescTxt;
        private Border _homeIslandBtn, _homeStartupBtn;

        private Border _togVisible, _togStartup, _togHover, _togIdle, _togFs, _togTop, _togSec;
        private Ellipse _knobVisible, _knobStartup, _knobHover, _knobIdle, _knobFs, _knobTop, _knobSec;

        private readonly Border[] _posXBtns = new Border[3];
        private readonly Border[] _posYBtns = new Border[2];
        private readonly Border[] _modeBtns = new Border[2];
        private Slider _slWidth, _slHeight, _slRadius, _slMargin;
        private TextBlock _lblWidth, _lblHeight, _lblRadius, _lblMargin;
        private bool _suppressEvents = false;

        public SettingsWindow(IslandSettings settings, DynamicIslandWindow island, ReminderService reminders = null)
        {
            _settings = settings;
            _island = island;
            _reminders = reminders ?? new ReminderService();

            Title = "NekoBar";
            Width = 820;
            Height = 580;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.SingleBorderWindow;
            Background = Brush(ColBg);
            ResizeMode = ResizeMode.CanMinimize;
            ApplyModernControlStyles();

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
            subStack.Children.Add(MakeNavItem(3, "Reminders", null, "Pengingat", true));
            subStack.Children.Add(MakeNavItem(4, "Layout", null, "Layout & Size", true));
            subStack.Children.Add(MakeNavItem(5, "Tema", null, "Tema & Gaya", true));
            subWrap.Child = subStack;
            navStack.Children.Add(subWrap);

            navStack.Children.Add(MakeNavItem(6, "ScreenTime", Icons.Timer, "Screen Time", out _sideStartupStatusTxt, false));
            navStack.Children.Add(MakeNavItem(7, "General", Icons.Settings, "General", false));
            navStack.Children.Add(MakeNavItem(8, "WhatsNew", Icons.Sparkles, "What's New", false));
            navStack.Children.Add(MakeNavItem(9, "Feedback", Icons.Clip, "Aduan & Bug", false));
            navStack.Children.Add(MakeNavItem(10, "Donate", Icons.Heart, "Donasi", false));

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
            var verCurrentTxt = new TextBlock { Text = "Versi " + UpdateService.CurrentVersion, Foreground = Brush(ColSub), FontSize = 11, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            var verArrowTxt = new TextBlock { Text = " → ", Foreground = Brush(ColIndigo), FontSize = 11.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
            var verLatest = new TextBlock { Text = " • Sudah terbaru ✓", Foreground = Brush(ColGreen), FontSize = 10.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            verRow.Children.Add(verCurrentTxt);
            verRow.Children.Add(verArrowTxt);
            verRow.Children.Add(verLatest);
            botStack.Children.Add(verRow);

            var botBtns = new StackPanel { Orientation = Orientation.Horizontal };
            Border bCheck = null;
            string pendingDownloadUrl = "";
            string pendingAssetName = "";
            bool updateAvailable = false;
            bool isUpgrading = false;

            Action runUpdateCheck = () =>
            {
                if (isUpgrading) return;
                ((TextBlock)bCheck.Child).Text = "Mengecek...";
                UpdateService.CheckAsync(info =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (info.HasUpdate)
                        {
                            updateAvailable = true;
                            pendingDownloadUrl = info.DownloadUrl;
                            pendingAssetName = info.AssetName;
                            botTitle.Text = "Tersedia Versi Baru";
                            verArrowTxt.Visibility = Visibility.Visible;
                            verLatest.Text = "Terbaru " + info.LatestVersion;
                            verLatest.Foreground = Brush(ColIndigo);
                            bCheck.Background = Brush(ColIndigo);
                            ((TextBlock)bCheck.Child).Text = "Upgrade sekarang";
                        }
                        else
                        {
                            updateAvailable = false;
                            botTitle.Text = "Versi Terbaru";
                            verArrowTxt.Visibility = Visibility.Collapsed;
                            verLatest.Text = " • Terbaru ✓";
                            verLatest.Foreground = Brush(ColGreen);
                            bCheck.Background = Brush(ColText);
                            ((TextBlock)bCheck.Child).Text = "Cek Update";
                        }
                    }));
                });
            };

            bCheck = MakeBlackPill("Cek Update", () =>
            {
                if (isUpgrading) return;
                if (updateAvailable && !string.IsNullOrEmpty(pendingDownloadUrl))
                {
                    isUpgrading = true;
                    ((TextBlock)bCheck.Child).Text = "Mengunduh 0%...";
                    UpdateService.DownloadAndUpgradeInApp(
                        pendingDownloadUrl,
                        pendingAssetName,
                        pct => Dispatcher.BeginInvoke(new Action(() =>
                        {
                            ((TextBlock)bCheck.Child).Text = pct < 100 ? ("Mengunduh " + pct + "%") : "Memasang...";
                        })),
                        err => Dispatcher.BeginInvoke(new Action(() =>
                        {
                            isUpgrading = false;
                            ((TextBlock)bCheck.Child).Text = "Coba lagi";
                        }))
                    );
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
            _pageReminders = BuildPageReminders();
            _pageLayout = BuildPageLayout();
            _pageTema = BuildPageTema();
            _pageScreenTime = BuildPageScreenTime();
            _pageGeneral = BuildPageGeneral();
            _pageWhatsNew = BuildPageWhatsNew();
            _pageFeedback = BuildPageFeedback();
            _pageDonate = BuildPageDonate();

            _contentHost.Children.Add(_pageHome);
            _contentHost.Children.Add(_pageIsland);
            _contentHost.Children.Add(_pageNotif);
            _contentHost.Children.Add(_pageReminders);
            _contentHost.Children.Add(_pageLayout);
            _contentHost.Children.Add(_pageTema);
            _contentHost.Children.Add(_pageScreenTime);
            _contentHost.Children.Add(_pageGeneral);
            _contentHost.Children.Add(_pageWhatsNew);
            _contentHost.Children.Add(_pageFeedback);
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

        private Grid BuildPageReminders()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var sp = new StackPanel { Margin = new Thickness(0, 0, 8, 24) };

            sp.Children.Add(MakeHeader("Pengingat", "Atur pengingat rutin atau waktu tertentu dengan suara notifikasi."));

            var formCard = MakeCard();
            var formStack = (StackPanel)formCard.Child;
            formStack.Children.Add(new TextBlock
            {
                Text = "Tambah Pengingat Baru",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brush(ColText),
                Margin = new Thickness(0, 0, 0, 12)
            });

            formStack.Children.Add(new TextBlock { Text = "Judul Pengingat", FontSize = 11.5, Foreground = Brush(ColSub), Margin = new Thickness(0, 0, 0, 4) });
            var tbTitle = new TextBox
            {
                Text = "Minum Air",
                FontSize = 12.5,
                Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 12),
                BorderBrush = Brush(ColBorder),
                BorderThickness = new Thickness(1)
            };
            formStack.Children.Add(tbTitle);

            var modeGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var pMode = new StackPanel();
            pMode.Children.Add(new TextBlock { Text = "Jenis Jadwal", FontSize = 11.5, Foreground = Brush(ColSub), Margin = new Thickness(0, 0, 0, 4) });
            var cbMode = new ComboBox { FontSize = 12.5, Padding = new Thickness(8, 5, 8, 5) };
            cbMode.Items.Add("Rutin / Interval");
            cbMode.Items.Add("Waktu Tertentu (Harian)");
            cbMode.SelectedIndex = 0;
            pMode.Children.Add(cbMode);
            Grid.SetColumn(pMode, 0);
            modeGrid.Children.Add(pMode);

            var pInterval = new StackPanel();
            pInterval.Children.Add(new TextBlock { Text = "Setiap", FontSize = 11.5, Foreground = Brush(ColSub), Margin = new Thickness(0, 0, 0, 4) });
            var intRow = new StackPanel { Orientation = Orientation.Horizontal };
            var tbIntervalVal = new TextBox
            {
                Text = "30",
                Width = 64,
                FontSize = 12.5,
                Padding = new Thickness(8, 5, 8, 5),
                BorderBrush = Brush(ColBorder),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 8, 0)
            };
            var cbIntervalUnit = new ComboBox { Width = 96, FontSize = 12.5, Padding = new Thickness(8, 5, 8, 5) };
            cbIntervalUnit.Items.Add("Menit");
            cbIntervalUnit.Items.Add("Detik");
            cbIntervalUnit.SelectedIndex = 0;
            intRow.Children.Add(tbIntervalVal);
            intRow.Children.Add(cbIntervalUnit);
            pInterval.Children.Add(intRow);
            Grid.SetColumn(pInterval, 2);
            modeGrid.Children.Add(pInterval);

            var pTime = new StackPanel { Visibility = Visibility.Collapsed };
            pTime.Children.Add(new TextBlock { Text = "Jam (HH:mm)", FontSize = 11.5, Foreground = Brush(ColSub), Margin = new Thickness(0, 0, 0, 4) });
            var tbTime = new TextBox
            {
                Text = DateTime.Now.AddMinutes(5).ToString("HH:mm"),
                FontSize = 12.5,
                Padding = new Thickness(8, 5, 8, 5),
                BorderBrush = Brush(ColBorder),
                BorderThickness = new Thickness(1)
            };
            pTime.Children.Add(tbTime);
            Grid.SetColumn(pTime, 2);
            modeGrid.Children.Add(pTime);

            cbMode.SelectionChanged += delegate
            {
                bool isInterval = cbMode.SelectedIndex == 0;
                pInterval.Visibility = isInterval ? Visibility.Visible : Visibility.Collapsed;
                pTime.Visibility = isInterval ? Visibility.Collapsed : Visibility.Visible;
            };

            formStack.Children.Add(modeGrid);

            formStack.Children.Add(new TextBlock { Text = "Suara Notifikasi", FontSize = 11.5, Foreground = Brush(ColSub), Margin = new Thickness(0, 0, 0, 4) });
            var soundRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            var cbSound = new ComboBox { Width = 170, FontSize = 12.5, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 8, 0) };
            cbSound.Items.Add("Chime");
            cbSound.Items.Add("Alert");
            cbSound.Items.Add("Ping");
            cbSound.Items.Add("Silent");
            cbSound.Items.Add("Custom");
            cbSound.SelectedIndex = 0;

            string selectedCustomSound = "";
            var lblCustomFile = new TextBlock
            {
                Text = "Belum ada file audio dipilih",
                FontSize = 11.5,
                Foreground = Brush(ColSub),
                Margin = new Thickness(0, 0, 0, 12),
                Visibility = Visibility.Collapsed,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            var btnUpload = MakeColoredPill("Pilih Audio...", delegate
            {
                var dlg = new Microsoft.Win32.OpenFileDialog();
                dlg.Filter = "Audio Files (*.wav;*.mp3;*.wma)|*.wav;*.mp3;*.wma|All Files (*.*)|*.*";
                dlg.Title = "Pilih Suara Notifikasi";
                if (dlg.ShowDialog() == true)
                {
                    selectedCustomSound = dlg.FileName;
                    cbSound.SelectedIndex = 4;
                    lblCustomFile.Text = "File: " + System.IO.Path.GetFileName(selectedCustomSound);
                    lblCustomFile.Visibility = Visibility.Visible;
                }
            }, ColTrackOff, ColText, 12, 32, 12);
            btnUpload.Margin = new Thickness(0, 0, 8, 0);

            var btnTest = MakeColoredPill("Tes Suara", delegate
            {
                string st = cbSound.SelectedItem != null ? cbSound.SelectedItem.ToString() : "Chime";
                ReminderService.PlaySound(st, selectedCustomSound);
            }, ColTrackOff, ColText, 12, 32, 12);

            cbSound.SelectionChanged += delegate
            {
                bool isCustom = cbSound.SelectedIndex == 4;
                lblCustomFile.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
            };

            soundRow.Children.Add(cbSound);
            soundRow.Children.Add(btnUpload);
            soundRow.Children.Add(btnTest);
            formStack.Children.Add(soundRow);
            formStack.Children.Add(lblCustomFile);

            var lblError = new TextBlock
            {
                FontSize = 11.5,
                Foreground = Brush(ColRed),
                Margin = new Thickness(0, 0, 0, 10),
                Visibility = Visibility.Collapsed
            };
            formStack.Children.Add(lblError);

            var btnAdd = MakeBlackPill("+ Tambah Pengingat", delegate
            {
                lblError.Visibility = Visibility.Collapsed;
                string title = (tbTitle.Text ?? "").Trim();
                if (string.IsNullOrEmpty(title)) title = "Pengingat";

                bool isInterval = cbMode.SelectedIndex == 0;
                int val = 30;
                if (isInterval)
                {
                    if (!int.TryParse((tbIntervalVal.Text ?? "").Trim(), out val) || val <= 0)
                    {
                        lblError.Text = "Masukkan angka interval lebih dari 0.";
                        lblError.Visibility = Visibility.Visible;
                        return;
                    }
                }

                string targetTime = (tbTime.Text ?? "").Trim();
                if (!isInterval)
                {
                    TimeSpan parsed;
                    if (!TimeSpan.TryParseExact(targetTime, "hh\\:mm", System.Globalization.CultureInfo.InvariantCulture, out parsed))
                    {
                        lblError.Text = "Format jam harus HH:mm (contoh: 09:30 atau 14:15).";
                        lblError.Visibility = Visibility.Visible;
                        return;
                    }
                    targetTime = string.Format("{0:D2}:{1:D2}", parsed.Hours, parsed.Minutes);
                }

                string soundType = cbSound.SelectedItem != null ? cbSound.SelectedItem.ToString() : "Chime";
                if (soundType == "Custom" && string.IsNullOrEmpty(selectedCustomSound))
                {
                    lblError.Text = "Pilih file audio terlebih dahulu untuk mode Custom.";
                    lblError.Visibility = Visibility.Visible;
                    return;
                }

                if (_reminders != null)
                {
                    var item = new ReminderItem
                    {
                        Title = title,
                        Enabled = true,
                        Mode = isInterval ? "Interval" : "Time",
                        IntervalValue = val,
                        IntervalUnit = cbIntervalUnit.SelectedIndex == 1 ? "Seconds" : "Minutes",
                        TargetTime = targetTime,
                        SoundType = soundType,
                        CustomSoundPath = selectedCustomSound
                    };
                    _reminders.Add(item);
                    RefreshRemindersList();
                }
            }, 12.5, 36, 18);
            btnAdd.HorizontalAlignment = HorizontalAlignment.Left;
            formStack.Children.Add(btnAdd);

            sp.Children.Add(formCard);

            var listCard = MakeCard();
            var listCardStack = (StackPanel)listCard.Child;
            listCardStack.Children.Add(new TextBlock
            {
                Text = "Daftar Pengingat",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brush(ColText),
                Margin = new Thickness(0, 0, 0, 12)
            });

            _remindersListStack = new StackPanel();
            listCardStack.Children.Add(_remindersListStack);
            sp.Children.Add(listCard);

            RefreshRemindersList();

            sv.Content = sp;
            g.Children.Add(sv);
            return g;
        }

        private void RefreshRemindersList()
        {
            if (_remindersListStack == null) return;
            _remindersListStack.Children.Clear();

            if (_reminders == null) return;
            var items = _reminders.GetAll();
            if (items.Count == 0)
            {
                _remindersListStack.Children.Add(new TextBlock
                {
                    Text = "Belum ada pengingat. Tambahkan pengingat baru di atas.",
                    FontSize = 12,
                    Foreground = Brush(ColSub)
                });
                return;
            }

            foreach (var rem in items)
            {
                ReminderItem current = rem;
                var row = new Border
                {
                    Background = Brush(ColBg),
                    BorderBrush = Brush(ColBorder),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(12, 10, 12, 10),
                    Margin = new Thickness(0, 0, 0, 8)
                };

                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(new TextBlock
                {
                    Text = current.Title,
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brush(current.Enabled ? ColText : ColSub)
                });
                info.Children.Add(new TextBlock
                {
                    Text = current.GetScheduleSummary() + "  •  Suara: " + current.GetSoundSummary(),
                    FontSize = 11.5,
                    Foreground = Brush(ColSub),
                    Margin = new Thickness(0, 2, 0, 0)
                });
                Grid.SetColumn(info, 0);
                grid.Children.Add(info);

                var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var btnToggle = MakeColoredPill(
                    current.Enabled ? "Aktif" : "Nonaktif",
                    delegate
                    {
                        _reminders.Toggle(current.Id);
                        RefreshRemindersList();
                    },
                    current.Enabled ? Color.FromRgb(220, 252, 231) : ColTrackOff,
                    current.Enabled ? Color.FromRgb(22, 101, 52) : ColSub,
                    11.5, 28, 12);
                btnToggle.Margin = new Thickness(0, 0, 6, 0);

                var btnDel = MakeColoredPill(
                    "Hapus",
                    delegate
                    {
                        _reminders.Remove(current.Id);
                        RefreshRemindersList();
                    },
                    Color.FromRgb(254, 226, 226),
                    ColRed,
                    11.5, 28, 12);

                actions.Children.Add(btnToggle);
                actions.Children.Add(btnDel);
                Grid.SetColumn(actions, 1);
                grid.Children.Add(actions);

                row.Child = grid;
                _remindersListStack.Children.Add(row);
            }
        }

        private Grid BuildPageLayout()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            var sp = new StackPanel();
            sp.Children.Add(MakeHeader("Layout & Size", "Atur posisi, ukuran pil, radius border, dan jarak dari tepi layar"));

            var card = MakeCard();
            var cStack = (StackPanel)card.Child;

            cStack.Children.Add(new TextBlock
            {
                Text = "Mode Tampilan",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brush(ColText),
                Margin = new Thickness(0, 0, 0, 6)
            });
            var modeGrid = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            modeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            string[] modeLabels = { "Dynamic Island (Mengambang)", "Notch iPhone (Menempel Sisi)" };
            string[] modeVals = { "island", "notch" };
            for (int i = 0; i < 2; i++)
            {
                string mv = modeVals[i];
                _modeBtns[i] = MakeColoredPill(modeLabels[i], () => { _settings.island_mode = mv; SaveAndApply(); }, ColBg, ColSub, 11.5, 30, 10);
                Grid.SetColumn(_modeBtns[i], i == 0 ? 0 : 2);
                modeGrid.Children.Add(_modeBtns[i]);
            }
            cStack.Children.Add(modeGrid);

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
            sp.Children.Add(MakeHeader("What's New & Versi", "Status versi aplikasi dan pembaruan terbaru pada NekoBar"));

            // Dedicated Version & In-App Upgrade Card
            var verCard = MakeCard();
            verCard.Margin = new Thickness(0, 0, 0, 12);
            var vStack = (StackPanel)verCard.Child;
            var vTop = new Grid();
            var vText = new TextBlock
            {
                Text = "Versi " + UpdateService.CurrentVersion + "  •  Sudah versi terbaru ✓",
                Foreground = Brush(ColGreen),
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Border vBtn = null;
            string vUrl = "", vAsset = "";
            bool vHas = false, vBusy = false;

            Action checkPageVer = () =>
            {
                if (vBusy) return;
                ((TextBlock)vBtn.Child).Text = "Mengecek...";
                UpdateService.CheckAsync(info =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (info.HasUpdate)
                        {
                            vHas = true;
                            vUrl = info.DownloadUrl;
                            vAsset = info.AssetName;
                            vText.Text = "Versi " + info.CurrentVersion + " → Terbaru " + info.LatestVersion;
                            vText.Foreground = Brush(ColIndigo);
                            vBtn.Background = Brush(ColIndigo);
                            ((TextBlock)vBtn.Child).Text = "Upgrade sekarang";
                        }
                        else
                        {
                            vHas = false;
                            vText.Text = "Versi " + UpdateService.CurrentVersion + "  •  Sudah versi terbaru ✓";
                            vText.Foreground = Brush(ColGreen);
                            vBtn.Background = Brush(ColText);
                            ((TextBlock)vBtn.Child).Text = "Cek Update";
                        }
                    }));
                });
            };

            vBtn = MakeBlackPill("Cek Update", () =>
            {
                if (vBusy) return;
                if (vHas && !string.IsNullOrEmpty(vUrl))
                {
                    vBusy = true;
                    ((TextBlock)vBtn.Child).Text = "Mengunduh 0%...";
                    UpdateService.DownloadAndUpgradeInApp(
                        vUrl,
                        vAsset,
                        pct => Dispatcher.BeginInvoke(new Action(() =>
                        {
                            ((TextBlock)vBtn.Child).Text = pct < 100 ? ("Mengunduh " + pct + "%") : "Memasang...";
                        })),
                        err => Dispatcher.BeginInvoke(new Action(() =>
                        {
                            vBusy = false;
                            ((TextBlock)vBtn.Child).Text = "Coba lagi";
                        }))
                    );
                }
                else
                {
                    checkPageVer();
                }
            }, 11.5, 30, 14);
            vBtn.HorizontalAlignment = HorizontalAlignment.Right;
            vTop.Children.Add(vText);
            vTop.Children.Add(vBtn);
            vStack.Children.Add(vTop);
            sp.Children.Add(verCard);
            checkPageVer();

            Action<string, string, bool, Action<Action<string, string>>> addVersionCard = (verLabel, dateOrTag, isLatest, populate) =>
            {
                var card = MakeCard();
                card.Margin = new Thickness(0, 0, 0, 12);
                var cStack = (StackPanel)card.Child;

                var hdrRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
                var verBadge = new Border
                {
                    Background = Brush(isLatest ? ColIndigo : ColBg),
                    BorderBrush = Brush(isLatest ? ColIndigo : ColBorder),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(9, 3, 9, 3),
                    Margin = new Thickness(0, 0, 8, 0),
                    Child = new TextBlock
                    {
                        Text = verLabel,
                        Foreground = Brush(isLatest ? Colors.White : ColText),
                        FontSize = 11.5,
                        FontWeight = FontWeights.Bold
                    }
                };
                hdrRow.Children.Add(verBadge);
                hdrRow.Children.Add(new TextBlock
                {
                    Text = dateOrTag,
                    Foreground = Brush(isLatest ? ColIndigo : ColSub),
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center
                });
                cStack.Children.Add(hdrRow);

                Action<string, string> addItem = (title, desc) =>
                {
                    var item = new StackPanel { Margin = new Thickness(0, 0, 0, 9) };
                    item.Children.Add(new TextBlock { Text = "• " + title, Foreground = Brush(ColText), FontSize = 12.5, FontWeight = FontWeights.Bold });
                    item.Children.Add(new TextBlock { Text = desc, Foreground = Brush(ColSub), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 2, 0, 0) });
                    cStack.Children.Add(item);
                };

                populate(addItem);
                sp.Children.Add(card);
            };

            addVersionCard("v2.1.0", "Rilis Terbaru", true, addItem =>
            {
                addItem("Fitur Pengingat (Reminders) + Suara Custom", "Tambah banyak pengingat sekaligus (rutin per menit/detik atau jam harian) dengan suara bawaan sistem atau upload audio sendiri, bisa diatur di Settings & Dynamic Island.");
                addItem("2 Mode Tampilan: Dynamic Island & Notch iPhone", "Pilih pil mengambang atau mode Notch iPhone yang menempel rata di sisi layar melalui Layout & Size atau klik kanan.");
                addItem("Lirik Live Per Baris di Pil Dynamic", "Baris lirik lagu tampil bergantian mengikuti lagu (termasuk Spotify Web) dan otomatis dipecah sesuai lebar pil agar tidak terpotong.");
                addItem("Tema Claymorphism & Neo-Brutalism", "Pilihan gaya Claymorphism 3D yang lembut serta Neo-Brutalism dengan kontras tegas, border hitam, dan bayangan solid.");
                addItem("Settings UI Modern & Menu Aduan Terpisah", "Tampilan slider, dropdown, dan input yang lebih modern, serta menu Aduan & Bug terpisah dari Donasi.");
            });

            addVersionCard("v2.0.1", "Update Sebelumnya", false, addItem =>
            {
                addItem("Upgrade Otomatis dari Aplikasi", "Deteksi rilis GitHub terbaru dan tombol Upgrade Sekarang untuk memperbarui aplikasi langsung tanpa unduh manual.");
                addItem("Always On Top Kecuali Fullscreen", "Dynamic Island selalu berada di atas layar dan otomatis bersembunyi saat aplikasi atau game fullscreen aktif.");
                addItem("Form Pengaduan Bug & Saran", "Integrasi Google Form resmi untuk melaporkan bug dan mengirim saran fitur.");
            });

            addVersionCard("v2.0.0", "Rilis Awal NekoBar", false, addItem =>
            {
                addItem("Deteksi Musik, Beat Equalizer & Lirik", "Otomatis mendeteksi Spotify, YouTube, dan VLC lengkap dengan animasi equalizer sesuai beat serta lirik tersinkronisasi.");
                addItem("Audio Mixer Per-Aplikasi", "Atur volume utama (Master) maupun volume masing-masing aplikasi yang sedang berjalan.");
                addItem("Screen Time & Notifikasi Logo Aplikasi", "Pantau durasi penggunaan tiap aplikasi dan lihat daftar notifikasi lengkap dengan logo aplikasinya.");
                addItem("Animasi Navbar & Buka/Tutup Halus", "Indikator navbar bergeser mulus, dan klik ikon NekoBar di taskbar menganimasikan jendela.");
            });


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

            g.Children.Add(sp);
            return g;
        }

        private Grid BuildPageFeedback()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            var sp = new StackPanel();
            sp.Children.Add(MakeHeader("Aduan & Laporkan Bug", "Kirim laporan kendala, bug tampilan, atau saran fitur baru"));

            var bugCard = MakeCard();
            var bStack = (StackPanel)bugCard.Child;

            var topRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            var badge = new Border
            {
                Width = 40, Height = 40, CornerRadius = new CornerRadius(12),
                Background = Brush(ColIndigoSoft), Margin = new Thickness(0, 0, 12, 0),
                Child = Icons.MakeStrokeIcon(Icons.Clip, ColIndigo, 20, 2.0)
            };
            var txtWrap = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            txtWrap.Children.Add(new TextBlock { Text = "Form Pengaduan Resmi NekoBar", Foreground = Brush(ColText), FontSize = 15, FontWeight = FontWeights.Bold });
            txtWrap.Children.Add(new TextBlock { Text = "Google Form (Cepat & Tanpa Login Wajib)", Foreground = Brush(ColSub), FontSize = 11.5 });
            topRow.Children.Add(badge); topRow.Children.Add(txtWrap);
            bStack.Children.Add(topRow);

            bStack.Children.Add(new TextBlock
            {
                Text = "Menemukan error, lirik tidak cocok, posisi terpotong, atau punya ide fitur baru? Laporkan langsung agar bisa segera diperbaiki di rilis berikutnya.",
                Foreground = Brush(ColSub), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14)
            });

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal };
            var bReport = MakeColoredPill("Buka Form Pengaduan →", () =>
            {
                try { System.Diagnostics.Process.Start(FeedbackFormUrl); } catch { }
            }, ColIndigo, Colors.White, 12, 34, 18);
            bReport.Margin = new Thickness(0, 0, 10, 0);

            Border bCopy = null;
            bCopy = MakeBlackPill("Salin Link Form", () =>
            {
                try
                {
                    Clipboard.SetText(FeedbackFormUrl);
                    ((TextBlock)bCopy.Child).Text = "Tersalin ✓";
                }
                catch { }
            }, 12, 34, 16);

            btnRow.Children.Add(bReport);
            btnRow.Children.Add(bCopy);
            bStack.Children.Add(btnRow);
            sp.Children.Add(bugCard);

            g.Children.Add(sp);
            return g;
        }

        private void ApplyModernControlStyles()
        {
            try
            {
                string xaml = @"
<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
    <Style TargetType=""{x:Type TextBox}"">
        <Setter Property=""Background"" Value=""#FFFFFF""/>
        <Setter Property=""Foreground"" Value=""#0F172A""/>
        <Setter Property=""BorderBrush"" Value=""#CBD5E1""/>
        <Setter Property=""BorderThickness"" Value=""1.2""/>
        <Setter Property=""Padding"" Value=""10,7,10,7""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""{x:Type TextBox}"">
                    <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}""
                            BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""9"">
                        <ScrollViewer x:Name=""PART_ContentHost"" VerticalAlignment=""Center"" Margin=""2,0,2,0""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#94A3B8""/>
                        </Trigger>
                        <Trigger Property=""IsKeyboardFocused"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#4F46E5""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType=""{x:Type Slider}"">
        <Setter Property=""Stylus.IsPressAndHoldEnabled"" Value=""False""/>
        <Setter Property=""Background"" Value=""Transparent""/>
        <Setter Property=""Height"" Value=""24""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""{x:Type Slider}"">
                    <Grid VerticalAlignment=""Center"">
                        <Border Height=""6"" CornerRadius=""3"" Background=""#E2E8F0"" VerticalAlignment=""Center""/>
                        <Track x:Name=""PART_Track"">
                            <Track.DecreaseRepeatButton>
                                <RepeatButton Command=""Slider.DecreaseLarge"" Focusable=""False"">
                                    <RepeatButton.Template>
                                        <ControlTemplate TargetType=""RepeatButton"">
                                            <Border Height=""6"" CornerRadius=""3"" Background=""#4F46E5"" VerticalAlignment=""Center""/>
                                        </ControlTemplate>
                                    </RepeatButton.Template>
                                </RepeatButton>
                            </Track.DecreaseRepeatButton>
                            <Track.IncreaseRepeatButton>
                                <RepeatButton Command=""Slider.IncreaseLarge"" Focusable=""False"">
                                    <RepeatButton.Template>
                                        <ControlTemplate TargetType=""RepeatButton"">
                                            <Border Height=""6"" Background=""Transparent""/>
                                        </ControlTemplate>
                                    </RepeatButton.Template>
                                </RepeatButton>
                            </Track.IncreaseRepeatButton>
                            <Track.Thumb>
                                <Thumb x:Name=""thumb"">
                                    <Thumb.Template>
                                        <ControlTemplate TargetType=""Thumb"">
                                            <Border x:Name=""tb"" Width=""16"" Height=""16"" CornerRadius=""8""
                                                    Background=""#FFFFFF"" BorderBrush=""#4F46E5"" BorderThickness=""2.5""/>
                                            <ControlTemplate.Triggers>
                                                <Trigger Property=""IsMouseOver"" Value=""True"">
                                                    <Setter TargetName=""tb"" Property=""Width"" Value=""18""/>
                                                    <Setter TargetName=""tb"" Property=""Height"" Value=""18""/>
                                                    <Setter TargetName=""tb"" Property=""CornerRadius"" Value=""9""/>
                                                </Trigger>
                                            </ControlTemplate.Triggers>
                                        </ControlTemplate>
                                    </Thumb.Template>
                                </Thumb>
                            </Track.Thumb>
                        </Track>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType=""{x:Type ComboBoxItem}"">
        <Setter Property=""Padding"" Value=""10,7,10,7""/>
        <Setter Property=""Foreground"" Value=""#0F172A""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""{x:Type ComboBoxItem}"">
                    <Border x:Name=""bd"" Background=""Transparent"" CornerRadius=""6"" Padding=""{TemplateBinding Padding}"" Margin=""3,1,3,1"">
                        <ContentPresenter/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsHighlighted"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""#EEF2FF""/>
                            <Setter Property=""Foreground"" Value=""#4F46E5""/>
                        </Trigger>
                        <Trigger Property=""IsSelected"" Value=""True"">
                            <Setter TargetName=""bd"" Property=""Background"" Value=""#E0E7FF""/>
                            <Setter Property=""Foreground"" Value=""#4338CA""/>
                            <Setter Property=""FontWeight"" Value=""SemiBold""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType=""{x:Type ComboBox}"">
        <Setter Property=""Foreground"" Value=""#0F172A""/>
        <Setter Property=""Background"" Value=""#FFFFFF""/>
        <Setter Property=""BorderBrush"" Value=""#CBD5E1""/>
        <Setter Property=""BorderThickness"" Value=""1.2""/>
        <Setter Property=""Height"" Value=""34""/>
        <Setter Property=""Padding"" Value=""10,0,10,0""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""{x:Type ComboBox}"">
                    <Grid>
                        <ToggleButton x:Name=""ToggleButton"" Focusable=""False"" ClickMode=""Press""
                                      IsChecked=""{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"">
                            <ToggleButton.Template>
                                <ControlTemplate TargetType=""ToggleButton"">
                                    <Border x:Name=""bd"" Background=""#FFFFFF"" BorderBrush=""#CBD5E1"" BorderThickness=""1.2"" CornerRadius=""9"">
                                        <Grid>
                                            <Grid.ColumnDefinitions>
                                                <ColumnDefinition Width=""*""/>
                                                <ColumnDefinition Width=""28""/>
                                            </Grid.ColumnDefinitions>
                                            <Path Grid.Column=""1"" Data=""M 0 0 L 4 4 L 8 0"" Stroke=""#64748B"" StrokeThickness=""1.8""
                                                  StrokeStartLineCap=""Round"" StrokeEndLineCap=""Round"" StrokeLineJoin=""Round""
                                                  HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                                        </Grid>
                                    </Border>
                                    <ControlTemplate.Triggers>
                                        <Trigger Property=""IsMouseOver"" Value=""True"">
                                            <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#4F46E5""/>
                                        </Trigger>
                                        <Trigger Property=""IsChecked"" Value=""True"">
                                            <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#4F46E5""/>
                                        </Trigger>
                                    </ControlTemplate.Triggers>
                                </ControlTemplate>
                            </ToggleButton.Template>
                        </ToggleButton>
                        <ContentPresenter IsHitTestVisible=""False"" Content=""{TemplateBinding SelectionBoxItem}""
                                          ContentTemplate=""{TemplateBinding SelectionBoxItemTemplate}""
                                          Margin=""11,0,30,0"" VerticalAlignment=""Center"" HorizontalAlignment=""Left""/>
                        <Popup x:Name=""PART_Popup"" Placement=""Bottom"" IsOpen=""{TemplateBinding IsDropDownOpen}""
                               AllowsTransparency=""True"" Focusable=""False"" PopupAnimation=""Slide"">
                            <Border MinWidth=""{TemplateBinding ActualWidth}"" MaxHeight=""220"" Margin=""0,4,0,0""
                                    Background=""#FFFFFF"" BorderBrush=""#CBD5E1"" BorderThickness=""1"" CornerRadius=""10"" Padding=""0,3,0,3"">
                                <ScrollViewer VerticalScrollBarVisibility=""Auto"">
                                    <StackPanel IsItemsHost=""True"" KeyboardNavigation.DirectionalNavigation=""Contained""/>
                                </ScrollViewer>
                            </Border>
                        </Popup>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
</ResourceDictionary>";
                var rd = (ResourceDictionary)System.Windows.Markup.XamlReader.Parse(xaml);
                Resources = rd;
            }
            catch { }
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
            return new Border { Background = Brush(ColCard), BorderBrush = Brush(ColBorder), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 14, 16, 14), Child = new StackPanel() };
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
            var b = new Border { Background = Brush(bg), CornerRadius = new CornerRadius(9), Height = height, Padding = new Thickness(padH, 0, padH, 0), Cursor = Cursors.Hand, Child = tb };
            b.MouseEnter += (s, e) => b.Opacity = 0.88;
            b.MouseLeave += (s, e) => b.Opacity = 1.0;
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
            _pageReminders.Visibility = key == "Reminders" ? Visibility.Visible : Visibility.Collapsed;
            if (key == "Reminders") RefreshRemindersList();
            _pageLayout.Visibility = key == "Layout" ? Visibility.Visible : Visibility.Collapsed;
            _pageTema.Visibility = key == "Tema" ? Visibility.Visible : Visibility.Collapsed;
            _pageScreenTime.Visibility = key == "ScreenTime" ? Visibility.Visible : Visibility.Collapsed;
            _pageGeneral.Visibility = key == "General" ? Visibility.Visible : Visibility.Collapsed;
            _pageWhatsNew.Visibility = key == "WhatsNew" ? Visibility.Visible : Visibility.Collapsed;
            _pageFeedback.Visibility = key == "Feedback" ? Visibility.Visible : Visibility.Collapsed;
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
            string[] modeVals = { "island", "notch" };
            for (int i = 0; i < 2; i++)
            {
                bool act = _settings.island_mode == modeVals[i];
                _modeBtns[i].Background = Brush(act ? ColText : ColBg);
                ((TextBlock)_modeBtns[i].Child).Foreground = Brush(act ? Colors.White : ColSub);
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
