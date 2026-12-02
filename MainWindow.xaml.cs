using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using StandUpBuddy.Models;
using StandUpBuddy.Services;

namespace StandUpBuddy
{
    public partial class MainWindow : Window
    {
        private static readonly Geometry GeoStandUp = Geometry.Parse("M 12,19 V 5 M 6,11 L 12,5 L 18,11");
        private static readonly Geometry GeoSitDown = Geometry.Parse("M 12,5 V 19 M 6,13 L 12,19 L 18,13");
        private static readonly Geometry GeoPlay = Geometry.Parse("M 8,5 L 19,12 L 8,19 Z");
        private static readonly Geometry GeoPause = Geometry.Parse("M 8,5 V 19 M 16,5 V 19");
        private static readonly Geometry GeoSnooze = Geometry.Parse("M 12,6 V 12 L 16,14 M 12,3 A 9,9 0 1 0 21,12 A 9,9 0 1 0 12,3");
        private static readonly Geometry GeoVolumeOn = Geometry.Parse("M 11,5 L 6,9 H 3 V 15 H 6 L 11,19 Z M 15.5,8.5 A 5,5 0 0 1 15.5,15.5 M 18.5,6 A 8.5,8.5 0 0 1 18.5,18");
        private static readonly Geometry GeoVolumeMuted = Geometry.Parse("M 11,5 L 6,9 H 3 V 15 H 6 L 11,19 Z M 21,9 L 15,15 M 15,9 L 21,15");
        private static readonly Geometry GeoMoon = Geometry.Parse("M 20,14.5 A 8,8 0 1 1 9.5,4 A 6.5,6.5 0 0 0 20,14.5 Z");
        private static readonly Geometry GeoSun = Geometry.Parse("M 12,16 A 4,4 0 1 0 12,8 A 4,4 0 1 0 12,16 M 12,2 V 4 M 12,20 V 22 M 4.9,4.9 L 6.3,6.3 M 17.7,17.7 L 19.1,19.1 M 2,12 H 4 M 20,12 H 22 M 4.9,19.1 L 6.3,17.7 M 17.7,6.3 L 19.1,4.9");

        private static readonly Brush DefaultSpecularBorder = new LinearGradientBrush(
            Color.FromArgb(60, 255, 255, 255),
            Color.FromArgb(18, 255, 255, 255),
            new Point(0, 0),
            new Point(0, 1));

        private readonly StandTimerEngine _engine;
        private readonly SpeechService _speech;
        private readonly TrayService _tray;
        private readonly DispatcherTimer _tickTimer;
        private readonly DispatcherTimer _pulseTimer;
        private readonly DispatcherTimer _savePosDebounce;
        private double _pulseStep;
        private bool _isInitializing = true;

        public MainWindow(StandTimerEngine engine, SpeechService speech, TrayService tray)
        {
            InitializeComponent();
            _engine = engine;
            _speech = speech;
            _tray = tray;

            _speech.SetVoice(_engine.Config.VoiceName);
            _speech.SetVolume(_engine.Config.Volume);

            _engine.StateChanged += (_, _) => Dispatcher.Invoke(RefreshUI);
            _engine.AlertTriggered += OnAlertTriggered;

            _tray.ToggleWindowRequested += () => Dispatcher.Invoke(ToggleWindowVisibility);
            _tray.ToggleMiniRequested += () => Dispatcher.Invoke(ToggleMiniMode);
            _tray.StartStandingRequested += () => Dispatcher.Invoke(() => _engine.StartStanding());
            _tray.ToggleMuteRequested += () => Dispatcher.Invoke(ToggleMuteAndStopSpeech);
            _tray.ResetPositionRequested += () => Dispatcher.Invoke(ResetWindowToBottomRight);
            _tray.ExitRequested += () => Dispatcher.Invoke(ExitApplication);

            _tickTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _tickTimer.Tick += (_, _) => _engine.Tick(DateTime.Now, DateTime.UtcNow);
            _tickTimer.Start();

            _pulseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            _pulseTimer.Tick += OnPulseTick;

            _savePosDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _savePosDebounce.Tick += (_, _) =>
            {
                _savePosDebounce.Stop();
                _engine.Config.WindowLeft = Left;
                _engine.Config.WindowTop = Top;
                _engine.SaveConfig();
            };

            LocationChanged += (_, _) =>
            {
                if (!_isInitializing && IsLoaded)
                {
                    _savePosDebounce.Stop();
                    _savePosDebounce.Start();
                }
            };

            ApplyWindowMode(_engine.Config.IsMiniMode);
            Topmost = _engine.Config.AlwaysOnTop;
            RestoreOrPlaceWindowPosition();
            RefreshUI();
            Loaded += (_, _) => RefreshUI();
            _isInitializing = false;
        }

