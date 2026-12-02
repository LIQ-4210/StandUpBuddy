using System;
using System.Collections.Generic;

namespace StandUpBuddy.Models
{
    public enum TimerPhase
    {
        BeforeWork,
        Sitting,
        WaitingToStand,
        Standing,
        StandCompleted,
        LunchBreak,
        Paused,
        OffWork
    }

    public enum VoiceCue
    {
        None,
        SitUp,
        StandDone,
        EarlySit,
        Overdue,
        Morning,
        Lunch,
        Afternoon,
        Unmute,
        Test
    }

    public sealed class AppConfig
    {
        public int SitMinutes { get; set; } = 40;
        public int StandMinutes { get; set; } = 10;
        public int DailyStandGoalMinutes { get; set; } = 90;

        public string MorningStartTime { get; set; } = "09:00";
        public string LunchStartTime { get; set; } = "12:00";
        public string AfternoonStartTime { get; set; } = "13:30";

        public bool IsMuted { get; set; } = false;
        public DateTime? MuteUntilUtc { get; set; }

        public string VoiceName { get; set; } = "pack:xiaoyi";
        public bool VoicePackMigrated { get; set; } = false;
        public int Volume { get; set; } = 90;

        public bool AlwaysOnTop { get; set; } = true;
        public bool IsMiniMode { get; set; } = false;
        public double? WindowLeft { get; set; }
        public double? WindowTop { get; set; }
    }

    public sealed class StandSessionEntry
    {
        public string TimeLabel { get; set; } = "";
        public int StandSeconds { get; set; }
        public int NextSitSeconds { get; set; }
        public bool WasEarly { get; set; }
    }

    public sealed class DailyStats
    {
        public string DateKey { get; set; } = "";
        public int TotalSitSeconds { get; set; }
        public int TotalStandSeconds { get; set; }
        public int CompletedRounds { get; set; }
        public int EarlyEndRounds { get; set; }
        public List<StandSessionEntry> SessionLog { get; set; } = new List<StandSessionEntry>();
    }

    public sealed class PersistedState
    {
        public TimerPhase Phase { get; set; } = TimerPhase.Sitting;
        public TimerPhase PausedFromPhase { get; set; } = TimerPhase.Sitting;
        public int PhaseTotalSeconds { get; set; } = 2400;
        public int RemainingSeconds { get; set; } = 2400;
        public int StandElapsedSeconds { get; set; } = 0;
        public int OverdueSitSeconds { get; set; } = 0;
        public bool IsShortenedSit { get; set; } = false;
        public string LastStandSummary { get; set; } = "";

        public string? ManualLunchOverrideDate { get; set; }
        public string? ManualBeforeWorkOverrideDate { get; set; }
        public string? OffWorkDate { get; set; }

        public DailyStats DailyStats { get; set; } = new DailyStats();
        public List<DailyStats> History { get; set; } = new List<DailyStats>();
    }
}
