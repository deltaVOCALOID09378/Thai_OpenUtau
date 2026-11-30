// ============================================================================
// 1. Date         : 29/11/2569 (29/11/2026 A.D.)
// 2. File Name    : PreferencesDialog.axaml.cs
// 3. Version      : 1.2
// 4. Author Credit: Made And Checked By DELTA SYNTH [Patiphat Wongyai] & All Code Agentic AI Engine [ Original by OpenUtau Authors ]
// 5. File Location: D:\Program Developing\Thai_OpenUtau\OpenUtau\Views\PreferencesDialog.axaml.cs
// 6. Changes      :
//    - v1.0 (baseline): Preferences dialog code-behind.
//    - v1.2 (29/11/2026): Updated ReloadSingers to clear avatar cache and use non-blocking SingerManager.Inst.SearchAllSingersAsync().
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
using Avalonia.Input;

namespace OpenUtau.App.Views {
    public partial class PreferencesDialog : Window {
        private PreferencesViewModel? viewModel => this.DataContext as PreferencesViewModel;   

        public PreferencesDialog() {
            InitializeComponent();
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
            var path = await FilePicker.OpenFolder(this, "prefs.paths.data", viewModel?.UserDataPath);
            if (string.IsNullOrEmpty(path)) {
                return;
            }
            if (Directory.Exists(path)) {
                viewModel?.SetUserDataPath(path);
            }
        }

        void OpenSingersFolder(object sender, RoutedEventArgs e) {
            try {
                Directory.CreateDirectory(viewModel!.SingerPath);
                OS.OpenFolder(viewModel!.SingerPath);
            } catch (Exception ex) {
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }

        void OpenAddlSingersFolder(object sender, RoutedEventArgs e) {
            try {
                if (Directory.Exists(viewModel!.AdditionalSingersPath)) {
                    OS.OpenFolder(viewModel!.AdditionalSingersPath);
                }
            } catch (Exception ex) {
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }

        void ResetAddlSingersPath(object sender, RoutedEventArgs e) {
            viewModel!.SetAddlSingersPath(string.Empty);
        }

        async void SelectAddlSingersPath(object sender, RoutedEventArgs e) {
            var path = await FilePicker.OpenFolderAboutSinger(this, "prefs.paths.addlsinger");
            if (string.IsNullOrEmpty(path)) {
                return;
            }
            if (Directory.Exists(path)) {
                viewModel!.SetAddlSingersPath(path);
            }
        }

        async void ReloadSingers(object sender, RoutedEventArgs e) {
            LoadingWindow.SetLoadingStatus(LoadingWindow.FormatReason("singer"));
            LoadingWindow.BeginLoading(this);
            try {
                TrackHeaderViewModel.ClearAvatarCache();
                await SingerManager.Inst.SearchAllSingersAsync();
            } finally {
                LoadingWindow.EndLoading();
            }
        }

        void ResetVLabelerPath(object sender, RoutedEventArgs e) {
            viewModel!.SetVLabelerPath(string.Empty);
        }

        async void SelectVLabelerPath(object sender, RoutedEventArgs e) {
            var type = OS.IsWindows() ? FilePicker.EXE : OS.IsMacOS() ? FilePicker.APP : FilePickerFileTypes.All;
            var path = await FilePicker.OpenFile(this, "prefs.advanced.vlabelerpath", type);
            if (string.IsNullOrEmpty(path)) {
                return;
            }
            if (OS.AppExists(path)) {
                viewModel!.SetVLabelerPath(path);
            }
        }

        void ResetSetParamPath(object sender, RoutedEventArgs e) {
            viewModel!.SetSetParamPath(string.Empty);
        }

        async void SelectSetParamPath(object sender, RoutedEventArgs e) {
            var path = await FilePicker.OpenFile(this, "prefs.otoeditor.setparampath", FilePicker.EXE);
            if (string.IsNullOrEmpty(path)) {
                return;
            }
            if (File.Exists(path)) {
                viewModel!.SetSetParamPath(path);
            }
        }

        void ResetWinePath(object sender, RoutedEventArgs e) {
            ((PreferencesViewModel)DataContext!).SetWinePath(string.Empty);
        }

        async void SelectWinePath(object sender, RoutedEventArgs e) {
            var path = await FilePicker.OpenFile(this, "prefs.advanced.winepath", FilePicker.UnixExecutable);
            if (string.IsNullOrEmpty(path)) {
                return;
            }
            if (File.Exists(path)) {
                ((PreferencesViewModel)DataContext!).SetWinePath(path);
            }
        }

        void DetectWinePath(object sender, RoutedEventArgs e) {
            string[] wineNames = { "wine", "wine64", "wine32", "wine32on64" };
            string winePath = string.Empty;

            foreach (string wineName in wineNames) {
                winePath = OS.WhereIs(wineName);
                if (!string.IsNullOrEmpty(winePath)) {
                    break;
                }
            }

            if (string.IsNullOrEmpty(winePath)) {
                return;
            }

            ((PreferencesViewModel)DataContext!).SetWinePath(winePath);
        }
        async void SelectScreenshotPath(object sender, RoutedEventArgs e) {
            var path = await FilePicker.OpenFolder(this, "prefs.capture.screenshotpath", viewModel?.CaptureScreenshotPath);
            if (!string.IsNullOrEmpty(path)) {
                viewModel?.SetScreenshotPath(path);
            }
        }

        void ResetScreenshotPath(object sender, RoutedEventArgs e) {
            viewModel?.ResetScreenshotPath();
        }

        async void SelectVideoRenderPath(object sender, RoutedEventArgs e) {
            var path = await FilePicker.OpenFolder(this, "prefs.capture.videopath", viewModel?.CaptureVideoRenderPath);
            if (!string.IsNullOrEmpty(path)) {
                viewModel?.SetVideoRenderPath(path);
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