        private void RestoreOrPlaceWindowPosition()
        {
            var area = SystemParameters.WorkArea;
            if (_engine.Config.WindowLeft.HasValue && _engine.Config.WindowTop.HasValue)
            {
                double x = _engine.Config.WindowLeft.Value;
                double y = _engine.Config.WindowTop.Value;
                if (x >= area.Left - 80 && x <= area.Right - 80 && y >= area.Top - 40 && y <= area.Bottom - 40)
                {
                    Left = x;
                    Top = y;
                    return;
                }
            }
            ResetWindowToBottomRight();
        }

        public void ResetWindowToBottomRight()
        {
            UpdateLayout();
            double w = ActualWidth > 0 ? ActualWidth : (_engine.Config.IsMiniMode ? 188 : 238);
            double h = ActualHeight > 0 ? ActualHeight : (_engine.Config.IsMiniMode ? 48 : 228);
            var area = SystemParameters.WorkArea;
            Left = Math.Max(area.Left + 12, area.Right - w - 20);
            Top = Math.Max(area.Top + 12, area.Bottom - h - 20);
            _engine.Config.WindowLeft = Left;
            _engine.Config.WindowTop = Top;
            _engine.SaveConfig();
            ShowAndActivate();
        }

        public void ShowAndActivate()
        {
            Show();
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            Activate();
        }

        private void ToggleWindowVisibility()
        {
            if (IsVisible) Hide();
            else ShowAndActivate();
        }

        private void ApplyWindowMode(bool mini)
        {
            _engine.Config.IsMiniMode = mini;
            if (mini)
            {
                FullCardContainer.Visibility = Visibility.Collapsed;
                MiniCapsuleContainer.Visibility = Visibility.Visible;
            }
            else
            {
                MiniCapsuleContainer.Visibility = Visibility.Collapsed;
                FullCardContainer.Visibility = Visibility.Visible;
            }
            UpdateLayout();
            double w = ActualWidth > 0 ? ActualWidth : (mini ? 188 : 238);
            double h = ActualHeight > 0 ? ActualHeight : (mini ? 48 : 228);
            var area = SystemParameters.WorkArea;
            if (Left + w > area.Right) Left = Math.Max(area.Left, area.Right - w - 12);
            if (Top + h > area.Bottom) Top = Math.Max(area.Top, area.Bottom - h - 12);
        }

        private void ToggleMiniMode()
        {
            ApplyWindowMode(!_engine.Config.IsMiniMode);
            _engine.SaveConfig();
            RefreshUI();
        }

        private void OnAlertTriggered(object? sender, AlertEventArgs e)
        {
            bool muted = _engine.IsEffectivelyMuted(DateTime.UtcNow);
            if (!muted)
            {
                _speech.PlayCue(e.Cue, e.VoiceText);
            }

            if (e.ForceBalloonEvenIfMuted)
            {
                _tray.ShowBalloon(e.Title, e.Message);
            }

            if (_engine.State.Phase == TimerPhase.WaitingToStand && !IsVisible)
            {
                ShowAndActivate();
            }
        }

        private void OnPulseTick(object? sender, EventArgs e)
        {
            _pulseStep += 0.14;
            double alpha = 0.45 + 0.55 * (0.5 + 0.5 * Math.Sin(_pulseStep));
            var pulseBrush = new SolidColorBrush(Color.FromArgb((byte)(alpha * 255), 249, 115, 22));
            FullCardContainer.BorderBrush = pulseBrush;
            MiniCapsuleContainer.BorderBrush = pulseBrush;
        }

