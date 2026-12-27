// ============================================================================
// 1. Date         : 20/12/2569 (20/12/2026 A.D.)
// 2. File Name    : TrackHeaderViewModel.cs
// 3. Version      : 3.4.4
// 4. Author Credit: Made And Checked By DELTA SYNTH [Patiphat Wongyai] & All Code Agentic AI Engine [ Original by OpenUtau Authors ]
// 5. File Location: D:\Program Developing\Thai_OpenUtau\OpenUtau\ViewModels\TrackHeaderViewModel.cs
// 6. Changes      :
//    - v3.2.3 (06/11/2026): Static ConcurrentDictionary avatar cache, dynamic high-contrast TrackNoForeground, and singer-supported phonemizer filtering.
//    - v3.4.3 (29/11/2026): Added "All Singers" category showing all engines in RefreshSingers and switched singers.refresh to async non-blocking SearchAllSingersAsync.
//    - v3.4.4 (20/12/2026): Always sync TrackColor with track.TrackColor, fix DiffSinger menu deduplication bug, replace async-void ReactiveCommand.Create with CreateFromTask, clone RendererSettings on duplicate, guard MoveUp/MoveDown/SelectTrackColor/RotateSelectedTrackSingers, and refresh TrackNoForeground on accent update.
// ============================================================================
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using OpenUtau.Api;
using OpenUtau.App;
using OpenUtau.App.Views;
using OpenUtau.Core;
using OpenUtau.Core.DiffSinger;
using OpenUtau.Core.Render;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
using Serilog;

namespace OpenUtau.App.ViewModels {
    public partial class TrackHeaderViewModel : ViewModelBase, IActivatableViewModel {
        private static readonly ConcurrentDictionary<string, Bitmap?> _avatarCache = new ConcurrentDictionary<string, Bitmap?>();
        private static Bitmap? _emptyAvatar;

        public static void ClearAvatarCache() {
            _avatarCache.Clear();
        }

        public int TrackNo => track.TrackNo + 1;
        public USinger Singer => track.Singer;
        public Phonemizer Phonemizer => track.Phonemizer;
        public string PhonemizerTag => track.Phonemizer.Tag;
        public Core.Render.IRenderer? Renderer => track.RendererSettings.Renderer;
        public IReadOnlyList<MenuItemViewModel>? SingerMenuItems { get; set; }
        public ReactiveCommand<USinger, RxVoid> SelectSingerCommand { get; }
        public ReactiveCommand<USinger?, RxVoid> AllSetSingerCommand { get; }
        public IReadOnlyList<MenuItemViewModel>? PhonemizerMenuItems { get; set; }
        public ReactiveCommand<PhonemizerFactory, RxVoid> SelectPhonemizerCommand { get; }
        public ReactiveCommand<PhonemizerFactory, RxVoid> AllSetPhonemizerCommand { get; }
        public IReadOnlyList<MenuItemViewModel>? RenderersMenuItems { get; set; }
        public ReactiveCommand<string, RxVoid> SelectRendererCommand { get; }
        [Reactive] public partial string TrackName { get; set; } = string.Empty;
        [Reactive] public partial SolidColorBrush TrackAccentColor { get; set; } = ThemeManager.GetTrackColor("Crimson").AccentColor;
        [Reactive] public partial IBrush TrackNoForeground { get; set; } = Brushes.White;
        [Reactive] public partial TrackColor TrackColor { get; set; } = ThemeManager.GetTrackColor("Crimson");
        [Reactive] public partial double Volume { get; set; }
        [Reactive] public partial double Pan { get; set; }
        [Reactive] public partial bool Mute { get; set; }
        [Reactive] public partial bool Muted { get; set; }
        [Reactive] public partial bool Solo { get; set; }
        [Reactive] public partial bool IsSelected { get; set; }
        [Reactive] public partial bool IsOpenInPianoRoll { get; set; }
        [Reactive] public partial Bitmap? Avatar { get; set; }
        [Reactive] public partial bool IsSingerVisible { get; set; }
        [Reactive] public partial bool IsPhonemizerVisible { get; set; }
        [Reactive] public partial bool IsRendererVisible { get; set; }
        [Reactive] public partial bool IsTrackSettingsVisible { get; set; }
        [Reactive] public partial bool MixFxEnabled { get; set; }
        [Reactive] public partial IBrush HeaderBorderBrush { get; set; } = ThemeManager.NeutralAccentBrushSemi;
        [Reactive] public partial IBrush HeaderBackgroundBrush { get; set; } = Brushes.Transparent;

        public string SingerTooltip {
            get {
                if (track?.Singer == null || !track.Singer.Found) {
                    return ThemeManager.GetString("tracks.selectsinger") ?? "Select Singer";
                }
                var singer = track.Singer;
                var systems = SingerCompatibilityService.GetCompatibleSingingSystems(singer);
                string systemsStr = string.Join(", ", systems);
                return $"{singer.LocalizedName}\n----------------------------------------\n⚡ ระบบที่รองรับ (Compatible Systems): {systemsStr}\n✨ {SingerCompatibilityService.GetRecommendationDescription(singer, track.Phonemizer)}";
            }
        }

        public string PhonemizerTooltip {
            get {
                var p = track?.Phonemizer;
                string pDesc = p != null ? p.ToString() : "[None]";
                if (track?.Singer == null || !track.Singer.Found) {
                    return pDesc;
                }
                var singer = track.Singer;
                var systems = SingerCompatibilityService.GetCompatibleSingingSystems(singer);
                string systemsStr = string.Join(", ", systems);
                string reco = SingerCompatibilityService.GetRecommendationDescription(singer, p);
                return $"{pDesc}\n----------------------------------------\n👤 นักร้อง: {singer.LocalizedName}\n⚡ ระบบคลังเสียงที่รองรับ: {systemsStr}\n{reco}";
            }
        }

        public void OpenPhonemeTiming() {
            var part = DocManager.Inst.Project.parts
                .OfType<UVoicePart>()
                .FirstOrDefault(p => p.trackNo == track.TrackNo);
            var vm = new PhonemeTimingConfigViewModel(part, null) {
                ApplyProjectWide = false
            };
            if (track.Singer != null && track.Singer.Found) {
                var systems = SingerCompatibilityService.GetCompatibleSingingSystems(track.Singer);
                if (systems.Contains("DiffSinger AI")) {
                    vm.SelectedSystemIndex = 4;
                } else if (systems.Contains("UTAU VCCV") || systems.Contains("Thai VCCV / CVVC")) {
                    vm.SelectedSystemIndex = 3;
                } else if (systems.Contains("UTAU CVVC")) {
                    vm.SelectedSystemIndex = 2;
                } else if (systems.Contains("UTAU VCV")) {
                    vm.SelectedSystemIndex = 1;
                }
            }
            var dialog = new PhonemeTimingConfigDialog() {
                DataContext = vm,
            };
            if (Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop && desktop.MainWindow != null) {
                dialog.ShowDialog(desktop.MainWindow);
                if (dialog.Position.Y < 0) {
                    dialog.Position = dialog.Position.WithY(0);
                }
            }
        }

        public ViewModelActivator Activator { get; }

