// ============================================================================
// Date         : 03/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : TrackSettingsViewModel.cs
// Version      : 1.2
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau/ViewModels/TrackSettingsViewModel.cs
// Description  : Track settings ViewModel supporting Classic (MoresampleR + SimpleW default), Worldline (WorldlineR + WorldlineW), and Moresample (MoresampleR + MoresampleW) modes.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using DynamicData.Binding;
using OpenUtau.Classic;
using OpenUtau.Core;
using OpenUtau.Core.Render;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;
using ReactiveUI;
using ReactiveUI.Fody.Helpers;

namespace OpenUtau.App.ViewModels {
    public sealed class TrackRendererOption {
        public string Id { get; }
        public string DisplayName { get; }

        public TrackRendererOption(string id, string displayName) {
            Id = id;
            DisplayName = displayName;
        }

        public override string ToString() => DisplayName;
    }

    class TrackSettingsViewModel : ViewModelBase {
        public UTrack Track { get; private set; }
        public IReadOnlyList<TrackRendererOption> RendererOptions { get; }
        [Reactive] public TrackRendererOption? SelectedRenderer { get; set; }
        public ObservableCollectionExtended<IResampler> Resamplers => resamplers;
        [Reactive] public IResampler? Resampler { get; set; }
        [Reactive] public bool NeedsResampler { get; set; }
        public ObservableCollectionExtended<IWavtool> Wavtools => wavtools;
        [Reactive] public IWavtool? Wavtool { get; set; }
        [Reactive] public bool NeedsWavtool { get; set; }

        readonly ObservableCollectionExtended<IResampler> resamplers =
            new ObservableCollectionExtended<IResampler>();
        readonly ObservableCollectionExtended<IWavtool> wavtools =
            new ObservableCollectionExtended<IWavtool>();

        public TrackSettingsViewModel(UTrack track) {
            ToolsManager.Inst.Initialize();
            Track = track;
            RendererOptions = Renderers.GetSupportedRenderers(USingerType.Classic)
                .Select(id => new TrackRendererOption(id, FormatRendererName(id)))
                .ToArray();

            var currentRenderer = string.IsNullOrEmpty(Track.RendererSettings.renderer)
                ? Renderers.GetDefaultRenderer(USingerType.Classic)
                : Track.RendererSettings.renderer;
            SelectedRenderer = RendererOptions.FirstOrDefault(option =>
                string.Equals(option.Id, currentRenderer, StringComparison.OrdinalIgnoreCase))
                ?? RendererOptions.FirstOrDefault();

            resamplers.AddRange(ToolsManager.Inst.Resamplers);
            string? resamplerName = currentRenderer == Renderers.CLASSIC ? Track.RendererSettings.resampler : null;
            if (string.IsNullOrEmpty(resamplerName)) {
                if (!Preferences.Default.DefaultResamplers.TryGetValue(Renderers.CLASSIC, out resamplerName)) {
                    resamplerName = string.Empty;
                }
            }
            Resampler = ToolsManager.Inst.GetResampler(resamplerName);
            wavtools.AddRange(Renderers.GetSupportedWavtools(Resampler));
            string? wavtoolName = currentRenderer == Renderers.CLASSIC ? Track.RendererSettings.wavtool : null;
            if (string.IsNullOrEmpty(wavtoolName)) {
                if (!Preferences.Default.DefaultWavtools.TryGetValue(Renderers.CLASSIC, out wavtoolName)) {
                    wavtoolName = SharpWavtool.nameSimple;
                }
            }
            Wavtool = ToolsManager.Inst.GetWavtool(wavtoolName);

            this.WhenAnyValue(x => x.SelectedRenderer)
                .Subscribe(option => UpdateClassicToolsVisibility(option?.Id));
            UpdateClassicToolsVisibility(SelectedRenderer?.Id);

            this.WhenAnyValue(x => x.Resampler)
                .Subscribe(resampler => {
                    resampler?.CheckPermissions();
                    var wavtool = Wavtool;
                    wavtools.Clear();
                    wavtools.AddRange(Renderers.GetSupportedWavtools(resampler));
                    if (wavtool != null && wavtools.Contains(wavtool)) {
                        Wavtool = wavtool;
                    } else {
                        Wavtool = ToolsManager.Inst.GetWavtool(SharpWavtool.nameSimple);
                    }
                });
            this.WhenAnyValue(x => x.Wavtool)
                .Subscribe(wavtool => {
                    wavtool?.CheckPermissions();
                });
        }

        static string FormatRendererName(string id) {
            return id switch {
                Renderers.CLASSIC => Renderers.OPTION_CLASSIC,
                Renderers.WORLDLINE_R => Renderers.OPTION_WORLDLINE,
                Renderers.MORESAMPLER => Renderers.OPTION_MORESAMPLE,
                _ => id,
            };
        }

        void UpdateClassicToolsVisibility(string? rendererId) {
            bool classic = rendererId == Renderers.CLASSIC;
            NeedsResampler = classic;
            NeedsWavtool = classic;
        }

        public void OpenResamplerLocation() {
            OS.OpenFolder(PathManager.Inst.ResamplersPath);
        }

        public void SetDefaultResampler() {
            if (Resampler != null) {
                Preferences.Default.DefaultResamplers[Renderers.CLASSIC] = Resampler.ToString() ?? string.Empty;
                Preferences.Save();
            }
        }

        public void OpenWavtoolLocation() {
            OS.OpenFolder(PathManager.Inst.WavtoolsPath);
        }

        public void SetDefaultWavtool() {
            if (Wavtool != null) {
                Preferences.Default.DefaultWavtools[Renderers.CLASSIC] = Wavtool.ToString() ?? string.Empty;
                Preferences.Save();
            }
        }

        public void Finish() {
            if (Track.Singer?.SingerType != USingerType.Classic) {
                return;
            }
            DocManager.Inst.StartUndoGroup("command.track.setting");
            var settings = Track.RendererSettings.Clone();
            settings.renderer = SelectedRenderer?.Id ?? settings.renderer;
            if (settings.renderer == Renderers.CLASSIC) {
                settings.resampler = Resampler?.ToString() ?? string.Empty;
                settings.wavtool = Wavtool?.ToString() ?? SharpWavtool.nameSimple;
            } else if (settings.renderer == Renderers.MORESAMPLER) {
                settings.resampler = ToolsManager.Inst.GetMoresamplerResampler()?.ToString() ?? string.Empty;
                settings.wavtool = ToolsManager.Inst.GetMoresamplerWavtool()?.ToString() ?? string.Empty;
            } else {
                settings.wavtool = null;
            }
            DocManager.Inst.ExecuteCmd(new TrackChangeRenderSettingCommand(DocManager.Inst.Project, Track, settings));
            DocManager.Inst.EndUndoGroup();
            MessageBus.Current.SendMessage(new TracksRefreshEvent());
        }
    }
}
