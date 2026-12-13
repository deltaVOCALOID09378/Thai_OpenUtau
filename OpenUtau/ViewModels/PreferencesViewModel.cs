// ============================================================================
// 1. Date         : 29/11/2569 (29/11/2026 A.D.)
// 2. File Name    : PreferencesViewModel.cs
// 3. Version      : 1.8
// 4. Author Credit: Made And Checked By DELTA SYNTH [Patiphat Wongyai] & All Code Agentic AI Engine [ Original by OpenUtau Authors ]
// 5. File Location: D:\Program Developing\Thai_OpenUtau\OpenUtau\ViewModels\PreferencesViewModel.cs
// 6. Changes      :
//    - v1.6 (21/10/2026): Enhanced audio routing enabling immediate Speaker/Headphone selection and reactive switching.
//    - v1.8 (29/11/2026): Added non-blocking RefreshSingersAsync triggered immediately when changing singer/data paths or LoadDeepFolders.
// ============================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using OpenUtau.App;
using OpenUtau.Audio;
using OpenUtau.Classic;
using OpenUtau.Core;
using OpenUtau.Core.Util;
using OpenUtau.Colors;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
using OpenUtau.Core.Render;
using Serilog;
using Avalonia.Input;
using System.Collections.ObjectModel;
using OpenUtau.Core.Editing;

namespace OpenUtau.App.ViewModels {
    public partial class LyricsHelperOption {
        public readonly Type klass;
        public LyricsHelperOption(Type klass) {
            this.klass = klass;
        }
        public override string ToString() {
            return klass.Name;
        }
    }
    public partial class ShortcutsRefreshEvent { }
    public partial class ShortcutItemViewModel : ViewModelBase {
        public string ActionName { get; set; } = string.Empty;
        public string ActionId { get; set; } = string.Empty;
        
        [Reactive] public partial Key Key { get; set; }
        [Reactive] public partial KeyModifiers Modifiers { get; set; }
        [Reactive] public partial bool IsListening { get; set; }

        public string DisplayString {
            get {
                if (IsListening) return ThemeManager.GetString("prefs.shortcuts.listening") ?? "Press keys...";
                string mods = KeyTranslator.GetFriendlyModifiersName(Modifiers);
                string friendlyKey = KeyTranslator.GetFriendlyName(Key.ToString());
                if (!string.IsNullOrEmpty(mods)) {
                    return KeyTranslator.IsMac ? $"{mods}{friendlyKey}" : $"{mods} + {friendlyKey}";
                }
                
                return friendlyKey;
            }
        }

        public void RefreshDisplay() {
            this.RaisePropertyChanged(nameof(DisplayString));
        }
    }
    public partial class PreferencesViewModel : ViewModelBase {
        // General
        private CultureInfo? language;
        private CultureInfo? sortingOrder;

        public List<CultureInfo>? Languages { get; }
        public CultureInfo? Language {
            get => language;
            set => this.RaiseAndSetIfChanged(ref language, value);
        }
        public List<CultureInfo>? SortingOrders { get; }
        public CultureInfo? SortingOrder {
            get => sortingOrder;
            set => this.RaiseAndSetIfChanged(ref sortingOrder, value);
        }
        [Reactive] public partial bool Beta { get; set; }

        // Playback
        private List<AudioOutputDevice>? audioOutputDevices;
        private AudioOutputDevice? audioOutputDevice;

        public List<AudioOutputDevice>? AudioOutputDevices {
            get => audioOutputDevices;
            set => this.RaiseAndSetIfChanged(ref audioOutputDevices, value);
        }
        public AudioOutputDevice? AudioOutputDevice {
            get => audioOutputDevice;
            set => this.RaiseAndSetIfChanged(ref audioOutputDevice, value);
        }
        [Reactive] public partial bool UseSystemDefaultDevice { get; set; }
        [Reactive] public partial int PreferPortAudio { get; set; }
        [Reactive] public partial uint AudioBackEnd { get; set; }
        [Reactive] public partial int MetronomeVolume { get; set; }
        [Reactive] public partial int MetronomeHighFrequency { get; set; }
        [Reactive] public partial int MetronomeLowFrequency { get; set; }
        [Reactive] public partial int LockStartTime { get; set; }
        [Reactive] public partial int PlaybackAutoScroll { get; set; }
        [Reactive] public partial double PlayPosMarkerMargin { get; set; }
        [Reactive] public partial bool UseModernPlayhead { get; set; }
        [Reactive] public partial bool PlaybackPitchFollowEnabled { get; set; }
        [Reactive] public partial int PlaybackPitchFollowSemitoneThreshold { get; set; }
        [Reactive] public partial double PlaybackPitchFollowVerticalPosition { get; set; }
        [Reactive] public partial double PlaybackPitchFollowFrameSmoothing { get; set; }
        [Reactive] public partial bool PlaybackPitchFollowShowPath { get; set; }

        // Paths
        // DELTA SYNTH: User data path selection & relocation
        public string UserDataPath => PathManager.Inst.DataPath;
        public bool IsCustomUserDataPath => PathManager.Inst.IsCustomDataPath;
        public string SingerPath => PathManager.Inst.SingersPath;
        public string AdditionalSingersPath => !string.IsNullOrWhiteSpace(PathManager.Inst.AdditionalSingersPath) ? PathManager.Inst.AdditionalSingersPath : "(None)";
        [Reactive] public partial bool InstallToAdditionalSingersPath { get; set; }
        [Reactive] public partial bool LoadDeepFolders { get; set; }

        // Editing
        public List<LyricsHelperOption> LyricsHelpers { get; } =
            ActiveLyricsHelper.Inst.Available
                .Select(klass => new LyricsHelperOption(klass))
                .ToList();
        [Reactive] public partial LyricsHelperOption? LyricsHelper { get; set; }
        [Reactive] public partial bool LyricsHelperBrackets { get; set; }
        [Reactive] public partial bool PenPlusDefault { get; set; }
        [Reactive] public partial bool RenderStatusInTrackBar { get; set; }

        // Render
        [Reactive] public partial bool PreRender { get; set; }
        [Reactive] public partial int NumRenderThreads { get; set; }
        public int LogicalCoreCount {
            get => Environment.ProcessorCount;
        }
        [Reactive] public partial bool HighThreads { get; set; }
        public int SafeMaxThreadCount {
            get => Math.Min(8, LogicalCoreCount / 2);
        }
        [Reactive] public partial bool SkipRenderingMutedTracks { get; set; }
        [Reactive] public partial bool ClearCacheOnQuit { get; set; }
        public List<string> OnnxRunnerOptions { get; set; }
        [Reactive] public partial string OnnxRunner { get; set; }
        public List<GpuInfo> OnnxGpuOptions { get; set; }
        [Reactive] public partial GpuInfo OnnxGpu { get; set; }
        [Reactive] public partial bool ShowOnnxGpu { get; set; }
        public List<string> MergePhrasesSecs { get; } = new List<string> { "Auto", "2.5", "5", "7.5", "10" };
        [Reactive] public partial int MergePhrasesSecIndex { get; set; }
        public List<string> GameBackendOptions { get; } = new() { "ONNX", "GGML" };
        [Reactive] public partial string GameBackend { get; set; } = "ONNX";