        private readonly UTrack track;
        // Parameterless constructor for Avalonia preview only.
        public TrackHeaderViewModel() {
            SelectSingerCommand = ReactiveCommand.Create<USinger>(_ => { });
            AllSetSingerCommand = ReactiveCommand.Create<USinger?>(_ => { });
            SelectPhonemizerCommand = ReactiveCommand.Create<PhonemizerFactory>(_ => { });
            AllSetPhonemizerCommand = ReactiveCommand.Create<PhonemizerFactory>(_ => { });
            SelectRendererCommand = ReactiveCommand.Create<string>(_ => { });
            Activator = new ViewModelActivator();
            track = new UTrack(DocManager.Inst.Project);
            SubscribeSelectionStyle();
            RefreshSelectionStyle();
        }

        public TrackHeaderViewModel(UTrack track) {
            this.track = track;
            SelectSingerCommand = ReactiveCommand.Create<USinger>(singer => {
                if (track.Singer != singer) {
                    DocManager.Inst.StartUndoGroup("command.track.singer");
                    ApplySingerToTrack(track, singer);
                    DocManager.Inst.ExecuteCmd(new VoiceColorRemappingNotification(track.TrackNo, true));
                    DocManager.Inst.EndUndoGroup();
                    UpdateRecentSingers(singer);
                    Preferences.Save();
                    MessageBus.Current.SendMessage(new PianorollRefreshEvent("Part"));
                }
                MessageBus.Current.SendMessage(new TracksRefreshEvent());
                this.RaisePropertyChanged(nameof(Singer));
                this.RaisePropertyChanged(nameof(Renderer));
                this.RaisePropertyChanged(nameof(SingerTooltip));
                this.RaisePropertyChanged(nameof(PhonemizerTooltip));
                RefreshAvatar();
                UpdateTrackSettingsVisibility();
            });
            AllSetSingerCommand = ReactiveCommand.Create<USinger?>(singer => {
                var targetTracks = GetBatchTargetTracks();
                DocManager.Inst.StartUndoGroup("command.track.singer");
                foreach (var targetTrack in targetTracks) {
                    ApplySingerToTrack(targetTrack, singer);
                }
                DocManager.Inst.ExecuteCmd(new VoiceColorRemappingNotification(-1, true));
                DocManager.Inst.EndUndoGroup();
                UpdateRecentSingers(singer);
                Preferences.Save();
                MessageBus.Current.SendMessage(new PianorollRefreshEvent("Part"));
                MessageBus.Current.SendMessage(new TracksRefreshEvent());
                this.RaisePropertyChanged(nameof(Singer));
                this.RaisePropertyChanged(nameof(Renderer));
                this.RaisePropertyChanged(nameof(SingerTooltip));
                this.RaisePropertyChanged(nameof(PhonemizerTooltip));
                RefreshAvatar();
                UpdateTrackSettingsVisibility();
            });
            SelectRendererCommand = ReactiveCommand.Create<string>(name => {
                var settings = new URenderSettings {
                    renderer = name,
                };
                DocManager.Inst.StartUndoGroup("command.track.setting");
                DocManager.Inst.ExecuteCmd(new TrackChangeRenderSettingCommand(DocManager.Inst.Project, track, settings));
                DocManager.Inst.EndUndoGroup();
                this.RaisePropertyChanged(nameof(Renderer));
                UpdateTrackSettingsVisibility();
            });
            SelectPhonemizerCommand = ReactiveCommand.Create<PhonemizerFactory>(factory => {
                if (track.Phonemizer.GetType() != factory.type) {
                    DocManager.Inst.StartUndoGroup("command.track.setting");
                    var phonemizer = factory.Create();
                    Log.Information($"Loading Phonemizer: {phonemizer.ToString()}");
                    DocManager.Inst.ExecuteCmd(new TrackChangePhonemizerCommand(DocManager.Inst.Project, track, phonemizer));
                    DocManager.Inst.EndUndoGroup();
                    var name = phonemizer.GetType().FullName!;
                    if (!string.IsNullOrEmpty(Singer?.Id) && phonemizer != null) {
                        Preferences.Default.SingerPhonemizers[Singer.Id] = name;
                    }
                    Preferences.Default.RecentPhonemizers.Remove(name);
                    Preferences.Default.RecentPhonemizers.Insert(0, name);
                    while (Preferences.Default.RecentPhonemizers.Count > 8) {
                        Preferences.Default.RecentPhonemizers.RemoveRange(
                            8, Preferences.Default.RecentPhonemizers.Count - 8);
                    }
                    Preferences.Save();
                }
                this.RaisePropertyChanged(nameof(Phonemizer));
                this.RaisePropertyChanged(nameof(PhonemizerTag));
            this.RaisePropertyChanged(nameof(SingerTooltip));
            this.RaisePropertyChanged(nameof(PhonemizerTooltip));
            });
            AllSetPhonemizerCommand = ReactiveCommand.Create<PhonemizerFactory>(factory => {
                if (factory == null) {
                    return;
                }
                var name = factory.type.FullName!;
                Log.Information($"Loading Phonemizer: {factory}");
                var targetTracks = GetBatchTargetTracks();
                DocManager.Inst.StartUndoGroup("command.track.setting");
                foreach (var targetTrack in targetTracks) {
                    if (!IsPhonemizerAllowedForTrack(factory, targetTrack)) {
                        continue;
                    }
                    var phonemizer = factory.Create();
                    if (phonemizer != null) {
                        DocManager.Inst.ExecuteCmd(new TrackChangePhonemizerCommand(DocManager.Inst.Project, targetTrack, phonemizer));
                    }
                    var targetSingerId = targetTrack.Singer?.Id;
                    if (!string.IsNullOrEmpty(targetSingerId) && targetTrack.Singer?.Found == true && phonemizer != null) {
                        Preferences.Default.SingerPhonemizers[targetSingerId] = name;
                    }
                }
                Preferences.Default.RecentPhonemizers.Remove(name);
                Preferences.Default.RecentPhonemizers.Insert(0, name);
                DocManager.Inst.EndUndoGroup();
                Preferences.Save();
                MessageBus.Current.SendMessage(new PianorollRefreshEvent("Part"));
                MessageBus.Current.SendMessage(new TracksRefreshEvent());
                this.RaisePropertyChanged(nameof(Phonemizer));
                this.RaisePropertyChanged(nameof(PhonemizerTag));
            });
            Activator = new ViewModelActivator();

            TrackName = track.TrackName;
            TrackColor = ThemeManager.GetTrackColor(track.TrackColor);
            TrackAccentColor = TrackColor.AccentColor;
            UpdateTrackNoForeground();
            Volume = track.Volume;
            Pan = track.Pan;
            Mute = track.Mute;
            Muted = track.Muted;
            Solo = track.Solo;
            MixFxEnabled = track.MixFx?.Enabled ?? false;
            this.WhenAnyValue(x => x.Volume)
                .Subscribe(volume => {
                    track.Volume = volume;
                    DocManager.Inst.ExecuteCmd(new VolumeChangeNotification(track.TrackNo, Muted ? -24 : volume));
                });
            this.WhenAnyValue(x => x.Pan)
                .Subscribe(pan => {
                    track.Pan = pan;
                    DocManager.Inst.ExecuteCmd(new PanChangeNotification(track.TrackNo, pan));
                });
            this.WhenAnyValue(x => x.Mute)
                .Subscribe(mute => {
                    track.Mute = mute;
                });
            this.WhenAnyValue(x => x.Muted)
                .Subscribe(muted => {
                    track.Muted = muted;
                    DocManager.Inst.ExecuteCmd(new VolumeChangeNotification(track.TrackNo, muted ? -24 : Volume));
                });
            this.WhenAnyValue(x => x.Solo)
                .Subscribe(solo => {
                    track.Solo = solo;
                });
            this.WhenAnyValue(x => x.MixFxEnabled)
                .Subscribe(enabled => {
                    if (track.MixFx != null) {
                        track.MixFx.Enabled = enabled;
                    } else if (enabled) {
                        track.MixFx = new UMixFx { Enabled = true };
                    }
                });
            SubscribeSelectionStyle();

            RefreshAvatar();
            RefreshSelectionStyle();
            UpdateTrackSettingsVisibility();
        }

