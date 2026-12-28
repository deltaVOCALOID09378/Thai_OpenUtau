// ============================================================================
// 1. วัน/เดือน/ปี พ.ศ. กับ ปี ค.ศ.: 20 ธันวาคม 2569 / 20 December 2026
// 2. ชื่อไฟล์: AdvancedNoteBatchEdits.cs
// 3. ลำดับเวอร์ชัน: 1.0
// 4. รายชื่อเครดิต: Made And Checked By DELTA SYNTH & Gemini AI [ Original by DELTA SYNTH ]
// 5. ตำแหน่งที่จัดวาง: OpenUtau.Core/Editing/AdvancedNoteBatchEdits.cs
// 6. รายละเอียดการแก้ไขงาน: เพิ่มชุด BatchEdit ความสามารถหลากหลาย 5 โมดูล (HumanizeNotesBatchEdit, ScaleSnapNotesBatchEdit, SmartSplitLongNotesBatchEdit, MergeSamePitchNotesBatchEdit, NormalizeDynamicsBatchEdit) รองรับ UndoGroup และกฎ Zero-Regression
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using OpenUtau.Core.Ustx;

namespace OpenUtau.Core.Editing {
    public enum MusicalScaleType {
        Major = 0,
        NaturalMinor = 1,
        PentatonicMajor = 2,
        PentatonicMinor = 3,
        ThaiPentatonic = 4,
    }

    /// <summary>
    /// 1. HumanizeNotesBatchEdit — เพิ่มความเป็นธรรมชาติให้จังหวะ (Timing) และความดัง (vel) แบบไม่ทับซ้อนโน้ตข้างเคียง
    /// </summary>
    public class HumanizeNotesBatchEdit : BatchEdit {
        private readonly int maxTimingJitterTicks;
        private readonly int maxVelJitter;
        private readonly int? seed;

        public string Name => "pianoroll.menu.notes.humanize";

        public HumanizeNotesBatchEdit() : this(12, 8, null) { }

        public HumanizeNotesBatchEdit(int maxTimingJitterTicks, int maxVelJitter, int? seed = null) {
            this.maxTimingJitterTicks = Math.Clamp(maxTimingJitterTicks, 0, 60);
            this.maxVelJitter = Math.Clamp(maxVelJitter, 0, 40);
            this.seed = seed;
        }

        public void Run(UProject project, UVoicePart part, List<UNote> selectedNotes, DocManager docManager) {
            if (project == null || part == null || docManager == null) return;
            if (part.trackNo < 0 || part.trackNo >= project.tracks.Count) return;

            var notes = (selectedNotes != null && selectedNotes.Count > 0 ? selectedNotes : part.notes.ToList())
                .Where(n => n != null)
                .OrderBy(n => n.position)
                .ToList();
            if (notes.Count == 0) return;

            var random = seed.HasValue ? new Random(seed.Value) : new Random();
            var track = project.tracks[part.trackNo];
            int minVel = 20, maxVel = 200, defaultVel = 100;
            if (project.expressions.TryGetValue("vel", out var desc)) {
                minVel = Math.Max(20, (int)desc.min);
                maxVel = (int)desc.max;
                defaultVel = (int)desc.defaultValue;
            }

            docManager.StartUndoGroup("command.batch.note", true);
            try {
                for (int i = 0; i < notes.Count; i++) {
                    var note = notes[i];

                    if (maxTimingJitterTicks > 0) {
                        int deltaTick = random.Next(-maxTimingJitterTicks, maxTimingJitterTicks + 1);
                        int prevEnd = note.Prev != null ? note.Prev.End : 0;
                        int nextStart = note.Next != null ? note.Next.position : int.MaxValue;
                        int targetPos = Math.Max(prevEnd, note.position + deltaTick);
                        if (targetPos + note.duration <= nextStart && targetPos != note.position) {
                            docManager.ExecuteCmd(new MoveNoteCommand(part, note, targetPos - note.position, 0));
                        }
                    }

                    if (maxVelJitter > 0) {
                        int currentVel = defaultVel;
                        var vals = note.GetExpressionNoteHas(project, track, "vel");
                        if (vals != null && vals.Length > 0 && vals[0] is float v) {
                            currentVel = (int)Math.Round(v);
                        }
                        int newVel = Math.Clamp(currentVel + random.Next(-maxVelJitter, maxVelJitter + 1), minVel, maxVel);
                        if (newVel != currentVel) {
                            docManager.ExecuteCmd(new SetNoteExpressionCommand(project, track, part, note, "vel", new float?[] { newVel }));
                        }
                    }
                }
            } finally {
                docManager.EndUndoGroup();
            }
        }
    }

