// ============================================================================
// Date         : 20/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : PreferencesDialog.axaml.cs
// Version      : 1.5
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau/Views/PreferencesDialog.axaml.cs
// Description  : Preferences dialog controller with non-blocking async singer reload and non-blocking preference flush on close.
// ============================================================================
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using OpenUtau.App.ViewModels;
using OpenUtau.Colors;
using OpenUtau.Core;
using Serilog;
using Avalonia.Input;

namespace OpenUtau.App.Views {
    public partial class PreferencesDialog : Window {
        private PreferencesViewModel? viewModel => this.DataContext as PreferencesViewModel;   

        public PreferencesDialog() {
            InitializeComponent();
        }

        protected override void OnClosed(EventArgs e) {
            base.OnClosed(e);
            _ = Core.Util.Preferences.SaveAsync();
        }

        protected override void OnKeyDown(KeyEventArgs e) {
            if (DataContext is PreferencesViewModel vm && vm.ActiveShortcut != null) {
                // If they hit escape without modifiers, cancel listening
                if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None) {
                    vm.ActiveShortcut.IsListening = false;
                    vm.ActiveShortcut.RefreshDisplay();
                    vm.ActiveShortcut = null;
                    e.Handled = true;
                    return;
                }

                vm.AssignShortcut(e.Key, e.KeyModifiers);
                e.Handled = true;
                return;
            }

            base.OnKeyDown(e);
        }

        public void OnShortcutRightClick(object sender, PointerReleasedEventArgs e) {
            if (e.InitialPressMouseButton == MouseButton.Right && 
                sender is Button btn && 
                btn.DataContext is ShortcutItemViewModel item) {
                
                if (DataContext is PreferencesViewModel vm) {
                    vm.ResetShortcut(item);
                    e.Handled = true;
                }
            }
        }