        void SubscribeSelectionStyle() {
            this.WhenAnyValue(x => x.IsOpenInPianoRoll)
                .Subscribe(_ => RefreshSelectionStyle());
            MessageBus.Current.Listen<ThemeChangedEvent>()
                .Subscribe(_ => RefreshSelectionStyle());
            MessageBus.Current.Listen<PianoRollOpenPartChangedEvent>()
                .Subscribe(e => IsOpenInPianoRoll = e.Part?.trackNo == track.TrackNo);
        }

        public void RefreshSelectionStyle() {
            HeaderBackgroundBrush = IsOpenInPianoRoll
                ? ThemeManager.TrackBackgroundAltBrush
                : ThemeManager.WorkspaceCardBrush;
        }

        public void ToggleSolo() {
            MessageBus.Current.SendMessage(new TracksSoloEvent(track.TrackNo, !track.Solo, false));
        }

        public void SoloAdditionally() {
            MessageBus.Current.SendMessage(new TracksSoloEvent(track.TrackNo, !track.Solo, true));
        }

        public void UnsoloAll() {
            MessageBus.Current.SendMessage(new TracksSoloEvent(-1, false, false));
        }

        public void ToggleMute() {
            if (!Mute) {
                Mute = true;
            } else {
                Mute = false;
            }
            this.RaisePropertyChanged(nameof(Mute));
            JudgeMuted();
        }

        public void ToggleMute(bool mute) {
            if (mute) {
                Mute = true;
            } else {
                Mute = false;
            }
            this.RaisePropertyChanged(nameof(Mute));
            JudgeMuted();
        }

        public void MuteOnly() {
            MessageBus.Current.SendMessage(new TracksMuteEvent(-1, false));
            ToggleMute();
        }

        public void MuteAllOthers() {
            MessageBus.Current.SendMessage(new TracksMuteEvent(-1, true));
            ToggleMute();
        }

        public void UnmuteAll() {
            MessageBus.Current.SendMessage(new TracksMuteEvent(-1, false));
        }

        public void JudgeMuted() {
            if (Solo) {
                Muted = false;
            } else if (Mute) {
                Muted = true;
            } else if (DocManager.Inst.Project.SoloTrackExist) {
                Muted = true;
            } else {
                Muted = false;
            }
            this.RaisePropertyChanged(nameof(Muted));
        }

        static bool IsTrackSelected(UTrack projectTrack) {
            var tracksViewModel = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)
                ?.MainWindow?.DataContext as MainWindowViewModel;
            return tracksViewModel?.TracksViewModel.SelectedTracks.Contains(projectTrack) == true;
        }

        List<UTrack> GetBatchTargetTracks() {
            var targetTracks = DocManager.Inst.Project.tracks
                .Where(projectTrack => projectTrack != null)
                .Where(IsTrackSelected)
                .ToList();
            if (targetTracks.Count <= 1) {
                targetTracks = DocManager.Inst.Project.tracks.ToList();
            }
            return targetTracks;
        }

        private void ApplySingerToTrack(UTrack targetTrack, USinger? singer) {
            if (singer is USinger selectedSinger) {
                Log.Information($"Loading Singer: {selectedSinger.Name}");
                DocManager.Inst.ExecuteCmd(new TrackChangeSingerCommand(DocManager.Inst.Project, targetTrack, selectedSinger));
                bool phonemizerApplied = false;
                if (!string.IsNullOrEmpty(selectedSinger.Id) &&
                    Preferences.Default.SingerPhonemizers.TryGetValue(selectedSinger.Id, out var phonemizerName) &&
                    TryChangePhonemizer(targetTrack, phonemizerName)) {
                    phonemizerApplied = true;
                } else if (!string.IsNullOrEmpty(selectedSinger.DefaultPhonemizer) &&
                           TryChangePhonemizer(targetTrack, selectedSinger.DefaultPhonemizer)) {
                    phonemizerApplied = true;
                }
                if (!phonemizerApplied) {
                    var autoFactory = AutoPhonemizerSelector.SelectBestPhonemizer(DocManager.Inst.Project, targetTrack, selectedSinger);
                    if (autoFactory != null) {
                        Log.Information($"[AutoPhonemizer] Selected {autoFactory.name} for track {targetTrack.TrackNo + 1} based on lyrics.");
                        TryChangePhonemizer(targetTrack, autoFactory.Id);
                    }
                }
                if (!selectedSinger.Found || selectedSinger.SingerType != targetTrack.RendererSettings.Renderer?.SingerType) {
                    var settings = new URenderSettings();
                    if (selectedSinger.Found) {
                        settings = new URenderSettings {
                            renderer = Core.Render.Renderers.GetDefaultRenderer(selectedSinger.SingerType),
                        };
                    }
                    DocManager.Inst.ExecuteCmd(new TrackChangeRenderSettingCommand(DocManager.Inst.Project, targetTrack, settings));
                }
            } else {
                DocManager.Inst.ExecuteCmd(new TrackChangeSingerCommand(DocManager.Inst.Project, targetTrack, USinger.CreateMissing(string.Empty)));
                var settings = new URenderSettings();
                DocManager.Inst.ExecuteCmd(new TrackChangeRenderSettingCommand(DocManager.Inst.Project, targetTrack, settings));
            }
        }

        private void UpdateRecentSingers(USinger? singer) {
            if (!string.IsNullOrEmpty(singer?.Id) && singer.Found) {
                Preferences.Default.RecentSingers.Remove(singer.Id);
                Preferences.Default.RecentSingers.Insert(0, singer.Id);
                if (Preferences.Default.RecentSingers.Count > 16) {
                    Preferences.Default.RecentSingers.RemoveRange(
                        16, Preferences.Default.RecentSingers.Count - 16);
                }
            }
        }

        private SingerMenuItemViewModel CreateSingerMenuItem(USinger singer) {
            return new SingerMenuItemViewModel() {
                Header = singer.LocalizedName,
                Command = SelectSingerCommand,
                SecondaryCommand = AllSetSingerCommand,
                CommandParameter = singer,
            };
        }

        private bool TryChangePhonemizer(UTrack targetTrack, string phonemizerName) {
            try {
                var factory = FindPhonemizerByName(phonemizerName);
                if (!IsPhonemizerAllowedForTrack(factory, targetTrack)) {
                    factory = null;
                }
                factory ??= GetFallbackPhonemizerFactory(targetTrack);
                var phonemizer = factory?.Create();
                if (phonemizer != null) {
                    DocManager.Inst.ExecuteCmd(new TrackChangePhonemizerCommand(DocManager.Inst.Project, targetTrack, phonemizer));
                    return true;
                }
            } catch (Exception e) {
                Log.Error(e, $"Failed to load phonemizer {phonemizerName}");
            }
            return false;
        }

