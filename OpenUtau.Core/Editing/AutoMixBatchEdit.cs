// ============================================================================
// 1. วัน/เดือน/ปี พ.ศ. กับ ปี ค.ศ.: 20 ธันวาคม 2569 / 20 December 2026
// 2. ชื่อไฟล์: AutoMixBatchEdit.cs
// 3. ลำดับเวอร์ชัน: 1.3
// 4. รายชื่อเครดิต: Made And Checked By DELTA SYNTH & Gemini AI [ Original by DELTA SYNTH ]
// 5. ตำแหน่งที่จัดวาง: OpenUtau.Core/Editing/AutoMixBatchEdit.cs
// 6. รายละเอียดการแก้ไขงาน: อ่านขอบเขต min/max ของ vel จาก project.expressions แทนการล็อก 127, เพิ่มการเช็กขอบเขต trackNo, ปรับไดนามิกแบบสัดส่วนตามระยะโน้ตและหัว/ท้ายประโยค พร้อมเพิ่มโปรไฟล์ AutoMixProfile 4 สไตล์
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using OpenUtau.Core.Ustx;

namespace OpenUtau.Core.Editing {
    public enum AutoMixProfile {
        Natural = 0,
        DynamicPop = 1,
        SoftBallad = 2,
        PowerRock = 3,
    }

    /// <summary>
    /// Applies automatic dynamic mixing to notes based on pitch contour and phrase position.
    /// </summary>
    public class AutoMixBatchEdit : BatchEdit {
        private const string VelKey = "vel";
        private readonly AutoMixProfile profile;
        private readonly string name;

        public string Name => name;

        public AutoMixBatchEdit() : this(AutoMixProfile.Natural, "AutoMix (Auto Dynamics)") { }

        public AutoMixBatchEdit(AutoMixProfile profile, string? customName = null) {
            this.profile = profile;
            this.name = string.IsNullOrWhiteSpace(customName) ? "AutoMix (Auto Dynamics)" : customName;
        }

        public void Run(UProject project, UVoicePart part, List<UNote> selectedNotes, DocManager docManager) {
            if (project == null || part == null || docManager == null) return;
            if (part.trackNo < 0 || part.trackNo >= project.tracks.Count) return;

            var notes = (selectedNotes != null && selectedNotes.Count > 0) ? selectedNotes : part.notes.ToList();
            if (notes.Count == 0) return;

            double avgTone = notes.Average(n => (double)n.tone);
            int minVel = 20;
            int maxVel = 200;
            int defaultVel = 100;
            if (project.expressions.TryGetValue(VelKey, out var velDesc)) {
                minVel = Math.Max(20, (int)velDesc.min);
                maxVel = (int)velDesc.max;
                defaultVel = (int)velDesc.defaultValue;
            }

            var (boostPerStep, cutPerStep, maxBoost, maxCut, phraseAccent, phraseTaper) = profile switch {
                AutoMixProfile.DynamicPop => (3.0, 2.0, 18, 12, 6, 5),
                AutoMixProfile.SoftBallad => (2.0, 2.5, 12, 16, 4, 8),
                AutoMixProfile.PowerRock => (3.5, 1.5, 24, 10, 8, 3),
                _ => (2.5, 1.8, 14, 10, 4, 4),
            };

            docManager.StartUndoGroup("command.batch.note", true);
            try {
                UTrack track = project.tracks[part.trackNo];
                for (int i = 0; i < notes.Count; i++) {
                    var note = notes[i];
                    if (note == null) continue;

                    int currentVel = defaultVel;
                    var exprVals = note.GetExpressionNoteHas(project, track, VelKey);
                    if (exprVals != null && exprVals.Length > 0 && exprVals[0] is float velValue) {
                        currentVel = (int)Math.Round(velValue);
                    }

                    int semitonesDelta = note.tone - (int)Math.Round(avgTone);
                    int delta = 0;
                    if (semitonesDelta >= 2) {
                        delta += Math.Min(maxBoost, (int)Math.Round((semitonesDelta - 1) * boostPerStep));
                    } else if (semitonesDelta <= -2) {
                        delta -= Math.Min(maxCut, (int)Math.Round((-semitonesDelta - 1) * cutPerStep));
                    }

                    var prev = (i > 0) ? notes[i - 1] : note.Prev;
                    var next = (i < notes.Count - 1) ? notes[i + 1] : note.Next;
                    bool isPhraseStart = prev == null || (note.position - prev.End) > 60;
                    bool isPhraseEnd = next == null || (next.position - note.End) > 60;

                    if (isPhraseStart) delta += phraseAccent;
                    if (isPhraseEnd && !isPhraseStart) delta -= phraseTaper;

                    int newVel = Math.Clamp(currentVel + delta, minVel, maxVel);
                    if (newVel != currentVel) {
                        docManager.ExecuteCmd(new SetNoteExpressionCommand(project, track, part, note, VelKey, new float?[] { newVel }));
                    }
                }
            } finally {
                docManager.EndUndoGroup();
            }
        }
    }
}
