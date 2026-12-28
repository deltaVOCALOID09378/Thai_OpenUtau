// ============================================================================
// 1. วัน/เดือน/ปี พ.ศ. กับ ปี ค.ศ.: 20 ธันวาคม 2569 / 20 December 2026
// 2. ชื่อไฟล์: VocalTuningMacro.cs
// 3. ลำดับเวอร์ชัน: 1.4
// 4. รายชื่อเครดิต: Made And Checked By DELTA SYNTH & Gemini AI [ Original by Patiphat Wongyai ]
// 5. ตำแหน่งที่จัดวาง: OpenUtau.Core/Editing/VocalTuningMacro.cs
// 6. รายละเอียดการแก้ไขงาน: แก้บั๊ก UVibrato.period (17.5ms -> 175ms), แก้บั๊ก DYN curve ที่คูณ defaultValue=0 แล้วได้ 0, แก้ลำดับจุด PitchPoint ให้เรียงตามเวลา และเพิ่ม VocalTuningStyle 5 สไตล์ (Balanced, Pop, Ballad, Rock, ThaiLukThung)
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using OpenUtau.Core.Ustx;

namespace OpenUtau.Core.Editing {
    public enum VocalTuningStyle {
        Balanced = 0,
        Pop = 1,
        Ballad = 2,
        Rock = 3,
        ThaiLukThung = 4,
    }

    public class VocalTuningMacro : BatchEdit {
        private readonly VocalTuningStyle style;
        private readonly string name;

        public virtual string Name => name;

        public VocalTuningMacro() : this(VocalTuningStyle.Balanced, "pianoroll.menu.notes.vocaltuning") { }

        public VocalTuningMacro(VocalTuningStyle style, string? customName = null) {
            this.style = style;
            this.name = string.IsNullOrWhiteSpace(customName)
                ? "pianoroll.menu.notes.vocaltuning"
                : customName;
        }

        public void Run(UProject project, UVoicePart part, List<UNote> selectedNotes, DocManager docManager) {
            if (project == null || part == null || docManager == null) return;
            var notes = (selectedNotes != null && selectedNotes.Count > 0) ? selectedNotes : part.notes.ToList();
            if (notes.Count == 0) return;

            var (scoopCents, dropCents, vbrLength, vbrPeriodMs, vbrDepth, dynStartDelta, dynEndDelta) = GetStyleParams(style);

            docManager.StartUndoGroup("command.batch.vocaltuning", true);
            try {
                for (int i = 0; i < notes.Count; i++) {
                    var note = notes[i];
                    if (note == null || note.pitch == null) continue;
                    var prev = (i > 0) ? notes[i - 1] : note.Prev;
                    var next = (i < notes.Count - 1) ? notes[i + 1] : note.Next;

                    bool isPhraseStart = prev == null || (note.position - prev.End) > 60;
                    bool isPhraseEnd = next == null || (next.position - note.End) > 60;

                    // 1. Pitch: Build strictly monotonic pitch curve
                    docManager.ExecuteCmd(new ResetPitchPointsCommand(part, note));

                    float durationMs = (float)project.timeAxis.MsBetweenTickPos(
                        part.position + note.position,
                        part.position + note.End);

                    var points = new List<PitchPoint>();
                    if (isPhraseStart && durationMs > 120) {
                        float settleX = Math.Min(45f, durationMs * 0.25f);
                        points.Add(new PitchPoint(-30f, 0f, PitchPointShape.io));
                        points.Add(new PitchPoint(0f, -scoopCents, PitchPointShape.io));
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
                            points.Add(new PitchPoint(durationMs, -dropCents, PitchPointShape.io));
                        }
                    }

                    int idx = 0;
                    foreach (var pt in points) {
                        docManager.ExecuteCmd(new AddPitchPointCommand(part, note, pt, idx++));
                    }
                    while (note.pitch.data.Count > idx) {
                        docManager.ExecuteCmd(new DeletePitchPointCommand(part, note, idx));
                    }

                    // 2. Vibrato: standard human period in ms (155-195 ms = ~5.1-6.5 Hz)
                    if (note.duration >= 480 && durationMs >= 350) {
                        var vbr = new UVibrato {
                            length = vbrLength,
                            period = vbrPeriodMs,
                            depth = vbrDepth,
                            @in = 30f,
                            @out = 15f,
                            shift = 0f,
                            drift = 0f
                        };
                        docManager.ExecuteCmd(new SetVibratoCommand(part, note, vbr));
                    } else {
                        docManager.ExecuteCmd(new VibratoLengthCommand(part, note, 0f));
                    }

                    // 3. Dynamics: safe relative DYN swell even when defaultValue == 0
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

        private static (float scoop, float drop, float vbrLen, float vbrPeriodMs, float vbrDepth, float dynStart, float dynEnd) GetStyleParams(VocalTuningStyle style) => style switch {
            VocalTuningStyle.Pop => (1.8f, 2.2f, 60f, 168f, 26f, -8f, 10f),
            VocalTuningStyle.Ballad => (2.4f, 2.8f, 72f, 185f, 32f, -15f, 12f),
            VocalTuningStyle.Rock => (1.2f, 1.5f, 52f, 158f, 34f, -4f, 16f),
            VocalTuningStyle.ThaiLukThung => (3.0f, 3.2f, 78f, 192f, 38f, -14f, 14f),
            _ => (1.5f, 2.0f, 65f, 175f, 28f, -10f, 8f),
        };
    }
}