        static bool IsDiffSingerTrack(UTrack targetTrack) {
            return targetTrack.Singer != null
                && targetTrack.Singer.Found
                && targetTrack.Singer.SingerType == USingerType.DiffSinger;
        }

        static bool IsPhonemizerAllowedForTrack(PhonemizerFactory? factory, UTrack targetTrack) {
            if (factory == null) {
                return false;
            }
            if (!IsDiffSingerTrack(targetTrack)) {
                return !PhonemizerFactory.IsDiffSingerPhonemizer(factory);
            }
            return PhonemizerFactory.IsDiffSingerPhonemizer(factory);
        }

        static PhonemizerFactory? GetFallbackPhonemizerFactory(UTrack targetTrack) {
            if (!IsDiffSingerTrack(targetTrack)) {
                return null;
            }
            if (!string.IsNullOrEmpty(targetTrack.Singer.DefaultPhonemizer)) {
                var singerDefault = PhonemizerFactory.Get(targetTrack.Singer.DefaultPhonemizer);
                if (singerDefault != null && PhonemizerFactory.IsDiffSingerPhonemizer(singerDefault)) {
                    return singerDefault;
                }
            }
            return PhonemizerFactory.Get(typeof(DiffSingerPhonemizer));
        }

        static MenuSeparatorViewModel SingerMenuSeparator() => new();

        static MenuItemViewModel MenuLineSeparator() => new PhonemizerMenuSeparatorViewModel();

        private MenuItemViewModel CreateDeltaSynthMenuCategory(IReadOnlyList<USinger> deltaSingers) {
            var deltaCategory = new MenuItemViewModel() {
                Header = (ThemeManager.GetString("tracks.deltasynth") ?? "DELTA SYNTH") + " ...",
            };

            var subItems = new List<MenuItemViewModel>();

            if (deltaSingers != null && deltaSingers.Count > 0) {
                if (deltaSingers.Count > 15) {
                    // 1. Official & Flagship (For DELTA SYNTH / Official)
                    var officialSingers = deltaSingers
                        .Where(s => (s.Location != null && s.Location.Contains("For DELTA SYNTH", StringComparison.OrdinalIgnoreCase))
                                 || (s.Id != null && s.Id.Contains("For DELTA SYNTH", StringComparison.OrdinalIgnoreCase))
                                 || (s.LocalizedName != null && (s.LocalizedName.Contains("Official", StringComparison.OrdinalIgnoreCase) || s.LocalizedName.Contains("EVO", StringComparison.OrdinalIgnoreCase))))
                        .LocalizedOrderBy(s => s.LocalizedName)
                        .ToList();
                    if (officialSingers.Count > 0) {
                        subItems.Add(new MenuItemViewModel() {
                            Header = (ThemeManager.GetString("tracks.deltasynth.official_group") ?? "Official & Flagship (For DELTA SYNTH)") + " ...",
                            Items = officialSingers.Select(CreateSingerMenuItem).ToArray(),
                        });
                    }

                    // 2. DiffSinger AI
                    var dsSingers = deltaSingers
                        .Where(s => s.SingerType == USingerType.DiffSinger
                                 || (s.Location != null && (s.Location.Contains("Diffsinger", StringComparison.OrdinalIgnoreCase) || s.Location.Contains("AI VB", StringComparison.OrdinalIgnoreCase)))
                                 || (s.Id != null && s.Id.Contains("Diffsinger", StringComparison.OrdinalIgnoreCase)))
                        .LocalizedOrderBy(s => s.LocalizedName)
                        .ToList();
                    if (dsSingers.Count > 0) {
                        subItems.Add(new MenuItemViewModel() {
                            Header = (ThemeManager.GetString("tracks.deltasynth.diffsinger_group") ?? "DiffSinger AI Singers") + " ...",
                            Items = dsSingers.Select(CreateSingerMenuItem).ToArray(),
                        });
                    }

                    // 3. Thai Voicebanks
                    var thaiSingers = deltaSingers
                        .Where(s => (s.Location != null && s.Location.Contains("Thai", StringComparison.OrdinalIgnoreCase))
                                 || (s.Id != null && s.Id.Contains("Thai", StringComparison.OrdinalIgnoreCase))
                                 || (s.LocalizedName != null && s.LocalizedName.Contains("Thai", StringComparison.OrdinalIgnoreCase)))
                        .LocalizedOrderBy(s => s.LocalizedName)
                        .ToList();
                    if (thaiSingers.Count > 0) {
                        subItems.Add(new MenuItemViewModel() {
                            Header = (ThemeManager.GetString("tracks.deltasynth.thai_group") ?? "Thai Voicebanks (Thai VCCV/CVVC)") + " ...",
                            Items = thaiSingers.Select(CreateSingerMenuItem).ToArray(),
                        });
                    }

                    // 4. Japanese VCV
                    var jpnSingers = deltaSingers
                        .Where(s => (s.Location != null && (s.Location.Contains("Japanese", StringComparison.OrdinalIgnoreCase) || s.Location.Contains("JPN", StringComparison.OrdinalIgnoreCase)))
                                 || (s.Id != null && (s.Id.Contains("Japanese", StringComparison.OrdinalIgnoreCase) || s.Id.Contains("JPN", StringComparison.OrdinalIgnoreCase)))
                                 || (s.LocalizedName != null && (s.LocalizedName.Contains("JPN", StringComparison.OrdinalIgnoreCase) || s.LocalizedName.Contains("VCV", StringComparison.OrdinalIgnoreCase))))
                        .LocalizedOrderBy(s => s.LocalizedName)
                        .ToList();
                    if (jpnSingers.Count > 0) {
                        subItems.Add(new MenuItemViewModel() {
                            Header = (ThemeManager.GetString("tracks.deltasynth.jpn_group") ?? "Japanese Voicebanks (JPN VCV)") + " ...",
                            Items = jpnSingers.Select(CreateSingerMenuItem).ToArray(),
                        });
                    }

                    // 5. English Arpasing
                    var engSingers = deltaSingers
                        .Where(s => (s.Location != null && (s.Location.Contains("English", StringComparison.OrdinalIgnoreCase) || s.Location.Contains("ENG", StringComparison.OrdinalIgnoreCase)))
                                 || (s.Id != null && (s.Id.Contains("English", StringComparison.OrdinalIgnoreCase) || s.Id.Contains("ENG", StringComparison.OrdinalIgnoreCase)))
                                 || (s.LocalizedName != null && (s.LocalizedName.Contains("ENG", StringComparison.OrdinalIgnoreCase) || s.LocalizedName.Contains("Arpasing", StringComparison.OrdinalIgnoreCase))))
                        .LocalizedOrderBy(s => s.LocalizedName)
                        .ToList();
                    if (engSingers.Count > 0) {
                        subItems.Add(new MenuItemViewModel() {
                            Header = (ThemeManager.GetString("tracks.deltasynth.eng_group") ?? "English Voicebanks (ENG Arpasing)") + " ...",
                            Items = engSingers.Select(CreateSingerMenuItem).ToArray(),
                        });
                    }

                    // 6. Complete list of all DELTA SYNTH singers (A-Z)
                    subItems.Add(new MenuItemViewModel() {
                        Header = $"{ThemeManager.GetString("tracks.deltasynth.all") ?? "All DELTA SYNTH Singers (A-Z)"} ({deltaSingers.Count}) ...",
                        Items = deltaSingers.Select(CreateSingerMenuItem).ToArray(),
                    });
                } else {
                    subItems.AddRange(deltaSingers.Select(CreateSingerMenuItem));
                }
            } else {
                subItems.Add(new MenuItemViewModel() {
                    Header = ThemeManager.GetString("tracks.deltasynth.none") ?? "No DELTA SYNTH voicebanks installed",
                    IsEnabled = false,
                });
            }

            subItems.Add(SingerMenuSeparator());
            subItems.Add(new MenuItemViewModel() {
                Header = ThemeManager.GetString("tracks.deltasynth.website") ?? "DELTA SYNTH Official Website",
                Command = ReactiveCommand.Create(() => {
                    try {
                        OS.OpenWeb("https://patiphatwongyai.wixsite.com/deltasynth");
                    } catch (Exception e) {
                        Log.Error(e, "Failed to open DELTA SYNTH website");
                    }
                })
            });
            subItems.Add(new MenuItemViewModel() {
                Header = ThemeManager.GetString("tracks.deltasynth.openfolder") ?? "Open DELTA SYNTH Voicebank Location",
                Command = ReactiveCommand.Create(() => {
                    try {
                        string target = Directory.Exists(@"E:\All Voicebank in DELTA SYNTH")
                            ? @"E:\All Voicebank in DELTA SYNTH"
                            : PathManager.Inst.SingersPath;
                        OS.OpenFolder(target);
                    } catch (Exception e) {
                        Log.Error(e, "Failed to open DELTA SYNTH singers folder");
                    }
                })
            });

            deltaCategory.Items = subItems;
            return deltaCategory;
        }

