// ============================================================================
// 1. วัน/เดือน/ปี พ.ศ. กับ ปี ค.ศ.: 20 ธันวาคม 2569 / 20 December 2026
// 2. ชื่อไฟล์: RealTimePitchGenerationService.cs
// 3. ลำดับเวอร์ชัน: 1.2
// 4. รายชื่อเครดิต: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine [ Original by OpenUtau Authors ]
// 5. ตำแหน่งที่จัดวาง: OpenUtau.Core/Editing/RealTimePitchGenerationService.cs
// 6. รายละเอียดการแก้ไขงาน: ผสานการแก้ CTS Resource Leak + ClearAllPending เมื่อสลับโปรเจกต์ เข้ากับระบบร่างเส้นทักษะการร้องอัตโนมัติ (AutoPitch Writer) สำหรับแทร็ก UTAU/Classic ควบคู่กับ DiffSinger Live Pitch บน UI Thread
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpenUtau.Core.AutoPitch;
using OpenUtau.Core.Render;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;
using Serilog;

namespace OpenUtau.Core.Editing {
    /// <summary>
    /// When enabled, regenerates DiffSinger pitch curves (Ctrl+R) after relevant piano roll edits.
    /// </summary>
    public sealed class RealTimePitchGenerationService : ICmdSubscriber {
        public static RealTimePitchGenerationService Inst { get; } = new();

        internal static bool SuppressCallbacks;

        static readonly HashSet<Type> TriggerCommandTypes = new HashSet<Type> {
            typeof(AddNoteCommand),
            typeof(RemoveNoteCommand),
            typeof(ResizeNoteCommand),
            typeof(MoveNoteCommand),
            typeof(PhonemeOffsetCommand),
            typeof(PhonemePreutterCommand),
            typeof(PhonemeOverlapCommand),
            typeof(ClearPhonemeTimingCommand),
            typeof(ChangePhonemeAliasCommand),
        };

        readonly object scheduleLock = new();
        readonly Dictionary<UVoicePart, CancellationTokenSource> debounceTokens = new();
        readonly Dictionary<UVoicePart, HashSet<UNote>> pendingNotesByPart = new();
        readonly HashSet<UVoicePart> lyricPendingParts = new();
        readonly LoadRenderedPitch pitchLoader = new();

        readonly struct RealtimePitchSettings {
            public double PitchSteps { get; init; }
            public int DebounceMs { get; init; }
            public int LyricFallbackMs { get; init; }
            public int AfterPhonemizeMs { get; init; }
            public bool FastRealtime { get; init; }
        }

        static LivePitchMode ActiveMode =>
            (LivePitchMode)Preferences.Default.RealTimePitchMode;

        static bool IsEnabled => ActiveMode != LivePitchMode.Off;

        static RealtimePitchSettings GetSettings() => ActiveMode switch {
            LivePitchMode.Normal => new RealtimePitchSettings {
                PitchSteps = 2,
                DebounceMs = 200,
                LyricFallbackMs = 1200,
                AfterPhonemizeMs = 50,
                FastRealtime = false,
            },
            LivePitchMode.SuperFast => new RealtimePitchSettings {
                PitchSteps = 0.1,
                DebounceMs = 80,
                LyricFallbackMs = 800,
                AfterPhonemizeMs = 30,
                FastRealtime = true,
            },
            _ => default,
        };

        RealTimePitchGenerationService() { }

        public void Initialize() {
            DocManager.Inst.AddSubscriber(this);
        }

        public void OnNext(UCommand cmd, bool isUndo) {
            if (cmd is LoadProjectNotification) {
                ClearAllPending();
                return;
            }
            if (isUndo || SuppressCallbacks || !IsEnabled) {
                return;
            }
            var settings = GetSettings();
            if (cmd is ChangeNoteLyricCommand lyricCmd) {
                lock (scheduleLock) {
                    lyricPendingParts.Add(lyricCmd.Part);
                    TrackAffectedNotes(lyricCmd.Part, lyricCmd.Notes);
                }
                SchedulePart(lyricCmd.Part, settings.LyricFallbackMs);
                return;
            }
            if (cmd is PhonemizedNotification phonemized) {
                bool schedule;
                lock (scheduleLock) {
                    schedule = lyricPendingParts.Remove(phonemized.part);
                }
                if (schedule) {
                    SchedulePart(phonemized.part, settings.AfterPhonemizeMs);
                }
                return;
            }
            if (cmd is NoteCommand noteCmd && TriggerCommandTypes.Contains(cmd.GetType())) {
                lock (scheduleLock) {
                    TrackAffectedNotes(noteCmd.Part, noteCmd.Notes);
                }
                SchedulePart(noteCmd.Part, settings.DebounceMs);
            }
        }

        void TrackAffectedNotes(UVoicePart part, UNote[] notes) {
            if (notes == null || notes.Length == 0) {
                return;
            }
            if (!pendingNotesByPart.TryGetValue(part, out var set)) {
                set = new HashSet<UNote>();
                pendingNotesByPart[part] = set;
            }
            foreach (var note in notes) {
                set.Add(note);
            }
        }

