using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using StandUpBuddy.Models;

namespace StandUpBuddy.Controls
{
    public partial class MascotControl : UserControl
    {
        private readonly DispatcherTimer _animTimer;
        private double _time;
        private TimerPhase _phase = TimerPhase.Sitting;
        private double _progress;
        private bool _dailyGoalReached;

        public MascotControl()
        {
            InitializeComponent();
            _animTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(33)
            };
            _animTimer.Tick += OnAnimTick;
            Loaded += (_, _) => _animTimer.Start();
            Unloaded += (_, _) => _animTimer.Stop();
        }

        public void UpdateMood(TimerPhase phase, double progress, bool dailyGoalReached)
        {
            _phase = phase;
            _progress = Math.Clamp(progress, 0, 1);
            _dailyGoalReached = dailyGoalReached;

            ApplyVisualMood();
        }

        private void ApplyVisualMood()
        {
            CrownShape.Visibility = _dailyGoalReached ? Visibility.Visible : Visibility.Collapsed;
            SparkleLeft.Visibility = (_phase == TimerPhase.Standing || _phase == TimerPhase.StandCompleted)
                ? Visibility.Visible : Visibility.Collapsed;
            SparkleRight.Visibility = SparkleLeft.Visibility;

            AlertBadge.Visibility = _phase == TimerPhase.WaitingToStand ? Visibility.Visible : Visibility.Collapsed;
            ZzzText.Visibility = (_phase == TimerPhase.LunchBreak || _phase == TimerPhase.OffWork || _phase == TimerPhase.BeforeWork)
                ? Visibility.Visible : Visibility.Collapsed;

            bool showSweat = (_phase == TimerPhase.Sitting && _progress >= 0.78) || _phase == TimerPhase.WaitingToStand;
            SweatDrop.Visibility = showSweat ? Visibility.Visible : Visibility.Collapsed;

            if (_phase == TimerPhase.Standing || _phase == TimerPhase.StandCompleted)
            {
                NormalEyes.Visibility = Visibility.Collapsed;
                HappyEyes.Visibility = Visibility.Visible;
                SleepEyes.Visibility = Visibility.Collapsed;
                BodyGradTop.Color = Color.FromRgb(110, 231, 183);
                BodyGradBot.Color = Color.FromRgb(16, 185, 129);
                LeftArm.Background = new SolidColorBrush(Color.FromRgb(110, 231, 183));
                RightArm.Background = new SolidColorBrush(Color.FromRgb(110, 231, 183));
                LeftFoot.Fill = new SolidColorBrush(Color.FromRgb(5, 150, 105));
                RightFoot.Fill = new SolidColorBrush(Color.FromRgb(5, 150, 105));
                MouthPath.Data = Geometry.Parse("M 52,69 Q 60,79 68,69");
            }
            else if (_phase == TimerPhase.WaitingToStand)
            {
                NormalEyes.Visibility = Visibility.Visible;
                HappyEyes.Visibility = Visibility.Collapsed;
                SleepEyes.Visibility = Visibility.Collapsed;
                BodyGradTop.Color = Color.FromRgb(253, 186, 116);
                BodyGradBot.Color = Color.FromRgb(249, 115, 22);
                LeftArm.Background = new SolidColorBrush(Color.FromRgb(253, 186, 116));
                RightArm.Background = new SolidColorBrush(Color.FromRgb(253, 186, 116));
                LeftFoot.Fill = new SolidColorBrush(Color.FromRgb(234, 88, 12));
                RightFoot.Fill = new SolidColorBrush(Color.FromRgb(234, 88, 12));
                MouthPath.Data = Geometry.Parse("M 55,72 A 5,5 0 1 1 65,72 A 5,5 0 1 1 55,72");
            }
            else if (_phase == TimerPhase.LunchBreak || _phase == TimerPhase.OffWork || _phase == TimerPhase.BeforeWork)
            {
                NormalEyes.Visibility = Visibility.Collapsed;
                HappyEyes.Visibility = Visibility.Collapsed;
                SleepEyes.Visibility = Visibility.Visible;
                BodyGradTop.Color = Color.FromRgb(196, 181, 253);
                BodyGradBot.Color = Color.FromRgb(139, 92, 246);
                LeftArm.Background = new SolidColorBrush(Color.FromRgb(196, 181, 253));
                RightArm.Background = new SolidColorBrush(Color.FromRgb(196, 181, 253));
                LeftFoot.Fill = new SolidColorBrush(Color.FromRgb(109, 40, 217));
                RightFoot.Fill = new SolidColorBrush(Color.FromRgb(109, 40, 217));
                MouthPath.Data = Geometry.Parse("M 56,71 Q 60,74 64,71");
            }
            else
            {
                NormalEyes.Visibility = Visibility.Visible;
                HappyEyes.Visibility = Visibility.Collapsed;
                SleepEyes.Visibility = Visibility.Collapsed;
                BodyGradTop.Color = Color.FromRgb(147, 197, 253);
                BodyGradBot.Color = Color.FromRgb(59, 130, 246);
                LeftArm.Background = new SolidColorBrush(Color.FromRgb(147, 197, 253));
                RightArm.Background = new SolidColorBrush(Color.FromRgb(147, 197, 253));
                LeftFoot.Fill = new SolidColorBrush(Color.FromRgb(37, 99, 235));
                RightFoot.Fill = new SolidColorBrush(Color.FromRgb(37, 99, 235));
                MouthPath.Data = _phase == TimerPhase.Paused
                    ? Geometry.Parse("M 55,72 L 65,72")
                    : Geometry.Parse("M 54,70 Q 60,75 66,70");
            }
        }