        private void RefreshUI()
        {
            var st = _engine.State;
            var cfg = _engine.Config;
            bool muted = _engine.IsEffectivelyMuted(DateTime.UtcNow);
            TimeSpan? muteLeft = _engine.GetMuteRemaining(DateTime.UtcNow);

            Topmost = cfg.AlwaysOnTop;
            PinButton.Opacity = cfg.AlwaysOnTop ? 1.0 : 0.45;

            if (st.Phase == TimerPhase.WaitingToStand)
            {
                if (!_pulseTimer.IsEnabled) _pulseTimer.Start();
            }
            else
            {
                if (_pulseTimer.IsEnabled) _pulseTimer.Stop();
            }

            double progress = ComputeProgress(st);
            bool dailyGoalReached = st.DailyStats.TotalStandSeconds >= _engine.DailyStandGoalSeconds;
            Mascot.UpdateMood(st.Phase, progress, dailyGoalReached);

            // Colors & Texts by phase
            Color accent;
            Color accentEnd;
            string badgeText;
            string subText;
            string countdownStr;
            string infoText;
            string primaryText;
            Geometry primaryGeo;
            Geometry secondaryGeo;
            string secondaryTip;
            bool showSecondary = true;
            string miniPhase;

            switch (st.Phase)
            {
                case TimerPhase.Sitting:
                    accent = Color.FromRgb(96, 165, 250);
                    accentEnd = Color.FromRgb(37, 99, 235);
                    badgeText = st.IsShortenedSit ? "缩时静坐" : "静坐中";
                    countdownStr = StandTimerEngine.FormatMmSs(st.RemainingSeconds);
                    subText = "距离下次站立";
                    infoText = st.IsShortenedSit
                        ? $"早坐折算 · 限坐 {StandTimerEngine.FormatMmSs(st.PhaseTotalSeconds)}"
                        : $"坐 {cfg.SitMinutes}分 · 站 {cfg.StandMinutes}分";
                    primaryText = "立即站立";
                    primaryGeo = GeoStandUp;
                    secondaryGeo = GeoPause;
                    secondaryTip = "暂停计时";
                    miniPhase = "静坐";
                    break;

                case TimerPhase.WaitingToStand:
                    accent = Color.FromRgb(249, 115, 22);
                    accentEnd = Color.FromRgb(234, 88, 12);
                    badgeText = "该站啦";
                    countdownStr = "+" + StandTimerEngine.FormatMmSs(st.OverdueSitSeconds);
                    subText = "已超时久坐";
                    infoText = $"到点啦 · 请站立 {cfg.StandMinutes}分";
                    primaryText = "开始站立";
                    primaryGeo = GeoStandUp;
                    secondaryGeo = GeoSnooze;
                    secondaryTip = "推迟 5 分钟提醒";
                    miniPhase = "该站啦";
                    break;

                case TimerPhase.Standing:
                    accent = Color.FromRgb(16, 185, 129);
                    accentEnd = Color.FromRgb(5, 150, 105);
                    badgeText = "站立中";
                    countdownStr = StandTimerEngine.FormatMmSs(st.RemainingSeconds);
                    subText = $"已站 {StandTimerEngine.FormatMmSs(st.StandElapsedSeconds)} / {cfg.StandMinutes:D2}:00";
                    int previewSit = _engine.CalculateNextSitSeconds(st.StandElapsedSeconds);
                    infoText = $"坐下 → 下次 {StandTimerEngine.FormatMmSs(previewSit)}";
                    primaryText = "结束站立";
                    primaryGeo = GeoSitDown;
                    secondaryGeo = GeoPause;
                    secondaryTip = "暂停计时";
                    miniPhase = "站立";
                    break;

                case TimerPhase.StandCompleted:
                    accent = Color.FromRgb(52, 211, 153);
                    accentEnd = Color.FromRgb(16, 185, 129);
                    badgeText = "已达标";
                    countdownStr = StandTimerEngine.FormatMmSs(st.StandElapsedSeconds);
                    subText = "额外站立加分中";
                    infoText = $"已站满 · 可安心坐下";
                    primaryText = $"坐下 ({cfg.SitMinutes}m)";
                    primaryGeo = GeoSitDown;
                    secondaryGeo = GeoPause;
                    secondaryTip = "暂停计时";
                    miniPhase = "达标";
                    break;

                case TimerPhase.LunchBreak:
                    accent = Color.FromRgb(167, 139, 250);
                    accentEnd = Color.FromRgb(124, 58, 237);
                    badgeText = "午休中";
                    countdownStr = "午休";
                    subText = $"{cfg.LunchStartTime} – {cfg.AfternoonStartTime}";
                    infoText = $"{cfg.AfternoonStartTime} 自动恢复";
                    primaryText = "提前开工";
                    primaryGeo = GeoPlay;
                    secondaryGeo = GeoStandUp;
                    secondaryTip = "先站一会";
                    miniPhase = "午休";
                    break;

                case TimerPhase.BeforeWork:
                    accent = Color.FromRgb(167, 139, 250);
                    accentEnd = Color.FromRgb(124, 58, 237);
                    badgeText = "未开工";
                    countdownStr = cfg.MorningStartTime;
                    subText = "自动开始时间";
                    infoText = $"{cfg.MorningStartTime} 开工 · 12:00 午休";
                    primaryText = "提前上班";
                    primaryGeo = GeoPlay;
                    secondaryGeo = GeoStandUp;
                    secondaryTip = "先站一会";
                    miniPhase = "待命";
                    break;

                case TimerPhase.Paused:
                    accent = Color.FromRgb(148, 163, 184);
                    accentEnd = Color.FromRgb(100, 116, 139);
                    badgeText = "已暂停";
                    countdownStr = StandTimerEngine.FormatMmSs(st.RemainingSeconds);
                    subText = "计时已暂停";
                    infoText = "点左侧继续计时";
                    primaryText = "继续计时";
                    primaryGeo = GeoPlay;
                    secondaryGeo = GeoStandUp;
                    secondaryTip = "直接站立";
                    miniPhase = "暂停";
                    break;

                default: // OffWork
                    accent = Color.FromRgb(167, 139, 250);
                    accentEnd = Color.FromRgb(124, 58, 237);
                    badgeText = "已下班";
                    countdownStr = "收工";
                    subText = "今日辛苦啦";
                    infoText = $"共站 {FormatMinutes(st.DailyStats.TotalStandSeconds)}分 · 明早{cfg.MorningStartTime}";
                    primaryText = "继续加班";
                    primaryGeo = GeoPlay;
                    secondaryGeo = GeoStandUp;
                    secondaryTip = "";
                    showSecondary = false;
                    miniPhase = "下班";
                    break;
            }

            // Apply Obsidian Glass accent styling
            var accentBrush = new SolidColorBrush(accent);
            var tintBg = new SolidColorBrush(Color.FromArgb(28, accent.R, accent.G, accent.B));

            if (st.Phase != TimerPhase.WaitingToStand)
            {
                FullCardContainer.BorderBrush = DefaultSpecularBorder;
                MiniCapsuleContainer.BorderBrush = DefaultSpecularBorder;
            }

            PhaseBadge.Background = tintBg;
            PhaseBadgeDot.Fill = accentBrush;
            PhaseBadgeText.Foreground = accentBrush;
            PhaseBadgeText.Text = badgeText;

            AuraCenterColor.Color = Color.FromArgb(44, accent.R, accent.G, accent.B);
            ProgressArc.Stroke = accentBrush;
            ArcGlowEffect.Color = accent;
            UpdateArcGeometry(progress);

            CountdownText.Text = countdownStr;
            CountdownSubText.Text = subText;
            Mascot.ToolTip = _engine.GetCurrentTagline();

            InfoPill.Background = new SolidColorBrush(Color.FromArgb(20, accent.R, accent.G, accent.B));
            InfoPill.BorderBrush = new SolidColorBrush(Color.FromArgb(46, accent.R, accent.G, accent.B));
            InfoPillText.Text = infoText;

            PrimaryBtn.Background = new LinearGradientBrush(accent, accentEnd, new Point(0, 0), new Point(1, 0));
            PrimaryBtnIcon.Data = primaryGeo;
            PrimaryBtnText.Text = primaryText;
            SecondaryBtn.Visibility = showSecondary ? Visibility.Visible : Visibility.Collapsed;
            SecondaryBtnIcon.Data = secondaryGeo;
            SecondaryBtn.ToolTip = secondaryTip;

            // Mute UI & Segmented Chips
            var chipNormalBg = new SolidColorBrush(Color.FromArgb(0, 255, 255, 255));
            var chipNormalFg = new SolidColorBrush(Color.FromRgb(148, 163, 184));
            var chipNormalBd = new SolidColorBrush(Color.FromArgb(0, 255, 255, 255));
            Mute30Btn.Background = chipNormalBg; Mute30Btn.Foreground = chipNormalFg; Mute30Btn.BorderBrush = chipNormalBd;
            Mute60Btn.Background = chipNormalBg; Mute60Btn.Foreground = chipNormalFg; Mute60Btn.BorderBrush = chipNormalBd;
            MutePermBtn.Background = chipNormalBg; MutePermBtn.Foreground = chipNormalFg; MutePermBtn.BorderBrush = chipNormalBd;

            if (cfg.IsMuted)
            {
                MuteToggleIcon.Data = GeoVolumeMuted;
                MuteToggleText.Text = "已静音";
                MuteToggleBtn.Foreground = new SolidColorBrush(Color.FromRgb(252, 165, 165));
                MuteToggleBtn.Background = new SolidColorBrush(Color.FromArgb(42, 239, 68, 68));
                MuteToggleBtn.BorderBrush = new SolidColorBrush(Color.FromArgb(90, 239, 68, 68));

                MutePermBtn.Background = new SolidColorBrush(Color.FromArgb(46, 239, 68, 68));
                MutePermBtn.Foreground = new SolidColorBrush(Color.FromRgb(252, 165, 165));
                MutePermBtn.BorderBrush = new SolidColorBrush(Color.FromArgb(90, 239, 68, 68));
            }
            else if (muteLeft.HasValue)
            {
                int minsLeft = Math.Max(1, (int)Math.Ceiling(muteLeft.Value.TotalMinutes));
                MuteToggleIcon.Data = GeoVolumeMuted;
                MuteToggleText.Text = $"开会 {minsLeft}m";
                MuteToggleBtn.Foreground = new SolidColorBrush(Color.FromRgb(252, 211, 77));
                MuteToggleBtn.Background = new SolidColorBrush(Color.FromArgb(42, 245, 158, 11));
                MuteToggleBtn.BorderBrush = new SolidColorBrush(Color.FromArgb(90, 245, 158, 11));

                var activeChip = minsLeft <= 31 ? Mute30Btn : Mute60Btn;
                activeChip.Background = new SolidColorBrush(Color.FromArgb(46, 245, 158, 11));
                activeChip.Foreground = new SolidColorBrush(Color.FromRgb(252, 211, 77));
                activeChip.BorderBrush = new SolidColorBrush(Color.FromArgb(90, 245, 158, 11));
            }
            else
            {
                MuteToggleIcon.Data = GeoVolumeOn;
                MuteToggleText.Text = "语音";
                MuteToggleBtn.Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225));
                MuteToggleBtn.Background = chipNormalBg;
                MuteToggleBtn.BorderBrush = chipNormalBd;
            }