    /// <summary>
    /// 2. ScaleSnapNotesBatchEdit — ดึงโน้ตที่เพี้ยนนอกคีย์ให้เข้าสเกลที่เลือกอัตโนมัติ (Major, Minor, Pentatonic, Thai)
    /// </summary>
    public class ScaleSnapNotesBatchEdit : BatchEdit {
        private readonly int rootPitchClass; // 0=C .. 11=B
        private readonly MusicalScaleType scaleType;

        public string Name => "pianoroll.menu.notes.scalesnap";

        public ScaleSnapNotesBatchEdit() : this(0, MusicalScaleType.Major) { }

        public ScaleSnapNotesBatchEdit(int rootPitchClass, MusicalScaleType scaleType) {
            this.rootPitchClass = ((rootPitchClass % 12) + 12) % 12;
            this.scaleType = scaleType;
        }

        public void Run(UProject project, UVoicePart part, List<UNote> selectedNotes, DocManager docManager) {
            if (project == null || part == null || docManager == null) return;
            var notes = (selectedNotes != null && selectedNotes.Count > 0 ? selectedNotes : part.notes.ToList())
                .Where(n => n != null)
                .ToList();
            if (notes.Count == 0) return;

            int[] intervals = GetScaleIntervals(scaleType);
            docManager.StartUndoGroup("command.batch.note", true);
            try {
                foreach (var note in notes) {
                    int rel = ((note.tone - rootPitchClass) % 12 + 12) % 12;
                    if (intervals.Contains(rel)) continue;

                    int bestDelta = 0;
                    int bestDist = 99;
                    foreach (int iv in intervals) {
                        int dUp = (iv - rel + 12) % 12;
                        int dDown = -((rel - iv + 12) % 12);
                        int candidate = Math.Abs(dUp) <= Math.Abs(dDown) ? dUp : dDown;
                        if (Math.Abs(candidate) < bestDist) {
                            bestDist = Math.Abs(candidate);
                            bestDelta = candidate;
                        }
                    }

                    int newTone = Math.Clamp(note.tone + bestDelta, 1, 12 * 11 - 1);
                    if (newTone != note.tone) {
                        docManager.ExecuteCmd(new MoveNoteCommand(part, note, 0, newTone - note.tone));
                    }
                }
            } finally {
                docManager.EndUndoGroup();
            }
        }

        private static int[] GetScaleIntervals(MusicalScaleType scale) => scale switch {
            MusicalScaleType.NaturalMinor => new[] { 0, 2, 3, 5, 7, 8, 10 },
            MusicalScaleType.PentatonicMajor => new[] { 0, 2, 4, 7, 9 },
            MusicalScaleType.PentatonicMinor => new[] { 0, 3, 5, 7, 10 },
            MusicalScaleType.ThaiPentatonic => new[] { 0, 2, 4, 7, 9 },
            _ => new[] { 0, 2, 4, 5, 7, 9, 11 },
        };
    }

    /// <summary>
    /// 3. SmartSplitLongNotesBatchEdit — แบ่งโน้ตยาวเกินเกณฑ์เป็นโน้ตย่อยหรือโน้ตลากเสียง ("-") อัตโนมัติ
    /// </summary>
    public class SmartSplitLongNotesBatchEdit : BatchEdit {
        private readonly int maxNoteTicks;
        private readonly string continuationLyric;

        public string Name => "pianoroll.menu.notes.smartsplit";

        public SmartSplitLongNotesBatchEdit() : this(960, "-") { }

        public SmartSplitLongNotesBatchEdit(int maxNoteTicks, string continuationLyric = "-") {
            this.maxNoteTicks = Math.Clamp(maxNoteTicks, 120, 3840);
            this.continuationLyric = string.IsNullOrEmpty(continuationLyric) ? "-" : continuationLyric;
        }

        public void Run(UProject project, UVoicePart part, List<UNote> selectedNotes, DocManager docManager) {
            if (project == null || part == null || docManager == null) return;
            var targets = (selectedNotes != null && selectedNotes.Count > 0 ? selectedNotes : part.notes.ToList())
                .Where(n => n != null && n.duration > maxNoteTicks)
                .OrderByDescending(n => n.position)
                .ToList();
            if (targets.Count == 0) return;

            docManager.StartUndoGroup("command.batch.note", true);
            try {
                foreach (var note in targets) {
                    int remaining = note.duration - maxNoteTicks;
                    int nextPos = note.position + maxNoteTicks;
                    docManager.ExecuteCmd(new ResizeNoteCommand(part, note, -remaining));

                    while (remaining > 0) {
                        int segDur = Math.Min(maxNoteTicks, remaining);
                        var seg = project.CreateNote(note.tone, nextPos, segDur);
                        seg.lyric = continuationLyric;
                        docManager.ExecuteCmd(new AddNoteCommand(part, seg));
                        nextPos += segDur;
                        remaining -= segDur;
                    }
                }
            } finally {
                docManager.EndUndoGroup();
            }
        }
    }