        // Appearance
        [Reactive] public partial string ThemeName { get; set; }
        [Reactive] public partial double UiScale { get; set; }
        [Reactive] public partial string UiFontPath { get; set; } = string.Empty;
        [Reactive] public partial string UiFontFamily { get; set; } = string.Empty;
        [Reactive] public partial bool UseUiFontForNotes { get; set; }
        public List<string> UiFontFamilies { get; private set; } = new();
        [Reactive] public partial bool NoteHoverGlow { get; set; }
        [Reactive] public partial bool ReduceAnimations { get; set; }
        [Reactive] public partial bool ShowPlaybackNoteHighlight { get; set; }
        [Reactive] public partial bool ShowPlaybackNoteBounce { get; set; }
        [Reactive] public partial int DegreeStyle { get; set; }
        [Reactive] public partial bool UseTrackColor { get; set; }
        [Reactive] public partial bool TintPianoRollBackgroundWithTrackColor { get; set; }
        public IReadOnlyList<TrackColor> TrackColors => ThemeManager.TrackColors;
        [Reactive] public partial TrackColor DefaultTrackColor { get; set; }
        [Reactive] public partial bool ShowPortrait { get; set; }
        [Reactive] public partial bool ShowIcon { get; set; }
        [Reactive] public partial bool ShowGhostNotes { get; set; }
        [Reactive] public partial bool ShowNoteBorder { get; set; }
        [Reactive] public partial bool SolidTickGridLines { get; set; }
        [Reactive] public partial bool SolidExpPanelGridLines { get; set; }
        [Reactive] public partial double NoteCornerRadius { get; set; }
        [Reactive] public partial bool ThemeEditable { get; set; }
        public List<string> ThemeItems => ThemeManager.GetAvailableThemes();
        public ObservableCollection<ThemePickerItemViewModel> BuiltInThemePickerItems { get; } = new();
        public ObservableCollection<ThemePickerItemViewModel> BuiltInCustomThemePickerItems { get; } = new();
        public ObservableCollection<ThemePickerItemViewModel> CustomThemePickerItems { get; } = new();
        public bool IsThemeEditorOpen => Views.ThemeEditorWindow.IsOpen || ThemeEditorDockState.IsOpen;

        // UTAU
        public List<string> DefaultRendererOptions { get; set; }
        [Reactive] public partial string DefaultRenderer { get; set; }
        [Reactive] public partial int OtoEditor { get; set; }
        public string VLabelerPath => Preferences.Default.VLabelerPath;
        public string SetParamPath => Preferences.Default.SetParamPath;

        // Diffsinger
        public static readonly List<int> DiffSingerStepsChoices = new List<int> {
            1, 2, 5, 10, 20, 30, 40, 50, 100, 200, 500, 1000,
        };
        public List<int> DiffSingerStepsOptions { get; } = DiffSingerStepsChoices;
        public List<int> DiffSingerStepsVarianceOptions { get; } = DiffSingerStepsChoices;
        public List<int> DiffSingerStepsPitchOptions { get; } = DiffSingerStepsChoices;
        [Reactive] public partial int DiffSingerSteps { get; set; }
        [Reactive] public partial int DiffSingerStepsVariance { get; set; }
        [Reactive] public partial int DiffSingerStepsPitch { get; set; }
        [Reactive] public partial double DiffSingerDepth { get; set; }
        [Reactive] public partial bool DiffSingerTensorCache { get; set; }
        [Reactive] public partial bool DiffSingerVarianceLocalPitchPatch { get; set; }
        [Reactive] public partial bool DiffSingerUnvoicedConsonantAcousticF0Interpolate { get; set; }
        [Reactive] public partial bool DiffSingerShowAcousticF0PatchPreview { get; set; }
        [Reactive] public partial bool DiffSingerLangCodeHide { get; set; }
        [Reactive] public partial bool DiffSingerPhonemePanelMode { get; set; }
        [Reactive] public partial bool DiffSingerLocalRetaking { get; set; }
        [Reactive] public partial bool DiffSingerShowRenderPhraseBoundaries { get; set; }

        // Advanced
        [Reactive] public partial bool RememberMid { get; set; }
        [Reactive] public partial bool RememberUst { get; set; }
        [Reactive] public partial bool RememberVsqx { get; set; }
        public string WinePath => Preferences.Default.WinePath;

        // Shortcuts
        [Reactive] public partial ShortcutItemViewModel? ActiveShortcut { get; set; }
        public void ListenForShortcut(ShortcutItemViewModel item) {
            // Cancel any existing listening item
            if (ActiveShortcut != null) {
                ActiveShortcut.IsListening = false;
                ActiveShortcut.RefreshDisplay();
            }

            ActiveShortcut = item;
            ActiveShortcut.IsListening = true;
            ActiveShortcut.RefreshDisplay();
        }

        private void SaveShortcuts() {
            Preferences.Default.Shortcuts.Clear();
            foreach (var sc in allShortcuts) { 
                Preferences.Default.Shortcuts.Add(new Preferences.ShortcutBinding {
                    ActionId = sc.ActionId,
                    KeyName = sc.Key.ToString(),
                    ModifiersName = sc.Modifiers.ToString()
                });
            }
            Preferences.Save();
            MessageBus.Current.SendMessage(new ShortcutsRefreshEvent());
        }

        public void AssignShortcut(Key key, KeyModifiers modifiers) {
            if (ActiveShortcut == null) return;
            if (key == Key.LeftCtrl || key == Key.RightCtrl || key == Key.LeftShift || key == Key.RightShift || key == Key.LeftAlt || key == Key.RightAlt || key == Key.LWin || key == Key.RWin) {
                return;
            }

            var duplicate = allShortcuts.FirstOrDefault(s => s != ActiveShortcut && s.Key == key && s.Modifiers == modifiers);
            
            if (duplicate != null) {
                ActiveShortcut.IsListening = false;
                ActiveShortcut.RefreshDisplay();
                ActiveShortcut = null;
                string formatString = ThemeManager.GetString("prefs.shortcuts.duplicate") ?? "The shortcut '{0}' is already assigned to '{1}'.";
                string message = string.Format(formatString, duplicate.DisplayString, duplicate.ActionName);
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(message));
                return; 
            }
            ActiveShortcut.Key = key;
            ActiveShortcut.Modifiers = modifiers;
            ActiveShortcut.IsListening = false;
            ActiveShortcut.RefreshDisplay();
            ActiveShortcut = null;
            SaveShortcuts();
        }

        public void ResetShortcut(ShortcutItemViewModel item) {
            var defaults = new Preferences.SerializablePreferences().Shortcuts;
            var defaultBinding = defaults.FirstOrDefault(s => s.ActionId == item.ActionId);
            
            if (defaultBinding != null && 
                Enum.TryParse<Key>(defaultBinding.KeyName, out var defKey) && 
                Enum.TryParse<KeyModifiers>(defaultBinding.ModifiersName, out var defMods)) {
                
                item.Key = defKey;
                item.Modifiers = defMods;
            } else {
                item.Key = Key.None;
                item.Modifiers = KeyModifiers.None;
            }
            item.IsListening = false;
            item.RefreshDisplay();
            SaveShortcuts();
        }

        public void ResetAllShortcuts() {
            var defaults = new Preferences.SerializablePreferences().Shortcuts;

            Preferences.Default.Shortcuts = defaults.ToList(); 
            Preferences.Save(); 
            foreach (var item in allShortcuts) {
                var defaultBinding = defaults.FirstOrDefault(s => s.ActionId == item.ActionId);
                
                if (defaultBinding != null && 
                    Enum.TryParse<Key>(defaultBinding.KeyName, out var defKey) && 
                    Enum.TryParse<KeyModifiers>(defaultBinding.ModifiersName, out var defMods)) {
                    
                    item.Key = defKey;
                    item.Modifiers = defMods;
                } else {
                    item.Key = Key.None;
                    item.Modifiers = KeyModifiers.None;
                }
                
                item.IsListening = false;
                item.RefreshDisplay();
            }
            SaveShortcuts(); 
        }
        private List<ShortcutItemViewModel> allShortcuts = new List<ShortcutItemViewModel>();
        public ObservableCollection<ShortcutItemViewModel> FilteredShortcuts { get; } = new ObservableCollection<ShortcutItemViewModel>();
        [Reactive] public partial string ShortcutSearchText { get; set; } = string.Empty;
        public ReactiveCommand<ShortcutItemViewModel, RxVoid> ListenForShortcutCommand { get; }