        void OpenUserDataFolder(object sender, RoutedEventArgs e) {
            try {
                Directory.CreateDirectory(PathManager.Inst.DataPath);
                OS.OpenFolder(PathManager.Inst.DataPath);
            } catch (Exception ex) {
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }

        void ResetUserDataPath(object sender, RoutedEventArgs e) {
            viewModel?.ResetUserDataPath();
        }

        async void SelectUserDataPath(object sender, RoutedEventArgs e) {
            try {
                var path = await FilePicker.OpenFolder(this, "prefs.paths.data", viewModel?.UserDataPath);
                if (string.IsNullOrEmpty(path)) {
                    return;
                }
                if (Directory.Exists(path)) {
                    viewModel?.SetUserDataPath(path);
                }
            } catch (Exception ex) {
                Log.Error(ex, "Failed to select user data path");
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }

        void OpenSingersFolder(object sender, RoutedEventArgs e) {
            if (viewModel == null || string.IsNullOrWhiteSpace(viewModel.SingerPath)) {
                return;
            }
            try {
                Directory.CreateDirectory(viewModel.SingerPath);
                OS.OpenFolder(viewModel.SingerPath);
            } catch (Exception ex) {
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }

        void OpenAddlSingersFolder(object sender, RoutedEventArgs e) {
            if (viewModel == null || string.IsNullOrWhiteSpace(viewModel.AdditionalSingersPath)) {
                return;
            }
            try {
                if (Directory.Exists(viewModel.AdditionalSingersPath)) {
                    OS.OpenFolder(viewModel.AdditionalSingersPath);
                }
            } catch (Exception ex) {
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }

        void ResetAddlSingersPath(object sender, RoutedEventArgs e) {
            viewModel?.SetAddlSingersPath(string.Empty);
        }

        async void SelectAddlSingersPath(object sender, RoutedEventArgs e) {
            try {
                var path = await FilePicker.OpenFolderAboutSinger(this, "prefs.paths.addlsinger");
                if (string.IsNullOrEmpty(path)) {
                    return;
                }
                if (Directory.Exists(path)) {
                    viewModel?.SetAddlSingersPath(path);
                }
            } catch (Exception ex) {
                Log.Error(ex, "Failed to select additional singers path");
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }

        async void ReloadSingers(object sender, RoutedEventArgs e) {
            LoadingWindow.SetLoadingStatus(LoadingWindow.FormatReason("singer"));
            LoadingWindow.BeginLoading(this);
            try {
                TrackHeaderViewModel.ClearAvatarCache();
                await SingerManager.Inst.SearchAllSingersAsync();
            } catch (Exception ex) {
                Log.Error(ex, "Failed to reload singers");
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            } finally {
                LoadingWindow.EndLoading();
            }
        }

        void ResetVLabelerPath(object sender, RoutedEventArgs e) {
            viewModel?.SetVLabelerPath(string.Empty);
        }

        async void SelectVLabelerPath(object sender, RoutedEventArgs e) {
            try {
                var type = OS.IsWindows() ? FilePicker.EXE : OS.IsMacOS() ? FilePicker.APP : FilePickerFileTypes.All;
                var path = await FilePicker.OpenFile(this, "prefs.advanced.vlabelerpath", type);
                if (string.IsNullOrEmpty(path)) {
                    return;
                }
                if (OS.AppExists(path)) {
                    viewModel?.SetVLabelerPath(path);
                }
            } catch (Exception ex) {
                Log.Error(ex, "Failed to select vLabeler path");
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }

        void ResetSetParamPath(object sender, RoutedEventArgs e) {
            viewModel?.SetSetParamPath(string.Empty);
        }

        async void SelectSetParamPath(object sender, RoutedEventArgs e) {
            try {
                var path = await FilePicker.OpenFile(this, "prefs.otoeditor.setparampath", FilePicker.EXE);
                if (string.IsNullOrEmpty(path)) {
                    return;
                }
                if (File.Exists(path)) {
                    viewModel?.SetSetParamPath(path);
                }
            } catch (Exception ex) {
                Log.Error(ex, "Failed to select setParam path");
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }

        void ResetWinePath(object sender, RoutedEventArgs e) {
            viewModel?.SetWinePath(string.Empty);
        }

        async void SelectWinePath(object sender, RoutedEventArgs e) {
            try {
                var path = await FilePicker.OpenFile(this, "prefs.advanced.winepath", FilePicker.UnixExecutable);
                if (string.IsNullOrEmpty(path)) {
                    return;
                }
                if (File.Exists(path)) {
                    viewModel?.SetWinePath(path);
                }
            } catch (Exception ex) {
                Log.Error(ex, "Failed to select Wine path");
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }

        void DetectWinePath(object sender, RoutedEventArgs e) {
            try {
                string[] wineNames = { "wine", "wine64", "wine32", "wine32on64" };
                string? winePath = string.Empty;

                foreach (string wineName in wineNames) {
                    winePath = OS.WhereIs(wineName);
                    if (!string.IsNullOrEmpty(winePath)) {
                        break;
                    }
                }

                if (string.IsNullOrEmpty(winePath)) {
                    return;
                }

                viewModel?.SetWinePath(winePath);
            } catch (Exception ex) {
                Log.Error(ex, "Failed to detect Wine path");
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }

        async void SelectScreenshotPath(object sender, RoutedEventArgs e) {
            try {
                var path = await FilePicker.OpenFolder(this, "prefs.capture.screenshotpath", viewModel?.CaptureScreenshotPath);
                if (!string.IsNullOrEmpty(path)) {
                    viewModel?.SetScreenshotPath(path);
                }
            } catch (Exception ex) {
                Log.Error(ex, "Failed to select screenshot path");
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }

        void ResetScreenshotPath(object sender, RoutedEventArgs e) {
            viewModel?.ResetScreenshotPath();
        }

        async void SelectVideoRenderPath(object sender, RoutedEventArgs e) {
            try {
                var path = await FilePicker.OpenFolder(this, "prefs.capture.videopath", viewModel?.CaptureVideoRenderPath);
                if (!string.IsNullOrEmpty(path)) {
                    viewModel?.SetVideoRenderPath(path);
                }
            } catch (Exception ex) {
                Log.Error(ex, "Failed to select video render path");
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }

        void ResetVideoRenderPath(object sender, RoutedEventArgs e) {
            viewModel?.ResetVideoRenderPath();
        }

        void OnSaveCaptureSettingsClick(object sender, RoutedEventArgs e) {
            viewModel?.SaveCaptureSettings();
        }
    }
}