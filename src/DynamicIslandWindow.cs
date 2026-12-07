using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DynamicIsland
{
    public class DynamicIslandWindow : Window
    {
        // Claymorphism Midnight + Soft Pastel Indigo/Sky/Violet Palette
        private static readonly Color ColBgTop = Color.FromRgb(38, 45, 72);
        private static readonly Color ColBgBot = Color.FromRgb(20, 24, 42);
        private static readonly Color ColNavPillBg = Color.FromRgb(32, 38, 62);
        private static readonly Color ColActivePill = Color.FromRgb(248, 250, 252);
        private static readonly Color ColCard = Color.FromArgb(205, 36, 43, 70);
        private static readonly Color ColElevated = Color.FromArgb(225, 48, 57, 90);
        private static readonly Color ColHover = Color.FromRgb(62, 73, 112);
        private static readonly Color ColBorder = Color.FromArgb(80, 255, 255, 255);

        private static readonly Color ColText = Color.FromRgb(248, 250, 252);
        private static readonly Color ColSub = Color.FromRgb(148, 163, 184);
        private static readonly Color ColMuted = Color.FromRgb(100, 116, 139);
        private static readonly Color ColAccent = Color.FromRgb(99, 102, 241);   // Indigo
        private static readonly Color ColSky = Color.FromRgb(56, 189, 248);      // Sky Cyan
        private static readonly Color ColGreen = Color.FromRgb(16, 185, 129);    // Emerald
        private static readonly Color ColAmber = Color.FromRgb(245, 158, 11);    // Amber
        private static readonly Color ColRed = Color.FromRgb(244, 63, 94);       // Rose
        private static readonly Color ColPurple = Color.FromRgb(168, 85, 247);   // Violet

        private const double HOST_W = 620.0;
        private const double HOST_H = 410.0;
        private static readonly Dictionary<Color, SolidColorBrush> _brushCache = new Dictionary<Color, SolidColorBrush>();

        private readonly IslandSettings _settings;
        private readonly MediaService _mediaService;
        private readonly LyricsService _lyricsService;
        private readonly ScreenTimeService _screenTimeService;
        private readonly NotificationService _notificationService;
        private readonly SpectrumAnalyzer _spectrum;
        private readonly ReminderService _reminderService;
        private IntPtr _hwnd = IntPtr.Zero;

        // State
        private string _state = "compact"; // compact, hover, expanded, alert
        private string _activeTab = "Music"; // Home, Music, Timer, Reminders, ScreenTime, Notif, Clip, Audio
        private bool _showLyrics = false;
        private bool _isHovered = false;
        private bool _hoverSuppressUntilLeave = false;
        private bool _isHiddenFs = false;
        private DateTime _lastInteractionUtc = DateTime.UtcNow;

        public event Action OpenSettingsRequested;
        public event Action SettingsUpdated;

        // Smooth Geometry & Nav Pill Sliding (Critically-Damped Spring)
        private double _curW, _curH, _curR, _curX, _curY;
        private double _tgtW, _tgtH, _tgtR, _tgtX, _tgtY;
        private double _velW, _velH, _velR, _velX, _velY;
        private double _curNavX = 34.0, _tgtNavX = 34.0, _velNavX = 0.0;
        private double _contentOpacity = 1.0;
        private DateTime _lastRender = DateTime.UtcNow;
        private double _phase = 0;
        private double _beatEnvelope = 0;

        // 6-dot Dragging State
        private bool _isDragging = false;
        private Point _dragStartMouseScreen;
        private double _dragStartX, _dragStartY;

        // Alert & Battery
        private DateTime _alertUntil = DateTime.MinValue;
        private bool? _lastPlugged = null;
        private bool _lowBattWarned = false;

        // Timer
        private int _timerRemainingSecs = 0;
        private bool _timerRunning = false;
        private DateTime _lastTimerTick = DateTime.UtcNow;

        // Media & Lyrics
        private MediaInfo _currentMedia = new MediaInfo();
        private string _currentLyricsKey = "";
        private LyricsResult _currentLyrics = null;
        private int _activeLyricIndex = -1;
        private string _activeLyricLine = "";
        private DateTime _mediaTrackStartUtc = DateTime.UtcNow;
        private readonly List<TextBlock> _lyricLineBlocks = new List<TextBlock>();

        // Shell
        private readonly Border _shell;
        private readonly Grid _rootGrid;
        private readonly Grid _compactView;
        private readonly Grid _alertView;
        private readonly Border _expandedView;

        // Compact
        private readonly Ellipse _compactDot;
        private readonly Border _compactChargeIcon;
        private readonly Border _compactArtBorder;
        private readonly Image _compactArtImg;
        private readonly TextBlock _compactMainTxt;
        private readonly StackPanel _compactVis;
        private readonly Rectangle[] _visBars = new Rectangle[4];
        private readonly TextBlock _compactRight;

        // Alert
        private readonly Border _alertIconBg;
        private readonly Border _alertLogoBorder;
        private readonly Image _alertLogoImg;
        private readonly TextBlock _alertTitleTxt;
        private readonly TextBlock _alertSubTxt;

        // Nav Bar
        private Border _navPillContainer;
        private Border _navActiveIndicator;
        private TextBlock _navTitleTxt;
        private IslandTheme _currentTheme;
        private readonly string[] _navIds = { "Home", "Music", "Timer", "Reminders", "ScreenTime", "Notif", "Clip", "Audio" };
        private readonly string[] _navIconPaths = { Icons.Home, Icons.Music, Icons.Timer, Icons.Reminder, Icons.ScreenTime, Icons.Bell, Icons.Clip, Icons.Audio };
        private readonly Path[] _navPaths = new Path[8];

        // Panels
        private Grid _panelHome;
        private Grid _panelMusic;
        private Grid _panelTimer;
        private Grid _panelReminders;
        private Grid _panelScreenTime;
        private Grid _panelNotif;
        private Grid _panelClip;
        private Grid _panelAudio;

        // Reminders controls
        private StackPanel _remindersListStack;
        private int _lastReminderVersion = -1;

        // Home controls
        private TextBlock _homeClockTxt, _homeDateTxt, _homeBattTxt, _homeMediaTxt;

        // Music controls
        private Image _musicArtImg;
        private TextBlock _musicArtFallback;
        private TextBlock _musicTitleTxt, _musicArtistTxt;
        private readonly Rectangle[] _musicEqBars = new Rectangle[10];
        private Border _musicProgFill;
        private ColumnDefinition _musicProgFillCol, _musicProgRemCol;
        private TextBlock _musicElapsedTxt, _musicRemainTxt;
        private Path _musicPlayPath;
        private Slider _musicVolSlider;
        private TextBlock _musicMuteIcon;
        private Border _lyricsBtn;
        private Border _lyricsContainer;
        private TextBlock _lyricsBadgeTxt;
        private ScrollViewer _lyricsScroll;
        private StackPanel _lyricsStack;
        private bool _suppressVolEvent = false;

        // ScreenTime controls
        private TextBlock _screenTimeTotalTxt;
        private StackPanel _screenTimeAppsStack;

        // Notif controls
        private TextBlock _notifAccessTxt;
        private Border _notifPermBtn;
        private StackPanel _notifListStack;
        private int _lastNotifCount = -1;

        // Timer controls
        private TextBlock _timerDisplayTxt, _timerStatusTxt, _timerToggleTxt;

        // Clip controls
        private TextBlock _clipPreviewTxt;

        // Audio controls
        private Slider _audioVolSlider;
        private TextBlock _audioVolPctTxt;
        private TextBlock _audioMasterMuteTxt;
        private Border _audioPeakFill;
        private StackPanel _audioAppsStack;
        private bool _isDraggingAppVol = false;
        private DateTime _lastAudioAppsRefresh = DateTime.MinValue;

        private readonly DispatcherTimer _pollTimer;

        public DynamicIslandWindow(IslandSettings sharedSettings = null, ReminderService sharedReminders = null)
        {
            _settings = sharedSettings ?? IslandSettings.Load();
            _mediaService = new MediaService();
            _lyricsService = new LyricsService();
            _screenTimeService = new ScreenTimeService();
            _notificationService = new NotificationService();
            _spectrum = new SpectrumAnalyzer();
            _reminderService = sharedReminders ?? new ReminderService();
            _notificationService.NotificationReceived += item =>
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    ShowAlert(item.Title, item.Body, item.ToneColor, item.AppLogo, item.AppName, false);
                    RefreshNotifListUI();
                }));
            };

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = _settings.always_on_top;

            _curW = _settings.compact_width;
            _curH = _settings.compact_height;
            _curR = Math.Min(_settings.border_radius, _curH / 2.0);
            _tgtW = _curW; _tgtH = _curH; _tgtR = _curR;

            Width = HOST_W;
            Height = HOST_H;

            var bgBrush = MakeClayGradient(ColBgTop, 1.10, 0.80);
            _shell = new Border
            {
                Background = bgBrush,
                BorderBrush = Brush(Color.FromArgb(55, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(_curR),
                Width = _curW,
                Height = _curH,
                ClipToBounds = true
            };
            _rootGrid = new Grid();
            _shell.Child = _rootGrid;

            var hostGrid = new Grid { Background = Brushes.Transparent };
            hostGrid.Children.Add(_shell);
            Content = hostGrid;

            _compactView = BuildCompactView(out _compactDot, out _compactChargeIcon, out _compactArtBorder, out _compactArtImg, out _compactMainTxt, out _compactVis, _visBars, out _compactRight);
            _alertView = BuildAlertView(out _alertIconBg, out _alertLogoBorder, out _alertLogoImg, out _alertTitleTxt, out _alertSubTxt);
            _expandedView = BuildExpandedView();
            _expandedView.Width = Math.Max(580, _settings.expanded_width) - 2;
            _expandedView.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
            _expandedView.VerticalAlignment = VerticalAlignment.Top;

            _rootGrid.Children.Add(_compactView);
            _rootGrid.Children.Add(_alertView);
            _rootGrid.Children.Add(_expandedView);

            UpdateWindowAnchor();
            ApplyTheme();
            UpdateVisibility();
            BuildContextMenu();

            // Hover-to-open & auto-close when cursor leaves _shell (not transparent outer Window!)
            _shell.MouseEnter += (s, e) =>
            {
                _isHovered = true;
                _lastInteractionUtc = DateTime.UtcNow;
                if (_state == "compact" && !_hoverSuppressUntilLeave)
                {
                    if (_settings.open_on_hover) SetState("expanded");
                    else SetState("hover");
                }
            };
            _shell.MouseLeave += (s, e) =>
            {
                _isHovered = false;
                _hoverSuppressUntilLeave = false;
                if (_isDragging) return;
                if (ContextMenu != null && ContextMenu.IsOpen) return;
                if (_state == "hover" || _state == "expanded") SetState("compact");
            };
            _shell.MouseMove += (s, e) => { _lastInteractionUtc = DateTime.UtcNow; };
            _shell.PreviewMouseDown += (s, e) => { _lastInteractionUtc = DateTime.UtcNow; };
            _shell.PreviewMouseWheel += (s, e) => { _lastInteractionUtc = DateTime.UtcNow; };

            _shell.MouseLeftButtonDown += (s, e) =>
            {
                _lastInteractionUtc = DateTime.UtcNow;
                if (_state != "expanded")
                {
                    SetState("expanded");
                    e.Handled = true;
                }
            };
            KeyDown += (s, e) =>
            {
                _lastInteractionUtc = DateTime.UtcNow;
                if (e.Key == Key.Escape) Collapse();
            };
            Closed += (s, e) => { _mediaService.Stop(); _notificationService.Stop(); _screenTimeService.Save(); _spectrum.Stop(); };
            SourceInitialized += (s, e) =>
            {
                _hwnd = new WindowInteropHelper(this).Handle;
                NativeMethods.ApplyToolWindow(_hwnd);
                ApplyTheme();
            };

            CompositionTarget.Rendering += OnRendering;

            _pollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _pollTimer.Tick += (s, e) => PollSystem();
            _pollTimer.Start();
            PollSystem();
        }

        private static SolidColorBrush Brush(Color c)
        {
            SolidColorBrush b;
            if (!_brushCache.TryGetValue(c, out b))
            {
                b = new SolidColorBrush(c);
                b.Freeze();
                _brushCache[c] = b;
            }
            return b;
        }

        private static Color ScaleColor(Color c, double factor)
        {
            byte r = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(c.R * factor)));
            byte g = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(c.G * factor)));
            byte b = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(c.B * factor)));
            return Color.FromArgb(c.A, r, g, b);
        }

        private static LinearGradientBrush MakeClayGradient(Color baseColor, double lift = 1.18, double shade = 0.84)
        {
            var topCol = ScaleColor(baseColor, lift);
            var botCol = ScaleColor(baseColor, shade);
            var lgb = new LinearGradientBrush(topCol, botCol, new Point(0, 0), new Point(1, 1));
            lgb.Freeze();
            return lgb;
        }

        private static LinearGradientBrush MakeClayBorderBrush(byte topAlpha = 50, byte botAlpha = 22)
        {
            var lgb = new LinearGradientBrush(
                Color.FromArgb(topAlpha, 255, 255, 255),
                Color.FromArgb(botAlpha, 255, 255, 255),
                new Point(0, 0),
                new Point(1, 1));
            lgb.Freeze();
            return lgb;
        }

        private static System.Windows.Media.Effects.DropShadowEffect MakeClayShadow(double blur = 8, double depth = 2, double opacity = 0.22)
        {
            var fx = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Color.FromRgb(6, 8, 16),
                BlurRadius = blur,
                ShadowDepth = depth,
                Direction = 270,
                Opacity = opacity
            };
            fx.Freeze();
            return fx;
        }

        private static Border MakeClayCard(Thickness padding, int radius = 16, Thickness margin = default(Thickness))
        {
            return new Border
            {
                Background = MakeClayGradient(ColCard, 1.08, 0.90),
                BorderBrush = MakeClayBorderBrush(46, 18),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(radius),
                Padding = padding,
                Margin = margin,
                Effect = MakeClayShadow(8, 2, 0.22)
            };
        }

        private Border MakePillButton(string text, Action onClick, Color bg, Color fg, double fontSize = 11, int radius = 11, int height = 28)
        {
            var tb = new TextBlock
            {
                Text = text, Foreground = Brush(fg), FontFamily = new FontFamily("Segoe UI"),
                FontWeight = FontWeights.SemiBold, FontSize = fontSize,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var b = new Border
            {
                Background = MakeClayGradient(bg, 1.10, 0.88),
                BorderBrush = MakeClayBorderBrush(52, 20),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(radius), Height = height,
                Padding = new Thickness(8, 0, 8, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                Effect = MakeClayShadow(6, 2, 0.20),
                Child = tb
            };
            b.MouseEnter += (s, e) => { if (bg == ColElevated) b.Background = MakeClayGradient(ColHover, 1.10, 0.88); };
            b.MouseLeave += (s, e) => { if (bg == ColElevated) b.Background = MakeClayGradient(bg, 1.10, 0.88); };
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; _lastInteractionUtc = DateTime.UtcNow; onClick(); };
            return b;
        }

        // ------------------------------------------------------------------
        // Compact & Alert Views
        // ------------------------------------------------------------------
        private Grid BuildCompactView(
            out Ellipse dot, out Border chargeIcon, out Border artBorder, out Image artImg,
            out TextBlock mainTxt, out StackPanel vis, Rectangle[] bars, out TextBlock rightTxt)
        {
            var g = new Grid { Margin = new Thickness(12, 0, 14, 0), Cursor = System.Windows.Input.Cursors.Hand };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var leftGrid = new Grid { VerticalAlignment = VerticalAlignment.Center };
            leftGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            leftGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            leftGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            chargeIcon = new Border
            {
                Width = 18, Height = 18, CornerRadius = new CornerRadius(9),
                Background = Brush(Color.FromArgb(45, 16, 185, 129)),
                BorderBrush = Brush(ColGreen), BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed,
                Child = Icons.MakeFillIcon(Icons.Bolt, ColGreen, 11)
            };

            var iconHost = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            dot = new Ellipse { Width = 8, Height = 8, Fill = Brush(ColSky), VerticalAlignment = VerticalAlignment.Center };
            artImg = new Image { Stretch = Stretch.UniformToFill };
            artBorder = new Border
            {
                Width = 22, Height = 22, CornerRadius = new CornerRadius(6),
                Background = Brush(ColElevated), ClipToBounds = true, Visibility = Visibility.Collapsed, Child = artImg
            };
            iconHost.Children.Add(dot);
            iconHost.Children.Add(artBorder);

            mainTxt = new TextBlock
            {
                Text = "00:00", Foreground = Brush(ColText), FontFamily = new FontFamily("Segoe UI"),
                FontWeight = FontWeights.SemiBold, FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(chargeIcon, 0); Grid.SetColumn(iconHost, 1); Grid.SetColumn(mainTxt, 2);
            leftGrid.Children.Add(chargeIcon); leftGrid.Children.Add(iconHost); leftGrid.Children.Add(mainTxt);

            var rightStack = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            vis = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Height = 18, Margin = new Thickness(0, 0, 6, 0), Visibility = Visibility.Collapsed };
            Color[] barCols = { ColAccent, ColSky, ColPurple, ColSky };
            for (int i = 0; i < bars.Length; i++)
            {
                bars[i] = new Rectangle
                {
                    Width = 2.5, Height = 10, RadiusX = 1.2, RadiusY = 1.2,
                    Fill = Brush(barCols[i % barCols.Length]), Margin = new Thickness(0, 0, 2.2, 0), VerticalAlignment = VerticalAlignment.Center
                };
                vis.Children.Add(bars[i]);
            }

            rightTxt = new TextBlock
            {
                Text = "100%", Foreground = Brush(ColSub), FontFamily = new FontFamily("Segoe UI"),
                FontWeight = FontWeights.SemiBold, FontSize = 12, VerticalAlignment = VerticalAlignment.Center
            };
            rightStack.Children.Add(vis); rightStack.Children.Add(rightTxt);

            Grid.SetColumn(leftGrid, 0); Grid.SetColumn(rightStack, 1);
            g.Children.Add(leftGrid); g.Children.Add(rightStack);
            return g;
        }

        private Grid BuildAlertView(out Border iconBg, out Border logoBorder, out Image logoImg, out TextBlock titleTxt, out TextBlock subTxt)
        {
            var g = new Grid { Margin = new Thickness(14, 0, 14, 0), Visibility = Visibility.Collapsed };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var leftIconHost = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            iconBg = new Border
            {
                Width = 30, Height = 30, CornerRadius = new CornerRadius(15),
                Background = Brush(ColAccent), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "!", Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 14, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            logoImg = new Image { Stretch = Stretch.UniformToFill };
            logoBorder = new Border
            {
                Width = 32, Height = 32, CornerRadius = new CornerRadius(9),
                Background = Brush(ColElevated), BorderBrush = Brush(ColBorder), BorderThickness = new Thickness(1),
                ClipToBounds = true, Visibility = Visibility.Collapsed, Child = logoImg
            };
            leftIconHost.Children.Add(iconBg);
            leftIconHost.Children.Add(logoBorder);

            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titleTxt = new TextBlock { Text = "", Foreground = Brush(ColText), FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.Bold, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis };
            subTxt = new TextBlock { Text = "", Foreground = Brush(ColSub), FontFamily = new FontFamily("Segoe UI"), FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
            stack.Children.Add(titleTxt); stack.Children.Add(subTxt);
            Grid.SetColumn(leftIconHost, 0); Grid.SetColumn(stack, 1);
            g.Children.Add(leftIconHost); g.Children.Add(stack);
            return g;
        }

        // ------------------------------------------------------------------
        // Expanded View (Modern Vector Icons + Sliding Nav Pill)
        // ------------------------------------------------------------------
        private Border BuildExpandedView()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var topBar = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _navPillContainer = new Border
            {
                Background = MakeClayGradient(ColNavPillBg, 1.08, 0.90),
                CornerRadius = new CornerRadius(17),
                Height = 34,
                Padding = new Thickness(4, 3, 4, 3),
                BorderBrush = MakeClayBorderBrush(46, 18),
                BorderThickness = new Thickness(1)
            };
            var navPillContainer = _navPillContainer;
            var navCanvas = new Canvas { Width = _navIds.Length * 32, Height = 26 };
            _navActiveIndicator = new Border
            {
                Width = 28, Height = 24,
                CornerRadius = new CornerRadius(12),
                Background = MakeClayGradient(ColActivePill, 1.02, 0.92)
            };
            Canvas.SetLeft(_navActiveIndicator, _curNavX);
            Canvas.SetTop(_navActiveIndicator, 1);
            navCanvas.Children.Add(_navActiveIndicator);

            for (int i = 0; i < _navIds.Length; i++)
            {
                string tabId = _navIds[i];
                var iconPath = Icons.MakeStrokeIcon(_navIconPaths[i], ColMuted, 14, 1.85);
                _navPaths[i] = iconPath;
                var hit = new Border
                {
                    Width = 32, Height = 26,
                    Background = Brushes.Transparent,
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Child = iconPath
                };
                hit.MouseLeftButtonDown += (s, e) => { e.Handled = true; _lastInteractionUtc = DateTime.UtcNow; SwitchTab(tabId); };
                Canvas.SetLeft(hit, i * 32);
                Canvas.SetTop(hit, 0);
                navCanvas.Children.Add(hit);
            }
            navPillContainer.Child = navCanvas;
            Grid.SetColumn(navPillContainer, 0);
            topBar.Children.Add(navPillContainer);

            _navTitleTxt = new TextBlock
            {
                Text = "Music",
                Foreground = Brush(ColSub),
                FontFamily = new FontFamily("Segoe UI"),
                FontWeight = FontWeights.SemiBold,
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            Grid.SetColumn(_navTitleTxt, 1);
            topBar.Children.Add(_navTitleTxt);

            var rightTop = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            var settingsBtn = new Border
            {
                Width = 28, Height = 28, CornerRadius = new CornerRadius(14),
                Background = Brushes.Transparent,
                Cursor = System.Windows.Input.Cursors.Hand, Margin = new Thickness(0, 0, 8, 0),
                ToolTip = "Buka Pengaturan",
                Child = Icons.MakeStrokeIcon(Icons.Settings, ColSub, 15, 1.8)
            };
            settingsBtn.MouseEnter += (s, e) => settingsBtn.Background = Brush(ColElevated);
            settingsBtn.MouseLeave += (s, e) => settingsBtn.Background = Brushes.Transparent;
            settingsBtn.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                var h = OpenSettingsRequested;
                if (h != null) h();
            };

            rightTop.Children.Add(settingsBtn);
            rightTop.Children.Add(BuildSixDotGrip());
            Grid.SetColumn(rightTop, 2);
            topBar.Children.Add(rightTop);

            Grid.SetRow(topBar, 0);
            root.Children.Add(topBar);

            var contentHost = new Grid();
            Grid.SetRow(contentHost, 1);
            root.Children.Add(contentHost);

            _panelHome = BuildHomePanel();
            _panelMusic = BuildMusicPanel();
            _panelTimer = BuildTimerPanel();
            _panelReminders = BuildRemindersPanel();
            _panelScreenTime = BuildScreenTimePanel();
            _panelNotif = BuildNotifPanel();
            _panelClip = BuildClipPanel();
            _panelAudio = BuildAudioPanel();

            contentHost.Children.Add(_panelHome);
            contentHost.Children.Add(_panelMusic);
            contentHost.Children.Add(_panelTimer);
            contentHost.Children.Add(_panelReminders);
            contentHost.Children.Add(_panelScreenTime);
            contentHost.Children.Add(_panelNotif);
            contentHost.Children.Add(_panelClip);
            contentHost.Children.Add(_panelAudio);

            return new Border
            {
                Padding = new Thickness(16, 12, 16, 14),
                Visibility = Visibility.Collapsed,
                Child = root
            };
        }

        private Border BuildSixDotGrip()
        {
            var grid = new Grid { Width = 14, Height = 20, VerticalAlignment = VerticalAlignment.Center };
            for (int r = 0; r < 3; r++) grid.RowDefinitions.Add(new RowDefinition());
            for (int c = 0; c < 2; c++) grid.ColumnDefinitions.Add(new ColumnDefinition());
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 2; c++)
                {
                    var dot = new Ellipse { Width = 3, Height = 3, Fill = Brush(ColMuted), HorizontalAlignment = System.Windows.HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                    Grid.SetRow(dot, r); Grid.SetColumn(dot, c);
                    grid.Children.Add(dot);
                }
            }
            var grip = new Border
            {
                Width = 24, Height = 28,
                CornerRadius = new CornerRadius(10),
                Background = Brushes.Transparent,
                Cursor = System.Windows.Input.Cursors.SizeAll,
                ToolTip = "Geser untuk memindahkan posisi NekoBar",
                Child = grid
            };
            grip.MouseEnter += (s, e) => grip.Background = Brush(ColElevated);
            grip.MouseLeave += (s, e) => { if (!_isDragging) grip.Background = Brushes.Transparent; };
            grip.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                _isDragging = true;
                _lastInteractionUtc = DateTime.UtcNow;
                _dragStartMouseScreen = PointToScreen(e.GetPosition(this));
                _dragStartX = Left;
                _dragStartY = Top;
                grip.CaptureMouse();
            };
            grip.MouseMove += (s, e) =>
            {
                if (!_isDragging) return;
                _lastInteractionUtc = DateTime.UtcNow;
                Point curScreen = PointToScreen(e.GetPosition(this));
                var source = PresentationSource.FromVisual(this);
                double dpiX = source != null && source.CompositionTarget != null ? source.CompositionTarget.TransformToDevice.M11 : 1.0;
                double dpiY = source != null && source.CompositionTarget != null ? source.CompositionTarget.TransformToDevice.M22 : 1.0;
                double dx = (curScreen.X - _dragStartMouseScreen.X) / dpiX;
                double dy = (curScreen.Y - _dragStartMouseScreen.Y) / dpiY;

                Left = _dragStartX + dx;
                Top = _dragStartY + dy;
            };
            grip.MouseLeftButtonUp += (s, e) =>
            {
                if (!_isDragging) return;
                _isDragging = false;
                grip.ReleaseMouseCapture();
                SnapToNearestEdge();
            };
            return grip;
        }

        private void SnapToNearestEdge()
        {
            Rect work = SystemParameters.WorkArea;
            double cx = Left + HOST_W / 2.0;
            double cy = Top + HOST_H / 2.0;

            string px = cx < work.Left + work.Width / 3.0 ? "left" : (cx > work.Left + work.Width * 2.0 / 3.0 ? "right" : "center");
            string py = cy < work.Top + work.Height / 2.0 ? "top" : "bottom";
            SetPosition(px, py);
        }

        // ------------------------------------------------------------------
        // Page Panels
        // ------------------------------------------------------------------
        private Grid BuildHomePanel()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var leftCard = MakeClayCard(new Thickness(16, 14, 16, 14), 18);
            var lStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _homeClockTxt = new TextBlock { Text = "00:00", Foreground = Brush(ColText), FontSize = 34, FontWeight = FontWeights.Bold };
            _homeDateTxt = new TextBlock { Text = "Sunday, 06 Dec", Foreground = Brush(ColSky), FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 6) };
            _homeBattTxt = new TextBlock { Text = "Battery: 100%", Foreground = Brush(ColSub), FontSize = 11.5 };
            lStack.Children.Add(_homeClockTxt); lStack.Children.Add(_homeDateTxt); lStack.Children.Add(_homeBattTxt);
            leftCard.Child = lStack;

            var rightCard = MakeClayCard(new Thickness(16, 14, 16, 14), 18);
            var rStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            rStack.Children.Add(new TextBlock { Text = "NOW PLAYING", Foreground = Brush(ColMuted), FontSize = 10, FontWeight = FontWeights.Bold });
            _homeMediaTxt = new TextBlock { Text = "No media playing", Foreground = Brush(ColText), FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 4, 0, 10) };
            var goMusic = MakePillButton("Buka Music →", () => SwitchTab("Music"), ColAccent, Colors.White, 11, 10, 30);
            rStack.Children.Add(_homeMediaTxt); rStack.Children.Add(goMusic);
            rightCard.Child = rStack;

            Grid.SetColumn(leftCard, 0); Grid.SetColumn(rightCard, 2);
            g.Children.Add(leftCard); g.Children.Add(rightCard);
            return g;
        }

        private Grid BuildMusicPanel()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var artBorder = new Border
            {
                Width = 118, Height = 118, CornerRadius = new CornerRadius(16),
                Background = new LinearGradientBrush(ColElevated, ColCard, 45),
                BorderBrush = Brush(ColBorder), BorderThickness = new Thickness(1),
                ClipToBounds = true, VerticalAlignment = VerticalAlignment.Top
            };
            var artGrid = new Grid();
            _musicArtImg = new Image { Stretch = Stretch.UniformToFill, Visibility = Visibility.Collapsed };
            _musicArtFallback = new TextBlock { Text = "♫", Foreground = Brush(ColSky), FontSize = 36, FontWeight = FontWeights.Bold, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            artGrid.Children.Add(_musicArtFallback);
            artGrid.Children.Add(_musicArtImg);
            artBorder.Child = artGrid;
            Grid.SetColumn(artBorder, 0);
            top.Children.Add(artBorder);

            var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center };

            var titleRow = new Grid { Height = 26 };
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _musicTitleTxt = new TextBlock { Text = "No Active Media", Foreground = Brush(ColText), FontSize = 15.5, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            var eqStack = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Height = 24, Margin = new Thickness(10, 0, 0, 0) };
            for (int i = 0; i < _musicEqBars.Length; i++)
            {
                Color barCol = i < 4 ? ColAccent : (i < 7 ? ColSky : ColPurple);
                _musicEqBars[i] = new Rectangle
                {
                    Width = 3, Height = 4, RadiusX = 1.5, RadiusY = 1.5,
                    Fill = Brush(barCol), Margin = new Thickness(1.5, 0, 1.5, 0), VerticalAlignment = VerticalAlignment.Center
                };
                eqStack.Children.Add(_musicEqBars[i]);
            }
            Grid.SetColumn(_musicTitleTxt, 0); Grid.SetColumn(eqStack, 1);
            titleRow.Children.Add(_musicTitleTxt); titleRow.Children.Add(eqStack);
            right.Children.Add(titleRow);

            _musicArtistTxt = new TextBlock { Text = "Putar musik atau video di mana saja", Foreground = Brush(ColSub), FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 10) };
            right.Children.Add(_musicArtistTxt);

            var progTrack = new Border { Height = 4.5, CornerRadius = new CornerRadius(2.2), Background = Brush(ColElevated), ClipToBounds = true };
            var progGrid = new Grid();
            _musicProgFillCol = new ColumnDefinition { Width = new GridLength(0, GridUnitType.Star) };
            _musicProgRemCol = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
            progGrid.ColumnDefinitions.Add(_musicProgFillCol);
            progGrid.ColumnDefinitions.Add(_musicProgRemCol);
            _musicProgFill = new Border { Height = 4.5, CornerRadius = new CornerRadius(2.2), Background = new LinearGradientBrush(ColAccent, ColSky, 0) };
            Grid.SetColumn(_musicProgFill, 0);
            progGrid.Children.Add(_musicProgFill);
            progTrack.Child = progGrid;
            right.Children.Add(progTrack);

            var timeRow = new Grid { Margin = new Thickness(0, 4, 0, 10) };
            _musicElapsedTxt = new TextBlock { Text = "0:00", Foreground = Brush(ColMuted), FontSize = 11, FontWeight = FontWeights.SemiBold };
            _musicRemainTxt = new TextBlock { Text = "-0:00", Foreground = Brush(ColMuted), FontSize = 11, FontWeight = FontWeights.SemiBold, HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
            timeRow.Children.Add(_musicElapsedTxt); timeRow.Children.Add(_musicRemainTxt);
            right.Children.Add(timeRow);

            var ctrlRow = new Grid();
            ctrlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ctrlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var playStack = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var bPrev = MakeVectorBtn(Icons.Prev, 16, () => _mediaService.PrevTrack());
            _musicPlayPath = Icons.MakeFillIcon(Icons.Pause, ColText, 18);
            var bPlay = new Border
            {
                Width = 34, Height = 34, CornerRadius = new CornerRadius(17),
                Background = Brush(ColElevated), BorderBrush = Brush(ColBorder), BorderThickness = new Thickness(1),
                Margin = new Thickness(12, 0, 12, 0), Cursor = System.Windows.Input.Cursors.Hand,
                Child = _musicPlayPath
            };
            bPlay.MouseLeftButtonDown += (s, e) => { e.Handled = true; _lastInteractionUtc = DateTime.UtcNow; _mediaService.TogglePlayPause(); };
            var bNext = MakeVectorBtn(Icons.Next, 16, () => _mediaService.NextTrack());
            playStack.Children.Add(bPrev); playStack.Children.Add(bPlay); playStack.Children.Add(bNext);
            Grid.SetColumn(playStack, 0);
            ctrlRow.Children.Add(playStack);

            var volPill = new Border
            {
                Background = Brush(ColElevated), CornerRadius = new CornerRadius(15),
                BorderBrush = Brush(ColBorder), BorderThickness = new Thickness(1),
                Height = 30, Padding = new Thickness(10, 0, 12, 0),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Width = 176
            };
            var volGrid = new Grid();
            volGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            volGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _musicMuteIcon = new TextBlock { Text = "🔊", Foreground = Brush(ColText), FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Cursor = System.Windows.Input.Cursors.Hand, Margin = new Thickness(0, 0, 8, 0) };
            _musicMuteIcon.MouseLeftButtonDown += (s, e) => { e.Handled = true; _lastInteractionUtc = DateTime.UtcNow; AudioService.ToggleMute(); };
            _musicVolSlider = new Slider { Minimum = 0, Maximum = 100, Value = AudioService.GetMasterVolume() * 100.0, VerticalAlignment = VerticalAlignment.Center, Cursor = System.Windows.Input.Cursors.Hand };
            _musicVolSlider.ValueChanged += (s, e) => { if (!_suppressVolEvent) AudioService.SetMasterVolume((float)(e.NewValue / 100.0)); };
            Grid.SetColumn(_musicMuteIcon, 0); Grid.SetColumn(_musicVolSlider, 1);
            volGrid.Children.Add(_musicMuteIcon); volGrid.Children.Add(_musicVolSlider);
            volPill.Child = volGrid;
            Grid.SetColumn(volPill, 1);
            ctrlRow.Children.Add(volPill);
            right.Children.Add(ctrlRow);

            _lyricsBtn = MakePillButton("Lyrics", ToggleLyrics, ColElevated, ColSub, 11, 12, 24);
            _lyricsBtn.Width = 72;
            _lyricsBtn.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
            _lyricsBtn.Margin = new Thickness(0, 8, 0, 0);
            right.Children.Add(_lyricsBtn);

            Grid.SetColumn(right, 2);
            top.Children.Add(right);
            Grid.SetRow(top, 0);
            root.Children.Add(top);

            _lyricsContainer = new Border
            {
                Background = Brush(ColCard), BorderBrush = Brush(ColBorder), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 10, 0, 0), Height = 136, Visibility = Visibility.Collapsed
            };
            var lyrInner = new Grid();
            lyrInner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lyrInner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var lyrHdr = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            lyrHdr.Children.Add(new TextBlock { Text = "LIRIK", Foreground = Brush(ColMuted), FontSize = 9.5, FontWeight = FontWeights.Bold });
            _lyricsBadgeTxt = new TextBlock { Text = "IDLE", Foreground = Brush(ColSky), FontSize = 9, FontWeight = FontWeights.Bold, HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
            lyrHdr.Children.Add(_lyricsBadgeTxt);
            Grid.SetRow(lyrHdr, 0);
            lyrInner.Children.Add(lyrHdr);

            _lyricsStack = new StackPanel();
            _lyricsScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = _lyricsStack };
            Grid.SetRow(_lyricsScroll, 1);
            lyrInner.Children.Add(_lyricsScroll);
            _lyricsContainer.Child = lyrInner;
            Grid.SetRow(_lyricsContainer, 1);
            root.Children.Add(_lyricsContainer);

            return root;
        }

        private Border MakeVectorBtn(string pathData, double size, Action onClick)
        {
            var b = new Border
            {
                Width = 28, Height = 28, CornerRadius = new CornerRadius(14),
                Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand,
                Child = Icons.MakeFillIcon(pathData, ColText, size)
            };
            b.MouseEnter += (s, e) => b.Background = Brush(ColElevated);
            b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
            b.MouseLeftButtonDown += (s, e) => { e.Handled = true; _lastInteractionUtc = DateTime.UtcNow; onClick(); };
            return b;
        }

        private Grid BuildTimerPanel()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var top = new Grid { VerticalAlignment = VerticalAlignment.Center };
            _timerDisplayTxt = new TextBlock { Text = "00:00", Foreground = Brush(ColText), FontSize = 40, FontWeight = FontWeights.Bold };
            var rStack = new StackPanel { HorizontalAlignment = System.Windows.HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            rStack.Children.Add(new TextBlock { Text = "Focus Timer", Foreground = Brush(ColSky), FontSize = 13, FontWeight = FontWeights.SemiBold, HorizontalAlignment = System.Windows.HorizontalAlignment.Right });
            _timerStatusTxt = new TextBlock { Text = "Pick a preset", Foreground = Brush(ColSub), FontSize = 11.5, HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
            rStack.Children.Add(_timerStatusTxt);
            top.Children.Add(_timerDisplayTxt); top.Children.Add(rStack);
            Grid.SetRow(top, 0); g.Children.Add(top);

            var btns = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            for (int i = 0; i < 5; i++) btns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var b5 = MakePillButton("5m", () => StartTimer(5), ColElevated, ColText, 11.5, 10, 34);
            var b15 = MakePillButton("15m", () => StartTimer(15), ColElevated, ColText, 11.5, 10, 34);
            var b25 = MakePillButton("25m", () => StartTimer(25), ColElevated, ColText, 11.5, 10, 34);
            var bTog = MakePillButton("Resume", ToggleTimer, ColAccent, Colors.White, 11.5, 10, 34);
            _timerToggleTxt = (TextBlock)bTog.Child;
            var bRst = MakePillButton("Reset", ResetTimer, ColElevated, ColRed, 11.5, 10, 34);
            Border[] arr = { b5, b15, b25, bTog, bRst };
            for (int i = 0; i < 5; i++) { arr[i].Margin = new Thickness(i == 0 ? 0 : 4, 0, i == 4 ? 0 : 4, 0); Grid.SetColumn(arr[i], i); btns.Children.Add(arr[i]); }
            Grid.SetRow(btns, 1); g.Children.Add(btns);
            return g;
        }

        private Grid BuildScreenTimePanel()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var hdrCard = MakeClayCard(new Thickness(14, 10, 14, 10), 16, new Thickness(0, 0, 0, 10));
            var hdr = new Grid();
            hdr.Children.Add(new TextBlock { Text = "TOTAL SCREEN TIME HARI INI", Foreground = Brush(ColSub), FontSize = 10.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
            _screenTimeTotalTxt = new TextBlock { Text = "0m", Foreground = Brush(ColSky), FontSize = 20, FontWeight = FontWeights.Bold, HorizontalAlignment = System.Windows.HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            hdr.Children.Add(_screenTimeTotalTxt);
            hdrCard.Child = hdr;
            Grid.SetRow(hdrCard, 0);
            g.Children.Add(hdrCard);

            var appsCard = MakeClayCard(new Thickness(12, 8, 12, 8), 16);
            _screenTimeAppsStack = new StackPanel();
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = _screenTimeAppsStack };
            appsCard.Child = scroll;
            Grid.SetRow(appsCard, 1);
            g.Children.Add(appsCard);
            return g;
        }

        private Grid BuildRemindersPanel()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var formBox = MakeClayCard(new Thickness(10, 8, 10, 8), 16, new Thickness(0, 0, 0, 8));
            var formStack = new StackPanel();

            bool isIntervalMode = true;
            bool isSecondsUnit = false;
            string[] soundModes = { "Chime", "Alert", "Ping", "Silent", "Custom" };
            int soundIdx = 0;
            string customSoundPath = "";

            var row1 = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var tbTitle = new System.Windows.Controls.TextBox
            {
                Text = "Minum Air",
                FontSize = 11.5,
                Foreground = Brush(ColText),
                Background = Brush(ColElevated),
                BorderBrush = Brush(ColBorder),
                BorderThickness = new Thickness(1),
                CaretBrush = Brush(ColText),
                Padding = new Thickness(8, 4, 8, 4),
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
                ToolTip = "Judul pengingat"
            };
            Grid.SetColumn(tbTitle, 0);
            row1.Children.Add(tbTitle);

            var tbVal = new System.Windows.Controls.TextBox
            {
                Text = "30",
                Width = 44,
                FontSize = 11.5,
                Foreground = Brush(ColText),
                Background = Brush(ColElevated),
                BorderBrush = Brush(ColBorder),
                BorderThickness = new Thickness(1),
                CaretBrush = Brush(ColText),
                Padding = new Thickness(6, 4, 6, 4),
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
                ToolTip = "Nilai interval atau jam (HH:mm)"
            };

            Border btnUnit = null;
            btnUnit = MakePillButton("Menit", delegate
            {
                isSecondsUnit = !isSecondsUnit;
                ((TextBlock)btnUnit.Child).Text = isSecondsUnit ? "Detik" : "Menit";
            }, ColElevated, ColSky, 10.5, 10, 26);
            btnUnit.Width = 54;
            btnUnit.Margin = new Thickness(0, 0, 6, 0);

            Border btnMode = null;
            btnMode = MakePillButton("Interval", delegate
            {
                isIntervalMode = !isIntervalMode;
                ((TextBlock)btnMode.Child).Text = isIntervalMode ? "Interval" : "Jam";
                if (isIntervalMode)
                {
                    tbVal.Text = "30";
                    tbVal.Width = 44;
                    btnUnit.Visibility = Visibility.Visible;
                }
                else
                {
                    tbVal.Text = DateTime.Now.AddMinutes(5).ToString("HH:mm");
                    tbVal.Width = 58;
                    btnUnit.Visibility = Visibility.Collapsed;
                }
            }, ColElevated, ColText, 10.5, 10, 26);
            btnMode.Width = 64;
            btnMode.Margin = new Thickness(0, 0, 6, 0);

            Grid.SetColumn(btnMode, 1);
            Grid.SetColumn(tbVal, 2);
            Grid.SetColumn(btnUnit, 3);
            row1.Children.Add(btnMode);
            row1.Children.Add(tbVal);
            row1.Children.Add(btnUnit);
            formStack.Children.Add(row1);

            var row2 = new Grid();
            row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row2.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var soundPanel = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Border btnSound = null;
            btnSound = MakePillButton("Suara: Chime", delegate
            {
                soundIdx = (soundIdx + 1) % soundModes.Length;
                string label = soundModes[soundIdx];
                if (label == "Custom" && !string.IsNullOrEmpty(customSoundPath))
                    label = System.IO.Path.GetFileNameWithoutExtension(customSoundPath);
                ((TextBlock)btnSound.Child).Text = "Suara: " + label;
            }, ColElevated, ColText, 10.5, 10, 26);
            btnSound.Margin = new Thickness(0, 0, 6, 0);

            var btnUpload = MakePillButton("Audio...", delegate
            {
                var dlg = new Microsoft.Win32.OpenFileDialog();
                dlg.Filter = "Audio Files (*.wav;*.mp3;*.wma)|*.wav;*.mp3;*.wma|All Files (*.*)|*.*";
                dlg.Title = "Pilih Suara Notifikasi";
                if (dlg.ShowDialog() == true)
                {
                    customSoundPath = dlg.FileName;
                    soundIdx = 4; // Custom
                    ((TextBlock)btnSound.Child).Text = "Suara: " + System.IO.Path.GetFileNameWithoutExtension(customSoundPath);
                }
            }, ColElevated, ColSky, 10.5, 10, 26);
            btnUpload.Margin = new Thickness(0, 0, 6, 0);

            var btnTest = MakePillButton("Tes", delegate
            {
                ReminderService.PlaySound(soundModes[soundIdx], customSoundPath);
            }, ColElevated, ColSub, 10.5, 10, 26);
            btnTest.Width = 42;

            soundPanel.Children.Add(btnSound);
            soundPanel.Children.Add(btnUpload);
            soundPanel.Children.Add(btnTest);
            Grid.SetColumn(soundPanel, 0);
            row2.Children.Add(soundPanel);

            var lblErr = new TextBlock
            {
                Foreground = Brush(ColRed),
                FontSize = 10,
                Margin = new Thickness(0, 4, 0, 0),
                Visibility = Visibility.Collapsed
            };

            var btnAdd = MakePillButton("+ Tambah", delegate
            {
                lblErr.Visibility = Visibility.Collapsed;
                string title = (tbTitle.Text ?? "").Trim();
                if (string.IsNullOrEmpty(title)) title = "Pengingat";

                int intervalVal = 30;
                string targetTime = "09:00";
                if (isIntervalMode)
                {
                    if (!int.TryParse((tbVal.Text ?? "").Trim(), out intervalVal) || intervalVal <= 0)
                    {
                        lblErr.Text = "Interval harus angka > 0";
                        lblErr.Visibility = Visibility.Visible;
                        return;
                    }
                }
                else
                {
                    TimeSpan parsed;
                    if (!TimeSpan.TryParseExact((tbVal.Text ?? "").Trim(), "hh\\:mm", System.Globalization.CultureInfo.InvariantCulture, out parsed))
                    {
                        lblErr.Text = "Format jam harus HH:mm (contoh 14:30)";
                        lblErr.Visibility = Visibility.Visible;
                        return;
                    }
                    targetTime = string.Format("{0:D2}:{1:D2}", parsed.Hours, parsed.Minutes);
                }

                string st = soundModes[soundIdx];
                if (st == "Custom" && string.IsNullOrEmpty(customSoundPath))
                {
                    lblErr.Text = "Pilih file audio dahulu untuk mode Custom";
                    lblErr.Visibility = Visibility.Visible;
                    return;
                }

                _reminderService.Add(new ReminderItem
                {
                    Title = title,
                    Enabled = true,
                    Mode = isIntervalMode ? "Interval" : "Time",
                    IntervalValue = intervalVal,
                    IntervalUnit = isSecondsUnit ? "Seconds" : "Minutes",
                    TargetTime = targetTime,
                    SoundType = st,
                    CustomSoundPath = customSoundPath
                });
                RefreshRemindersUI();
            }, ColAccent, Colors.White, 10.5, 12, 26);
            Grid.SetColumn(btnAdd, 1);
            row2.Children.Add(btnAdd);

            formStack.Children.Add(row2);
            formStack.Children.Add(lblErr);
            formBox.Child = formStack;
            Grid.SetRow(formBox, 0);
            g.Children.Add(formBox);

            var listBox = MakeClayCard(new Thickness(8), 16);
            _remindersListStack = new StackPanel();
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = _remindersListStack };
            listBox.Child = scroll;
            Grid.SetRow(listBox, 1);
            g.Children.Add(listBox);

            RefreshRemindersUI();
            return g;
        }

        private void RefreshRemindersUI()
        {
            if (_remindersListStack == null || _reminderService == null) return;
            _lastReminderVersion = _reminderService.Version;
            _remindersListStack.Children.Clear();

            var items = _reminderService.GetAll();
            if (items.Count == 0)
            {
                _remindersListStack.Children.Add(new TextBlock
                {
                    Text = "Belum ada pengingat. Tambahkan di atas.",
                    Foreground = Brush(ColMuted),
                    FontSize = 11,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    Margin = new Thickness(0, 20, 0, 20)
                });
                return;
            }

            foreach (var rem in items)
            {
                ReminderItem current = rem;
                var row = new Border
                {
                    Background = Brush(ColElevated),
                    BorderBrush = Brush(ColBorder),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(10, 6, 8, 6),
                    Margin = new Thickness(0, 0, 0, 5)
                };

                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                info.Children.Add(new TextBlock
                {
                    Text = current.Title,
                    Foreground = Brush(current.Enabled ? ColText : ColMuted),
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                info.Children.Add(new TextBlock
                {
                    Text = current.GetScheduleSummary() + " • " + current.GetSoundSummary(),
                    Foreground = Brush(ColSub),
                    FontSize = 10,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                Grid.SetColumn(info, 0);
                grid.Children.Add(info);

                var btns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var bTog = MakePillButton(
                    current.Enabled ? "Aktif" : "Mati",
                    delegate { _reminderService.Toggle(current.Id); RefreshRemindersUI(); },
                    current.Enabled ? Color.FromArgb(65, 16, 185, 129) : ColCard,
                    current.Enabled ? ColGreen : ColMuted,
                    10, 8, 22);
                bTog.Margin = new Thickness(0, 0, 5, 0);

                var bDel = MakePillButton(
                    "Hapus",
                    delegate { _reminderService.Remove(current.Id); RefreshRemindersUI(); },
                    Color.FromArgb(55, 244, 63, 94),
                    ColRed,
                    10, 8, 22);

                btns.Children.Add(bTog);
                btns.Children.Add(bDel);
                Grid.SetColumn(btns, 1);
                grid.Children.Add(btns);

                row.Child = grid;
                _remindersListStack.Children.Add(row);
            }
        }

        private Grid BuildNotifPanel()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var hdr = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            var leftHdr = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            leftHdr.Children.Add(new TextBlock { Text = "DAFTAR NOTIFIKASI", Foreground = Brush(ColSub), FontSize = 10.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            _notifAccessTxt = new TextBlock { Text = "Windows: Checking", Foreground = Brush(ColMuted), FontSize = 10, VerticalAlignment = VerticalAlignment.Center };
            leftHdr.Children.Add(_notifAccessTxt);
            hdr.Children.Add(leftHdr);

            var rightHdr = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
            _notifPermBtn = MakePillButton("Izin Notif", () => { try { System.Diagnostics.Process.Start("ms-settings:privacy-notifications"); } catch { } }, ColElevated, ColSky, 10, 8, 22);
            _notifPermBtn.Width = 72; _notifPermBtn.Margin = new Thickness(0, 0, 6, 0);
            _notifPermBtn.Visibility = Visibility.Collapsed;
            var clearBtn = MakePillButton("Hapus Semua", () => { _notificationService.ClearHistory(); RefreshNotifListUI(); }, ColElevated, ColRed, 10, 8, 22);
            clearBtn.Width = 86;
            rightHdr.Children.Add(_notifPermBtn);
            rightHdr.Children.Add(clearBtn);
            hdr.Children.Add(rightHdr);
            Grid.SetRow(hdr, 0);
            g.Children.Add(hdr);

            var listBox = MakeClayCard(new Thickness(8), 16);
            _notifListStack = new StackPanel();
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = _notifListStack };
            listBox.Child = scroll;
            Grid.SetRow(listBox, 1);
            g.Children.Add(listBox);

            return g;
        }

        private Grid BuildClipPanel()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _clipPreviewTxt = new TextBlock { Text = "(Clipboard is empty)", Foreground = Brush(ColSub), FontSize = 12, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            var box = MakeClayCard(new Thickness(14, 10, 14, 10), 16);
            box.Child = _clipPreviewTxt;
            Grid.SetRow(box, 0); g.Children.Add(box);

            var btns = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            btns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var bCopy = MakePillButton("Copy Current Time", () => { try { System.Windows.Clipboard.SetText(DateTime.Now.ToString("HH:mm:ss")); } catch { } }, ColAccent, Colors.White, 11.5, 10, 34);
            bCopy.Margin = new Thickness(0, 0, 4, 0);
            var bClr = MakePillButton("Clear Clipboard", () => { try { System.Windows.Clipboard.Clear(); } catch { } }, ColElevated, ColRed, 11.5, 10, 34);
            bClr.Margin = new Thickness(4, 0, 0, 0);
            Grid.SetColumn(bCopy, 0); Grid.SetColumn(bClr, 1);
            btns.Children.Add(bCopy); btns.Children.Add(bClr);
            Grid.SetRow(btns, 1); g.Children.Add(btns);
            return g;
        }

        private Grid BuildAudioPanel()
        {
            var g = new Grid { Visibility = Visibility.Collapsed };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Master Volume Card
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Per-App Mixer

            // Top Card: Master Volume (Semua Aplikasi)
            var masterCard = MakeClayCard(new Thickness(12, 10, 12, 10), 16, new Thickness(0, 0, 0, 10));
            var mStack = new StackPanel();

            var top = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            top.Children.Add(new TextBlock { Text = "SEMUA APLIKASI (MASTER)", Foreground = Brush(ColSub), FontSize = 10, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
            _audioVolPctTxt = new TextBlock { Text = "50%", Foreground = Brush(ColSky), FontSize = 11.5, FontWeight = FontWeights.Bold, HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
            top.Children.Add(_audioVolPctTxt);
            mStack.Children.Add(top);

            var slRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            slRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            slRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _audioMasterMuteTxt = new TextBlock { Text = "🔊", Foreground = Brush(ColText), FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Cursor = System.Windows.Input.Cursors.Hand, Margin = new Thickness(0, 0, 8, 0) };
            _audioMasterMuteTxt.MouseLeftButtonDown += (s, e) => { e.Handled = true; _lastInteractionUtc = DateTime.UtcNow; AudioService.ToggleMute(); };
            _audioVolSlider = new Slider { Minimum = 0, Maximum = 100, Value = AudioService.GetMasterVolume() * 100.0, VerticalAlignment = VerticalAlignment.Center, Cursor = System.Windows.Input.Cursors.Hand };
            _audioVolSlider.ValueChanged += (s, e) => { if (!_suppressVolEvent) AudioService.SetMasterVolume((float)(e.NewValue / 100.0)); };
            Grid.SetColumn(_audioMasterMuteTxt, 0); Grid.SetColumn(_audioVolSlider, 1);
            slRow.Children.Add(_audioMasterMuteTxt); slRow.Children.Add(_audioVolSlider);
            mStack.Children.Add(slRow);

            var track = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Brush(ColElevated) };
            _audioPeakFill = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = new LinearGradientBrush(ColAccent, ColSky, 0), HorizontalAlignment = System.Windows.HorizontalAlignment.Left, Width = 8 };
            track.Child = _audioPeakFill;
            mStack.Children.Add(track);
            masterCard.Child = mStack;
            Grid.SetRow(masterCard, 0);
            g.Children.Add(masterCard);

            // Bottom Card: Per-App Volume Mixer
            var appsCard = MakeClayCard(new Thickness(10, 8, 10, 8), 16);
            var appsGrid = new Grid();
            appsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            appsGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var aHdr = new Grid { Margin = new Thickness(2, 0, 2, 6) };
            aHdr.Children.Add(new TextBlock { Text = "VOLUME PER APLIKASI", Foreground = Brush(ColMuted), FontSize = 9.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
            var refBtn = MakePillButton("Refresh", () => RefreshAudioAppsUI(true), ColElevated, ColSky, 9.5, 7, 20);
            refBtn.Width = 58; refBtn.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
            aHdr.Children.Add(refBtn);
            Grid.SetRow(aHdr, 0);
            appsGrid.Children.Add(aHdr);

            _audioAppsStack = new StackPanel();
            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = _audioAppsStack };
            Grid.SetRow(scroll, 1);
            appsGrid.Children.Add(scroll);
            appsCard.Child = appsGrid;
            Grid.SetRow(appsCard, 1);
            g.Children.Add(appsCard);

            return g;
        }

        private void RefreshAudioAppsUI(bool force = false)
        {
            if (_isDraggingAppVol && !force) return;
            if (!force && (DateTime.UtcNow - _lastAudioAppsRefresh).TotalSeconds < 1.5) return;
            _lastAudioAppsRefresh = DateTime.UtcNow;

            var sessions = AudioService.GetAppSessions();
            _audioAppsStack.Children.Clear();
            if (sessions.Count == 0)
            {
                _audioAppsStack.Children.Add(new TextBlock { Text = "Belum ada aplikasi yang memutar audio.", Foreground = Brush(ColMuted), FontSize = 11.5, Margin = new Thickness(4, 8, 4, 4) });
                return;
            }

            foreach (var sess in sessions)
            {
                var row = new Border { Background = Brush(ColElevated), BorderBrush = Brush(ColBorder), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 5, 10, 5), Margin = new Thickness(0, 0, 0, 6) };
                var rg = new Grid();
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Icon
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) }); // Name
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Mute
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Slider
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) }); // Pct

                var icoBox = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(6), Background = Brush(ColCard), Margin = new Thickness(0, 0, 8, 0), ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center };
                if (sess.Icon != null)
                    icoBox.Child = new Image { Source = sess.Icon, Stretch = Stretch.UniformToFill };
                else
                    icoBox.Child = new TextBlock { Text = sess.AppName.Substring(0, 1).ToUpperInvariant(), Foreground = Brush(ColSky), FontSize = 10, FontWeight = FontWeights.Bold, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

                var nameTxt = new TextBlock { Text = (sess.IsActive ? "● " : "") + sess.AppName, Foreground = Brush(sess.IsActive ? ColText : ColSub), FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 6, 0) };

                string key = sess.Key;
                var muteTxt = new TextBlock { Text = sess.IsMuted ? "🔇" : "🔊", Foreground = Brush(sess.IsMuted ? ColRed : ColSub), FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Cursor = System.Windows.Input.Cursors.Hand, Margin = new Thickness(0, 0, 6, 0) };
                muteTxt.MouseLeftButtonDown += (s, e) =>
                {
                    e.Handled = true;
                    _lastInteractionUtc = DateTime.UtcNow;
                    AudioService.ToggleAppMute(key);
                    RefreshAudioAppsUI(true);
                };

                var pctTxt = new TextBlock { Text = ((int)Math.Round(sess.Volume * 100)) + "%", Foreground = Brush(ColSub), FontSize = 10.5, FontWeight = FontWeights.Bold, HorizontalAlignment = System.Windows.HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };

                var sl = new Slider { Minimum = 0, Maximum = 100, Value = sess.Volume * 100.0, VerticalAlignment = VerticalAlignment.Center, Cursor = System.Windows.Input.Cursors.Hand };
                sl.PreviewMouseLeftButtonDown += (s, e) => { _isDraggingAppVol = true; _lastInteractionUtc = DateTime.UtcNow; };
                sl.PreviewMouseLeftButtonUp += (s, e) => { _isDraggingAppVol = false; _lastInteractionUtc = DateTime.UtcNow; };
                sl.ValueChanged += (s, e) =>
                {
                    _lastInteractionUtc = DateTime.UtcNow;
                    pctTxt.Text = ((int)Math.Round(e.NewValue)) + "%";
                    AudioService.SetAppVolume(key, (float)(e.NewValue / 100.0));
                };

                Grid.SetColumn(icoBox, 0); Grid.SetColumn(nameTxt, 1); Grid.SetColumn(muteTxt, 2); Grid.SetColumn(sl, 3); Grid.SetColumn(pctTxt, 4);
                rg.Children.Add(icoBox); rg.Children.Add(nameTxt); rg.Children.Add(muteTxt); rg.Children.Add(sl); rg.Children.Add(pctTxt);
                row.Child = rg;
                _audioAppsStack.Children.Add(row);
            }
        }

        private void BuildContextMenu()
        {
            var cm = new System.Windows.Controls.ContextMenu();
            Action<string, Action> add = (txt, act) => { var mi = new System.Windows.Controls.MenuItem { Header = txt }; mi.Click += (s, e) => act(); cm.Items.Add(mi); };
            add("Buka Pengaturan...", () => { var h = OpenSettingsRequested; if (h != null) h(); });
            add("Expand / Collapse", () => { if (_state == "expanded") Collapse(true); else SetState("expanded"); });
            add("Ganti Mode (Dynamic Island / Notch iPhone)", () =>
            {
                _settings.island_mode = _settings.island_mode == "notch" ? "island" : "notch";
                _settings.Save();
                ApplySettingsFromWindow();
                var su = SettingsUpdated; if (su != null) su();
            });
            add("Sembunyikan Dynamic Island", () =>
            {
                _settings.island_visible = false;
                _settings.Save();
                ApplySettingsFromWindow();
                var su = SettingsUpdated; if (su != null) su();
            });
            cm.Items.Add(new Separator());
            add("Keluar", () => { _settings.Save(); System.Windows.Application.Current.Shutdown(); });
            ContextMenu = cm;
        }

        public void TriggerTestAlert()
        {
            ShowAlert("NekoBar", "Notifikasi & pengaturan berjalan mulus!", ColGreen);
        }

        public void ApplySettingsFromWindow()
        {
            Topmost = _settings.always_on_top;
            if (!_settings.island_visible)
            {
                Hide();
            }
            else if (!_isHiddenFs)
            {
                Show();
            }
            UpdateWindowAnchor();
            ApplyTheme();
            RefreshTargets();
            PollSystem();
        }

        public void ApplyTheme()
        {
            var t = Themes.Get(_settings.theme);
            _currentTheme = t;

            var bgBrush = new LinearGradientBrush(t.BgTop, t.BgBot, new Point(0, 0), new Point(1, 1));
            bgBrush.Freeze();
            _shell.Background = bgBrush;
            _shell.BorderBrush = Brush(t.Border);

            var ff = new FontFamily(t.FontName);
            System.Windows.Documents.TextElement.SetFontFamily(_rootGrid, ff);

            if (t.Key == "NeoBrutalism")
            {
                _navPillContainer.Background = Brush(t.NavPillBg);
                _navPillContainer.BorderBrush = Brush(t.Border);
                _navPillContainer.BorderThickness = new Thickness(2);
                _navPillContainer.Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Colors.Black, BlurRadius = 0, ShadowDepth = 3, Direction = 315, Opacity = 1.0
                };
                _navActiveIndicator.Background = Brush(t.ActivePill);
                _navActiveIndicator.BorderBrush = Brush(t.Border);
                _navActiveIndicator.BorderThickness = new Thickness(1.5);
            }
            else
            {
                _navPillContainer.Background = MakeClayGradient(t.NavPillBg, 1.08, 0.90);
                _navPillContainer.BorderBrush = MakeClayBorderBrush(46, 18);
                _navPillContainer.BorderThickness = new Thickness(1);
                _navPillContainer.Effect = null;
                _navActiveIndicator.Background = MakeClayGradient(t.ActivePill, 1.02, 0.92);
                _navActiveIndicator.BorderThickness = new Thickness(0);
            }

            _compactDot.Fill = Brush(t.Accent2);
            for (int i = 0; i < _visBars.Length; i++)
                _visBars[i].Fill = Brush(i % 2 == 0 ? t.Accent : t.Accent2);
            for (int i = 0; i < _musicEqBars.Length; i++)
                _musicEqBars[i].Fill = Brush(i < 5 ? t.Accent : t.Accent2);

            var progBrush = new LinearGradientBrush(t.Accent, t.Accent2, 0);
            progBrush.Freeze();
            _musicProgFill.Background = progBrush;
            _audioPeakFill.Background = progBrush;

            UpdateVisibility();
        }

        // ------------------------------------------------------------------
        // State, Auto-Fit Height & Navigation Sliding
        // ------------------------------------------------------------------
        public void SetPosition(string px, string py)
        {
            if (px != null) _settings.position_x = px;
            if (py != null) _settings.position_y = py;
            _settings.Save();
            UpdateWindowAnchor();
            RefreshTargets();
            var su = SettingsUpdated; if (su != null) su();
        }

        private void UpdateWindowAnchor()
        {
            Rect work = SystemParameters.WorkArea;
            bool isNotch = _settings.island_mode == "notch";
            double m = isNotch ? 0 : _settings.edge_margin;
            double bt = _settings.theme == "NeoBrutalism" ? 2.5 : 1.0;
            _shell.BorderThickness = isNotch
                ? (_settings.position_y == "bottom" ? new Thickness(bt, bt, bt, 0) : new Thickness(bt, 0, bt, bt))
                : new Thickness(bt);

            if (_settings.position_x == "left")
            {
                _shell.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
                Left = work.Left + m;
            }
            else if (_settings.position_x == "right")
            {
                _shell.HorizontalAlignment = System.Windows.HorizontalAlignment.Right;
                Left = Math.Max(work.Left, work.Right - HOST_W - m);
            }
            else
            {
                _shell.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
                Left = work.Left + (work.Width - HOST_W) / 2.0;
            }

            if (_settings.position_y == "bottom")
            {
                _shell.VerticalAlignment = VerticalAlignment.Bottom;
                Top = Math.Max(work.Top, work.Bottom - HOST_H - m);
            }
            else
            {
                _shell.VerticalAlignment = VerticalAlignment.Top;
                Top = work.Top + m;
            }
        }

        private void SwitchTab(string tab)
        {
            _activeTab = tab;
            int idx = Array.IndexOf(_navIds, tab);
            if (idx >= 0) _tgtNavX = idx * 32.0 + 2.0;
            _contentOpacity = 0.25;
            if (tab == "Reminders") RefreshRemindersUI();
            RefreshTargets();
            UpdateVisibility();
        }

        private void ToggleLyrics()
        {
            _showLyrics = !_showLyrics;
            _lyricsContainer.Visibility = _showLyrics ? Visibility.Visible : Visibility.Collapsed;
            _lyricsBtn.Background = Brush(_showLyrics ? ColAccent : ColElevated);
            ((TextBlock)_lyricsBtn.Child).Foreground = Brush(_showLyrics ? Colors.White : ColSub);
            RefreshTargets();
        }

        private void SetState(string s)
        {
            if (s != _state) _contentOpacity = 0.25;
            _state = s;
            if (s == "expanded") _lastInteractionUtc = DateTime.UtcNow;
            RefreshTargets();
            UpdateVisibility();
        }

        private void Collapse(bool suppressHover = false)
        {
            if (_state == "expanded")
            {
                if (suppressHover && _isHovered) _hoverSuppressUntilLeave = true;
                SetState((_isHovered && !_hoverSuppressUntilLeave) ? "hover" : "compact");
            }
        }

        private double GetIdealExpandedHeight()
        {
            if (_activeTab == "Music") return _showLyrics ? 382 : 232;
            if (_activeTab == "Home") return 212;
            if (_activeTab == "Timer") return 218;
            if (_activeTab == "Reminders") return 328;
            if (_activeTab == "ScreenTime") return 300;
            if (_activeTab == "Notif") return 290;
            if (_activeTab == "Clip") return 218;
            if (_activeTab == "Audio") return 312;
            return 232;
        }

        private void RefreshTargets()
        {
            if (_state == "compact")
            {
                bool hasLyric = _currentMedia.HasMedia && !string.IsNullOrEmpty(_activeLyricLine);
                _tgtW = _currentMedia.HasMedia ? Math.Max(_settings.compact_width, hasLyric ? 340 : 300) : _settings.compact_width;
                _tgtH = _settings.compact_height;
            }
            else if (_state == "hover")
            {
                bool hasLyric = _currentMedia.HasMedia && !string.IsNullOrEmpty(_activeLyricLine);
                _tgtW = Math.Max(_currentMedia.HasMedia ? (hasLyric ? 360 : 330) : _settings.compact_width + 36, 264);
                _tgtH = Math.Max(_settings.compact_height + 6, 42);
            }
            else if (_state == "alert")
            {
                _tgtW = 350;
                _tgtH = 56;
            }
            else
            {
                _tgtW = Math.Max(580, _settings.expanded_width);
                _tgtH = GetIdealExpandedHeight();
                _expandedView.Width = _tgtW - 2;
                _expandedView.Height = _tgtH;
            }
            _tgtR = Math.Min(_settings.border_radius, _tgtH / 2.0);
        }

        private void UpdateVisibility()
        {
            _compactView.Visibility = (_state == "compact" || _state == "hover") ? Visibility.Visible : Visibility.Collapsed;
            _alertView.Visibility = _state == "alert" ? Visibility.Visible : Visibility.Collapsed;
            _expandedView.Visibility = _state == "expanded" ? Visibility.Visible : Visibility.Collapsed;

            _panelHome.Visibility = _activeTab == "Home" ? Visibility.Visible : Visibility.Collapsed;
            _panelMusic.Visibility = _activeTab == "Music" ? Visibility.Visible : Visibility.Collapsed;
            _panelTimer.Visibility = _activeTab == "Timer" ? Visibility.Visible : Visibility.Collapsed;
            _panelReminders.Visibility = _activeTab == "Reminders" ? Visibility.Visible : Visibility.Collapsed;
            _panelScreenTime.Visibility = _activeTab == "ScreenTime" ? Visibility.Visible : Visibility.Collapsed;
            _panelNotif.Visibility = _activeTab == "Notif" ? Visibility.Visible : Visibility.Collapsed;
            _panelClip.Visibility = _activeTab == "Clip" ? Visibility.Visible : Visibility.Collapsed;
            _panelAudio.Visibility = _activeTab == "Audio" ? Visibility.Visible : Visibility.Collapsed;

            _navTitleTxt.Text = _activeTab;
            Color actIconCol = _currentTheme != null ? _currentTheme.ActiveIcon : Color.FromRgb(15, 23, 42);
            for (int i = 0; i < _navIds.Length; i++)
            {
                bool active = _activeTab == _navIds[i];
                _navPaths[i].Stroke = Brush(active ? actIconCol : ColMuted);
            }
        }

        // ------------------------------------------------------------------
        // Lyrics UI
        // ------------------------------------------------------------------
        private void RefreshLyricsForMedia(MediaInfo info)
        {
            if (!info.HasMedia)
            {
                _activeLyricLine = "";
                if (_currentLyricsKey != "") { _currentLyricsKey = ""; _currentLyrics = null; RenderLyricsPanel(null, "IDLE", false); }
                return;
            }

            string key = (info.Artist ?? "") + "|" + (info.Title ?? "");
            if (key != _currentLyricsKey)
            {
                _currentLyricsKey = key; _currentLyrics = null; _activeLyricIndex = -1; _activeLyricLine = "";
                _mediaTrackStartUtc = DateTime.UtcNow;
                RenderLyricsPanel(null, "MENCARI...", true);

                var res = _lyricsService.GetOrFetch(info.Artist, info.Title, () =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (_currentLyricsKey == key)
                        {
                            _currentLyrics = _lyricsService.GetOrFetch(info.Artist, info.Title, null);
                            RenderLyricsPanel(_currentLyrics, null, false);
                        }
                    }));
                });
                if (res != null) { _currentLyrics = res; RenderLyricsPanel(res, null, false); }
            }

            // Use player position when reported, otherwise fall back to elapsed playback time
            TimeSpan effectivePos = info.Position;
            if (effectivePos <= TimeSpan.Zero && info.Duration <= TimeSpan.Zero && info.IsPlaying)
            {
                effectivePos = DateTime.UtcNow - _mediaTrackStartUtc;
            }

            if (_currentLyrics != null && _currentLyrics.Found)
            {
                double compactW = Math.Max(_settings.compact_width, 340);
                double availPx = Math.Max(110.0, compactW - 145.0);

                if (_currentLyrics.IsSynced && _currentLyrics.Lines.Count > 0)
                {
                    int activeIdx = -1;
                    for (int i = 0; i < _currentLyrics.Lines.Count; i++)
                    {
                        if (_currentLyrics.Lines[i].Time <= effectivePos + TimeSpan.FromMilliseconds(350)) activeIdx = i;
                        else break;
                    }
                    if (activeIdx < 0) activeIdx = 0;
                    string rawText = (_currentLyrics.Lines[activeIdx].Text ?? "").Trim();
                    var chunks = SplitLyricToFitWidth(rawText, availPx);
                    if (chunks.Count > 1)
                    {
                        TimeSpan curTime = _currentLyrics.Lines[activeIdx].Time;
                        TimeSpan nextTime = (activeIdx + 1 < _currentLyrics.Lines.Count)
                            ? _currentLyrics.Lines[activeIdx + 1].Time
                            : curTime + TimeSpan.FromSeconds(5);
                        double spanSecs = Math.Max(2.0, (nextTime - curTime).TotalSeconds);
                        double perChunk = spanSecs / chunks.Count;
                        double elapsedInLine = Math.Max(0.0, (effectivePos - curTime).TotalSeconds);
                        int chunkIdx = Math.Min(chunks.Count - 1, Math.Max(0, (int)(elapsedInLine / perChunk)));
                        _activeLyricLine = chunks[chunkIdx];
                    }
                    else
                    {
                        _activeLyricLine = chunks.Count == 1 ? chunks[0] : rawText;
                    }

                    if (activeIdx != _activeLyricIndex && _lyricLineBlocks.Count > 0)
                    {
                        _activeLyricIndex = activeIdx;
                        for (int i = 0; i < _lyricLineBlocks.Count; i++)
                        {
                            bool act = i == activeIdx;
                            _lyricLineBlocks[i].Foreground = Brush(act ? ColSky : ColMuted);
                            _lyricLineBlocks[i].FontWeight = act ? FontWeights.Bold : FontWeights.Normal;
                            _lyricLineBlocks[i].FontSize = act ? 13 : 11.5;
                        }
                        if (activeIdx >= 0 && activeIdx < _lyricLineBlocks.Count)
                        {
                            try { _lyricLineBlocks[activeIdx].BringIntoView(); } catch { }
                        }
                    }
                }
                else if (!string.IsNullOrWhiteSpace(_currentLyrics.PlainText))
                {
                    string[] rawLines = _currentLyrics.PlainText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    var clean = new List<string>();
                    foreach (var rl in rawLines)
                    {
                        string t = rl.Trim();
                        if (!string.IsNullOrEmpty(t))
                        {
                            var chunks = SplitLyricToFitWidth(t, availPx);
                            foreach (var ch in chunks) clean.Add(ch);
                        }
                    }
                    if (clean.Count > 0)
                    {
                        int idx;
                        if (info.Duration > TimeSpan.Zero && info.Position > TimeSpan.Zero)
                            idx = Math.Min(clean.Count - 1, Math.Max(0, (int)((effectivePos.TotalSeconds / info.Duration.TotalSeconds) * clean.Count)));
                        else
                            idx = Math.Max(0, (int)(effectivePos.TotalSeconds / 3.5)) % clean.Count;
                        _activeLyricLine = clean[idx];
                    }
                    else
                    {
                        _activeLyricLine = "";
                    }
                }
                else
                {
                    _activeLyricLine = "";
                }
            }
            else
            {
                _activeLyricLine = "";
            }
        }

        private static double MeasureCompactTextWidth(string text)
        {
            var ft = new FormattedText(
                text ?? "",
                System.Globalization.CultureInfo.CurrentUICulture,
                System.Windows.FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                12.5,
                Brushes.White);
            return ft.Width;
        }

        private static List<string> SplitLyricToFitWidth(string line, double maxPx)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(line)) return result;

            if (MeasureCompactTextWidth("♪ " + line) <= maxPx)
            {
                result.Add(line);
                return result;
            }

            string[] words = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string current = "";
            foreach (string w in words)
            {
                string candidate = string.IsNullOrEmpty(current) ? w : (current + " " + w);
                if (MeasureCompactTextWidth("♪ " + candidate) <= maxPx)
                {
                    current = candidate;
                }
                else
                {
                    if (!string.IsNullOrEmpty(current))
                    {
                        result.Add(current);
                        current = w;
                    }
                    else
                    {
                        // Single word longer than maxPx: split by characters
                        string part = "";
                        foreach (char c in w)
                        {
                            if (MeasureCompactTextWidth("♪ " + part + c) <= maxPx) part += c;
                            else
                            {
                                if (!string.IsNullOrEmpty(part)) result.Add(part);
                                part = c.ToString();
                            }
                        }
                        current = part;
                    }
                }
            }
            if (!string.IsNullOrEmpty(current)) result.Add(current);
            return result;
        }

        private void RenderLyricsPanel(LyricsResult res, string overrideBadge, bool loading)
        {
            _lyricsStack.Children.Clear();
            _lyricLineBlocks.Clear();
            _activeLyricIndex = -1;

            if (loading)
            {
                _lyricsBadgeTxt.Text = overrideBadge ?? "MENCARI...";
                _lyricsBadgeTxt.Foreground = Brush(ColAmber);
                _lyricsStack.Children.Add(new TextBlock { Text = "Mencari lirik lagu...", Foreground = Brush(ColMuted), FontSize = 11.5, Margin = new Thickness(0, 6, 0, 0) });
                return;
            }
            if (res == null || !res.Found)
            {
                _lyricsBadgeTxt.Text = overrideBadge ?? "TIDAK TERSEDIA";
                _lyricsBadgeTxt.Foreground = Brush(ColMuted);
                _lyricsStack.Children.Add(new TextBlock
                {
                    Text = string.IsNullOrEmpty(_currentLyricsKey) ? "Putar musik atau video untuk melihat lirik di sini." : "Lirik tidak tersedia untuk media ini.",
                    Foreground = Brush(ColMuted), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0)
                });
                return;
            }
            if (res.IsSynced)
            {
                _lyricsBadgeTxt.Text = "SYNCED";
                _lyricsBadgeTxt.Foreground = Brush(ColGreen);
                foreach (var line in res.Lines)
                {
                    var tb = new TextBlock { Text = line.Text, Foreground = Brush(ColMuted), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) };
                    _lyricLineBlocks.Add(tb);
                    _lyricsStack.Children.Add(tb);
                }
            }
            else
            {
                _lyricsBadgeTxt.Text = "LYRICS";
                _lyricsBadgeTxt.Foreground = Brush(ColSky);
                _lyricsStack.Children.Add(new TextBlock { Text = res.PlainText, Foreground = Brush(ColSub), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, LineHeight = 18 });
            }
        }

        // ------------------------------------------------------------------
        // Alerts, Timer & Polling
        // ------------------------------------------------------------------
        private void ShowAlert(string title, string subtitle, Color tone, System.Windows.Media.Imaging.BitmapImage logo = null, string appName = "Dynamic Island", bool recordHistory = true, double durationSeconds = 3.4, bool forceAlert = false)
        {
            if (logo != null)
            {
                _alertLogoImg.Source = logo;
                _alertLogoBorder.Visibility = Visibility.Visible;
                _alertIconBg.Visibility = Visibility.Collapsed;
            }
            else
            {
                _alertLogoBorder.Visibility = Visibility.Collapsed;
                _alertIconBg.Visibility = Visibility.Visible;
                _alertIconBg.Background = Brush(tone);
            }
            _alertTitleTxt.Text = title;
            _alertSubTxt.Text = subtitle;
            _alertUntil = DateTime.UtcNow.AddSeconds(durationSeconds);
            if (recordHistory)
            {
                _notificationService.AddInternalNotification(appName, title, subtitle, tone);
                RefreshNotifListUI();
            }
            if (forceAlert || _state != "expanded") SetState("alert");
        }

        private void RefreshScreenTimeUI()
        {
            _screenTimeTotalTxt.Text = ScreenTimeService.FormatDuration(_screenTimeService.TotalSeconds);
            _screenTimeAppsStack.Children.Clear();
            var topApps = _screenTimeService.GetTopApps(8);
            if (topApps.Count == 0)
            {
                _screenTimeAppsStack.Children.Add(new TextBlock { Text = "Belum ada aktivitas tercatat", Foreground = Brush(ColMuted), FontSize = 11.5, Margin = new Thickness(4, 8, 4, 4) });
                return;
            }
            foreach (var app in topApps)
            {
                var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var icoHost = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(6), Background = Brush(ColElevated), Margin = new Thickness(0, 0, 10, 0), ClipToBounds = true };
                if (app.Icon != null)
                    icoHost.Child = new Image { Source = app.Icon, Stretch = Stretch.UniformToFill };
                else
                    icoHost.Child = new TextBlock { Text = app.AppName.Substring(0, 1), Foreground = Brush(ColSky), FontSize = 11, FontWeight = FontWeights.Bold, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

                var nameStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                nameStack.Children.Add(new TextBlock { Text = app.AppName, Foreground = Brush(ColText), FontSize = 11.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                var barTrack = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Brush(ColElevated), Margin = new Thickness(0, 3, 0, 0), ClipToBounds = true };
                var barGrid = new Grid();
                double rFill = Math.Max(0.02, Math.Min(1.0, app.Ratio));
                barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(rFill, GridUnitType.Star) });
                barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0 - rFill, GridUnitType.Star) });
                var progBrush = new LinearGradientBrush(ColAccent, ColSky, 0);
                progBrush.Freeze();
                var fillB = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = progBrush };
                Grid.SetColumn(fillB, 0);
                barGrid.Children.Add(fillB);
                barTrack.Child = barGrid;
                nameStack.Children.Add(barTrack);

                int pct = (int)Math.Round(app.Ratio * 100);
                var durTxt = new TextBlock { Text = ScreenTimeService.FormatDuration(app.Seconds) + " (" + pct + "%)", Foreground = Brush(ColSub), FontSize = 11, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };

                Grid.SetColumn(icoHost, 0); Grid.SetColumn(nameStack, 1); Grid.SetColumn(durTxt, 2);
                row.Children.Add(icoHost); row.Children.Add(nameStack); row.Children.Add(durTxt);
                _screenTimeAppsStack.Children.Add(row);
            }
        }

        private void RefreshNotifListUI()
        {
            string st = _notificationService.AccessState;
            _notifAccessTxt.Text = st == "Allowed" ? "• Windows Live Aktif" : ("• Windows: " + st);
            _notifAccessTxt.Foreground = Brush(st == "Allowed" ? ColGreen : ColAmber);
            _notifPermBtn.Visibility = st == "Allowed" ? Visibility.Collapsed : Visibility.Visible;

            var items = _notificationService.GetHistory();
            _notifListStack.Children.Clear();
            if (items.Count == 0)
            {
                _notifListStack.Children.Add(new TextBlock { Text = "Belum ada notifikasi masuk.", Foreground = Brush(ColMuted), FontSize = 11.5, Margin = new Thickness(6, 10, 6, 6) });
                return;
            }
            foreach (var it in items)
            {
                var card = new Border { Background = Brush(ColElevated), BorderBrush = Brush(ColBorder), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 0, 0, 6) };
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var logoBox = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(8), Background = Brush(it.AppLogo != null ? ColCard : it.ToneColor), Margin = new Thickness(0, 0, 10, 0), ClipToBounds = true, VerticalAlignment = VerticalAlignment.Center };
                if (it.AppLogo != null)
                    logoBox.Child = new Image { Source = it.AppLogo, Stretch = Stretch.UniformToFill };
                else
                    logoBox.Child = new TextBlock { Text = string.IsNullOrEmpty(it.AppName) ? "!" : it.AppName.Substring(0, 1).ToUpperInvariant(), Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 12, HorizontalAlignment = System.Windows.HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

                var txtStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                var topLine = new Grid();
                topLine.Children.Add(new TextBlock { Text = it.Title, Foreground = Brush(ColText), FontSize = 11.5, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 44, 0) });
                topLine.Children.Add(new TextBlock { Text = it.Time.ToString("HH:mm"), Foreground = Brush(ColMuted), FontSize = 10, HorizontalAlignment = System.Windows.HorizontalAlignment.Right });
                txtStack.Children.Add(topLine);
                if (!string.IsNullOrWhiteSpace(it.Body))
                    txtStack.Children.Add(new TextBlock { Text = it.Body, Foreground = Brush(ColSub), FontSize = 10.5, TextTrimming = TextTrimming.CharacterEllipsis });

                Grid.SetColumn(logoBox, 0); Grid.SetColumn(txtStack, 1);
                g.Children.Add(logoBox); g.Children.Add(txtStack);
                card.Child = g;
                _notifListStack.Children.Add(card);
            }
        }

        private void StartTimer(int minutes) { _timerRemainingSecs = minutes * 60; _timerRunning = true; _lastTimerTick = DateTime.UtcNow; UpdateTimerUI(); }
        private void ToggleTimer() { if (_timerRemainingSecs <= 0) return; _timerRunning = !_timerRunning; _lastTimerTick = DateTime.UtcNow; UpdateTimerUI(); }
        private void ResetTimer() { _timerRunning = false; _timerRemainingSecs = 0; UpdateTimerUI(); }
        private void UpdateTimerUI()
        {
            _timerDisplayTxt.Text = string.Format("{0:00}:{1:00}", _timerRemainingSecs / 60, _timerRemainingSecs % 60);
            _timerDisplayTxt.Foreground = Brush(_timerRunning ? ColGreen : ColText);
            _timerStatusTxt.Text = _timerRunning ? "Running" : (_timerRemainingSecs > 0 ? "Paused" : "Pick a preset");
            _timerToggleTxt.Text = _timerRunning ? "Pause" : "Resume";
        }

        private void PollSystem()
        {
            DateTime now = DateTime.Now;
            string timeStr = now.ToString(_settings.show_seconds ? "HH:mm:ss" : "HH:mm");
            _homeClockTxt.Text = timeStr;
            _homeDateTxt.Text = now.ToString("dddd, dd MMM yyyy");

            // Close expanded menu if cursor is no longer over _shell (or after idle timeout)
            if (_state == "expanded" && !_isDragging && (ContextMenu == null || !ContextMenu.IsOpen))
            {
                if (!_shell.IsMouseOver)
                {
                    SetState("compact");
                }
                else if (_settings.auto_collapse_idle && (DateTime.UtcNow - _lastInteractionUtc).TotalSeconds >= _settings.idle_timeout_secs)
                {
                    Collapse(true);
                }
            }

            bool prevHasMedia = _currentMedia.HasMedia;
            _currentMedia = _mediaService.GetLatest();
            if (_currentMedia.HasMedia != prevHasMedia && _state != "expanded") RefreshTargets();

            PowerStatus ps = SystemInformation.PowerStatus;
            bool hasBatt = ps.BatteryChargeStatus != BatteryChargeStatus.NoSystemBattery;
            int pct = (int)Math.Round(ps.BatteryLifePercent * 100.0);
            bool plugged = ps.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
            _homeBattTxt.Text = hasBatt ? ("Battery: " + pct + "% (" + (plugged ? "Charging" : "On Battery") + ")") : "AC Power";
            _homeMediaTxt.Text = _currentMedia.HasMedia ? _currentMedia.Title : "No media playing";

            if (hasBatt)
            {
                if (_lastPlugged.HasValue && _lastPlugged.Value != plugged)
                {
                    if (plugged) ShowAlert("Sedang Mengisi Daya ⚡", "Baterai " + pct + "%", ColGreen, null, "Power");
                    else ShowAlert("Charger Dilepas", "Menggunakan baterai (" + pct + "%)", ColAmber, null, "Power");
                }
                _lastPlugged = plugged;
                if (!plugged && pct <= 15 && !_lowBattWarned) { _lowBattWarned = true; ShowAlert("Baterai Lemah", "Tersisa " + pct + "%", ColRed, null, "Power"); }
                else if (plugged || pct > 20) _lowBattWarned = false;
            }
            _compactChargeIcon.Visibility = (hasBatt && plugged) ? Visibility.Visible : Visibility.Collapsed;

            if (_timerRunning)
            {
                double elapsed = (DateTime.UtcNow - _lastTimerTick).TotalSeconds;
                if (elapsed >= 1.0)
                {
                    int steps = (int)elapsed;
                    _lastTimerTick = _lastTimerTick.AddSeconds(steps);
                    _timerRemainingSecs = Math.Max(0, _timerRemainingSecs - steps);
                    if (_timerRemainingSecs == 0) { _timerRunning = false; ShowAlert("Timer Finished!", "Waktu habis — istirahat sejenak", ColRed); }
                    UpdateTimerUI();
                }
            }

            if (_currentMedia.HasMedia)
            {
                bool hadLyric = !string.IsNullOrEmpty(_activeLyricLine);
                RefreshLyricsForMedia(_currentMedia);
                bool hasLyric = !string.IsNullOrEmpty(_activeLyricLine);
                if (hasLyric != hadLyric && _state != "expanded") RefreshTargets();

                _compactDot.Visibility = Visibility.Collapsed;
                _compactArtBorder.Visibility = _currentMedia.Thumbnail != null ? Visibility.Visible : Visibility.Collapsed;
                if (_currentMedia.Thumbnail != null) _compactArtImg.Source = _currentMedia.Thumbnail;
                _compactMainTxt.Text = hasLyric ? ("♪ " + _activeLyricLine) : _currentMedia.Title;
                _compactVis.Visibility = _currentMedia.IsPlaying ? Visibility.Visible : Visibility.Collapsed;
                _compactRight.Text = _timerRemainingSecs > 0 ? string.Format("⏱ {0:00}:{1:00}", _timerRemainingSecs / 60, _timerRemainingSecs % 60) : timeStr;
                _compactRight.Foreground = Brush(_timerRemainingSecs > 0 ? ColRed : ColSub);
            }
            else
            {
                RefreshLyricsForMedia(_currentMedia);
                _compactDot.Visibility = Visibility.Visible;
                _compactArtBorder.Visibility = Visibility.Collapsed;
                _compactMainTxt.Text = timeStr;
                _compactVis.Visibility = Visibility.Collapsed;
                if (_timerRemainingSecs > 0) { _compactRight.Text = string.Format("⏱ {0:00}:{1:00}", _timerRemainingSecs / 60, _timerRemainingSecs % 60); _compactRight.Foreground = Brush(_timerRunning ? ColRed : ColAmber); }
                else if (hasBatt) { _compactRight.Text = plugged ? ("⚡ " + pct + "%") : (pct + "%"); _compactRight.Foreground = Brush(plugged ? ColGreen : (pct <= 20 ? ColRed : ColSub)); }
                else { _compactRight.Text = "ONLINE"; _compactRight.Foreground = Brush(ColSub); }
            }

            _musicTitleTxt.Text = _currentMedia.HasMedia ? _currentMedia.Title : "No Active Media";
            _musicArtistTxt.Text = _currentMedia.HasMedia
                ? ((string.IsNullOrEmpty(_currentMedia.Artist) ? "" : _currentMedia.Artist + " · ") + _currentMedia.SourceApp)
                : "Putar musik atau video di mana saja";
            _musicPlayPath.Data = Geometry.Parse(_currentMedia.IsPlaying ? Icons.Pause : Icons.Play);

            if (_currentMedia.Thumbnail != null)
            {
                _musicArtImg.Source = _currentMedia.Thumbnail;
                _musicArtImg.Visibility = Visibility.Visible;
                _musicArtFallback.Visibility = Visibility.Collapsed;
            }
            else
            {
                _musicArtImg.Visibility = Visibility.Collapsed;
                _musicArtFallback.Visibility = Visibility.Visible;
            }

            if (_currentMedia.HasMedia && _currentMedia.Duration > TimeSpan.Zero)
            {
                _musicElapsedTxt.Text = FormatTime(_currentMedia.Position);
                TimeSpan rem = _currentMedia.Duration - _currentMedia.Position;
                if (rem < TimeSpan.Zero) rem = TimeSpan.Zero;
                _musicRemainTxt.Text = "-" + FormatTime(rem);
                double ratio = Math.Max(0.0, Math.Min(1.0, _currentMedia.Position.TotalSeconds / _currentMedia.Duration.TotalSeconds));
                _musicProgFillCol.Width = new GridLength(ratio, GridUnitType.Star);
                _musicProgRemCol.Width = new GridLength(1.0 - ratio, GridUnitType.Star);
            }
            else
            {
                _musicElapsedTxt.Text = "0:00"; _musicRemainTxt.Text = "-0:00";
                _musicProgFillCol.Width = new GridLength(0, GridUnitType.Star);
                _musicProgRemCol.Width = new GridLength(1, GridUnitType.Star);
            }

            float sysVol = AudioService.GetMasterVolume() * 100f;
            bool muted = AudioService.GetMute();
            _musicMuteIcon.Text = muted ? "🔇" : "🔊";
            _audioMasterMuteTxt.Text = muted ? "🔇" : "🔊";
            _suppressVolEvent = true;
            _musicVolSlider.Value = sysVol;
            _audioVolSlider.Value = sysVol;
            _audioVolPctTxt.Text = ((int)Math.Round(sysVol)) + "%";
            _suppressVolEvent = false;
            if (_activeTab == "Audio" && _state == "expanded") RefreshAudioAppsUI();

            _screenTimeService.Tick();
            _reminderService.Tick(rem =>
            {
                ShowAlert("Pengingat: " + rem.Title, rem.GetScheduleSummary() + " • Suara: " + rem.GetSoundSummary(), ColSky, null, "Pengingat", true, 5.0, true);
            });
            if (_activeTab == "ScreenTime" && _state == "expanded") RefreshScreenTimeUI();
            if (_activeTab == "Reminders" && _state == "expanded" && _reminderService.Version != _lastReminderVersion) RefreshRemindersUI();
            var notifHist = _notificationService.GetHistory();
            if (notifHist.Count != _lastNotifCount || (_activeTab == "Notif" && _state == "expanded"))
            {
                _lastNotifCount = notifHist.Count;
                RefreshNotifListUI();
            }

            try
            {
                if (System.Windows.Clipboard.ContainsText())
                {
                    string clip = System.Windows.Clipboard.GetText().Trim().Replace("\r", " ").Replace("\n", " ");
                    _clipPreviewTxt.Text = clip.Length > 130 ? clip.Substring(0, 129) + "…" : (clip.Length == 0 ? "(Clipboard is empty)" : clip);
                }
                else _clipPreviewTxt.Text = "(Clipboard is empty)";
            }
            catch { }

            if (!_settings.island_visible)
            {
                if (IsVisible) Hide();
            }
            else if (_settings.auto_hide_fullscreen && _hwnd != IntPtr.Zero)
            {
                bool fs = NativeMethods.IsForegroundFullscreen(_hwnd);
                if (fs && !_isHiddenFs)
                {
                    _isHiddenFs = true;
                    Hide();
                }
                else if (!fs)
                {
                    if (_isHiddenFs || !IsVisible)
                    {
                        _isHiddenFs = false;
                        Show();
                    }
                    if (_settings.always_on_top)
                        NativeMethods.EnsureTopmost(_hwnd);
                }
            }
            else
            {
                if (_isHiddenFs || !IsVisible)
                {
                    _isHiddenFs = false;
                    Show();
                }
                if (_settings.always_on_top && _hwnd != IntPtr.Zero)
                    NativeMethods.EnsureTopmost(_hwnd);
            }

            if (_state == "alert" && DateTime.UtcNow >= _alertUntil) SetState(_isHovered ? "hover" : "compact");
        }

        private static string FormatTime(TimeSpan t)
        {
            return string.Format("{0}:{1:00}", (int)t.TotalMinutes, t.Seconds);
        }

        private void OnRendering(object sender, EventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            double dt = Math.Min(0.05, Math.Max(0.001, (now - _lastRender).TotalSeconds));
            _lastRender = now;
            _phase += dt * 11.0;

            float rawPeak = AudioService.GetAudioPeak();
            double boosted = Math.Min(1.0, Math.Pow(rawPeak, 0.65) * 1.35);
            double envAlpha = boosted > _beatEnvelope ? 0.55 : 0.16;
            _beatEnvelope = Lerp(_beatEnvelope, boosted, envAlpha);

            double audioWidth = Math.Max(40, Math.Max(540, _settings.expanded_width) - 36);
            _audioPeakFill.Width = Math.Max(6, audioWidth * _beatEnvelope);

            // Real-time 10-band FFT Spectrum Equalizer (Bass -> Mid -> Treble)
            double[] bands = _spectrum.GetBands();
            for (int i = 0; i < _musicEqBars.Length; i++)
            {
                double val = bands[i];
                if (val > 0.01)
                {
                    _musicEqBars[i].Height = 3.0 + 21.0 * val;
                }
                else
                {
                    _musicEqBars[i].Height = Lerp(_musicEqBars[i].Height, 3.0, 0.25);
                }
            }

            // 4-bar Compact Equalizer (Bass, Low-Mid, High-Mid, Treble)
            double[] mini = {
                (bands[0] + bands[1]) * 0.5,
                (bands[2] + bands[3] + bands[4]) / 3.0,
                (bands[5] + bands[6] + bands[7]) / 3.0,
                (bands[8] + bands[9]) * 0.5
            };
            for (int i = 0; i < _visBars.Length; i++)
            {
                double val = mini[i];
                _visBars[i].Height = val > 0.01 ? (3.0 + 13.0 * val) : Lerp(_visBars[i].Height, 3.0, 0.25);
            }

            // Critically-Damped Spring Physics (SmoothDamp) purely inside fixed HWND (zero DWM resize glitch!)
            _curNavX = SmoothDamp(_curNavX, _tgtNavX, ref _velNavX, 0.10, dt);
            Canvas.SetLeft(_navActiveIndicator, _curNavX);

            double opAlpha = 1.0 - Math.Exp(-20.0 * dt);
            _contentOpacity = Lerp(_contentOpacity, 1.0, opAlpha);
            _rootGrid.Opacity = _contentOpacity;

            _curW = SmoothDamp(_curW, _tgtW, ref _velW, 0.11, dt);
            _curH = SmoothDamp(_curH, _tgtH, ref _velH, 0.11, dt);
            _curR = SmoothDamp(_curR, _tgtR, ref _velR, 0.11, dt);

            _shell.Width = _curW;
            _shell.Height = _curH;
            if (_settings.island_mode == "notch")
            {
                _shell.CornerRadius = _settings.position_y == "bottom"
                    ? new CornerRadius(_curR, _curR, 0, 0)
                    : new CornerRadius(0, 0, _curR, _curR);
            }
            else
            {
                _shell.CornerRadius = new CornerRadius(_curR);
            }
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

        private static double Lerp(double cur, double tgt, double alpha)
        {
            double nxt = cur + (tgt - cur) * alpha;
            return Math.Abs(tgt - nxt) < 0.25 ? tgt : nxt;
        }
    }
}