        // DELTA SYNTH: Multi-Resolution & Split-Path Capture Settings
        public List<string> CaptureResolutions { get; } = new List<string> {
            "240", "480", "720", "1080", "2k", "2160", "4k"
        };

        private string selectedCaptureResolution = string.Empty;
        public string SelectedCaptureResolution {
            get {
                if (string.IsNullOrEmpty(selectedCaptureResolution)) {
                    selectedCaptureResolution = Preferences.Default.CaptureResolutionPreset;
                    if (string.IsNullOrEmpty(selectedCaptureResolution)) {
                        selectedCaptureResolution = Preferences.Default.CaptureResolution switch {
                            240 => "240",
                            480 => "480",
                            720 => "720",
                            1080 => "1080",
                            1440 => "2k",
                            2160 => "2160",
                            4096 => "4k",
                            _ => "1080"
                        };
                    }
                }
                return selectedCaptureResolution;
            }
            set {
                this.RaiseAndSetIfChanged(ref selectedCaptureResolution, value);
                Preferences.Default.CaptureResolutionPreset = value;
                if (value == "240") Preferences.Default.CaptureResolution = 240;
                else if (value == "480") Preferences.Default.CaptureResolution = 480;
                else if (value == "720") Preferences.Default.CaptureResolution = 720;
                else if (value == "1080") Preferences.Default.CaptureResolution = 1080;
                else if (value == "2k") Preferences.Default.CaptureResolution = 1440;
                else if (value == "2160") Preferences.Default.CaptureResolution = 2160;
                else if (value == "4k") Preferences.Default.CaptureResolution = 2160;
            }
        }

        private string captureScreenshotPath = string.Empty;
        public string CaptureScreenshotPath {
            get {
                if (string.IsNullOrEmpty(captureScreenshotPath)) {
                    captureScreenshotPath = string.IsNullOrWhiteSpace(Preferences.Default.CaptureScreenshotExportLocation)
                        ? Preferences.ResolveDefaultScreenshotLocation()
                        : Preferences.Default.CaptureScreenshotExportLocation;
                }
                return captureScreenshotPath;
            }
            set {
                this.RaiseAndSetIfChanged(ref captureScreenshotPath, value);
                Preferences.Default.CaptureScreenshotExportLocation = value;
            }
        }

        private string captureVideoRenderPath = string.Empty;
        public string CaptureVideoRenderPath {
            get {
                if (string.IsNullOrEmpty(captureVideoRenderPath)) {
                    captureVideoRenderPath = string.IsNullOrWhiteSpace(Preferences.Default.CaptureVideoExportLocation)
                        ? Preferences.ResolveDefaultVideoRenderLocation()
                        : Preferences.Default.CaptureVideoExportLocation;
                }
                return captureVideoRenderPath;
            }
            set {
                this.RaiseAndSetIfChanged(ref captureVideoRenderPath, value);
                Preferences.Default.CaptureVideoExportLocation = value;
            }
        }

        public List<string> CaptureVideoFormats { get; } = new List<string> { "mp4", "avi", "mkv" };
        private string selectedCaptureVideoFormat = string.Empty;
        public string SelectedCaptureVideoFormat {
            get {
                if (string.IsNullOrEmpty(selectedCaptureVideoFormat)) {
                    selectedCaptureVideoFormat = Preferences.Default.CaptureVideoFormat ?? "mp4";
                }
                return selectedCaptureVideoFormat;
            }
            set {
                this.RaiseAndSetIfChanged(ref selectedCaptureVideoFormat, value);
                Preferences.Default.CaptureVideoFormat = value;
            }
        }

        public ReactiveCommand<RxVoid, RxVoid> SaveCaptureSettingsCommand { get; }

        public void SetScreenshotPath(string path) {
            CaptureScreenshotPath = path;
        }

        public void ResetScreenshotPath() {
            Preferences.Default.CaptureScreenshotExportLocation = string.Empty;
            CaptureScreenshotPath = Preferences.ResolveDefaultScreenshotLocation();
            Preferences.Save();
        }

        public void SetVideoRenderPath(string path) {
            CaptureVideoRenderPath = path;
        }

        public void ResetVideoRenderPath() {
            Preferences.Default.CaptureVideoExportLocation = string.Empty;
            CaptureVideoRenderPath = Preferences.ResolveDefaultVideoRenderLocation();
            Preferences.Save();
        }

        public void SaveCaptureSettings() {
            try {
                Preferences.Default.CaptureScreenshotExportLocation = CaptureScreenshotPath;
                Preferences.Default.CaptureVideoExportLocation = CaptureVideoRenderPath;
                Preferences.Default.CaptureResolutionPreset = SelectedCaptureResolution;
                Preferences.Default.CaptureVideoFormat = SelectedCaptureVideoFormat;
                Preferences.Save();
                DocManager.Inst.ExecuteCmd(new UserMessageNotification("💾 บันทึกการตั้งค่าแคปหน้าจอและเรนเดอร์เรียบร้อยแล้ว"));
            } catch (Exception ex) {
                Log.Error(ex, "Failed to save capture preferences.");
                DocManager.Inst.ExecuteCmd(new UserMessageNotification("เกิดข้อผิดพลาดในการบันทึกการตั้งค่า"));
            }
        }

        // Backward compatibility properties
        public string CaptureExportLocation {
            get => CaptureVideoRenderPath;
            set => SetVideoRenderPath(value);
        }
        public string CaptureFilenameFormat {
            get => Core.Util.Preferences.Default.CaptureFilenameFormat;
            set {
                Core.Util.Preferences.Default.CaptureFilenameFormat = value;
                Core.Util.Preferences.Save();
                this.RaisePropertyChanged(nameof(CaptureFilenameFormat));
            }
        }
        public int CaptureVideoFormatIndex {
            get => Core.Util.Preferences.Default.CaptureVideoFormat == "mp4" ? 0 : 1;
            set {
                Core.Util.Preferences.Default.CaptureVideoFormat = value == 0 ? "mp4" : "avi";
                Core.Util.Preferences.Save();
                this.RaisePropertyChanged(nameof(CaptureVideoFormatIndex));
            }
        }
        public int CaptureResolutionIndex {
            get => SelectedCaptureResolution == "1080" ? 0 : (SelectedCaptureResolution == "720" ? 1 : 2);
            set {
                SelectedCaptureResolution = value == 0 ? "1080" : (value == 1 ? "720" : "480");
                this.RaisePropertyChanged(nameof(CaptureResolutionIndex));
            }
        }
        public int CaptureCountdownIndex {
            get => Core.Util.Preferences.Default.CaptureCountdown;
            set {
                Core.Util.Preferences.Default.CaptureCountdown = value;
                Core.Util.Preferences.Save();
                this.RaisePropertyChanged(nameof(CaptureCountdownIndex));
            }
        }