        public void RefreshSingers() {
            var items = new List<MenuItemViewModel>();
            var groupItems = new List<MenuItemViewModel>();

            // Place DELTA SYNTH as the first category
            groupItems.Add(CreateDeltaSynthMenuCategory(SingerManager.Inst.DeltaSynthSingers));

            if (SingerManager.Inst.Singers.Count > 0) {
                var recentItems = Preferences.Default.RecentSingers
                    .Select(id => SingerManager.Inst.Singers.Values.FirstOrDefault(singer => singer.Id == id))
                    .OfType<USinger>()
                    .Select(CreateSingerMenuItem)
                    .ToList();
                items.AddRange(recentItems);

                groupItems.Add(new MenuItemViewModel() {
                    Header = ThemeManager.GetString("tracks.favorite") + " ...",
                    Items = Preferences.Default.FavoriteSingers
                        .Select(id => SingerManager.Inst.Singers.Values.FirstOrDefault(singer => singer.Id == id))
                        .OfType<USinger>()
                        .LocalizedOrderBy(singer => singer.LocalizedName)
                        .Select(CreateSingerMenuItem).ToArray(),
                });

                var allSingers = SingerManager.Inst.Singers.Values
                    .LocalizedOrderBy(singer => singer.LocalizedName)
                    .Select(CreateSingerMenuItem)
                    .ToArray();
                groupItems.Add(new MenuItemViewModel() {
                    Header = $"{ThemeManager.GetString("tracks.all_singers") ?? "All Singers"} ({allSingers.Length}) ...",
                    Items = allSingers,
                });
                var keys = SingerManager.Inst.SingerGroups.Keys.OrderBy(k => k);
                foreach (var key in keys) {
                    groupItems.Add(new MenuItemViewModel() {
                        Header = $"{key} ...",
                        Items = SingerManager.Inst.SingerGroups[key]
                            .Select(CreateSingerMenuItem).ToArray(),
                    });
                }

                if (groupItems.Count > 0) {
                    if (items.Count > 0) {
                        items.Add(SingerMenuSeparator());
                    }
                    items.AddRange(groupItems);
                }
            } else {
                items.AddRange(groupItems);
                items.Add(SingerMenuSeparator());
                items.Add(new MenuItemViewModel() {
                    Header = ThemeManager.GetString("tracks.nosinger"),
                    IsEnabled = false
                });
            }

            if (items.Count > 0) {
                items.Add(SingerMenuSeparator());
            }
            items.Add(new MenuItemViewModel() {
                Header = ThemeManager.GetString("tracks.installsinger"),
                Command = ReactiveCommand.CreateFromTask(async () => {
                    var mainWindow = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)
                        ?.MainWindow as MainWindow;
                    if (mainWindow == null) {
                        return;
                    }
                    var file = await FilePicker.OpenFileAboutSinger(
                        mainWindow, "menu.tools.singer.install", FilePicker.ArchiveFiles);
                    if (file == null) {
                        return;
                    }
                    try {
                        if (file.EndsWith(Core.Vogen.VogenSingerInstaller.FileExt)) {
                            Core.Vogen.VogenSingerInstaller.Install(file);
                            return;
                        }
                        if (file.EndsWith(PackageManager.OudepExt)) {
                            await PackageManager.Inst.InstallFromFileAsync(file);
                            return;
                        }

                        var setup = new SingerSetupDialog() {
                            DataContext = new SingerSetupViewModel() {
                                ArchiveFilePath = file,
                            },
                        };
                        _ = setup.ShowDialog(mainWindow);
                        if (setup.Position.Y < 0) {
                            setup.Position = setup.Position.WithY(0);
                        }
                    } catch (Exception e) {
                        Log.Error(e, $"Failed to install singer {file}");
                        _ = await MessageBox.ShowError(mainWindow, new MessageCustomizableException($"Failed to install singer {file}", $"<translate:errors.failed.installsinger>: {file}", e));
                    }
                })
            });
            items.Add(new MenuItemViewModel() {
                Header = ThemeManager.GetString("tracks.opensingers"),
                Command = ReactiveCommand.Create(() => {
                    try {
                        OS.OpenFolder(PathManager.Inst.SingersPath);
                    } catch (Exception e) {
                        DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(e));
                    }
                })
            });
            if (!string.IsNullOrWhiteSpace(PathManager.Inst.AdditionalSingersPath) && Directory.Exists(PathManager.Inst.AdditionalSingersPath)) {
                items.Add(new MenuItemViewModel() {
                    Header = ThemeManager.GetString("tracks.openaddsingers"),
                    Command = ReactiveCommand.Create(() => {
                        try {
                            OS.OpenFolder(PathManager.Inst.AdditionalSingersPath);
                        } catch (Exception e) {
                            DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(e));
                        }
                    })
                });
            }
            items.Add(SingerMenuSeparator());
            items.Add(new MenuItemViewModel() {
                Header = ThemeManager.GetString("singers.refresh"),
                Command = ReactiveCommand.CreateFromTask(async () => {
                    DocManager.Inst.ExecuteCmd(new LoadingNotification(typeof(MainWindow), true, "singer"));
                    try {
                        ClearAvatarCache();
                        await SingerManager.Inst.SearchAllSingersAsync();
                    } finally {
                        DocManager.Inst.ExecuteCmd(new LoadingNotification(typeof(MainWindow), false, "singer"));
                    }
                })
            });

            SingerMenuItems = items;
            this.RaisePropertyChanged(nameof(SingerMenuItems));
        }

        public string GetPhonemizerGroupHeader(string key) {
            if (key is null) {
                return "General";
            }
            if (ThemeManager.TryGetString($"languages.{key.ToLowerInvariant()}", out var value)) {
                return $"{key}: {value}";
            }
            return key;
        }

        PhonemizerFactory? FindPhonemizerByName(string name) {
            return PhonemizerFactory.Get(name);
        }

        public void RefreshPhonemizers() {
            var items = new List<MenuItemViewModel>();
            var available = PhonemizerFactory.EnumerateForSinger(track.Singer).ToArray();
            var availableTypes = available.Select(factory => factory.type).ToHashSet();
            bool isDiffSinger = IsDiffSingerTrack(track);

            // Recommended for current singer (คลังเสียงที่แนะนำสำหรับนักร้องนี้โดยเฉพาะ)
            if (track.Singer != null && track.Singer.Found) {
                var recommendedFactories = new List<PhonemizerFactory>();
                if (!string.IsNullOrEmpty(track.Singer.DefaultPhonemizer)) {
                    var defaultFactory = FindPhonemizerByName(track.Singer.DefaultPhonemizer);
                    if (defaultFactory != null && availableTypes.Contains(defaultFactory.type)) {
                        recommendedFactories.Add(defaultFactory);
                    }
                }
                var systems = SingerCompatibilityService.GetCompatibleSingingSystems(track.Singer);
                if (systems.Contains("UTAU VCV")) {
                    var vcvFactories = available.Where(f => f.tag.Contains("VCV", StringComparison.OrdinalIgnoreCase) || f.name.Contains("VCV", StringComparison.OrdinalIgnoreCase)).ToList();
                    foreach (var vf in vcvFactories) {
                        if (!recommendedFactories.Any(r => r.type == vf.type)) {
                            recommendedFactories.Add(vf);
                        }
                    }
                } else if (systems.Contains("Thai VCCV / CVVC") || systems.Contains("UTAU VCCV")) {
                    var thFactories = available.Where(f => f.tag.Contains("TH", StringComparison.OrdinalIgnoreCase) || f.tag.Contains("VCCV", StringComparison.OrdinalIgnoreCase)).ToList();
                    foreach (var tf in thFactories) {
                        if (!recommendedFactories.Any(r => r.type == tf.type)) {
                            recommendedFactories.Add(tf);
                        }
                    }
                }

                if (recommendedFactories.Count > 0) {
                    items.Add(new MenuItemViewModel() {
                        Header = "★ " + (ThemeManager.GetString("tracks.recommended_phonemizers") ?? "แนะนำสำหรับนักร้องนี้ (Recommended for Singer)"),
                        Items = recommendedFactories.Select(f => new PhonemizerMenuItemViewModel(f, SelectPhonemizerCommand, $"★ [{f.tag}] {f.name}", AllSetPhonemizerCommand)).ToArray()
                    });
                    items.Add(MenuLineSeparator());
                }
            }

            //Singer default
            if (track.Singer != null && track.Singer.Found && !string.IsNullOrEmpty(track.Singer.DefaultPhonemizer)) {
                var factory = FindPhonemizerByName(track.Singer.DefaultPhonemizer);
                if (factory != null && availableTypes.Contains(factory.type)) {
                    items.Add(new PhonemizerMenuItemViewModel(
                        factory,
                        SelectPhonemizerCommand,
                        ThemeManager.GetString("tracks.singerdefault"),
                        AllSetPhonemizerCommand));
                }
            }
            //Recently used phonemizers
            var recentItems = Preferences.Default.RecentPhonemizers
                .Select(name => FindPhonemizerByName(name))
                .Where(factory => factory != null && availableTypes.Contains(factory.type))
                .OrderBy(factory => factory!.tag)
                .Select(factory => new PhonemizerMenuItemViewModel(factory!, SelectPhonemizerCommand, null, AllSetPhonemizerCommand))
                .ToArray();
            items.AddRange(recentItems);
            if (isDiffSinger) {
                var listed = items
                    .Select(item => item.CommandParameter)
                    .OfType<PhonemizerFactory>()
                    .Select(factory => factory.type)
                    .ToHashSet();
                var remaining = available
                    .Where(factory => !listed.Contains(factory.type))
                    .OrderBy(factory => factory.tag)
                    .ThenBy(factory => factory.name)
                    .Select(factory => new PhonemizerMenuItemViewModel(factory, SelectPhonemizerCommand, null, AllSetPhonemizerCommand))
                    .ToArray();
                if (remaining.Length > 0 && items.Count > 0) {
                    items.Add(MenuLineSeparator());
                }
                items.AddRange(remaining);
                var allDs = PhonemizerFactory.GetAll().Where(PhonemizerFactory.IsDiffSingerPhonemizer).ToArray();
                if (allDs.Length > remaining.Length) {
                    var remainingTypes = remaining
                        .Select(r => r.CommandParameter)
                        .OfType<PhonemizerFactory>()
                        .Select(f => f.type)
                        .ToHashSet();
                    var otherDs = allDs.Where(f => !listed.Contains(f.type) && !remainingTypes.Contains(f.type)).ToArray();
                    if (otherDs.Length > 0) {
                        items.Add(new MenuItemViewModel() {
                            Header = (ThemeManager.GetString("tracks.all_languages") ?? "All DiffSinger Languages (แสดงทั้งหมด)") + " ...",
                            Items = otherDs.Select(factory => new PhonemizerMenuItemViewModel(factory, SelectPhonemizerCommand, null, AllSetPhonemizerCommand)).ToArray()
                        });
                    }
                }
            } else {
                //more phonemizers grouped by singing language
                if (items.Count > 0) {
                    items.Add(MenuLineSeparator());
                }
                items.Add(new MenuItemViewModel() {
                    Header = $"{ThemeManager.GetString("tracks.more")} ...",

                    Items = available.GroupBy(factory => factory.language)
                    .OrderBy(group => group.Key)
                    .Select(group => new MenuItemViewModel() {
                        Header = GetPhonemizerGroupHeader(group.Key),
                        Items = group.Select(factory => new PhonemizerMenuItemViewModel(factory, SelectPhonemizerCommand, null, AllSetPhonemizerCommand)).ToArray(),
                    }).ToArray()
                });
            }
            PhonemizerMenuItems = items.ToArray();
            this.RaisePropertyChanged(nameof(PhonemizerMenuItems));
        }

        public void RefreshAvatar() {
            var singer = track?.Singer;
            if (singer == null || singer.AvatarData == null) {
                _emptyAvatar ??= new RenderTargetBitmap(new PixelSize(1, 1));
                Avatar = _emptyAvatar;
                return;
            }
            string cacheKey = $"{singer.Id ?? singer.Name}_{singer.AvatarData.Length}";
            if (_avatarCache.TryGetValue(cacheKey, out var cachedBitmap)) {
                Avatar = cachedBitmap;
                return;
            }
            try {
                using var stream = new MemoryStream(singer.AvatarData);
                using var fullBitmap = new Bitmap(stream);
                var scaled = fullBitmap.CreateScaledBitmap(new PixelSize(100, 100));
                _avatarCache[cacheKey] = scaled;
                Avatar = scaled;
            } catch (Exception e) {
                _avatarCache[cacheKey] = null;
                Avatar = null;
                Log.Error(e, "Failed to decode avatar.");
            }
        }

        public void RefreshRenderers() {
            var items = new List<MenuItemViewModel>();
            if (track.Singer != null && track.Singer.Found) {
                items.AddRange(Core.Render.Renderers.GetSupportedRenderers(track.Singer.SingerType)
                    .Select(name => new MenuItemViewModel() {
                        Header = name,
                        Command = SelectRendererCommand,
                        CommandParameter = name,
                    }));
            }
            RenderersMenuItems = items.ToArray();
            this.RaisePropertyChanged(nameof(RenderersMenuItems));
        }

        void UpdateTrackSettingsVisibility() {
            IsTrackSettingsVisible = track.Singer is { Found: true, SingerType: USingerType.Classic };
        }

        void UpdateTrackNoForeground() {
            var color = TrackAccentColor?.Color ?? Avalonia.Media.Colors.White;
            double luminance = 0.299 * color.R + 0.587 * color.G + 0.114 * color.B;
            TrackNoForeground = luminance > 160 ? Brushes.Black : Brushes.White;
        }

        public void ManuallyRaise() {
            TrackName = track.TrackName;
            TrackColor = ThemeManager.GetTrackColor(track.TrackColor);
            TrackAccentColor = TrackColor.AccentColor;
            Mute = track.Mute;
            Muted = track.Muted;
            Solo = track.Solo;
            Volume = track.Volume;
            Pan = track.Pan;
            RefreshSelectionStyle();
            this.RaisePropertyChanged(nameof(Singer));
            this.RaisePropertyChanged(nameof(TrackNo));
            this.RaisePropertyChanged(nameof(TrackName));
            this.RaisePropertyChanged(nameof(TrackAccentColor));
            UpdateTrackNoForeground();
            this.RaisePropertyChanged(nameof(TrackColor));
            this.RaisePropertyChanged(nameof(Phonemizer));
            this.RaisePropertyChanged(nameof(PhonemizerTag));
            this.RaisePropertyChanged(nameof(Renderer));
            UpdateTrackSettingsVisibility();
            this.RaisePropertyChanged(nameof(Mute));
            this.RaisePropertyChanged(nameof(Muted));
            this.RaisePropertyChanged(nameof(Solo));
            MixFxEnabled = track.MixFx?.Enabled ?? false;
            this.RaisePropertyChanged(nameof(MixFxEnabled));
            this.RaisePropertyChanged(nameof(Volume));
            this.RaisePropertyChanged(nameof(Pan));
            RefreshAvatar();
        }

        public void Remove() {
            DocManager.Inst.StartUndoGroup("command.track.delete");
            var targetTracks = DocManager.Inst.Project.tracks
                .Where(projectTrack => projectTrack != null)
                .Where(IsTrackSelected)
                .ToList();
            if (targetTracks.Count < 2) {
                targetTracks = new List<UTrack> { track };
            }
            foreach (var target in targetTracks) {
                DocManager.Inst.ExecuteCmd(new RemoveTrackCommand(DocManager.Inst.Project, target));
            }
            DocManager.Inst.EndUndoGroup();
        }

        public void MoveUp() {
            if (DocManager.Inst.Project.tracks.Count == 0 || track == DocManager.Inst.Project.tracks.FirstOrDefault()) {
                return;
            }
            DocManager.Inst.StartUndoGroup("command.track.order");
            var targetTracks = DocManager.Inst.Project.tracks
                .Where(projectTrack => projectTrack != null)
                .Where(IsTrackSelected)
                .ToList();
            if (targetTracks.Count < 2) {
                targetTracks = new List<UTrack> { track };
            } else {
                targetTracks = targetTracks
                    .Where(target => target != DocManager.Inst.Project.tracks.First())
                    .OrderBy(target => target.TrackNo)
                    .ToList();
            }
            foreach (var target in targetTracks) {
                DocManager.Inst.ExecuteCmd(new MoveTrackCommand(DocManager.Inst.Project, target, true));
            }
            DocManager.Inst.EndUndoGroup();
        }

        public void MoveDown() {
            if (DocManager.Inst.Project.tracks.Count == 0 || track == DocManager.Inst.Project.tracks.LastOrDefault()) {
                return;
            }
            DocManager.Inst.StartUndoGroup("command.track.order");
            var targetTracks = DocManager.Inst.Project.tracks
                .Where(projectTrack => projectTrack != null)
                .Where(IsTrackSelected)
                .ToList();
            if (targetTracks.Count < 2) {
                targetTracks = new List<UTrack> { track };
            } else {
                targetTracks = targetTracks
                    .Where(target => target != DocManager.Inst.Project.tracks.Last())
                    .OrderByDescending(target => target.TrackNo)
                    .ToList();
            }
            foreach (var target in targetTracks) {
                DocManager.Inst.ExecuteCmd(new MoveTrackCommand(DocManager.Inst.Project, target, false));
            }
            DocManager.Inst.EndUndoGroup();
        }

        public void Rename() {
            var dialog = new TypeInDialog();
            dialog.Title = ThemeManager.GetString("tracks.rename");
            dialog.SetText(track.TrackName);
            dialog.onFinish = name => {
                if (!string.IsNullOrWhiteSpace(name) && name != track.TrackName) {
                    DocManager.Inst.StartUndoGroup("command.track.setting");
                    var targetTracks = DocManager.Inst.Project.tracks
                        .Where(projectTrack => projectTrack != null)
                        .Where(IsTrackSelected)
                        .ToList();
                    if (targetTracks.Count < 2) {
                        TrackName = name;
                        DocManager.Inst.ExecuteCmd(new RenameTrackCommand(DocManager.Inst.Project, track, name));
                    } else {
                        for (int i = 0; i < targetTracks.Count; i++) {
                            string batchName = $"{name}_{i:000}";
                            DocManager.Inst.ExecuteCmd(new RenameTrackCommand(DocManager.Inst.Project, targetTracks[i], batchName));
                        }
                    }
                    DocManager.Inst.EndUndoGroup();
                }
            };
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && desktop.MainWindow != null) {
                dialog.ShowDialog(desktop.MainWindow);
            }
        }

        public async void SelectTrackColor() {
            try {
                var targetTracks = DocManager.Inst.Project.tracks
                    .Where(projectTrack => projectTrack != null)
                    .Where(IsTrackSelected)
                    .ToList();
                if (targetTracks.Count < 2) {
                    targetTracks = new List<UTrack> { track };
                }
                if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop
                    || desktop.MainWindow == null) {
                    return;
                }
                foreach (var target in targetTracks) {
                    var dialog = new TrackColorDialog {
                        DataContext = new TrackColorViewModel(target),
                    };
                    await dialog.ShowDialog(desktop.MainWindow);
                }
                TrackColor = ThemeManager.GetTrackColor(track.TrackColor);
                TrackAccentColor = TrackColor.AccentColor;
                UpdateTrackNoForeground();
                RefreshSelectionStyle();
                MessageBus.Current.SendMessage(new TracksRefreshEvent());
                MessageBus.Current.SendMessage(new PianorollRefreshEvent("TrackColor"));
            } catch (Exception ex) {
                Log.Error(ex, "[TrackHeaderViewModel] Failed to select track color.");
            }
        }

        public void Duplicate() {
            var targetTracks = DocManager.Inst.Project.tracks
                .Where(projectTrack => projectTrack != null)
                .Where(IsTrackSelected)
                .ToList();
            if (targetTracks.Count < 2) {
                targetTracks = new List<UTrack> { track };
            } else {
                targetTracks = targetTracks
                    .OrderByDescending(target => target.TrackNo)
                    .ToList();
            }
            DocManager.Inst.StartUndoGroup("command.track.duplicate");
            foreach (var source in targetTracks) {
                var sourceTrackNo = source.TrackNo;
                var newTrack = new UTrack(source.TrackName + "_copy") {
                    TrackNo = sourceTrackNo + 1,
                    Singer = source.Singer,
                    Phonemizer = source.Phonemizer,
                    RendererSettings = source.RendererSettings.Clone(),
                    Mute = source.Mute,
                    Muted = source.Muted,
                    Solo = false,
                    Volume = source.Volume,
                    Pan = source.Pan,
                    TrackColor = source.TrackColor,
                    TrackExpressions = source.TrackExpressions.Select(exp => exp.Clone()).ToList(),
                };
                DocManager.Inst.ExecuteCmd(new AddTrackCommand(DocManager.Inst.Project, newTrack));
                var parts = DocManager.Inst.Project.parts
                    .Where(part => part.trackNo == sourceTrackNo)
                    .Select(part => part.Clone()).ToList();
                foreach (var part in parts) {
                    part.trackNo = newTrack.TrackNo;
                    DocManager.Inst.ExecuteCmd(new AddPartCommand(DocManager.Inst.Project, part));
                }
            }
            DocManager.Inst.EndUndoGroup();
        }

        public void DuplicateSettings() {
            var targetTracks = DocManager.Inst.Project.tracks
                .Where(projectTrack => projectTrack != null)
                .Where(IsTrackSelected)
                .ToList();
            if (targetTracks.Count < 2) {
                targetTracks = new List<UTrack> { track };
            } else {
                targetTracks = targetTracks
                    .OrderByDescending(target => target.TrackNo)
                    .ToList();
            }
            DocManager.Inst.StartUndoGroup("command.track.duplicate");
            foreach (var source in targetTracks) {
                DocManager.Inst.ExecuteCmd(new AddTrackCommand(DocManager.Inst.Project, new UTrack(source.TrackName + "_copy") {
                    TrackNo = source.TrackNo + 1,
                    Singer = source.Singer,
                    Phonemizer = source.Phonemizer,
                    RendererSettings = source.RendererSettings.Clone(),
                    Mute = source.Mute,
                    Muted = source.Muted,
                    Solo = false,
                    Volume = source.Volume,
                    Pan = source.Pan,
                    TrackColor = source.TrackColor,
                    TrackExpressions = source.TrackExpressions.Select(exp => exp.Clone()).ToList(),
                }));
            }
            DocManager.Inst.EndUndoGroup();
        }

        public void StandardizeSettings() {
            var targetTracks = DocManager.Inst.Project.tracks
                .Where(projectTrack => projectTrack != null)
                .Where(IsTrackSelected)
                .ToList();
            if (targetTracks.Count <= 1) {
                targetTracks = DocManager.Inst.Project.tracks.ToList();
            }
            var phonemizerFactory = PhonemizerFactory.Get(track.Phonemizer.GetType());
            DocManager.Inst.StartUndoGroup("command.track.setting");
            foreach (var targetTrack in targetTracks) {
                if (targetTrack == track) {
                    continue;
                }
                if (track.Singer != targetTrack.Singer) {
                    ApplySingerToTrack(targetTrack, track.Singer);
                }
                if (targetTrack.Phonemizer.GetType() != track.Phonemizer.GetType()) {
                    var phonemizer = phonemizerFactory?.Create();
                    if (phonemizer != null && IsPhonemizerAllowedForTrack(phonemizerFactory, targetTrack)) {
                        DocManager.Inst.ExecuteCmd(new TrackChangePhonemizerCommand(DocManager.Inst.Project, targetTrack, phonemizer));
                    }
                }
                DocManager.Inst.ExecuteCmd(new TrackChangeRenderSettingCommand(
                    DocManager.Inst.Project,
                    targetTrack,
                    track.RendererSettings.Clone()));
                DocManager.Inst.ExecuteCmd(new TrackChangeSettingsCommand(
                    DocManager.Inst.Project,
                    targetTrack,
                    track.Mute,
                    track.Volume,
                    track.Pan));
                DocManager.Inst.ExecuteCmd(new ChangeTrackColorCommand(
                    DocManager.Inst.Project,
                    targetTrack,
                    track.TrackColor));
                DocManager.Inst.ExecuteCmd(new ConfigureExpressionsCommand(
                    DocManager.Inst.Project,
                    DocManager.Inst.Project.expressions.Values.ToArray(),
                    targetTrack,
                    track.TrackExpressions.Select(exp => exp.Clone()).ToArray()));
            }
            DocManager.Inst.EndUndoGroup();
            MessageBus.Current.SendMessage(new TracksRefreshEvent());
            MessageBus.Current.SendMessage(new PianorollRefreshEvent("TrackColor"));
        }

        public void RotateSelectedTrackSingers() {
            var targetTracks = DocManager.Inst.Project.tracks
                .Where(projectTrack => projectTrack != null)
                .Where(IsTrackSelected)
                .OrderBy(targetTrack => targetTrack.TrackNo)
                .ToList();
            if (targetTracks.Count <= 1) {
                targetTracks = DocManager.Inst.Project.tracks.ToList();
            }
            if (targetTracks.Count <= 1) {
                return;
            }
            var singers = targetTracks
                .Select(targetTrack => targetTrack.Singer)
                .ToList();
            DocManager.Inst.StartUndoGroup("command.track.singer");
            for (int i = 0; i < targetTracks.Count; i++) {
                var singer = singers[(i + 1) % singers.Count];
                ApplySingerToTrack(targetTracks[i], singer);
            }
            DocManager.Inst.EndUndoGroup();
            DocManager.Inst.ExecuteCmd(new VoiceColorRemappingNotification(-1, true));
            MessageBus.Current.SendMessage(new TracksRefreshEvent());
            MessageBus.Current.SendMessage(new PianorollRefreshEvent("Part"));
        }

        public void VoiceColorRemapping() {
            var targetTracks = DocManager.Inst.Project.tracks
                .Where(projectTrack => projectTrack != null)
                .Where(IsTrackSelected)
                .ToList();
            if (targetTracks.Count < 2) {
                targetTracks = new List<UTrack> { track };
            }
            foreach (var target in targetTracks) {
                if (target.Singer != null && target.Singer.Found && target.VoiceColorExp != null) {
                    DocManager.Inst.ExecuteCmd(new VoiceColorRemappingNotification(target.TrackNo, false));
                }
            }
        }

        public void OpenMixFxDialog() {
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && desktop.MainWindow != null) {
                var dialog = new MixFxDialog(track);
                dialog.ShowDialog(desktop.MainWindow);
            }
        }
    }
}
