using System;
using System.Drawing;
using WinForms = System.Windows.Forms;

namespace StandUpBuddy.Services
{
    public sealed class TrayService : IDisposable
    {
        private readonly WinForms.NotifyIcon _notifyIcon;
        private readonly Icon _trayIcon;
        private readonly WinForms.ToolStripMenuItem _muteItem;
        private readonly WinForms.ToolStripMenuItem _miniItem;

        public event Action? ToggleWindowRequested;
        public event Action? ToggleMiniRequested;
        public event Action? StartStandingRequested;
        public event Action? ToggleMuteRequested;
        public event Action? ResetPositionRequested;
        public event Action? ExitRequested;

        public TrayService()
        {
            _trayIcon = IconGenerator.CreateTrayIcon();

            var menu = new WinForms.ContextMenuStrip();
            var showItem = new WinForms.ToolStripMenuItem("显示 / 隐藏悬浮窗");
            showItem.Click += (_, _) => ToggleWindowRequested?.Invoke();

            _miniItem = new WinForms.ToolStripMenuItem("切换迷你胶囊");
            _miniItem.Click += (_, _) => ToggleMiniRequested?.Invoke();

            var standItem = new WinForms.ToolStripMenuItem("立即开始站立");
            standItem.Click += (_, _) => StartStandingRequested?.Invoke();

            _muteItem = new WinForms.ToolStripMenuItem("静音语音播报");
            _muteItem.Click += (_, _) => ToggleMuteRequested?.Invoke();

            var resetPosItem = new WinForms.ToolStripMenuItem("重置窗口位置到右下角");
            resetPosItem.Click += (_, _) => ResetPositionRequested?.Invoke();

            var exitItem = new WinForms.ToolStripMenuItem("退出站立提醒小助手");
            exitItem.Click += (_, _) => ExitRequested?.Invoke();

            menu.Items.Add(showItem);
            menu.Items.Add(_miniItem);
            menu.Items.Add(standItem);
            menu.Items.Add(_muteItem);
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add(resetPosItem);
            menu.Items.Add(exitItem);

            _notifyIcon = new WinForms.NotifyIcon
            {
                Icon = _trayIcon,
                Text = "站立提醒小助手",
                Visible = true,
                ContextMenuStrip = menu
            };

            _notifyIcon.DoubleClick += (_, _) => ToggleWindowRequested?.Invoke();
        }

        public void UpdateTooltip(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            // NotifyIcon.Text has a hard 63-char limit on older Windows / 127-char on Win10+
            _notifyIcon.Text = text.Length > 60 ? text.Substring(0, 60) : text;
        }

        public void UpdateMenuState(bool isMuted, bool isMini)
        {
            _muteItem.Text = isMuted ? "🔊 恢复语音播报" : "🔇 静音语音播报";
            _miniItem.Text = isMini ? "🪟 展开完整卡片" : "💊 切换迷你胶囊";
        }

        public void ShowBalloon(string title, string message)
        {
            try
            {
                _notifyIcon.ShowBalloonTip(4000, title, message, WinForms.ToolTipIcon.Info);
            }
            catch
            {
                // Ignore if notifications disabled
            }
        }

        public void Dispose()
        {
            try
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
                _trayIcon.Dispose();
            }
            catch
            {
                // Ignore
            }
        }
    }
}