        private void OnAnimTick(object? sender, EventArgs e)
        {
            _time += 0.033;

            switch (_phase)
            {
                case TimerPhase.WaitingToStand:
                {
                    double jump = Math.Abs(Math.Sin(_time * 6.5)) * -10.0;
                    BodyTranslate.Y = jump;
                    BodyScale.ScaleX = 1.0 + (jump < -5 ? -0.04 : 0.03);
                    BodyScale.ScaleY = 1.0 + (jump < -5 ? 0.05 : -0.03);
                    LeftArmRotate.Angle = 120 + Math.Sin(_time * 12.0) * 28;
                    RightArmRotate.Angle = -120 - Math.Sin(_time * 12.0) * 28;
                    ShadowScale.ScaleX = 1.0 - Math.Abs(jump) * 0.02;
                    SweatTranslate.Y = (_time * 12) % 8;
                    break;
                }
                case TimerPhase.Standing:
                case TimerPhase.StandCompleted:
                {
                    double stretch = Math.Sin(_time * 3.5);
                    BodyTranslate.Y = -4 + stretch * 3.5;
                    BodyScale.ScaleX = 0.94;
                    BodyScale.ScaleY = 1.08;
                    LeftArmRotate.Angle = 145 + stretch * 22;
                    RightArmRotate.Angle = -145 + stretch * 22;
                    ShadowScale.ScaleX = 0.92 + stretch * 0.05;
                    double s1 = 0.65 + Math.Sin(_time * 5.0) * 0.35;
                    double s2 = 0.65 + Math.Cos(_time * 5.0) * 0.35;
                    SparkleLeftScale.ScaleX = s1;
                    SparkleLeftScale.ScaleY = s1;
                    SparkleRightScale.ScaleX = s2;
                    SparkleRightScale.ScaleY = s2;
                    break;
                }
                case TimerPhase.LunchBreak:
                case TimerPhase.OffWork:
                case TimerPhase.BeforeWork:
                {
                    double breath = Math.Sin(_time * 1.8);
                    BodyTranslate.Y = 2 + breath * 1.5;
                    BodyScale.ScaleX = 1.02 + breath * 0.02;
                    BodyScale.ScaleY = 0.97 - breath * 0.02;
                    LeftArmRotate.Angle = 16;
                    RightArmRotate.Angle = -16;
                    ShadowScale.ScaleX = 1.04;
                    ZzzTranslate.Y = -((_time * 8) % 10);
                    break;
                }
                default:
                {
                    double bob = Math.Sin(_time * 2.4) * 2.0;
                    BodyTranslate.Y = bob;
                    BodyScale.ScaleX = 1.03;
                    BodyScale.ScaleY = 0.96;
                    LeftArmRotate.Angle = 18 + Math.Sin(_time * 2.4) * 6;
                    RightArmRotate.Angle = -18 - Math.Sin(_time * 2.4) * 6;
                    ShadowScale.ScaleX = 1.02;
                    SweatTranslate.Y = (_time * 9) % 7;

                    // Cute periodic eye blink
                    double blinkCycle = _time % 3.8;
                    double eyeY = (blinkCycle > 3.65) ? 0.12 : 1.0;
                    LeftEyeScale.ScaleY = eyeY;
                    RightEyeScale.ScaleY = eyeY;
                    break;
                }
            }
        }
    }
}