            // Daily Goal Progress
            int standSec = st.DailyStats.TotalStandSeconds;
            int sitSec = st.DailyStats.TotalSitSeconds;
            int goalSec = _engine.DailyStandGoalSeconds;
            double goalPct = Math.Clamp((double)standSec / goalSec, 0, 1);
            int standMins = standSec / 60;
            int goalMins = cfg.DailyStandGoalMinutes;
            double ratioPct = (standSec + sitSec) > 0 ? (double)standSec / (standSec + sitSec) * 100.0 : 0;

            GoalDot.Fill = dailyGoalReached
                ? new SolidColorBrush(Color.FromRgb(250, 204, 21))
                : new SolidColorBrush(Color.FromRgb(16, 185, 129));
            DailyGoalTitle.Text = dailyGoalReached
                ? $"达标 {standMins}/{goalMins}分"
                : $"今日 {standMins}/{goalMins}分";
            DailyRatioText.Text = $"· 占比{ratioPct:F0}%";
            double trackW = DailyGoalBarTrack.ActualWidth > 0 ? DailyGoalBarTrack.ActualWidth : 202.0;
            DailyGoalBar.Width = Math.Round(trackW * goalPct);
            RoundsText.Text = $"满{st.DailyStats.CompletedRounds} · 早{st.DailyStats.EarlyEndRounds}";
            OffWorkIcon.Data = st.Phase == TimerPhase.OffWork ? GeoSun : GeoMoon;
            OffWorkBtn.ToolTip = st.Phase == TimerPhase.OffWork ? "继续上班" : "今日下班";

