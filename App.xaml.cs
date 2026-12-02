using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using StandUpBuddy.Services;

namespace StandUpBuddy
{
    public partial class App : Application
    {
        private const string MutexName = @"Global\StandUpBuddy_SingleInstance_Mutex";
        private const string ShowEventName = @"Global\StandUpBuddy_ShowWindow_Event";

        private Mutex? _mutex;
        private EventWaitHandle? _showEvent;
        private StandTimerEngine? _engine;
        private SpeechService? _speech;
        private TrayService? _tray;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            if (e.Args.Any(a => string.Equals(a, "--self-test", StringComparison.OrdinalIgnoreCase)))
            {
                try
                {
                    string icoPath = Path.Combine(AppContext.BaseDirectory, "StandUpBuddy.ico");
                    IconGenerator.SaveIconToFile(icoPath);
                    VerifyVoicePacks();
                    StandTimerEngine.RunSelfTest();
                    Environment.Exit(0);
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("SELF_TEST_FAILED: " + ex);
                    Environment.Exit(1);
                }
                return;
            }

            if (e.Args.Any(a => string.Equals(a, "--generate-icon", StringComparison.OrdinalIgnoreCase)))
            {
                string icoPath = Path.Combine(AppContext.BaseDirectory, "StandUpBuddy.ico");
                IconGenerator.SaveIconToFile(icoPath);
                Environment.Exit(0);
                return;
            }

            DispatcherUnhandledException += (_, args) =>
            {
                WriteCrashLog(args.Exception);
            };
            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            {
                if (args.ExceptionObject is Exception ex) WriteCrashLog(ex);
            };

            bool createdNew;
            _mutex = new Mutex(true, MutexName, out createdNew);
            if (!createdNew)
            {
                try
                {
                    using var ev = EventWaitHandle.OpenExisting(ShowEventName);
                    ev.Set();
                }
                catch
                {
                    // Ignore
                }
                Shutdown();
                return;
            }

            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

            try
            {
                string icoPath = Path.Combine(AppContext.BaseDirectory, "StandUpBuddy.ico");
                if (!File.Exists(icoPath))
                {
                    IconGenerator.SaveIconToFile(icoPath);
                }
            }
            catch
            {
                // Non-fatal
            }

            _engine = new StandTimerEngine();
            _speech = new SpeechService();
            _tray = new TrayService();

            var mainWindow = new MainWindow(_engine, _speech, _tray);
            MainWindow = mainWindow;
            mainWindow.Show();

            Task.Run(() =>
            {
                while (_showEvent != null)
                {
                    try
                    {
                        if (_showEvent.WaitOne())
                        {
                            Dispatcher.Invoke(() => mainWindow.ShowAndActivate());
                        }
                    }
                    catch
                    {
                        break;
                    }
                }
            });
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try { _showEvent?.Dispose(); } catch { }
            _showEvent = null;
            try { _tray?.Dispose(); } catch { }
            try { _speech?.Dispose(); } catch { }
            try { _mutex?.ReleaseMutex(); _mutex?.Dispose(); } catch { }
            base.OnExit(e);
        }

        private static void VerifyVoicePacks()
        {
            string root = Path.Combine(AppContext.BaseDirectory, "Assets", "Voices");
            string[] packs = { "xiaoyi", "xiaobei", "xiaoxiao", "yunxi" };
            string[] files =
            {
                "sit_up_1.mp3", "sit_up_2.mp3", "sit_up_3.mp3", "sit_up_4.mp3",
                "stand_done_1.mp3", "stand_done_2.mp3", "stand_done_3.mp3",
                "early_sit_1.mp3", "early_sit_2.mp3",
                "overdue_1.mp3", "overdue_2.mp3",
                "morning.mp3", "lunch.mp3", "afternoon.mp3", "unmute.mp3", "test.mp3"
            };
            foreach (var p in packs)
            {
                foreach (var f in files)
                {
                    string path = Path.Combine(root, p, f);
                    var fi = new FileInfo(path);
                    if (!fi.Exists || fi.Length < 5000)
                    {
                        throw new Exception($"Voice asset missing or invalid: {path}");
                    }
                }
            }
        }

        private static void WriteCrashLog(Exception ex)
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "StandUpBuddy");
                Directory.CreateDirectory(dir);
                File.AppendAllText(
                    Path.Combine(dir, "crash.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\r\n\r\n");
            }
            catch
            {
                // Ignore
            }
        }
    }
}
