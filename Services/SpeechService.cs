using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Speech.Synthesis;
using System.Windows;
using System.Windows.Media;
using StandUpBuddy.Models;

namespace StandUpBuddy.Services
{
    public sealed class VoiceOption
    {
        public string Id { get; init; } = "";
        public string DisplayName { get; init; } = "";
    }

    public sealed class SpeechService : IDisposable
    {
        private static readonly VoiceOption[] NeuralPacks =
        {
            new VoiceOption { Id = "pack:xiaoyi", DisplayName = "✨ 元气甜妹 · 晓伊（推荐）" },
            new VoiceOption { Id = "pack:xiaobei", DisplayName = "🤣 东北喜剧人 · 晓北" },
            new VoiceOption { Id = "pack:xiaoxiao", DisplayName = "🌿 温柔治愈 · 晓晓" },
            new VoiceOption { Id = "pack:yunxi", DisplayName = "☀️ 阳光暖男 · 云希" }
        };

        private static readonly Dictionary<VoiceCue, string[]> CueFiles = new Dictionary<VoiceCue, string[]>
        {
            [VoiceCue.SitUp] = new[] { "sit_up_1.mp3", "sit_up_2.mp3", "sit_up_3.mp3", "sit_up_4.mp3" },
            [VoiceCue.StandDone] = new[] { "stand_done_1.mp3", "stand_done_2.mp3", "stand_done_3.mp3" },
            [VoiceCue.EarlySit] = new[] { "early_sit_1.mp3", "early_sit_2.mp3" },
            [VoiceCue.Overdue] = new[] { "overdue_1.mp3", "overdue_2.mp3" },
            [VoiceCue.Morning] = new[] { "morning.mp3" },
            [VoiceCue.Lunch] = new[] { "lunch.mp3" },
            [VoiceCue.Afternoon] = new[] { "afternoon.mp3" },
            [VoiceCue.Unmute] = new[] { "unmute.mp3" },
            [VoiceCue.Test] = new[] { "test.mp3" }
        };

        private static readonly string[] PreviewRotation =
        {
            "test.mp3", "sit_up_1.mp3", "sit_up_2.mp3", "stand_done_1.mp3", "early_sit_1.mp3"
        };

        private readonly object _lock = new object();
        private readonly Random _rng = new Random();
        private readonly Dictionary<VoiceCue, string> _lastClip = new Dictionary<VoiceCue, string>();
        private SpeechSynthesizer? _synthesizer;
        private MediaPlayer? _player;
        private string _selectedVoiceId = "pack:xiaoyi";
        private int _volume = 90;
        private int _previewIndex = 0;

        public SpeechService()
        {
            TryInitSapi();
        }

        private void TryInitSapi()
        {
            try
            {
                _synthesizer = new SpeechSynthesizer();
                _synthesizer.SetOutputToDefaultAudioDevice();
                _synthesizer.Volume = Math.Clamp(_volume, 0, 100);
                _synthesizer.Rate = 0;
            }
            catch
            {
                _synthesizer = null;
            }
        }

