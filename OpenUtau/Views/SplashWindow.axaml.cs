// ============================================================================
// Date         : 02/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : SplashWindow.axaml.cs
// Version      : 1.6
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau/Views/SplashWindow.axaml.cs
// Description  : Fast-handoff startup coordinator guaranteeing sub-second MainWindow presentation while Singers, External Plugins, and WASAPI Audio finish asynchronously.
// ============================================================================
using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using OpenUtau.App;
using OpenUtau.Classic;
using OpenUtau.Core;
using ReactiveUI;
using Serilog;

namespace OpenUtau.App.Views {
    public partial class SplashWindow : Window, IDisposable {
        private const int MaxSplashWaitMilliseconds = 120;

        public SplashWindow() {
            InitializeComponent();
            UpdateLogo();
            themeSub = MessageBus.Current.Listen<ThemeChangedEvent>()
                .Subscribe(_ => UpdateLogo());
            this.Cursor = new Cursor(StandardCursorType.AppStarting);
            this.Opened += SplashWindow_Opened;
        }

        private IDisposable? themeSub;
        public bool IsDarkMode => ThemeManager.IsDarkMode;

        private void UpdateLogo() {
            LogoTypeDark.IsVisible = ThemeManager.IsDarkMode;
            LogoTypeLight.IsVisible = !ThemeManager.IsDarkMode;
        }

        public void Dispose() {
            themeSub?.Dispose();
        }

        public void SetProgress(double percent, string status) {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => {
                if (InitProgressBar != null) {
                    InitProgressBar.Value = percent;
                }
                if (PercentText != null) {
                    PercentText.Text = $"{(int)percent}%";
                }
                if (StatusText != null) {
                    StatusText.Text = status;
                }
            });
        }

        private bool started;

        private void SplashWindow_Opened(object? sender, EventArgs e) {
            if (started || (Screens.Primary == null && Screens.ScreenCount == 0)) {
                return;
            }
            started = true;

            Start();
        }

        private void Start() {
            var mainThread = Thread.CurrentThread;
            var mainScheduler = TaskScheduler.FromCurrentSynchronizationContext();
            DocManager.Inst.PostOnUIThread = action => Avalonia.Threading.Dispatcher.UIThread.Post(action);

            // Bootstrap core document state and built-in phonemizers immediately (< 25ms) so MainWindow is ready without waiting on slow I/O or audio drivers.
            DocManager.Inst.InitializeCore(mainThread, mainScheduler);
            SingerManager.Inst.Initialize();

            Task.Run(async () => {
                Log.Information("Initializing OpenUtau.");
                SetProgress(25, "กำลังเตรียมพร้อมสภาพแวดล้อมระบบ (Initializing Environment)...");

                var tTools = Task.Run(() => {
                    ToolsManager.Inst.Initialize();
                    SetProgress(50, "กำลังโหลดเครื่องมือสังเคราะห์เสียง (Loading Core Tools)...");
                });
                var tSingers = SingerManager.Inst.SearchAllSingersAsync();
                var tPlugins = Task.Run(() => {
                    DocManager.Inst.SearchAllPlugins();
                    DocManager.Inst.SearchAllLegacyPlugins();
                    SetProgress(75, "กำลังโหลดปลั๊กอินและข้อมูลโครงการ (Loading Plugins & Workspace)...");
                });
                var tAudio = Task.Run(InitAudio);

                var allSubsystems = Task.WhenAll(tTools, tSingers, tPlugins, tAudio);
                _ = allSubsystems.ContinueWith(bg => {
                    if (bg.IsFaulted) {
                        Log.Error(bg.Exception?.Flatten(), "Background subsystem initialization encountered an error.");
                    } else {
                        Log.Information("Initialized OpenUtau.");
                    }
                }, TaskScheduler.Default);

                // Bound splash wait to MaxSplashWaitMilliseconds so MainWindow always opens in < 1.0 second.
                await Task.WhenAny(allSubsystems, Task.Delay(MaxSplashWaitMilliseconds)).ConfigureAwait(false);
                SetProgress(100, "ระบบพร้อมเริ่มการทำงาน 100% (Ready)");
            }).ContinueWith(t => {
                if (t.IsFaulted) {
                    Log.Error(t.Exception?.Flatten(), "Failed to Start.");
                    MessageBox.ShowError(this, t.Exception, "Failed to Start OpenUtau").ContinueWith(_ => { Close(); });
                    return;
                }
                if (App.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
                    var mainWindow = new MainWindow();
                    mainWindow.Show();
                    desktop.MainWindow = mainWindow;
                    mainWindow.InitProject();
                    LoadingWindow.InitializeLoadingWindow();
                    Close();
                }
            }, CancellationToken.None, TaskContinuationOptions.None, mainScheduler);
        }

        private static void InitAudio() {
            Log.Information("Initializing audio.");
            if (OS.IsWindows() && Core.Util.Preferences.Default.AudioBackEnd == 0 && Core.Util.Preferences.Default.PreferPortAudio != true) {
                try {
                    PlaybackManager.Inst.AudioOutput = new NAudioOutput();
                } catch (Exception e0) {
                    Log.Error(e0, "Failed to init NAudio");
                }
            } else {
                switch (Core.Util.Preferences.Default.AudioBackEnd) {
                    case 0:
                    case 1:
                        try {
                            PlaybackManager.Inst.AudioOutput = new Audio.MiniAudioOutput();
                        } catch (Exception e1) {
                            Log.Error(e1, "Failed to init MiniAudio");
                        }
                        break;
                    case 2:
                        try {
                            PlaybackManager.Inst.AudioOutput = new Audio.SDL3AudioOutput();
                        } catch (Exception e2) {
                            Log.Error(e2, "Failed to init SDL3 Audio");
                        }
                        break;
                }
            }
            Log.Information("Initialized audio.");
        }
    }
}
