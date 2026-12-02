using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using StandUpBuddy.Models;
using StandUpBuddy.Services;

namespace StandUpBuddy
{
    public partial class SettingsWindow : Window
    {
        private readonly AppConfig _config;
        private readonly SpeechService _speech;

        public AppConfig? UpdatedConfig { get; private set; }
        public bool ResetTodayRequested { get; private set; }

        public SettingsWindow(AppConfig currentConfig, SpeechService speech)
        {
            InitializeComponent();
            _config = new AppConfig
            {
                SitMinutes = currentConfig.SitMinutes,
                StandMinutes = currentConfig.StandMinutes,
                DailyStandGoalMinutes = currentConfig.DailyStandGoalMinutes,
                MorningStartTime = currentConfig.MorningStartTime,
                LunchStartTime = currentConfig.LunchStartTime,
                AfternoonStartTime = currentConfig.AfternoonStartTime,
                IsMuted = currentConfig.IsMuted,
                MuteUntilUtc = currentConfig.MuteUntilUtc,
                VoiceName = currentConfig.VoiceName,
                VoicePackMigrated = true,
                Volume = currentConfig.Volume,
                AlwaysOnTop = currentConfig.AlwaysOnTop,
                IsMiniMode = currentConfig.IsMiniMode,
                WindowLeft = currentConfig.WindowLeft,
                WindowTop = currentConfig.WindowTop
            };
            _speech = speech;

            SitMinutesBox.Text = _config.SitMinutes.ToString();
            StandMinutesBox.Text = _config.StandMinutes.ToString();
            GoalMinutesBox.Text = _config.DailyStandGoalMinutes.ToString();
            MorningStartBox.Text = _config.MorningStartTime;
            LunchStartBox.Text = _config.LunchStartTime;
            AfternoonStartBox.Text = _config.AfternoonStartTime;

            List<VoiceOption> voices = _speech.GetVoiceOptions();
            VoiceCombo.ItemsSource = voices;
            if (voices.Exists(v => string.Equals(v.Id, _config.VoiceName, StringComparison.OrdinalIgnoreCase)))
            {
                VoiceCombo.SelectedValue = _config.VoiceName;
            }
            else if (voices.Count > 0)
            {
                VoiceCombo.SelectedIndex = 0;
            }

            VolumeSlider.Value = Math.Clamp(_config.Volume, 0, 100);
            VolumeText.Text = $"{(int)VolumeSlider.Value}%";
            TopmostCheck.IsChecked = _config.AlwaysOnTop;
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (VolumeText != null)
            {
                VolumeText.Text = $"{(int)e.NewValue}%";
            }
        }

        private void TestVoice_Click(object sender, RoutedEventArgs e)
        {
            string? selectedId = VoiceCombo.SelectedValue as string;
            if (!string.IsNullOrEmpty(selectedId))
            {
                _speech.SetVoice(selectedId);
            }
            _speech.SetVolume((int)VolumeSlider.Value);
            _speech.PlaySamplePreview();
        }

        private void ResetToday_Click(object sender, RoutedEventArgs e)
        {
            var res = MessageBox.Show(
                "确定要清空今天已累计的站立和静坐统计并重新开始计时吗？",
                "确认重置",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (res == MessageBoxResult.Yes)
            {
                ResetTodayRequested = true;
                DialogResult = true;
                Close();
            }
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(SitMinutesBox.Text.Trim(), out int sitMin) || sitMin < 1 || sitMin > 180)
            {
                MessageBox.Show("「每坐(分)」请输入 1 到 180 之间的整数。", "参数错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!int.TryParse(StandMinutesBox.Text.Trim(), out int standMin) || standMin < 1 || standMin > 60)
            {
                MessageBox.Show("「站立(分)」请输入 1 到 60 之间的整数。", "参数错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!int.TryParse(GoalMinutesBox.Text.Trim(), out int goalMin) || goalMin < 5 || goalMin > 480)
            {
                MessageBox.Show("「日站目标(分)」请输入 5 到 480 之间的整数。", "参数错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!TimeSpan.TryParse(MorningStartBox.Text.Trim(), out var morningTs) ||
                !TimeSpan.TryParse(LunchStartBox.Text.Trim(), out var lunchTs) ||
                !TimeSpan.TryParse(AfternoonStartBox.Text.Trim(), out var afternoonTs))
            {
                MessageBox.Show("时间格式请使用 24 小时制 HH:mm，例如 09:00、12:00、13:30。", "时间格式错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!(morningTs < lunchTs && lunchTs < afternoonTs))
            {
                MessageBox.Show("作息时间需满足：早上上班 < 午休开始 < 下午上班。", "时间逻辑错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _config.SitMinutes = sitMin;
            _config.StandMinutes = standMin;
            _config.DailyStandGoalMinutes = goalMin;
            _config.MorningStartTime = $"{morningTs.Hours:D2}:{morningTs.Minutes:D2}";
            _config.LunchStartTime = $"{lunchTs.Hours:D2}:{lunchTs.Minutes:D2}";
            _config.AfternoonStartTime = $"{afternoonTs.Hours:D2}:{afternoonTs.Minutes:D2}";
            _config.VoiceName = VoiceCombo.SelectedValue as string ?? _config.VoiceName;
            _config.VoicePackMigrated = true;
            _config.Volume = (int)VolumeSlider.Value;
            _config.AlwaysOnTop = TopmostCheck.IsChecked ?? true;

            UpdatedConfig = _config;
            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