        public List<VoiceOption> GetVoiceOptions()
        {
            var list = new List<VoiceOption>(NeuralPacks);
            try
            {
                using var temp = new SpeechSynthesizer();
                var voices = temp.GetInstalledVoices()
                    .Where(v => v.Enabled)
                    .Select(v => v.VoiceInfo)
                    .OrderByDescending(v => v.Culture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                foreach (var v in voices)
                {
                    list.Add(new VoiceOption
                    {
                        Id = "sapi:" + v.Name,
                        DisplayName = $"🤖 系统经典 · {v.Name}"
                    });
                }
            }
            catch
            {
                // Ignore if SAPI unavailable
            }
            return list;
        }

        public void SetVoice(string voiceId)
        {
            if (string.IsNullOrWhiteSpace(voiceId)) return;
            _selectedVoiceId = voiceId;
            if (voiceId.StartsWith("sapi:", StringComparison.OrdinalIgnoreCase))
            {
                string sapiName = voiceId.Substring("sapi:".Length);
                lock (_lock)
                {
                    try
                    {
                        _synthesizer?.SelectVoice(sapiName);
                    }
                    catch
                    {
                        // Ignore
                    }
                }
            }
        }

        public void SetVolume(int volume)
        {
            _volume = Math.Clamp(volume, 0, 100);
            lock (_lock)
            {
                try
                {
                    if (_synthesizer != null)
                    {
                        _synthesizer.Volume = _volume;
                    }
                }
                catch
                {
                    // Ignore
                }
            }
            RunOnUi(() =>
            {
                if (_player != null)
                {
                    _player.Volume = _volume / 100.0;
                }
            });
        }

        public void PlayCue(VoiceCue cue, string fallbackText)
        {
            if (_selectedVoiceId.StartsWith("pack:", StringComparison.OrdinalIgnoreCase))
            {
                string packId = _selectedVoiceId.Substring("pack:".Length);
                string? clipPath = PickClipPath(packId, cue);
                if (!string.IsNullOrEmpty(clipPath))
                {
                    PlayMp3File(clipPath);
                    return;
                }
            }

            SpeakSapiAsync(fallbackText);
        }

        public void PlaySamplePreview()
        {
            if (_selectedVoiceId.StartsWith("pack:", StringComparison.OrdinalIgnoreCase))
            {
                string packId = _selectedVoiceId.Substring("pack:".Length);
                string fileName = PreviewRotation[_previewIndex % PreviewRotation.Length];
                _previewIndex++;
                string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Voices", packId, fileName);
                if (File.Exists(path))
                {
                    PlayMp3File(path);
                    return;
                }
            }

            SpeakSapiAsync("你好！我是你的站立提醒小助手，到点我就叫你起来活动哦！");
        }

        private string? PickClipPath(string packId, VoiceCue cue)
        {
            if (!CueFiles.TryGetValue(cue, out var candidates) || candidates.Length == 0)
            {
                return null;
            }

            string chosen = candidates[0];
            if (candidates.Length > 1)
            {
                _lastClip.TryGetValue(cue, out string? prev);
                var pool = candidates.Where(c => c != prev).ToArray();
                chosen = pool.Length > 0 ? pool[_rng.Next(pool.Length)] : candidates[_rng.Next(candidates.Length)];
            }
            _lastClip[cue] = chosen;

            string fullPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Voices", packId, chosen);
            return File.Exists(fullPath) ? fullPath : null;
        }

        private void PlayMp3File(string fullPath)
        {
            StopSapiOnly();
            RunOnUi(() =>
            {
                try
                {
                    _player ??= new MediaPlayer();
                    _player.Stop();
                    _player.Close();
                    _player.Volume = Math.Clamp(_volume, 0, 100) / 100.0;
                    _player.Open(new Uri(fullPath, UriKind.Absolute));
                    _player.Play();
                }
                catch
                {
                    // Never crash on audio error
                }
            });
        }

        public void SpeakAsync(string text)
        {
            SpeakSapiAsync(text);
        }

        private void SpeakSapiAsync(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            StopPlayerOnly();
            lock (_lock)
            {
                try
                {
                    if (_synthesizer == null) TryInitSapi();
                    if (_synthesizer == null) return;
                    _synthesizer.SpeakAsyncCancelAll();
                    _synthesizer.SpeakAsync(text);
                }
                catch
                {
                    // Ignore
                }
            }
        }

        public void Stop()
        {
            StopPlayerOnly();
            StopSapiOnly();
        }

        private void StopPlayerOnly()
        {
            RunOnUi(() =>
            {
                try
                {
                    _player?.Stop();
                    _player?.Close();
                }
                catch
                {
                    // Ignore
                }
            });
        }

        private void StopSapiOnly()
        {
            lock (_lock)
            {
                try
                {
                    _synthesizer?.SpeakAsyncCancelAll();
                }
                catch
                {
                    // Ignore
                }
            }
        }

        private static void RunOnUi(Action action)
        {
            try
            {
                var disp = Application.Current?.Dispatcher;
                if (disp == null) return;
                if (disp.CheckAccess()) action();
                else disp.BeginInvoke(action);
            }
            catch
            {
                // Ignore
            }
        }

        public void Dispose()
        {
            Stop();
            RunOnUi(() =>
            {
                try { _player?.Close(); } catch { }
                _player = null;
            });
            lock (_lock)
            {
                try
                {
                    _synthesizer?.SpeakAsyncCancelAll();
                    _synthesizer?.Dispose();
                }
                catch
                {
                    // Ignore
                }
                _synthesizer = null;
            }
        }
    }
}