        public PreferencesViewModel() {
            SaveCaptureSettingsCommand = ReactiveCommand.Create(SaveCaptureSettings);
            bool isAudioInitializing = true;
            ListenForShortcutCommand = ReactiveCommand.Create<ShortcutItemViewModel>(ListenForShortcut);

            var validActionIds = new HashSet<string>();
            
            var defaultShortcuts = new Preferences.SerializablePreferences().Shortcuts;
            foreach (var sc in defaultShortcuts) {
                validActionIds.Add(sc.ActionId);
            }
            foreach (var type in DocManager.Inst.ExternalBatchEditTypes) {
                try { if (Activator.CreateInstance(type) is BatchEdit edit) validActionIds.Add(edit.Name); } catch { }
            }
            if (DocManager.Inst.Plugins != null) {
                foreach (var plugin in DocManager.Inst.Plugins) {
                    validActionIds.Add(plugin.Name);
                }
            }
            if (Preferences.Default.Shortcuts != null) {
                var orderedShortcuts = new List<Preferences.ShortcutBinding>();
                bool requiresSave = false;

                foreach (var defaultBinding in defaultShortcuts) {
                    var userBinding = Preferences.Default.Shortcuts.FirstOrDefault(s => s.ActionId == defaultBinding.ActionId);

                    if (userBinding != null) {
                        orderedShortcuts.Add(userBinding);
                    } else {
                        orderedShortcuts.Add(new Preferences.ShortcutBinding {
                            ActionId = defaultBinding.ActionId,
                            KeyName = defaultBinding.KeyName,
                            ModifiersName = defaultBinding.ModifiersName
                        });
                        requiresSave = true;
                    }
                }

                foreach (var userBinding in Preferences.Default.Shortcuts) {
                    bool isDefault = defaultShortcuts.Any(d => d.ActionId == userBinding.ActionId);
                    bool isValidPlugin = validActionIds.Contains(userBinding.ActionId);

                    if (!isDefault && isValidPlugin) {
                        orderedShortcuts.Add(userBinding);
                    }
                }

                if (Preferences.Default.Shortcuts.Count != orderedShortcuts.Count) {
                    requiresSave = true;
                } else {
                    for (int i = 0; i < orderedShortcuts.Count; i++) {
                        if (Preferences.Default.Shortcuts[i].ActionId != orderedShortcuts[i].ActionId) {
                            requiresSave = true;
                            break;
                        }
                    }
                }

                if (requiresSave) {
                    Preferences.Default.Shortcuts = orderedShortcuts;
                    Preferences.Save();
                }
            }

            if (Preferences.Default.Shortcuts != null) {
                foreach (var binding in Preferences.Default.Shortcuts) {
                    
                    Key parsedKey = Key.None;
                    KeyModifiers parsedMods = KeyModifiers.None;
                    
                    if (!string.IsNullOrEmpty(binding.KeyName)) {
                        Enum.TryParse(binding.KeyName, out parsedKey);
                    }
                    if (!string.IsNullOrEmpty(binding.ModifiersName)) {
                        Enum.TryParse(binding.ModifiersName, out parsedMods);
                    }

                    string lookupKey = "shortcut." + binding.ActionId;
                    string displayName = ThemeManager.GetString(lookupKey);
                    
                    if (string.IsNullOrEmpty(displayName) || displayName == lookupKey) {
                        displayName = ThemeManager.GetString(binding.ActionId);
                    }

                    if (string.IsNullOrEmpty(displayName) || displayName == binding.ActionId) {
                        displayName = binding.ActionId;
                    }

                    if (displayName.StartsWith("shortcut.")) {
                        displayName = displayName.Substring(9);
                    }

                    allShortcuts.Add(new ShortcutItemViewModel {
                        ActionId = binding.ActionId,
                        ActionName = displayName,
                        Key = parsedKey,
                        Modifiers = parsedMods
                    });
                }
            }
            
            // external batch edits
            foreach (var type in DocManager.Inst.ExternalBatchEditTypes) {
                try {
                    if (Activator.CreateInstance(type) is BatchEdit edit) {
                        
                        var savedSc = Preferences.Default.Shortcuts?.FirstOrDefault(s => s.ActionId == edit.Name);
                        Key savedKey = Key.None;
                        KeyModifiers savedMods = KeyModifiers.None;
                        
                        if (savedSc != null) {
                            Enum.TryParse(savedSc.KeyName, out savedKey);
                            Enum.TryParse(savedSc.ModifiersName, out savedMods);
                        }

                        string pluginName = edit.Name;
                        if (allShortcuts.Any(s => s.ActionId == pluginName)) {
                            continue; 
                        }
                        
                        string lookupKey = "shortcut." + pluginName;
                        string displayName = ThemeManager.GetString(lookupKey);
                        
                        if (string.IsNullOrEmpty(displayName) || displayName == lookupKey) {
                            displayName = pluginName;
                        }
                        if (displayName.StartsWith("shortcut.")) {
                            displayName = displayName.Substring(9);
                        }

                        allShortcuts.Add(new ShortcutItemViewModel {
                            ActionId = pluginName, 
                            ActionName = displayName,
                            Key = savedKey,
                            Modifiers = savedMods
                        });
                    }
                } catch { 
                }
            }
            
            // legacy plugins
            if (DocManager.Inst.Plugins != null) {
                foreach (var plugin in DocManager.Inst.Plugins) {
                    try {
                        var savedSc = Preferences.Default.Shortcuts?.FirstOrDefault(s => s.ActionId == plugin.Name);
                        
                        Key savedKey = Key.None;
                        KeyModifiers savedMods = KeyModifiers.None;
                        
                        if (savedSc != null) {
                            Enum.TryParse(savedSc.KeyName, out savedKey);
                            Enum.TryParse(savedSc.ModifiersName, out savedMods);
                        }

                        string pluginName = plugin.Name;
                        string lookupKey = "shortcut." + pluginName;
                        string displayName = ThemeManager.GetString(lookupKey);
                        
                        if (string.IsNullOrEmpty(displayName) || displayName == lookupKey) {
                            displayName = pluginName;
                        }

                        if (displayName.StartsWith("shortcut.")) {
                            displayName = displayName.Substring(9);
                        }

                        string legacyTag = ThemeManager.GetString("pianoroll.menu.part.legacypluginexp.shortcuts");
                        if (string.IsNullOrEmpty(legacyTag) || legacyTag == "pianoroll.menu.part.legacypluginexp.shortcuts") {
                            legacyTag = "(legacy)";
                        }

                        var existingItem = allShortcuts.FirstOrDefault(s => s.ActionId == pluginName);
                        if (existingItem != null) {
                            if (!existingItem.ActionName.EndsWith(legacyTag)) {
                                existingItem.ActionName = $"{existingItem.ActionName} {legacyTag}";
                            }
                            continue;
                        }

                        allShortcuts.Add(new ShortcutItemViewModel {
                            ActionId = pluginName, 
                            ActionName = $"{displayName} {legacyTag}",
                            Key = savedKey,
                            Modifiers = savedMods
                        });
                    } catch {
                        
                    }
                }
            }

            var uniqueShortcuts = allShortcuts
                .GroupBy(sc => sc.ActionId)
                .Select(group => group.First())
                .ToList();

            allShortcuts.Clear();
            foreach (var sc in uniqueShortcuts) {
                allShortcuts.Add(sc);
            }

            this.WhenAnyValue(vm => vm.ShortcutSearchText)
            .Subscribe(text => {
                FilteredShortcuts.Clear();
                var lowerText = text?.ToLowerInvariant() ?? string.Empty;
                foreach (var sc in allShortcuts) {
                    if (string.IsNullOrEmpty(lowerText) || 
                        sc.ActionName.ToLowerInvariant().Contains(lowerText) || 
                        sc.DisplayString.ToLowerInvariant().Contains(lowerText)) {
                        FilteredShortcuts.Add(sc);
                    }
                }
            });

            var audioOutput = PlaybackManager.Inst.AudioOutput;
            if (audioOutput != null) {
                AudioOutputDevices = audioOutput.GetOutputDevices();
                int deviceNumber = audioOutput.DeviceNumber;
                var device = AudioOutputDevices.FirstOrDefault(d => d.deviceNumber == deviceNumber);
                if (device != null) {
                    AudioOutputDevice = device;
                } else if (AudioOutputDevices != null && AudioOutputDevices.Count > 0) {
                    AudioOutputDevice = AudioOutputDevices[0];
                }
            }
            UseSystemDefaultDevice = Preferences.Default.UseSystemDefaultAudioDevice;
            AudioBackEnd = Preferences.Default.AudioBackEnd;
            MetronomeVolume = Preferences.Default.MetronomeVolume;
            MetronomeHighFrequency = Preferences.Default.MetronomeHighFrequency;
            MetronomeLowFrequency = Preferences.Default.MetronomeLowFrequency;
            PreferPortAudio = Preferences.Default.PreferPortAudio == true ? 1 : 0;
            PlaybackAutoScroll = Preferences.Default.PlaybackAutoScroll;
            PlayPosMarkerMargin = Preferences.Default.PlayPosMarkerMargin;
            UseModernPlayhead = Preferences.Default.UseModernPlayhead;
            PlaybackPitchFollowEnabled = Preferences.Default.PlaybackPitchFollowEnabled;
            PlaybackPitchFollowSemitoneThreshold = Preferences.Default.PlaybackPitchFollowSemitoneThreshold;
            PlaybackPitchFollowVerticalPosition = Preferences.Default.PlaybackPitchFollowVerticalPosition;
            PlaybackPitchFollowFrameSmoothing = Preferences.Default.PlaybackPitchFollowFrameSmoothing;
            PlaybackPitchFollowShowPath = Preferences.Default.PlaybackPitchFollowShowPath;
            LockStartTime = Preferences.Default.LockStartTime;
            InstallToAdditionalSingersPath = Preferences.Default.InstallToAdditionalSingersPath;
            LoadDeepFolders = Preferences.Default.LoadDeepFolderSinger;
            ToolsManager.Inst.Initialize();
            var pattern = new Regex(@"Strings\.([\w-]+)\.axaml");
            Languages = App.GetLanguages().Keys
                .Select(lang => CultureInfo.GetCultureInfo(lang))
                .ToList();
            Language = string.IsNullOrEmpty(Preferences.Default.Language)
                ? null
                : CultureInfo.GetCultureInfo(Preferences.Default.Language);
            SortingOrders = Languages.ToList();
            SortingOrders.Insert(0, CultureInfo.InvariantCulture);
            SortingOrder = Preferences.Default.SortingOrder == null ? Language
                : string.IsNullOrEmpty(Preferences.Default.SortingOrder) ? CultureInfo.InvariantCulture
                : CultureInfo.GetCultureInfo(Preferences.Default.SortingOrder);
            PreRender = Preferences.Default.PreRender;
            DefaultRendererOptions = Renderers.getRendererOptions();
            DefaultRenderer = String.IsNullOrEmpty(Preferences.Default.DefaultRenderer) ?
               DefaultRendererOptions[0] : Preferences.Default.DefaultRenderer;
            NumRenderThreads = Preferences.Default.NumRenderThreads;
            OnnxRunnerOptions = Onnx.getRunnerOptions();
            OnnxRunner = String.IsNullOrEmpty(Preferences.Default.OnnxRunner) ?
               OnnxRunnerOptions[0] : Preferences.Default.OnnxRunner;
            if (!OnnxRunnerOptions.Contains(OnnxRunner)) {
                OnnxRunner = OnnxRunnerOptions[0];
            }
            OnnxGpuOptions = Onnx.getGpuInfo();
            OnnxGpu = OnnxGpuOptions.Count > 0
                ? OnnxGpuOptions.FirstOrDefault(x => x.deviceId == Preferences.Default.OnnxGpu, OnnxGpuOptions[0])
                : new GpuInfo();
            ShowOnnxGpu = OnnxRunner == "DirectML" || OnnxRunner == "CUDA" || OnnxRunner == "WebGPU";
            MergePhrasesSecIndex = Math.Max(0, MergePhrasesSecs.IndexOf(Preferences.Default.MergePhrasesSec == 0 ? "Auto" : Preferences.Default.MergePhrasesSec.ToString()));
            GameBackend = Preferences.Default.GameBackend switch { "ggml" => "GGML", _ => "ONNX" };
            UiScale = Preferences.Default.UiScale;
            UiFontPath = Preferences.Default.UiFontPath;
            UiFontFamily = Preferences.Default.UiFontFamily;
            UseUiFontForNotes = Preferences.Default.UseUiFontForNotes;
            RefreshUiFontFamilies();
            NoteHoverGlow = Preferences.Default.NoteHoverGlow;
            ReduceAnimations = Preferences.Default.ReduceAnimations;
            ShowPlaybackNoteHighlight = Preferences.Default.ShowPlaybackNoteHighlight;
            ShowPlaybackNoteBounce = Preferences.Default.ShowPlaybackNoteBounce;
            RenderStatusInTrackBar = Preferences.Default.RenderStatusInTrackBar;
            DiffSingerDepth = Preferences.Default.DiffSingerDepth * 100;
            DiffSingerSteps = Preferences.Default.DiffSingerSteps;
            DiffSingerStepsVariance = Preferences.Default.DiffSingerStepsVariance;
            DiffSingerStepsPitch = Preferences.Default.DiffSingerStepsPitch;
            DiffSingerTensorCache = Preferences.Default.DiffSingerTensorCache;
            DiffSingerVarianceLocalPitchPatch = Preferences.Default.DiffSingerVarianceLocalPitchPatch;
            DiffSingerUnvoicedConsonantAcousticF0Interpolate = Preferences.Default.DiffSingerUnvoicedConsonantAcousticF0Interpolate;
            DiffSingerShowAcousticF0PatchPreview = Preferences.Default.DiffSingerShowAcousticF0PatchPreview;
            DiffSingerLangCodeHide = Preferences.Default.DiffSingerLangCodeHide;
            DiffSingerPhonemePanelMode = Preferences.Default.DiffSingerPhonemePanelMode;
            DiffSingerLocalRetaking = Preferences.Default.DiffSingerLocalRetaking;
            DiffSingerShowRenderPhraseBoundaries = Preferences.Default.DiffSingerShowRenderPhraseBoundaries;
            SkipRenderingMutedTracks = Preferences.Default.SkipRenderingMutedTracks;
            ThemeName = Preferences.Default.ThemeName;
            ThemeEditable = !BuiltInThemeLoader.IsBuiltInTheme(ThemeName) && !CustomTheme.IsPackageTheme(ThemeName);
            RefreshThemePickerItems();
            PenPlusDefault = Preferences.Default.PenPlusDefault;
            DegreeStyle = Preferences.Default.DegreeStyle;
            UseTrackColor = Preferences.Default.UseTrackColor;
            TintPianoRollBackgroundWithTrackColor = Preferences.Default.TintPianoRollBackgroundWithTrackColor;
            DefaultTrackColor = ThemeManager.GetTrackColor(Preferences.Default.DefaultTrackColor);
            ShowPortrait = Preferences.Default.ShowPortrait;
            ShowIcon = Preferences.Default.ShowIcon;
            ShowGhostNotes = Preferences.Default.ShowGhostNotes;
            ShowNoteBorder = Preferences.Default.ShowNoteBorder;
            SolidTickGridLines = Preferences.Default.SolidTickGridLines;
            SolidExpPanelGridLines = Preferences.Default.SolidExpPanelGridLines;
            NoteCornerRadius = Math.Clamp(Preferences.Default.NoteCornerRadius, 0, 12);
            Beta = Preferences.Default.Beta;
            LyricsHelper = LyricsHelpers.FirstOrDefault(option => option.klass.Equals(ActiveLyricsHelper.Inst.GetPreferred()));
            LyricsHelperBrackets = Preferences.Default.LyricsHelperBrackets;
            OtoEditor = Preferences.Default.OtoEditor;
            RememberMid = Preferences.Default.RememberMid;
            RememberUst = Preferences.Default.RememberUst;
            RememberVsqx = Preferences.Default.RememberVsqx;
            ClearCacheOnQuit = Preferences.Default.ClearCacheOnQuit;

            MessageBus.Current.Listen<ThemeEditorStateChangedEvent>()
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(_ => this.RaisePropertyChanged(nameof(IsThemeEditorOpen)));

            MessageBus.Current.Listen<ThemeEditorSavedEvent>()
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(_ => RefreshThemes());
            
            this.WhenAnyValue(vm => vm.UseSystemDefaultDevice)
                .Subscribe(useDefault => {
                    if (isAudioInitializing) {
                        return;
                    }
                    Preferences.Default.UseSystemDefaultAudioDevice = useDefault;
                    Preferences.Save();
                    if (useDefault) {
                        if (PlaybackManager.Inst.AudioOutput != null) {
                            try {
                                PlaybackManager.Inst.AudioOutput.SelectDevice(Guid.Empty, -1);
                            } catch (Exception ex) {
                                Log.Warning(ex, "Failed to switch to default audio device.");
                            }
                        }
                    } else if (AudioOutputDevice != null) {
                        if (PlaybackManager.Inst.AudioOutput != null) {
                            try {
                                PlaybackManager.Inst.AudioOutput.SelectDevice(AudioOutputDevice.guid, AudioOutputDevice.deviceNumber);
                            } catch (Exception ex) {
                                Log.Warning(ex, $"Failed to switch to audio device {AudioOutputDevice.name}.");
                            }
                        }
                    }
                });
            ObservableMixins.WhereNotNull(this.WhenAnyValue(vm => vm.AudioOutputDevice))
                .SubscribeOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(device => {
                    if (isAudioInitializing) {
                        return;
                    }
                    if (PlaybackManager.Inst.AudioOutput != null) {
                        try {
                            if (UseSystemDefaultDevice) {
                                UseSystemDefaultDevice = false;
                            }
                            PlaybackManager.Inst.AudioOutput.SelectDevice(device.guid, device.deviceNumber);
                        } catch (Exception e) {
                            DocManager.Inst.ExecuteCmd(new ErrorMessageNotification($"Failed to select device {device.name}", e));
                        }
                    }
                });
            this.WhenAnyValue(vm => vm.PreferPortAudio)
                .Subscribe(index => {
                    Preferences.Default.PreferPortAudio = index > 0;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.PlaybackAutoScroll)
                .Subscribe(autoScroll => {
                    Preferences.Default.PlaybackAutoScroll = autoScroll;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.PlayPosMarkerMargin)
                .Subscribe(playPosMarkerMargin => {
                    Preferences.Default.PlayPosMarkerMargin = playPosMarkerMargin;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.PlaybackPitchFollowEnabled)
                .Subscribe(enabled => {
                    Preferences.Default.PlaybackPitchFollowEnabled = enabled;
                    if (!enabled) {
                        PlaybackPitchFollowShowPath = false;
                        Preferences.Default.PlaybackPitchFollowShowPath = false;
                    }
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new PlaybackPitchFollowSettingsChangedEvent());
                });
            this.WhenAnyValue(vm => vm.PlaybackPitchFollowSemitoneThreshold)
                .Subscribe(threshold => {
                    Preferences.Default.PlaybackPitchFollowSemitoneThreshold = Math.Clamp(threshold, 0, 24);
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new PlaybackPitchFollowSettingsChangedEvent());
                });
            this.WhenAnyValue(vm => vm.PlaybackPitchFollowVerticalPosition)
                .Subscribe(position => {
                    Preferences.Default.PlaybackPitchFollowVerticalPosition = Math.Clamp(position, 0.15, 0.85);
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new PlaybackPitchFollowSettingsChangedEvent());
                });
            this.WhenAnyValue(vm => vm.PlaybackPitchFollowFrameSmoothing)
                .Subscribe(smoothing => {
                    Preferences.Default.PlaybackPitchFollowFrameSmoothing = Math.Clamp(smoothing, 0.05, 1);
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new PlaybackPitchFollowSettingsChangedEvent());
                });
            this.WhenAnyValue(vm => vm.PlaybackPitchFollowShowPath)
                .Subscribe(showPath => {
                    if (!Preferences.Default.PlaybackPitchFollowEnabled) {
                        return;
                    }
                    Preferences.Default.PlaybackPitchFollowShowPath = showPath;
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new PlaybackPitchFollowSettingsChangedEvent());
                });
            this.WhenAnyValue(vm => vm.UseModernPlayhead)
                .Subscribe(useModernPlayhead => {
                    Preferences.Default.UseModernPlayhead = useModernPlayhead;
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new NotesViewModel.PlayheadModeChangedEvent(useModernPlayhead));
                });
            this.WhenAnyValue(vm => vm.LockStartTime)
                .Subscribe(lockStartTime => {
                    Preferences.Default.LockStartTime = lockStartTime;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.InstallToAdditionalSingersPath)
                .Subscribe(additionalSingersPath => {
                    Preferences.Default.InstallToAdditionalSingersPath = additionalSingersPath;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.LoadDeepFolders)
                .Skip(1)
                .Subscribe(loadDeepFolders => {
                    Preferences.Default.LoadDeepFolderSinger = loadDeepFolders;
                    Preferences.Save();
                    _ = RefreshSingersAsync();
                });
            this.WhenAnyValue(vm => vm.PreRender)
                .Subscribe(preRender => {
                    Preferences.Default.PreRender = preRender;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.Language)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(lang => {
                    Preferences.Default.Language = lang?.Name ?? string.Empty;
                    Preferences.Save();
                    App.SetLanguage(Preferences.Default.Language);
                });
            this.WhenAnyValue(vm => vm.SortingOrder)
                .Subscribe(so => {
                    Preferences.Default.SortingOrder = so?.Name ?? null;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.ThemeName)
                .Subscribe(_ => SyncThemePickerSelection());
            this.WhenAnyValue(vm => vm.ThemeName)
                .Skip(1)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(themeName => {
                    ThemeEditable = !BuiltInThemeLoader.IsBuiltInTheme(themeName) && !CustomTheme.IsPackageTheme(themeName);
                    if (!IsThemeEditorOpen) {
                        Preferences.Default.ThemeName = themeName;
                        Preferences.Save();
                        App.SetTheme();
                    }
                });
            this.WhenAnyValue(vm => vm.DegreeStyle)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(degreeStyle => {
                    Preferences.Default.DegreeStyle = degreeStyle;
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new PianorollRefreshEvent("Part"));
                });
            this.WhenAnyValue(vm => vm.UseTrackColor)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(trackColor => {
                    Preferences.Default.UseTrackColor = trackColor;
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new PianorollRefreshEvent("TrackColor"));
                });
            this.WhenAnyValue(vm => vm.TintPianoRollBackgroundWithTrackColor)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(tint => {
                    Preferences.Default.TintPianoRollBackgroundWithTrackColor = tint;
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new PianorollRefreshEvent("TrackColor"));
                });
            ObservableMixins.WhereNotNull(this.WhenAnyValue(vm => vm.DefaultTrackColor))
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(trackColor => {
                    Preferences.Default.DefaultTrackColor = trackColor.Name;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.ShowPortrait)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(showPortrait => {
                    Preferences.Default.ShowPortrait = showPortrait;
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new PianorollRefreshEvent("Portrait"));
                });
            this.WhenAnyValue(vm => vm.ShowIcon)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(showIcon => {
                    Preferences.Default.ShowIcon = showIcon;
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new PianorollRefreshEvent("Portrait"));
                });
            this.WhenAnyValue(vm => vm.ShowGhostNotes)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(showGhostNotes => {
                    Preferences.Default.ShowGhostNotes = showGhostNotes;
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new PianorollRefreshEvent("Part"));
                });
            this.WhenAnyValue(vm => vm.ShowNoteBorder)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(showNoteBorder => {
                    Preferences.Default.ShowNoteBorder = showNoteBorder;
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new NotesRefreshEvent());
                });
            this.WhenAnyValue(vm => vm.SolidTickGridLines)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(solid => {
                    Preferences.Default.SolidTickGridLines = solid;
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new TickGridLinesStyleChangedEvent());
                });
            this.WhenAnyValue(vm => vm.SolidExpPanelGridLines)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(solid => {
                    Preferences.Default.SolidExpPanelGridLines = solid;
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new ExpressionCurveStyleChangedEvent());
                });
            this.WhenAnyValue(vm => vm.NoteCornerRadius)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(r => {
                    var c = Math.Clamp(r, 0, 12);
                    Preferences.Default.NoteCornerRadius = c;
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new NotesRefreshEvent());
                });
            this.WhenAnyValue(vm => vm.Beta)
                .Subscribe(beta => {
                    Preferences.Default.Beta = beta;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.LyricsHelper)
                .Subscribe(option => {
                    ActiveLyricsHelper.Inst.Set(option?.klass);
                    Preferences.Default.LyricHelper = option?.klass?.Name ?? string.Empty;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.LyricsHelperBrackets)
                .Subscribe(brackets => {
                    Preferences.Default.LyricsHelperBrackets = brackets;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.OtoEditor)
                .Subscribe(index => {
                    Preferences.Default.OtoEditor = index;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.NumRenderThreads)
                .Subscribe(index => {
                    Preferences.Default.NumRenderThreads = index;
                    HighThreads = index > SafeMaxThreadCount ? true : false;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.DefaultRenderer)
                .Subscribe(index => {
                    Preferences.Default.DefaultRenderer = index;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.OnnxRunner)
                .Subscribe(index => {
                    Preferences.Default.OnnxRunner = index;
                    Preferences.Save();
                    ToggleOnnxGpuDisplay(index == "DirectML");
                });
            this.WhenAnyValue(vm => vm.OnnxGpu)
                .Subscribe(index => {
                    Preferences.Default.OnnxGpu = index.deviceId;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.RememberMid)
                .Subscribe(index => {
                    Preferences.Default.RememberMid = index;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.RememberUst)
                .Subscribe(index => {
                    Preferences.Default.RememberUst = index;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.RememberVsqx)
                .Subscribe(index => {
                    Preferences.Default.RememberVsqx = index;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.ClearCacheOnQuit)
                .Subscribe(index => {
                    Preferences.Default.ClearCacheOnQuit = index;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.DiffSingerSteps)
                .Subscribe(index => {
                    Preferences.Default.DiffSingerSteps = index;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.DiffSingerStepsVariance)
                 .Subscribe(index => {
                     Preferences.Default.DiffSingerStepsVariance = index;
                     Preferences.Save();
                 });
            this.WhenAnyValue(vm => vm.DiffSingerStepsPitch)
                .Subscribe(index => {
                    Preferences.Default.DiffSingerStepsPitch = index;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.DiffSingerDepth)
                .Subscribe(index => {
                    Preferences.Default.DiffSingerDepth = index / 100;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.DiffSingerTensorCache)
                .Subscribe(useCache => {
                    Preferences.Default.DiffSingerTensorCache = useCache;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.DiffSingerPhonemePanelMode)
                .Subscribe(mode => {
                    Preferences.Default.DiffSingerPhonemePanelMode = mode;
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new NotesRefreshEvent());
                });
            this.WhenAnyValue(vm => vm.DiffSingerVarianceLocalPitchPatch)
                .Subscribe(useLocalPatch => {
                    Preferences.Default.DiffSingerVarianceLocalPitchPatch = useLocalPatch;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.DiffSingerUnvoicedConsonantAcousticF0Interpolate)
                .Subscribe(enabled => {
                    Preferences.Default.DiffSingerUnvoicedConsonantAcousticF0Interpolate = enabled;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.DiffSingerShowAcousticF0PatchPreview)
                .Subscribe(show => {
                    Preferences.Default.DiffSingerShowAcousticF0PatchPreview = show;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.DiffSingerLangCodeHide)
                .Subscribe(useCache => {
                    Preferences.Default.DiffSingerLangCodeHide = useCache;
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new NotesRefreshEvent());
                });
            this.WhenAnyValue(vm => vm.DiffSingerLocalRetaking)
                .Subscribe(value => {
                    Preferences.Default.DiffSingerLocalRetaking = value;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.DiffSingerShowRenderPhraseBoundaries)
                .Subscribe(showBoundaries => {
                    Preferences.Default.DiffSingerShowRenderPhraseBoundaries = showBoundaries;
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new NotesRefreshEvent());
                });
            this.WhenAnyValue(vm => vm.SkipRenderingMutedTracks)
                .Subscribe(skipRenderingMutedTracks => {
                    Preferences.Default.SkipRenderingMutedTracks = skipRenderingMutedTracks;
                    Preferences.Save();
                });
            this.WhenAnyValue(vm => vm.AudioBackEnd).Skip(1).Subscribe(v => { Preferences.Default.AudioBackEnd = v; Preferences.Save(); });
            this.WhenAnyValue(vm => vm.MetronomeVolume).Skip(1).Subscribe(v => { Preferences.Default.MetronomeVolume = v; Preferences.Save(); });
            this.WhenAnyValue(vm => vm.MetronomeHighFrequency).Skip(1).Subscribe(v => { Preferences.Default.MetronomeHighFrequency = v; Preferences.Save(); });
            this.WhenAnyValue(vm => vm.MetronomeLowFrequency).Skip(1).Subscribe(v => { Preferences.Default.MetronomeLowFrequency = v; Preferences.Save(); });
            this.WhenAnyValue(vm => vm.MergePhrasesSecIndex).Skip(1).Subscribe(index => {
                if (index < 0 || index >= MergePhrasesSecs.Count) return;
                string item = MergePhrasesSecs[index];
                Preferences.Default.MergePhrasesSec = item == "Auto" ? 0 : float.Parse(item);
                Preferences.Save();
                DocManager.Inst.ExecuteCmd(new ValidateProjectNotification());
                DocManager.Inst.ExecuteCmd(new PreRenderNotification());
            });
            this.WhenAnyValue(vm => vm.GameBackend).Skip(1).Subscribe(b => { Preferences.Default.GameBackend = b == "GGML" ? "ggml" : "onnx"; Preferences.Save(); });
            this.WhenAnyValue(vm => vm.UiScale).Skip(1).Subscribe(scale => {
                scale = Math.Round(scale, 2);
                Preferences.Default.UiScale = scale;
                Preferences.Save();
                App.SetUiScale(scale);
            });
            this.WhenAnyValue(vm => vm.UiFontPath).Skip(1).Subscribe(path => {
                Preferences.Default.UiFontPath = UiFontManager.IsSupportedFontPath(path) ? path : string.Empty;
                Preferences.Save();
                UiFontManager.Apply();
                RefreshUiFontFamilies();
            });
            this.WhenAnyValue(vm => vm.UiFontFamily).Skip(1).Subscribe(family => {
                Preferences.Default.UiFontFamily = family?.Trim() ?? string.Empty;
                Preferences.Save();
                UiFontManager.Apply();
            });
            this.WhenAnyValue(vm => vm.UseUiFontForNotes).Skip(1).Subscribe(u => {
                Preferences.Default.UseUiFontForNotes = u;
                Preferences.Save();
                OpenUtau.App.Controls.TextLayoutCache.Clear();
                MessageBus.Current.SendMessage(new NotesRefreshEvent());
            });
            this.WhenAnyValue(vm => vm.NoteHoverGlow).Skip(1).Subscribe(v => { Preferences.Default.NoteHoverGlow = v; Preferences.Save(); MessageBus.Current.SendMessage(new NotesRefreshEvent()); });
            this.WhenAnyValue(vm => vm.ReduceAnimations).Skip(1).Subscribe(v => { Preferences.Default.ReduceAnimations = v; Preferences.Save(); });
            this.WhenAnyValue(vm => vm.ShowPlaybackNoteHighlight).Skip(1).Subscribe(v => { Preferences.Default.ShowPlaybackNoteHighlight = v; Preferences.Save(); });
            this.WhenAnyValue(vm => vm.ShowPlaybackNoteBounce).Skip(1).Subscribe(v => { Preferences.Default.ShowPlaybackNoteBounce = v; Preferences.Save(); });
            this.WhenAnyValue(vm => vm.RenderStatusInTrackBar).Skip(1).Subscribe(v => { Preferences.Default.RenderStatusInTrackBar = v; Preferences.Save(); });
            isAudioInitializing = false;
        }

        public void RefreshAudioOutputDevices() {
            try {
                var audioOutput = PlaybackManager.Inst.AudioOutput;
                if (audioOutput != null) {
                    AudioOutputDevices = audioOutput.GetOutputDevices();
                    int deviceNumber = audioOutput.DeviceNumber;
                    var device = AudioOutputDevices?.FirstOrDefault(d => d.deviceNumber == deviceNumber);
                    if (device != null) {
                        AudioOutputDevice = device;
                    } else if (AudioOutputDevices != null && AudioOutputDevices.Count > 0) {
                        AudioOutputDevice = AudioOutputDevices[0];
                    }
                }
            } catch (Exception ex) {
                Log.Warning(ex, "Failed to refresh audio output devices.");
            }
        }

        public void TestMetronome() {
            try {
                PlaybackManager.Inst.PlayMetronomeClick();
            } catch (Exception e) {
                Log.Error(e, "Failed to play metronome preview.");
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification("Failed to play metronome preview.", e));
            }
        }
        public void ResetMetronomeVolume() => MetronomeVolume = new Preferences.SerializablePreferences().MetronomeVolume;
        public void ResetMetronomeHighFrequency() => MetronomeHighFrequency = new Preferences.SerializablePreferences().MetronomeHighFrequency;
        public void ResetMetronomeLowFrequency() => MetronomeLowFrequency = new Preferences.SerializablePreferences().MetronomeLowFrequency;
        public void DecreaseUiScale() => UiScale = Math.Max(0.75, Math.Round(UiScale - 0.05, 2));
        public void IncreaseUiScale() => UiScale = Math.Min(2.0, Math.Round(UiScale + 0.05, 2));
        public void ResetUiScale() => UiScale = 1.0;
        public void SetUiFontPath(string path) { UiFontPath = path; UiFontFamily = UiFontManager.GetSuggestedFamilyName(path); }
        public void ResetUiFont() { UiFontPath = string.Empty; UiFontFamily = string.Empty; }
        private void RefreshUiFontFamilies() {
            UiFontFamilies = UiFontManager.GetAvailableFontFamilies();
            if (!string.IsNullOrWhiteSpace(UiFontFamily) && !UiFontFamilies.Contains(UiFontFamily, StringComparer.OrdinalIgnoreCase)) {
                UiFontFamilies.Insert(0, UiFontFamily);
            }
            this.RaisePropertyChanged(nameof(UiFontFamilies));
        }

        public void TestAudioOutputDevice() {
            try {
                PlaybackManager.Inst.PlayTestSound();
            } catch (Exception e) {
                Log.Error(e, "Failed to play test sound.");
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification("Failed to play test sound.", e));
            }
        }

        public void OpenResamplerLocation() {
            try {
                string path = PathManager.Inst.ResamplersPath;
                Directory.CreateDirectory(path);
                OS.OpenFolder(path);
            } catch (Exception e) {
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(e));
            }
        }

        public async Task RefreshSingersAsync() {
            try {
                TrackHeaderViewModel.ClearAvatarCache();
                await SingerManager.Inst.SearchAllSingersAsync();
            } catch (Exception ex) {
                Log.Error(ex, "Failed to refresh singers asynchronously.");
            }
        }

        public void SetUserDataPath(string path) {
            try {
                PathManager.SetCustomDataPath(path);
                this.RaisePropertyChanged(nameof(UserDataPath));
                this.RaisePropertyChanged(nameof(IsCustomUserDataPath));
                this.RaisePropertyChanged(nameof(SingerPath));
                _ = RefreshSingersAsync();
                DocManager.Inst.ExecuteCmd(new UserMessageNotification($"📁 กำหนดที่อยู่ฐานข้อมูลผู้ใช้ใหม่เรียบร้อยแล้ว: {path} (โปรดรีสตาร์ทโปรแกรมเพื่อให้มีผลสมบูรณ์)"));
            } catch (Exception ex) {
                Serilog.Log.Error(ex, "Failed to set custom user data path");
                DocManager.Inst.ExecuteCmd(new UserMessageNotification("เกิดข้อผิดพลาดในการตั้งค่าที่อยู่ฐานข้อมูล"));
            }
        }

        public void ResetUserDataPath() {
            try {
                PathManager.SetCustomDataPath(null);
                this.RaisePropertyChanged(nameof(UserDataPath));
                this.RaisePropertyChanged(nameof(IsCustomUserDataPath));
                this.RaisePropertyChanged(nameof(SingerPath));
                _ = RefreshSingersAsync();
                DocManager.Inst.ExecuteCmd(new UserMessageNotification("📁 รีเซ็ตที่อยู่ฐานข้อมูลกลับสู่ค่าเริ่มต้นเรียบร้อยแล้ว (โปรดรีสตาร์ทโปรแกรมเพื่อให้มีผลสมบูรณ์)"));
            } catch (Exception ex) {
                Serilog.Log.Error(ex, "Failed to reset user data path");
            }
        }

        public void SetAddlSingersPath(string path) {
            Preferences.Default.AdditionalSingerPath = path;
            Preferences.Save();
            this.RaisePropertyChanged(nameof(AdditionalSingersPath));
            _ = RefreshSingersAsync();
        }

        public void SetVLabelerPath(string path) {
            Preferences.Default.VLabelerPath = path;
            Preferences.Save();
            this.RaisePropertyChanged(nameof(VLabelerPath));
        }

        public void SetSetParamPath(string path) {
            Preferences.Default.SetParamPath = path;
            Preferences.Save();
            this.RaisePropertyChanged(nameof(SetParamPath));
        }

        public void SetWinePath(string path) {
            Preferences.Default.WinePath = path;
            Preferences.Save();
            ToolsManager.Inst.Initialize();
            this.RaisePropertyChanged(nameof(WinePath));
        }

        public void RefreshThemes() {
            Colors.CustomTheme.ListThemes();
            _ = OudepLoaderRegistry.LoadAllAsync();
            _ = OudepLoaderRegistry.LoadAllAsync();
            this.RaisePropertyChanged(nameof(ThemeItems));
            RefreshThemePickerItems();
        }

        void RefreshThemePickerItems() {
            BuiltInThemePickerItems.Clear();
            foreach (var name in BuiltInThemeLoader.BaseThemeNames) {
                BuiltInThemePickerItems.Add(ThemePickerItemViewModel.FromThemeName(name));
            }

            BuiltInCustomThemePickerItems.Clear();
            foreach (var name in BuiltInThemeLoader.BuiltInCustomThemeNames) {
                BuiltInCustomThemePickerItems.Add(ThemePickerItemViewModel.FromThemeName(name));
            }

            CustomThemePickerItems.Clear();
            Colors.CustomTheme.ListThemes();
            foreach (var name in Colors.CustomTheme.Themes.Keys.OrderBy(key => key, StringComparer.OrdinalIgnoreCase)) {
                CustomThemePickerItems.Add(ThemePickerItemViewModel.FromThemeName(name));
            }
            CustomThemePickerItems.Add(ThemePickerItemViewModel.CreateAddTile());
            SyncThemePickerSelection();
        }

        void SyncThemePickerSelection() {
            foreach (var item in BuiltInThemePickerItems) {
                item.IsSelected = item.Name == ThemeName;
            }
            foreach (var item in BuiltInCustomThemePickerItems) {
                item.IsSelected = item.Name == ThemeName;
            }
            foreach (var item in CustomThemePickerItems) {
                item.IsSelected = !item.IsCreateTile && item.Name == ThemeName;
            }
        }

        public void ToggleOnnxGpuDisplay(bool show) {
            ShowOnnxGpu = show;
        }
    }
}