        void SchedulePart(UVoicePart part, int delayMs) {
            if (!IsSupportedPart(part)) {
                return;
            }
            CancellationTokenSource cts;
            lock (scheduleLock) {
                if (debounceTokens.TryGetValue(part, out var existing)) {
                    existing.Cancel();
                    existing.Dispose();
                }
                cts = new CancellationTokenSource();
                debounceTokens[part] = cts;
            }
            var token = cts.Token;
            _ = Task.Run(async () => {
                try {
                    await Task.Delay(delayMs, token).ConfigureAwait(false);
                } catch (TaskCanceledException) {
                    return;
                }
                if (token.IsCancellationRequested) {
                    return;
                }
                try {
                    lock (scheduleLock) {
                        if (debounceTokens.TryGetValue(part, out var current) && current == cts) {
                            debounceTokens.Remove(part);
                        }
                    }
                    RunForPart(part, token);
                } finally {
                    try { cts.Dispose(); } catch { }
                }
            });
        }

        public void ClearAllPending() {
            lock (scheduleLock) {
                foreach (var cts in debounceTokens.Values) {
                    try {
                        cts.Cancel();
                        cts.Dispose();
                    } catch { }
                }
                debounceTokens.Clear();
                pendingNotesByPart.Clear();
                lyricPendingParts.Clear();
            }
        }

        void RunForPart(UVoicePart part, CancellationToken cancellationToken) {
            if (cancellationToken.IsCancellationRequested || !IsEnabled) {
                return;
            }
            var settings = GetSettings();
            var project = DocManager.Inst.Project;
            if (!project.parts.Contains(part) || !IsSupportedPart(part)) {
                return;
            }
            List<UNote> affectedNotes;
            lock (scheduleLock) {
                if (!pendingNotesByPart.TryGetValue(part, out var set) || set.Count == 0) {
                    return;
                }
                affectedNotes = set.ToList();
                pendingNotesByPart.Remove(part);
            }
            affectedNotes = affectedNotes
                .Where(n => n != null)
                .Distinct()
                .ToList();
            if (affectedNotes.Count == 0) {
                return;
            }
            if (IsDiffSingerPart(part)) {
                try {
                    pitchLoader.RunLive(
                        project, part, affectedNotes,
                        DocManager.Inst,
                        cancellationToken,
                        settings.PitchSteps,
                        settings.FastRealtime);
                } catch (Exception e) {
                    Log.Warning(e, "Real-time DiffSinger pitch generation failed.");
                }
            } else {
                RunAutoPitchWriterForClassicPart(project, part, affectedNotes, cancellationToken);
            }
        }

        static void RunAutoPitchWriterForClassicPart(
            UProject project,
            UVoicePart part,
            List<UNote> affectedNotes,
            CancellationToken cancellationToken) {
            if (cancellationToken.IsCancellationRequested) {
                return;
            }
            DocManager.Inst.PostOnUIThread(() => {
                if (cancellationToken.IsCancellationRequested
                    || !IsEnabled
                    || DocManager.Inst.Project != project
                    || !project.parts.Contains(part)
                    || DocManager.Inst.HasOpenUndoGroup) {
                    return;
                }
                var orderedPartNotes = part.notes.OrderBy(n => n.position).ToList();
                if (orderedPartNotes.Count == 0) {
                    return;
                }
                var affectedSet = new HashSet<UNote>(affectedNotes);
                var drafts = new List<(UNote note, UPitch pitch, UVibrato vibrato)>();
                for (int i = 0; i < orderedPartNotes.Count; i++) {
                    var current = orderedPartNotes[i];
                    if (!affectedSet.Contains(current)
                        || AutoPitchContextualEngine.IsRestNote(current)
                        || !AutoPitchContextualEngine.HasDefaultPitch(current)) {
                        continue;
                    }
                    var prev = i > 0 ? orderedPartNotes[i - 1] : null;
                    var next = i < orderedPartNotes.Count - 1 ? orderedPartNotes[i + 1] : null;
                    var (draftPitch, draftVibrato) = AutoPitchContextualEngine.ComputeSmartDraftForNote(
                        part, current, prev, next, project, applyNaturalVibrato: true);
                    drafts.Add((current, draftPitch, draftVibrato));
                }
                if (drafts.Count == 0) {
                    return;
                }
                bool prevSuppress = SuppressCallbacks;
                SuppressCallbacks = true;
                try {
                    DocManager.Inst.StartUndoGroup("command.batch.contextualautopitch", true);
                    try {
                        foreach (var (note, draftPitch, draftVibrato) in drafts) {
                            DocManager.Inst.ExecuteCmd(new SetPitchPointsCommand(part, note, draftPitch));
                            DocManager.Inst.ExecuteCmd(new SetVibratoCommand(part, note, draftVibrato));
                        }
                    } finally {
                        DocManager.Inst.EndUndoGroup();
                    }
                } catch (Exception e) {
                    Log.Warning(e, "Real-time AutoPitch Writer drafting failed.");
                } finally {
                    SuppressCallbacks = prevSuppress;
                }
            });
        }

        static bool IsSupportedPart(UVoicePart part) {
            if (part == null || part.trackNo < 0 || part.trackNo >= DocManager.Inst.Project.tracks.Count) {
                return false;
            }
            var track = DocManager.Inst.Project.tracks[part.trackNo];
            return track != null;
        }

        static bool IsDiffSingerPart(UVoicePart part) {
            if (part == null || part.trackNo < 0 || part.trackNo >= DocManager.Inst.Project.tracks.Count) {
                return false;
            }
            var renderer = DocManager.Inst.Project.tracks[part.trackNo].RendererSettings.Renderer;
            return renderer != null
                && renderer.SupportsRenderPitch
                && renderer.SingerType == USingerType.DiffSinger;
        }
    }
}