            // Mini Capsule UI
            MiniStatusDot.Fill = accentBrush;
            MiniCountdownText.Text = countdownStr;
            MiniPhaseText.Text = miniPhase;
            MiniPhaseText.Foreground = accentBrush;
            MiniActionIcon.Data = primaryGeo;
            MiniMuteIcon.Data = muted ? GeoVolumeMuted : GeoVolumeOn;

            // Tray sync
            _tray.UpdateMenuState(muted, cfg.IsMiniMode);
            _tray.UpdateTooltip($"站立小助手 - {badgeText} {countdownStr} (今日已站 {standMins}/{goalMins}分)");
        }

        private static string FormatMinutes(int seconds) => $"{seconds / 60}";

        private double ComputeProgress(PersistedState st)
        {
            if (st.Phase == TimerPhase.WaitingToStand || st.Phase == TimerPhase.StandCompleted)
            {
                return 1.0;
            }
            if (st.Phase == TimerPhase.LunchBreak || st.Phase == TimerPhase.OffWork || st.Phase == TimerPhase.BeforeWork)
            {
                return 0.0;
            }
            if (st.PhaseTotalSeconds <= 0) return 0.0;
            double elapsed = st.PhaseTotalSeconds - st.RemainingSeconds;
            return Math.Clamp(elapsed / st.PhaseTotalSeconds, 0.0, 1.0);
        }

        private void UpdateArcGeometry(double progress)
        {
            if (progress <= 0.001)
            {
                ProgressArc.Visibility = Visibility.Collapsed;
                return;
            }
            ProgressArc.Visibility = Visibility.Visible;

            double clamped = Math.Min(progress, 0.9999);
            const double cx = 39.0;
            const double cy = 39.0;
            const double radius = 36.75;

            double angleDeg = clamped * 360.0;
            double angleRad = (angleDeg - 90.0) * Math.PI / 180.0;

            var start = new Point(cx, cy - radius);
            var end = new Point(cx + radius * Math.Cos(angleRad), cy + radius * Math.Sin(angleRad));

            var seg = new ArcSegment
            {
                Point = end,
                Size = new Size(radius, radius),
                IsLargeArc = angleDeg > 180.0,
                SweepDirection = SweepDirection.Clockwise
            };
            var fig = new PathFigure { StartPoint = start, IsClosed = false };
            fig.Segments.Add(seg);
            var geo = new PathGeometry();
            geo.Figures.Add(fig);
            ProgressArc.Data = geo;
        }

        private void ToggleMuteAndStopSpeech()
        {
            _engine.ToggleMute();
            if (_engine.IsEffectivelyMuted(DateTime.UtcNow))
            {
                _speech.Stop();
            }
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        }

        private void PinButton_Click(object sender, RoutedEventArgs e)
        {
            _engine.Config.AlwaysOnTop = !_engine.Config.AlwaysOnTop;
            _engine.SaveConfig();
            RefreshUI();
        }

        private void MiniModeButton_Click(object sender, RoutedEventArgs e) => ToggleMiniMode();

        private void HideButton_Click(object sender, RoutedEventArgs e)
        {
            Hide();
            _tray.ShowBalloon("站立提醒小助手已隐藏到托盘", "双击右下角托盘图标可随时重新打开悬浮窗。");
        }

        private void PrimaryBtn_Click(object sender, RoutedEventArgs e)
        {
            switch (_engine.State.Phase)
            {
                case TimerPhase.Sitting:
                case TimerPhase.WaitingToStand:
                    _engine.StartStanding();
                    break;
                case TimerPhase.Standing:
                case TimerPhase.StandCompleted:
                    _engine.EndStanding();
                    break;
                case TimerPhase.LunchBreak:
                case TimerPhase.BeforeWork:
                case TimerPhase.OffWork:
                    _engine.StartWorkNow();
                    break;
                case TimerPhase.Paused:
                    _engine.TogglePause();
                    break;
            }
        }

        private void SecondaryBtn_Click(object sender, RoutedEventArgs e)
        {
            switch (_engine.State.Phase)
            {
                case TimerPhase.Sitting:
                case TimerPhase.Standing:
                case TimerPhase.StandCompleted:
                    _engine.TogglePause();
                    break;
                case TimerPhase.WaitingToStand:
                    _engine.Snooze(5);
                    break;
                case TimerPhase.LunchBreak:
                case TimerPhase.BeforeWork:
                case TimerPhase.Paused:
                    _engine.StartStanding();
                    break;
            }
        }

        private void MuteToggleBtn_Click(object sender, RoutedEventArgs e) => ToggleMuteAndStopSpeech();

        private void Mute30Btn_Click(object sender, RoutedEventArgs e)
        {
            var rem = _engine.GetMuteRemaining(DateTime.UtcNow);
            if (rem.HasValue && rem.Value.TotalMinutes <= 31 && rem.Value.TotalMinutes > 0 && !_engine.Config.IsMuted)
            {
                _engine.SetMeetingMute(0);
            }
            else
            {
                _speech.Stop();
                _engine.SetMeetingMute(30);
            }
        }

        private void Mute60Btn_Click(object sender, RoutedEventArgs e)
        {
            var rem = _engine.GetMuteRemaining(DateTime.UtcNow);
            if (rem.HasValue && rem.Value.TotalMinutes > 31 && !_engine.Config.IsMuted)
            {
                _engine.SetMeetingMute(0);
            }
            else
            {
                _speech.Stop();
                _engine.SetMeetingMute(60);
            }
        }

        private void MutePermBtn_Click(object sender, RoutedEventArgs e)
        {
            if (_engine.Config.IsMuted)
            {
                _engine.SetMeetingMute(0);
            }
            else
            {
                _speech.Stop();
                _engine.SetMeetingMute(null);
            }
        }

        private void OffWorkBtn_Click(object sender, RoutedEventArgs e)
        {
            if (_engine.State.Phase == TimerPhase.OffWork)
            {
                _engine.StartWorkNow();
            }
            else
            {
                _speech.Stop();
                _engine.EndWorkForToday();
            }
        }

        private void SettingsBtn_Click(object sender, RoutedEventArgs e)
        {
            var win = new SettingsWindow(_engine.Config, _speech) { Owner = this };
            bool? ok = win.ShowDialog();
            if (ok == true)
            {
                if (win.ResetTodayRequested)
                {
                    _engine.ResetToday();
                }
                else if (win.UpdatedConfig != null)
                {
                    _speech.SetVoice(win.UpdatedConfig.VoiceName);
                    _speech.SetVolume(win.UpdatedConfig.Volume);
                    _engine.ApplyConfig(win.UpdatedConfig);
                }
            }
            else
            {
                // Restore previously configured voice/volume in case user clicked Test Voice
                _speech.SetVoice(_engine.Config.VoiceName);
                _speech.SetVolume(_engine.Config.Volume);
            }
        }

        private void ExitApplication()
        {
            _tickTimer.Stop();
            _pulseTimer.Stop();
            _engine.SaveAll(force: true);
            _speech.Dispose();
            _tray.Dispose();
            Application.Current.Shutdown();
        }

        protected override void OnClosed(EventArgs e)
        {
            _tickTimer.Stop();
            _pulseTimer.Stop();
            _engine.SaveAll(force: true);
            base.OnClosed(e);
        }
    }
}