    /// <summary>
    /// 4. MergeSamePitchNotesBatchEdit — รวมโน้ตติดกันที่ระดับเสียงเดียวกันและเป็นตัวลากเสียง ("-" / "+") ให้เป็นโน้ตเดียว
    /// </summary>
    public class MergeSamePitchNotesBatchEdit : BatchEdit {
        public string Name => "pianoroll.menu.notes.mergesamepitch";

        public void Run(UProject project, UVoicePart part, List<UNote> selectedNotes, DocManager docManager) {
            if (project == null || part == null || docManager == null) return;
            var notes = (selectedNotes != null && selectedNotes.Count > 0 ? selectedNotes : part.notes.ToList())
                .Where(n => n != null)
                .OrderBy(n => n.position)
                .ToList();
            if (notes.Count < 2) return;

            docManager.StartUndoGroup("command.batch.note", true);
            try {
                UNote anchor = notes[0];
                for (int i = 1; i < notes.Count; i++) {
                    var curr = notes[i];
                    bool isAdjacent = curr.position == anchor.End;
                    bool isContinuation = curr.lyric == "-" || curr.lyric == "+" || curr.lyric == "+~";
                    if (isAdjacent && curr.tone == anchor.tone && isContinuation) {
                        int addDur = curr.duration;
                        docManager.ExecuteCmd(new RemoveNoteCommand(part, curr));
                        docManager.ExecuteCmd(new ResizeNoteCommand(part, anchor, addDur));
                    } else {
                        anchor = curr;
                    }
                }
            } finally {
                docManager.EndUndoGroup();
            }
        }
    }

    /// <summary>
    /// 5. NormalizeDynamicsBatchEdit — ปรับสมดุลระดับความดัง (vel) ของโน้ตให้สม่ำเสมอด้วยอัตราการบีบอัด (Compression Ratio)
    /// </summary>
    public class NormalizeDynamicsBatchEdit : BatchEdit {
        private readonly int targetVel;
        private readonly float compressionStrength;

        public string Name => "pianoroll.menu.notes.normalizedynamics";

        public NormalizeDynamicsBatchEdit() : this(100, 0.65f) { }

        public NormalizeDynamicsBatchEdit(int targetVel, float compressionStrength = 0.65f) {
            this.targetVel = Math.Clamp(targetVel, 20, 200);
            this.compressionStrength = Math.Clamp(compressionStrength, 0.1f, 1.0f);
        }

        public void Run(UProject project, UVoicePart part, List<UNote> selectedNotes, DocManager docManager) {
            if (project == null || part == null || docManager == null) return;
            if (part.trackNo < 0 || part.trackNo >= project.tracks.Count) return;

            var notes = (selectedNotes != null && selectedNotes.Count > 0 ? selectedNotes : part.notes.ToList())
                .Where(n => n != null)
                .ToList();
            if (notes.Count == 0) return;

            var track = project.tracks[part.trackNo];
            int minVel = 20, maxVel = 200, defaultVel = 100;
            if (project.expressions.TryGetValue("vel", out var desc)) {
                minVel = Math.Max(20, (int)desc.min);
                maxVel = (int)desc.max;
                defaultVel = (int)desc.defaultValue;
            }

            docManager.StartUndoGroup("command.batch.note", true);
            try {
                foreach (var note in notes) {
                    int currentVel = defaultVel;
                    var vals = note.GetExpressionNoteHas(project, track, "vel");
                    if (vals != null && vals.Length > 0 && vals[0] is float v) {
                        currentVel = (int)Math.Round(v);
                    }
                    int newVel = Math.Clamp(
                        (int)Math.Round(currentVel + (targetVel - currentVel) * compressionStrength),
                        minVel, maxVel);
                    if (newVel != currentVel) {
                        docManager.ExecuteCmd(new SetNoteExpressionCommand(project, track, part, note, "vel", new float?[] { newVel }));
                    }
                }
            } finally {
                docManager.EndUndoGroup();
            }
        }
    }
}
