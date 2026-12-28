// ============================================================================
// Date         : 20/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : TrackSettingsViewModel.cs
// Version      : 1.3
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
using ReactiveUI.SourceGenerators;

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

    partial class TrackSettingsViewModel : ViewModelBase {
        public UTrack Track { get; private set; }
        public IReadOnlyList<TrackRendererOption> RendererOptions { get; }
        [Reactive] public partial TrackRendererOption? SelectedRenderer { get; set; }
        public ObservableCollectionExtended<IResampler> Resamplers => resamplers;
        [Reactive] public partial IResampler? Resampler { get; set; }
        [Reactive] public partial bool NeedsResampler { get; set; }
        public ObservableCollectionExtended<IWavtool> Wavtools => wavtools;
        [Reactive] public partial IWavtool? Wavtool { get; set; }
        [Reactive] public partial bool NeedsWavtool { get; set; }
        [Reactive] public partial bool HasRenderer { get; set; }
        public ObservableCollectionExtended<GraphChoice> Graphs => graphs;
        [Reactive] public partial GraphChoice? Graph { get; set; }

        public sealed class GraphChoice {
            public readonly string? Id;
            readonly string label;
            public GraphChoice(string? id, string label) {
                Id = id;
                this.label = label;
            }
            public override string ToString() => label;
        }
        ObservableCollectionExtended<GraphChoice> graphs = new ObservableCollectionExtended<GraphChoice>();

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
            string effectiveRenderer = rendererId ?? Track.RendererSettings.renderer ?? Renderers.CLASSIC;
            HasRenderer = !string.IsNullOrEmpty(effectiveRenderer);
            var project = DocManager.Inst.Project;
            var library = project.expressionGraphs ?? new List<Core.ExpressionGraph.UExpressionGraph>();
            string slot = Renderers.GetExpressionGraphSlot(effectiveRenderer);
            bool InSlot(Core.ExpressionGraph.UExpressionGraph g) =>
                g.renderer != null && Renderers.GetExpressionGraphSlot(g.renderer) == slot;
            string? defaultId = null;
            project.defaultExpressionGraphs?.TryGetValue(slot, out defaultId);
            var defaultGraph = library.FirstOrDefault(g => g.id == defaultId && InSlot(g));
            string defaultName = defaultGraph != null
                ? defaultGraph.name ?? defaultGraph.id
                : ThemeManager.GetString("tracks.expressiongraph.none");
            graphs.Clear();
            graphs.Add(new GraphChoice(null, $"{ThemeManager.GetString("tracks.expressiongraph.default")} ({defaultName})"));
            graphs.AddRange(library.Where(InSlot).Select(g => new GraphChoice(g.id, g.name ?? g.id)));
            Graph = graphs.FirstOrDefault(c => c.Id != null && c.Id == Track.ExpressionGraph) ?? graphs[0];
        }

        public void OpenResamplerLocation() {
            try {
                OS.OpenFolder(PathManager.Inst.ResamplersPath);
            } catch (Exception e) {
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(e));
            }
        }

        public void SetDefaultResampler() {
            if (Resampler != null) {
                Preferences.Default.DefaultResamplers[Renderers.CLASSIC] = Resampler.ToString() ?? string.Empty;
                Preferences.Save();
            }
        }

        public void OpenWavtoolLocation() {
            try {
                OS.OpenFolder(PathManager.Inst.WavtoolsPath);
            } catch (Exception e) {
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(e));
            }
        }

        public void SetDefaultWavtool() {
            if (Wavtool != null) {
                Preferences.Default.DefaultWavtools[Renderers.CLASSIC] = Wavtool.ToString() ?? string.Empty;
                Preferences.Save();
            }
        }

        public void Finish() {
            var project = DocManager.Inst.Project;
            if (project == null) {
                return;
            }
            int index = project.tracks.IndexOf(Track);
            if (Graph != null && index >= 0 && Graph.Id != Track.ExpressionGraph) {
                string? id = Graph.Id;
                Core.ExpressionGraph.ExpressionGraphEdits.Apply(project, draft => draft.TrackOverrides[index] = id);
            }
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
                settings.wavtool = string.Empty;
            }
            DocManager.Inst.ExecuteCmd(new TrackChangeRenderSettingCommand(DocManager.Inst.Project, Track, settings));
            DocManager.Inst.EndUndoGroup();
            MessageBus.Current.SendMessage(new TracksRefreshEvent());
        }
    }
}
