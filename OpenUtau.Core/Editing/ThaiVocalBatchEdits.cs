// ============================================================================
// 1. วัน/เดือน/ปี พ.ศ. กับ ปี ค.ศ.: 20 ธันวาคม 2569 / 20 December 2026
// 2. ชื่อไฟล์: ThaiVocalBatchEdits.cs
// 3. ลำดับเวอร์ชัน: 1.3
// 4. รายชื่อเครดิต: Made And Checked By DELTA SYNTH & Gemini AI [ Original by Patiphat Wongyai ]
// 5. ตำแหน่งที่จัดวาง: OpenUtau.Core/Editing/ThaiVocalBatchEdits.cs
// 6. รายละเอียดการแก้ไขงาน: แก้บั๊ก UVibrato.period (18ms -> 175ms), แก้ DYN curve defaultValue=0, แก้ลำดับ PitchPoint, เสริม try/finally ให้ UndoGroup ทุกคลาส และเพิ่มตัวเลือกสไตล์อารมณ์กับลูกเอื้อนแบบยืดหยุ่น
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using OpenUtau.Core.Ustx;

namespace OpenUtau.Core.Editing {
    public enum VocalMoodStyle {
        Expressive = 0,
        Soft = 1,
        Energetic = 2,
        Melancholic = 3,
    }

    // 1. ปรับปรุงการจัดพื้นที่ของพยัญชนะให้เข้าที่เข้าทาง
    public class AlignConsonants : BatchEdit {
        public string Name => "pianoroll.menu.notes.alignconsonants";

        public void Run(UProject project, UVoicePart part, List<UNote> selectedNotes, DocManager docManager) {
            if (project == null || part == null || docManager == null) return;
            var notes = (selectedNotes != null && selectedNotes.Count > 0) ? selectedNotes : part.notes.ToList();
            if (notes.Count == 0) return;

            docManager.StartUndoGroup("command.batch.alignconsonants", true);
            try {
                foreach (var note in notes) {
                    if (note == null) continue;
                    bool shouldClear = note.phonemeOverrides.Any(o => o.offset != null || o.preutterDelta != null || o.overlapDelta != null);
                    if (shouldClear) {
                        docManager.ExecuteCmd(new ClearPhonemeTimingCommand(part, note));
                    }
                }
            } finally {
                docManager.EndUndoGroup();
            }
        }
    }

    // 2. ร่างเส้นพิตช์และไดนามิกตามอารมณ์เสียงอัตโนมัติ
    public class DrawVocalMoodCurve : BatchEdit {
        private readonly VocalMoodStyle mood;
        private readonly string name;

        public string Name => name;

        public DrawVocalMoodCurve() : this(VocalMoodStyle.Expressive, "pianoroll.menu.notes.drawvocalmoodcurve") { }

        public DrawVocalMoodCurve(VocalMoodStyle mood, string? customName = null) {
            this.mood = mood;
            this.name = string.IsNullOrWhiteSpace(customName)
                ? "pianoroll.menu.notes.drawvocalmoodcurve"
                : customName;
        }

