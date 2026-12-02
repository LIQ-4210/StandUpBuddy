using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using StandUpBuddy.Models;

namespace StandUpBuddy.Services
{
    public sealed class AlertEventArgs : EventArgs
    {
        public string Title { get; init; } = "";
        public string Message { get; init; } = "";
        public string VoiceText { get; init; } = "";
        public VoiceCue Cue { get; init; } = VoiceCue.None;
        public bool ForceBalloonEvenIfMuted { get; init; } = true;
    }

    public sealed class StandTimerEngine
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true
        };

        private static readonly string[] SitReachedPrompts =
        {
            "坐够四十分钟啦！快站起来活动十分钟，腰椎感谢你！",
            "叮咚！久坐警报响起，起来站一站、伸个懒腰吧！",
            "椅子已经很辛苦啦，快站起来解放它十分钟吧！",
            "站立时间到！起来走动喝口水，精神百倍！"
        };

        private static readonly string[] StandDonePrompts =
        {
            "太棒了！站够十分钟啦，快坐下奖励自己四十分钟吧！",
            "站立任务满分完成！喝口水，优雅落座继续冲！",
            "耶！站立十分钟达成，今天距离健康达人又近了一步！"
        };

        private static readonly string[] SittingTaglines =
        {
            "专心搬砖中，腰背挺直哦~",
            "稳住输出，到点我叫你起来~",
            "喝口水保持节奏，不许偷偷驼背！",
            "椅子很舒服，但也别坐过头啦~"
        };

        private static readonly string[] StandingTaglines =
        {
            "正在吸收站立能量，腿直腰挺！",
            "站着办公视野更好，思路起飞中~",
            "每一秒站立都在为健康充值！",
            "坚持站够这波，下轮就能爽坐 40 分钟~"
        };

        private readonly string _dataDir;
        private readonly string _configPath;
        private readonly string _statePath;
        private readonly Random _rng = new Random();
        private DateTime? _lastSaveUtc;
        private string _currentTagline = SittingTaglines[0];

        public AppConfig Config { get; private set; }
        public PersistedState State { get; private set; }

        public event EventHandler? StateChanged;
        public event EventHandler<AlertEventArgs>? AlertTriggered;

        public StandTimerEngine(string? customDataDir = null)
        {
            _dataDir = customDataDir ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "StandUpBuddy");
            Directory.CreateDirectory(_dataDir);
            _configPath = Path.Combine(_dataDir, "config.json");
            _statePath = Path.Combine(_dataDir, "state.json");

            Config = LoadOrDefault(_configPath, () => new AppConfig());
            State = LoadOrDefault(_statePath, () => CreateFreshState(DateTime.Now));

            NormalizeLoadedState(DateTime.Now);
        }

        private static T LoadOrDefault<T>(string path, Func<T> factory)
        {
            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var obj = JsonSerializer.Deserialize<T>(json);
                    if (obj != null) return obj;
                }
            }
            catch
            {
                // Corrupt file fallback
            }
            return factory();
        }

        private PersistedState CreateFreshState(DateTime now)
        {
            int sitSec = SitFullSeconds;
            var st = new PersistedState
            {
                Phase = TimerPhase.Sitting,
                PausedFromPhase = TimerPhase.Sitting,
                PhaseTotalSeconds = sitSec,
                RemainingSeconds = sitSec,
                DailyStats = new DailyStats
                {
                    DateKey = now.ToString("yyyy-MM-dd")
                }
            };
            return st;
        }

        public int SitFullSeconds => Math.Max(1, Config.SitMinutes) * 60;
        public int StandFullSeconds => Math.Max(1, Config.StandMinutes) * 60;
        public int DailyStandGoalSeconds => Math.Max(1, Config.DailyStandGoalMinutes) * 60;

        public bool IsEffectivelyMuted(DateTime utcNow)
        {
            if (Config.IsMuted) return true;
            if (Config.MuteUntilUtc.HasValue && utcNow < Config.MuteUntilUtc.Value) return true;
            return false;
        }

        public TimeSpan? GetMuteRemaining(DateTime utcNow)
        {
            if (Config.IsMuted) return null;
            if (Config.MuteUntilUtc.HasValue && utcNow < Config.MuteUntilUtc.Value)
            {
                return Config.MuteUntilUtc.Value - utcNow;
            }
            return null;
        }

        public int CalculateNextSitSeconds(int standElapsedSeconds)
        {
            int sitFull = SitFullSeconds;
            int standFull = StandFullSeconds;
            if (standElapsedSeconds >= standFull)
            {
                return sitFull;
            }
            int proportional = (int)Math.Round(sitFull * ((double)standElapsedSeconds / standFull));
            int minFloor = Math.Min(60, sitFull);
            return Math.Clamp(proportional, minFloor, sitFull);
        }

        private static TimeSpan ParseTime(string value, TimeSpan fallback)
        {
            return TimeSpan.TryParse(value, out var ts) ? ts : fallback;
        }

        private void NormalizeLoadedState(DateTime now)
        {
            if (!Config.VoicePackMigrated)
            {
                if (string.IsNullOrWhiteSpace(Config.VoiceName) ||
                    string.Equals(Config.VoiceName, "Microsoft Yaoyao", StringComparison.OrdinalIgnoreCase))
                {
                    Config.VoiceName = "pack:xiaoyi";
                }
                else if (!Config.VoiceName.StartsWith("pack:", StringComparison.OrdinalIgnoreCase) &&
                         !Config.VoiceName.StartsWith("sapi:", StringComparison.OrdinalIgnoreCase))
                {
                    Config.VoiceName = "sapi:" + Config.VoiceName;
                }
                Config.VoicePackMigrated = true;
            }

            string todayKey = now.ToString("yyyy-MM-dd");
            if (string.IsNullOrEmpty(State.DailyStats.DateKey))
            {
                State.DailyStats.DateKey = todayKey;
            }

            if (State.DailyStats.DateKey != todayKey)
            {
                RolloverToNewDay(now);
            }
            else
            {
                EvaluateScheduleTransitions(now, emitAlerts: false);
            }

            RefreshTaglineForPhase();
            SaveAll(force: true);
        }

        private void RolloverToNewDay(DateTime now)
        {
            if (State.DailyStats.TotalSitSeconds > 0 || State.DailyStats.TotalStandSeconds > 0)
            {
                State.History.Insert(0, State.DailyStats);
                if (State.History.Count > 7)
                {
                    State.History = State.History.Take(7).ToList();
                }
            }

            string todayKey = now.ToString("yyyy-MM-dd");
            State.DailyStats = new DailyStats { DateKey = todayKey };
            State.StandElapsedSeconds = 0;
            State.OverdueSitSeconds = 0;
            State.IsShortenedSit = false;
            State.LastStandSummary = "";
            State.ManualLunchOverrideDate = null;
            State.ManualBeforeWorkOverrideDate = null;
            State.OffWorkDate = null;

            var morningStart = ParseTime(Config.MorningStartTime, new TimeSpan(9, 0, 0));
            var lunchStart = ParseTime(Config.LunchStartTime, new TimeSpan(12, 0, 0));
            var afternoonStart = ParseTime(Config.AfternoonStartTime, new TimeSpan(13, 30, 0));
            var tod = now.TimeOfDay;

            if (tod < morningStart)
            {
                State.Phase = TimerPhase.BeforeWork;
                State.PhaseTotalSeconds = 1;
                State.RemainingSeconds = 0;
            }
            else if (tod >= lunchStart && tod < afternoonStart)
            {
                State.Phase = TimerPhase.LunchBreak;
                State.PhaseTotalSeconds = 1;
                State.RemainingSeconds = 0;
            }
            else
            {
                StartSittingCycle(SitFullSeconds, isShortened: false);
            }
        }

        public void Tick(DateTime now)
        {
            Tick(now, DateTime.UtcNow);
        }

        public void Tick(DateTime now, DateTime utcNow)
        {
            string todayKey = now.ToString("yyyy-MM-dd");
            if (State.DailyStats.DateKey != todayKey)
            {
                RolloverToNewDay(now);
                RefreshTaglineForPhase();
                SaveAll(force: true);
                StateChanged?.Invoke(this, EventArgs.Empty);
                return;
            }

            // Check temporary meeting mute expiration
            if (Config.MuteUntilUtc.HasValue && utcNow >= Config.MuteUntilUtc.Value)
            {
                Config.MuteUntilUtc = null;
                SaveConfig();
                if (!Config.IsMuted)
                {
                    RaiseAlert("语音播报已自动恢复", "会议静音时间已到，语音提醒重新上线啦。", "会议静音结束，语音提醒已自动恢复！", VoiceCue.Unmute, forceBalloon: true);
                }
            }

            bool transitionedBySchedule = EvaluateScheduleTransitions(now, emitAlerts: true);

            if (!transitionedBySchedule)
            {
                switch (State.Phase)
                {
                    case TimerPhase.Sitting:
                        State.DailyStats.TotalSitSeconds++;
                        State.RemainingSeconds--;
                        if (State.RemainingSeconds <= 0)
                        {
                            State.RemainingSeconds = 0;
                            State.Phase = TimerPhase.WaitingToStand;
                            State.OverdueSitSeconds = 0;
                            RefreshTaglineForPhase();
                            string voice = SitReachedPrompts[_rng.Next(SitReachedPrompts.Length)];
                            RaiseAlert("⏰ 该站起来啦！", $"已连续坐满 {FormatMmSs(State.PhaseTotalSeconds)}，请站立 {Config.StandMinutes} 分钟。", voice, VoiceCue.SitUp);
                        }
                        break;

                    case TimerPhase.WaitingToStand:
                        State.DailyStats.TotalSitSeconds++;
                        State.OverdueSitSeconds++;
                        if (State.OverdueSitSeconds > 0 && State.OverdueSitSeconds % 180 == 0)
                        {
                            int mins = State.OverdueSitSeconds / 60;
                            RaiseAlert("🪑 久坐超时提醒", $"已经超时坐了 {mins} 分钟啦，快站起来吧！", $"已经超时坐了 {mins} 分钟啦，快起来站一站吧！", VoiceCue.Overdue);
                        }
                        break;

                    case TimerPhase.Standing:
                        State.DailyStats.TotalStandSeconds++;
                        State.StandElapsedSeconds++;
                        State.RemainingSeconds--;
                        if (State.RemainingSeconds <= 0)
                        {
                            State.RemainingSeconds = 0;
                            State.Phase = TimerPhase.StandCompleted;
                            State.DailyStats.CompletedRounds++;
                            RefreshTaglineForPhase();
                            string voice = StandDonePrompts[_rng.Next(StandDonePrompts.Length)];
                            RaiseAlert("🎉 站立目标达成！", $"已站满 {Config.StandMinutes} 分钟，可点击「坐下继续工作」获 {Config.SitMinutes} 分钟静坐。", voice, VoiceCue.StandDone);
                        }
                        break;

                    case TimerPhase.StandCompleted:
                        State.DailyStats.TotalStandSeconds++;
                        State.StandElapsedSeconds++;
                        break;
                }
            }

            if (!_lastSaveUtc.HasValue || (utcNow - _lastSaveUtc.Value).TotalSeconds >= 5)
            {
                SaveState();
                _lastSaveUtc = utcNow;
            }

            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        private bool EvaluateScheduleTransitions(DateTime now, bool emitAlerts)
        {
            string todayKey = now.ToString("yyyy-MM-dd");
            if (State.OffWorkDate == todayKey && State.Phase == TimerPhase.OffWork)
            {
                return false;
            }

            var morningStart = ParseTime(Config.MorningStartTime, new TimeSpan(9, 0, 0));
            var lunchStart = ParseTime(Config.LunchStartTime, new TimeSpan(12, 0, 0));
            var afternoonStart = ParseTime(Config.AfternoonStartTime, new TimeSpan(13, 30, 0));
            var tod = now.TimeOfDay;

            // Before 09:00 unless user manually started early
            if (tod < morningStart && State.ManualBeforeWorkOverrideDate != todayKey)
            {
                if (State.Phase != TimerPhase.BeforeWork && State.Phase != TimerPhase.Paused)
                {
                    State.Phase = TimerPhase.BeforeWork;
                    State.PhaseTotalSeconds = 1;
                    State.RemainingSeconds = 0;
                    RefreshTaglineForPhase();
                    return true;
                }
                return false;
            }

            // Reached 09:00 while waiting in BeforeWork
            if (tod >= morningStart && tod < lunchStart && State.Phase == TimerPhase.BeforeWork)
            {
                StartSittingCycle(SitFullSeconds, isShortened: false);
                RefreshTaglineForPhase();
                if (emitAlerts)
                {
                    RaiseAlert("☀️ 早安开工！", $"上午工作开始，本轮计时 {Config.SitMinutes} 分钟。", $"早安！{Config.MorningStartTime} 开工啦，先专心坐一会儿，{Config.SitMinutes} 分钟后我叫你起来！", VoiceCue.Morning);
                }
                return true;
            }

            // Lunch break 12:00 - 13:30 unless user manually skipped lunch break
            if (tod >= lunchStart && tod < afternoonStart && State.ManualLunchOverrideDate != todayKey)
            {
                if (State.Phase != TimerPhase.LunchBreak)
                {
                    // If user was actively standing when lunch arrived, log their standing time first
                    if (State.Phase == TimerPhase.Standing || State.Phase == TimerPhase.StandCompleted)
                    {
                        LogStandSession(State.StandElapsedSeconds, SitFullSeconds, State.Phase == TimerPhase.Standing);
                        if (State.Phase == TimerPhase.Standing)
                        {
                            State.DailyStats.EarlyEndRounds++;
                        }
                        State.StandElapsedSeconds = 0;
                    }
                    State.Phase = TimerPhase.LunchBreak;
                    State.PhaseTotalSeconds = 1;
                    State.RemainingSeconds = 0;
                    State.OverdueSitSeconds = 0;
                    RefreshTaglineForPhase();
                    if (emitAlerts)
                    {
                        RaiseAlert("🍱 午休时间到", $"12:00–{Config.AfternoonStartTime} 午休自动暂停提醒，好好吃饭休息吧！", $"十二点啦，午休时间到！快去吃饭休息，下午 {FormatSpokenTime(afternoonStart)} 我再继续叫你。", VoiceCue.Lunch);
                    }
                    return true;
                }
                return false;
            }

            // 13:30 Afternoon auto-resume
            if (tod >= afternoonStart && State.Phase == TimerPhase.LunchBreak)
            {
                State.ManualLunchOverrideDate = null;
                StartSittingCycle(SitFullSeconds, isShortened: false);
                RefreshTaglineForPhase();
                if (emitAlerts)
                {
                    RaiseAlert("⚡ 下午开工啦！", $"午休结束，恢复每坐 {Config.SitMinutes} 分钟站 {Config.StandMinutes} 分钟循环。", "午休结束，下午开工啦！新一轮计时开始，注意坐姿哦。", VoiceCue.Afternoon);
                }
                return true;
            }

            return false;
        }

        private void StartSittingCycle(int sitSeconds, bool isShortened)
        {
            State.Phase = TimerPhase.Sitting;
            State.PhaseTotalSeconds = Math.Max(1, sitSeconds);
            State.RemainingSeconds = Math.Max(1, sitSeconds);
            State.StandElapsedSeconds = 0;
            State.OverdueSitSeconds = 0;
            State.IsShortenedSit = isShortened;
        }

        public void StartStanding()
        {
            string todayKey = DateTime.Now.ToString("yyyy-MM-dd");
            if (State.Phase == TimerPhase.BeforeWork)
            {
                State.ManualBeforeWorkOverrideDate = todayKey;
            }
            else if (State.Phase == TimerPhase.LunchBreak)
            {
                State.ManualLunchOverrideDate = todayKey;
            }
            else if (State.Phase == TimerPhase.OffWork)
            {
                State.OffWorkDate = null;
            }

            State.Phase = TimerPhase.Standing;
            State.PhaseTotalSeconds = StandFullSeconds;
            State.RemainingSeconds = StandFullSeconds;
            State.StandElapsedSeconds = 0;
            State.OverdueSitSeconds = 0;
            RefreshTaglineForPhase();
            SaveState();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public int EndStanding()
        {
            int elapsed = State.StandElapsedSeconds;
            int nextSit = CalculateNextSitSeconds(elapsed);
            bool wasEarly = elapsed < StandFullSeconds;

            LogStandSession(elapsed, nextSit, wasEarly);

            if (wasEarly)
            {
                State.DailyStats.EarlyEndRounds++;
                State.IsShortenedSit = nextSit < SitFullSeconds;
                State.LastStandSummary = $"⚡ 上轮仅站 {FormatMmSs(elapsed)}，本轮静坐缩为 {FormatMmSs(nextSit)}";
            }
            else
            {
                State.IsShortenedSit = false;
                State.LastStandSummary = $"✨ 上轮站满 {FormatMmSs(elapsed)}，本轮可坐 {FormatMmSs(nextSit)}";
            }

            StartSittingCycle(nextSit, isShortened: wasEarly && nextSit < SitFullSeconds);
            RefreshTaglineForPhase();
            SaveState();
            StateChanged?.Invoke(this, EventArgs.Empty);

            if (wasEarly)
            {
                RaiseAlert("⚡ 已按比例缩短久坐时间", $"本轮站立 {FormatMmSs(elapsed)}，下次静坐缩为 {FormatMmSs(nextSit)}。",
                    $"已结束站立，你站了 {FormatSpokenDuration(elapsed)}，这次坐下调整为 {FormatSpokenDuration(nextSit)}。", VoiceCue.EarlySit, forceBalloon: false);
            }
            else
            {
                RaiseAlert("✨ 完美站立，继续加油！", $"本轮站立 {FormatMmSs(elapsed)}，可安心坐 {FormatMmSs(nextSit)}。",
                    $"太棒了，好好坐 {Config.SitMinutes} 分钟吧！", VoiceCue.StandDone, forceBalloon: false);
            }

            return nextSit;
        }

        private void LogStandSession(int elapsedSeconds, int nextSitSeconds, bool wasEarly)
        {
            if (elapsedSeconds <= 0) return;
            State.DailyStats.SessionLog.Insert(0, new StandSessionEntry
            {
                TimeLabel = DateTime.Now.ToString("HH:mm"),
                StandSeconds = elapsedSeconds,
                NextSitSeconds = nextSitSeconds,
                WasEarly = wasEarly
            });
            if (State.DailyStats.SessionLog.Count > 30)
            {
                State.DailyStats.SessionLog = State.DailyStats.SessionLog.Take(30).ToList();
            }
        }

        public void Snooze(int minutes = 5)
        {
            int sec = Math.Max(1, minutes) * 60;
            State.Phase = TimerPhase.Sitting;
            State.PhaseTotalSeconds = sec;
            State.RemainingSeconds = sec;
            State.OverdueSitSeconds = 0;
            State.IsShortenedSit = true;
            State.LastStandSummary = $"💤 推迟 {minutes} 分钟后再次提醒站立";
            RefreshTaglineForPhase();
            SaveState();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void TogglePause()
        {
            if (State.Phase == TimerPhase.Paused)
            {
                State.Phase = State.PausedFromPhase == TimerPhase.Paused ? TimerPhase.Sitting : State.PausedFromPhase;
            }
            else if (State.Phase == TimerPhase.Sitting || State.Phase == TimerPhase.WaitingToStand ||
                     State.Phase == TimerPhase.Standing || State.Phase == TimerPhase.StandCompleted)
            {
                State.PausedFromPhase = State.Phase;
                State.Phase = TimerPhase.Paused;
            }
            RefreshTaglineForPhase();
            SaveState();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void StartWorkNow()
        {
            string todayKey = DateTime.Now.ToString("yyyy-MM-dd");
            if (State.Phase == TimerPhase.BeforeWork)
            {
                State.ManualBeforeWorkOverrideDate = todayKey;
            }
            else if (State.Phase == TimerPhase.LunchBreak)
            {
                State.ManualLunchOverrideDate = todayKey;
            }
            else if (State.Phase == TimerPhase.OffWork)
            {
                State.OffWorkDate = null;
            }

            StartSittingCycle(SitFullSeconds, isShortened: false);
            RefreshTaglineForPhase();
            SaveState();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void EndWorkForToday()
        {
            if (State.Phase == TimerPhase.Standing || State.Phase == TimerPhase.StandCompleted)
            {
                LogStandSession(State.StandElapsedSeconds, SitFullSeconds, State.Phase == TimerPhase.Standing);
                if (State.Phase == TimerPhase.Standing)
                {
                    State.DailyStats.EarlyEndRounds++;
                }
                State.StandElapsedSeconds = 0;
            }

            State.OffWorkDate = DateTime.Now.ToString("yyyy-MM-dd");
            State.Phase = TimerPhase.OffWork;
            State.OverdueSitSeconds = 0;
            RefreshTaglineForPhase();
            SaveState();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ToggleMute()
        {
            if (IsEffectivelyMuted(DateTime.UtcNow))
            {
                Config.IsMuted = false;
                Config.MuteUntilUtc = null;
            }
            else
            {
                Config.IsMuted = true;
                Config.MuteUntilUtc = null;
            }
            SaveConfig();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void SetMeetingMute(int? minutes)
        {
            if (minutes == null)
            {
                // Permanent mute
                Config.IsMuted = true;
                Config.MuteUntilUtc = null;
            }
            else if (minutes.Value <= 0)
            {
                // Unmute immediately
                Config.IsMuted = false;
                Config.MuteUntilUtc = null;
            }
            else
            {
                Config.IsMuted = false;
                Config.MuteUntilUtc = DateTime.UtcNow.AddMinutes(minutes.Value);
            }
            SaveConfig();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ApplyConfig(AppConfig updated)
        {
            bool sitChanged = Config.SitMinutes != updated.SitMinutes;
            bool standChanged = Config.StandMinutes != updated.StandMinutes;

            Config = updated;

            if (sitChanged && State.Phase == TimerPhase.Sitting && !State.IsShortenedSit)
            {
                int full = SitFullSeconds;
                State.PhaseTotalSeconds = full;
                State.RemainingSeconds = Math.Min(State.RemainingSeconds, full);
            }
            if (standChanged && State.Phase == TimerPhase.Standing)
            {
                int full = StandFullSeconds;
                State.PhaseTotalSeconds = full;
                State.RemainingSeconds = Math.Max(0, full - State.StandElapsedSeconds);
            }

            SaveAll(force: true);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ResetToday()
        {
            State.DailyStats = new DailyStats
            {
                DateKey = DateTime.Now.ToString("yyyy-MM-dd")
            };
            State.LastStandSummary = "";
            StartSittingCycle(SitFullSeconds, isShortened: false);
            RefreshTaglineForPhase();
            SaveState();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public string GetCurrentTagline() => _currentTagline;

        private void RefreshTaglineForPhase()
        {
            _currentTagline = State.Phase switch
            {
                TimerPhase.Sitting => State.IsShortenedSit && !string.IsNullOrEmpty(State.LastStandSummary)
                    ? State.LastStandSummary
                    : SittingTaglines[_rng.Next(SittingTaglines.Length)],
                TimerPhase.WaitingToStand => "别再坐着啦，快点击下方按钮站起来！",
                TimerPhase.Standing => StandingTaglines[_rng.Next(StandingTaglines.Length)],
                TimerPhase.StandCompleted => "太稳了！已达标，继续站就是赚到健康~",
                TimerPhase.LunchBreak => "12:00–13:30 午休中，一点半自动恢复计时",
                TimerPhase.BeforeWork => $"9:00 自动开工，也可点下方提前开始",
                TimerPhase.Paused => "已临时暂停，准备好了点继续就行~",
                TimerPhase.OffWork => "今日辛苦啦！明早 9:00 自动开启新一天",
                _ => "陪你一起保持好体态~"
            };
        }

        private void RaiseAlert(string title, string message, string voiceText, VoiceCue cue = VoiceCue.None, bool forceBalloon = true)
        {
            AlertTriggered?.Invoke(this, new AlertEventArgs
            {
                Title = title,
                Message = message,
                VoiceText = voiceText,
                Cue = cue,
                ForceBalloonEvenIfMuted = forceBalloon
            });
        }

        public void SaveConfig()
        {
            try
            {
                File.WriteAllText(_configPath, JsonSerializer.Serialize(Config, JsonOptions));
            }
            catch
            {
                // Ignore IO error
            }
        }

        public void SaveState()
        {
            try
            {
                File.WriteAllText(_statePath, JsonSerializer.Serialize(State, JsonOptions));
            }
            catch
            {
                // Ignore IO error
            }
        }

        public void SaveAll(bool force = false)
        {
            SaveConfig();
            SaveState();
            if (force) _lastSaveUtc = DateTime.UtcNow;
        }

        public static string FormatMmSs(int totalSeconds)
        {
            int s = Math.Max(0, totalSeconds);
            int m = s / 60;
            int r = s % 60;
            return $"{m:D2}:{r:D2}";
        }

        private static string FormatSpokenDuration(int seconds)
        {
            int m = seconds / 60;
            int s = seconds % 60;
            if (m > 0 && s > 0) return $"{m}分{s}秒";
            if (m > 0) return $"{m}分钟";
            return $"{s}秒";
        }

        private static string FormatSpokenTime(TimeSpan ts)
        {
            return ts.Minutes == 0 ? $"{ts.Hours}点" : $"{ts.Hours}点{ts.Minutes}分";
        }

        public static void RunSelfTest()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "StandUpBuddy_SelfTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                var engine = new StandTimerEngine(tempDir);

                // 1. Proportional sitting math (default 40m sit : 10m stand)
                Trace.Assert(engine.CalculateNextSitSeconds(600) == 2400, "10m stand should give 40m sit");
                Trace.Assert(engine.CalculateNextSitSeconds(300) == 1200, "5m stand should give 20m sit");
                Trace.Assert(engine.CalculateNextSitSeconds(180) == 720, "3m stand should give 12m sit");
                Trace.Assert(engine.CalculateNextSitSeconds(10) == 60, "10s stand should clamp to 60s floor");
                Trace.Assert(engine.CalculateNextSitSeconds(720) == 2400, "12m stand should cap at 40m sit");

                // 2. Early end standing flow & daily stats accumulation
                var tMorning = new DateTime(2026, 12, 2, 9, 30, 0);
                engine.RolloverToNewDay(tMorning);
                engine.StartStanding();
                for (int i = 0; i < 180; i++)
                {
                    engine.Tick(tMorning.AddSeconds(i + 1), DateTime.UtcNow);
                }
                if (engine.State.DailyStats.TotalStandSeconds != 180)
                    throw new Exception($"Expected 180 stand seconds, got {engine.State.DailyStats.TotalStandSeconds}");
                int nextSit = engine.EndStanding();
                if (nextSit != 720 || engine.State.RemainingSeconds != 720 || !engine.State.IsShortenedSit)
                    throw new Exception($"Expected 720s shortened sit, got {nextSit}s");

                // 3. Over-stand 12m -> cap 40m sit, record full 720s stand
                engine.StartStanding();
                for (int i = 0; i < 720; i++)
                {
                    engine.Tick(tMorning.AddSeconds(200 + i), DateTime.UtcNow);
                }
                if (engine.State.Phase != TimerPhase.StandCompleted)
                    throw new Exception("Expected StandCompleted after 10m+");
                int cappedSit = engine.EndStanding();
                if (cappedSit != 2400)
                    throw new Exception($"Expected 2400s capped sit, got {cappedSit}");
                if (engine.State.DailyStats.TotalStandSeconds != 900)
                    throw new Exception($"Expected 900 total stand seconds, got {engine.State.DailyStats.TotalStandSeconds}");

                // 4. Lunch break 12:00 auto-pause & 13:30 auto-resume
                engine.Tick(new DateTime(2026, 12, 2, 12, 0, 5), DateTime.UtcNow);
                if (engine.State.Phase != TimerPhase.LunchBreak)
                    throw new Exception($"Expected LunchBreak at 12:00:05, got {engine.State.Phase}");
                engine.Tick(new DateTime(2026, 12, 2, 13, 30, 5), DateTime.UtcNow);
                if (engine.State.Phase != TimerPhase.Sitting)
                    throw new Exception($"Expected Sitting at 13:30:05, got {engine.State.Phase}");

                // 5. Meeting DND mute & auto-expiry
                var nowUtc = DateTime.UtcNow;
                engine.SetMeetingMute(30);
                if (!engine.IsEffectivelyMuted(nowUtc))
                    throw new Exception("Expected muted during meeting DND");
                engine.Tick(new DateTime(2026, 12, 2, 14, 1, 0), nowUtc.AddMinutes(31));
                if (engine.IsEffectivelyMuted(nowUtc.AddMinutes(31)))
                    throw new Exception("Expected unmuted after 31m");

                Console.WriteLine("SELF_TEST_PASSED");
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }
    }
}