        public void Run(UProject project, UVoicePart part, List<UNote> selectedNotes, DocManager docManager) {
            if (project == null || part == null || docManager == null) return;
            var notes = (selectedNotes != null && selectedNotes.Count > 0) ? selectedNotes : part.notes.ToList();
            if (notes.Count == 0) return;

            var (scoop, drop, vbrLen, vbrPeriodMs, vbrDepth, dynStartDelta, dynEndDelta) = mood switch {
                VocalMoodStyle.Soft => (1.2f, 1.8f, 58f, 185f, 22f, -16f, 4f),
                VocalMoodStyle.Energetic => (2.0f, 2.0f, 64f, 162f, 34f, -6f, 16f),
                VocalMoodStyle.Melancholic => (2.6f, 3.2f, 74f, 192f, 32f, -18f, 6f),
                _ => (1.8f, 2.5f, 68f, 175f, 30f, -12f, 10f),
            };

            docManager.StartUndoGroup("command.batch.drawvocalmoodcurve", true);
            try {
                for (int i = 0; i < notes.Count; i++) {
                    var note = notes[i];
                    if (note == null || note.pitch == null) continue;
                    var prev = (i > 0) ? notes[i - 1] : note.Prev;
                    var next = (i < notes.Count - 1) ? notes[i + 1] : note.Next;

                    bool isPhraseStart = prev == null || (note.position - prev.End) > 60;
                    bool isPhraseEnd = next == null || (next.position - note.End) > 60;

                    docManager.ExecuteCmd(new ResetPitchPointsCommand(part, note));

                    float durationMs = (float)project.timeAxis.MsBetweenTickPos(
                        part.position + note.position,
                        part.position + note.End);

                    var points = new List<PitchPoint>();
                    if (isPhraseStart && durationMs > 120) {
                        float settleX = Math.Min(45f, durationMs * 0.25f);
                        points.Add(new PitchPoint(-30f, 0f, PitchPointShape.io));
                        points.Add(new PitchPoint(0f, -scoop, PitchPointShape.io));
                        points.Add(new PitchPoint(settleX, 0f, PitchPointShape.io));
                    } else {
                        points.Add(new PitchPoint(-35f, 0f, PitchPointShape.io));
                        points.Add(new PitchPoint(15f, 0f, PitchPointShape.io));
                    }

                    if (isPhraseEnd && durationMs > 250) {
                        float lastX = points[^1].X;
                        float dropStart = Math.Max(lastX + 15f, durationMs - 70f);
                        if (dropStart < durationMs - 5f) {
                            points.Add(new PitchPoint(dropStart, 0f, PitchPointShape.io));
                            points.Add(new PitchPoint(durationMs, -drop, PitchPointShape.io));
                        }
                    }

                    int idx = 0;
                    foreach (var pt in points) {
                        docManager.ExecuteCmd(new AddPitchPointCommand(part, note, pt, idx++));
                    }
                    while (note.pitch.data.Count > idx) {
                        docManager.ExecuteCmd(new DeletePitchPointCommand(part, note, idx));
                    }

                    if (note.duration >= 480 && durationMs >= 350) {
                        var vbr = new UVibrato {
                            length = vbrLen,
                            period = vbrPeriodMs,
                            depth = vbrDepth,
                            @in = 25f,
                            @out = 15f,
                            shift = 0f,
                            drift = 0f
                        };
                        docManager.ExecuteCmd(new SetVibratoCommand(part, note, vbr));
                    } else {
                        docManager.ExecuteCmd(new VibratoLengthCommand(part, note, 0f));
                    }

                    string dynAbbr = Format.Ustx.DYN;
                    if (project.expressions.TryGetValue(dynAbbr, out var descriptor)) {
                        int startValue = Math.Clamp((int)Math.Round(descriptor.defaultValue + dynStartDelta), (int)descriptor.min, (int)descriptor.max);
                        int endValue = Math.Clamp((int)Math.Round(descriptor.defaultValue + dynEndDelta), (int)descriptor.min, (int)descriptor.max);
                        docManager.ExecuteCmd(new SetCurveCommand(project, part, dynAbbr, note.End, endValue, note.position, startValue));
                    }
                }
                docManager.ExecuteCmd(new ShowPitchNotification());
            } finally {
                docManager.EndUndoGroup();
            }
        }
    }

    // 3. สร้างเสียงเอื้อนจังหวะเร็วท้ายโน้ตยาว พร้อมรองรับการกำหนดความยาวและระยะขั้นคู่
    public class AddVocalRuns : BatchEdit {
        private readonly int runDurationTicks;
        private readonly int minNoteDurationTicks;
        private readonly int semitoneStep;

        public string Name => "pianoroll.menu.notes.addvocalruns";

        public AddVocalRuns() : this(120, 480, 0) { }

        public AddVocalRuns(int runDurationTicks, int minNoteDurationTicks = 480, int semitoneStep = 0) {
            this.runDurationTicks = Math.Clamp(runDurationTicks, 30, 480);
            this.minNoteDurationTicks = Math.Max(this.runDurationTicks * 2, minNoteDurationTicks);
            this.semitoneStep = Math.Clamp(semitoneStep, -12, 12);
        }

        public void Run(UProject project, UVoicePart part, List<UNote> selectedNotes, DocManager docManager) {
            if (project == null || part == null || docManager == null) return;
            var notes = (selectedNotes != null && selectedNotes.Count > 0) ? selectedNotes : part.notes.ToList();
            if (notes.Count == 0) return;

            var targetNotes = notes
                .Where(n => n != null && n.duration > minNoteDurationTicks && n.lyric != "-" && n.lyric != "+")
                .OrderByDescending(n => n.position)
                .ToList();
            if (targetNotes.Count == 0) return;

            UTrack? track = (part.trackNo >= 0 && part.trackNo < project.tracks.Count)
                ? project.tracks[part.trackNo]
                : null;

            docManager.StartUndoGroup("command.batch.addvocalruns", true);
            try {
                foreach (var note in targetNotes) {
                    int splitDuration = Math.Min(runDurationTicks, note.duration / 3);
                    int newDuration = note.duration - splitDuration;
                    if (newDuration <= 0 || splitDuration <= 0) continue;

                    docManager.ExecuteCmd(new ResizeNoteCommand(part, note, newDuration - note.duration));

                    int runTone = Math.Clamp(note.tone + semitoneStep, 1, 12 * 11 - 1);
                    var runNote = project.CreateNote(runTone, note.position + newDuration, splitDuration);
                    runNote.lyric = "-";

                    if (track != null) {
                        foreach (var exp in note.phonemeExpressions.OrderBy(e => e.index)) {
                            runNote.SetExpression(project, track, exp.abbr, new float?[] { exp.value });
                        }
                    }

                    docManager.ExecuteCmd(new AddNoteCommand(part, runNote));
                }
            } finally {
                docManager.EndUndoGroup();
            }
        }
    }
}
