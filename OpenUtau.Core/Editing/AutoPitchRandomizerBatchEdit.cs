// ==========================================
// วัน/เดือน/ปี: 20/12/2026 (2569)
// ชื่อไฟล์: AutoPitchRandomizerBatchEdit.cs
// ลำดับเวอร์ชัน: 1.5
// เครดิตผู้สร้าง: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine
// [ Original by DELTA ]
// ตำแหน่งที่จัดวางไฟล์: OpenUtau.Core/Editing/AutoPitchRandomizerBatchEdit.cs
// รายละเอียดการแก้ไข: ปรับปรุงประสิทธิภาพการรีเซ็ต Pitch ด้วยคำสั่งที่ปลอดภัยขึ้น (ResetPitchPointsCommand) และเพิ่มความรัดกุมในการตรวจสอบข้อมูล
// ==========================================

using System;
using System.Collections.Generic;
using System.Linq;
using OpenUtau.Core.Ustx;

namespace OpenUtau.Core.Editing {
    public class AutoPitchRandomizerBatchEdit : BatchEdit {
        public const int RandomPattern = -1;
        public const int PatternCount = 10;

        private const double PointSpacingMs = 125.0;
        private const int MaximumSegments = 20;

        private readonly int pattern;
        private readonly double intensity;

        public AutoPitchRandomizerBatchEdit() : this(RandomPattern, 15.0) { }

        public AutoPitchRandomizerBatchEdit(int pattern, double intensity) {
            if (pattern < RandomPattern || pattern >= PatternCount) {
                throw new ArgumentOutOfRangeException(nameof(pattern));
            }
            if (!double.IsFinite(intensity)) {
                throw new ArgumentOutOfRangeException(nameof(intensity));
            }
            this.pattern = pattern;
            this.intensity = Math.Clamp(intensity, 0, 100);
        }

        public string Name => pattern == RandomPattern
            ? "pianoroll.menu.notes.autopitchallin1"
            : "pianoroll.menu.notes.autopitchrandomizer";

        public void Run(UProject project, UVoicePart part, List<UNote> selectedNotes, DocManager docManager) {
            if (project == null || part == null || docManager == null) return;
            var notes = (selectedNotes != null && selectedNotes.Count > 0) ? selectedNotes : part.notes.ToList();
            if (notes.Count == 0) {
                return;
            }

            var random = new Random();
            docManager.StartUndoGroup("command.batch.note", true);
            try {
                foreach (var note in notes) {
                    // Guard validation เพื่อความปลอดภัยขั้นสูงสุด
                    if (note == null || note.pitch == null) continue;

                    // ใช้คำสั่งรีเซ็ตที่เสถียรที่สุดใน OpenUtau
                    docManager.ExecuteCmd(new ResetPitchPointsCommand(part, note));

                    double durationMs = project.timeAxis.MsBetweenTickPos(
                        part.position + note.position,
                        part.position + note.End);
                    int currentPattern = ResolvePattern(pattern, random);
                    var points = GeneratePatternPoints(currentPattern, durationMs, intensity, random);
                    
                    int index = 0;
                    for (int i = 0; i < points.Count; i++) {
                        docManager.ExecuteCmd(new AddPitchPointCommand(part, note, points[i], index));
                        index++;
                    }

                    // ลบจุดพิตช์ดั้งเดิมที่มาพร้อมกับการ Reset อย่างปลอดภัยโดยไม่เสี่ยง index เกินขอบเขต
                    while (note.pitch.data.Count > index) {
                        docManager.ExecuteCmd(new DeletePitchPointCommand(part, note, index));
                    }
                }
                docManager.ExecuteCmd(new ShowPitchNotification());
            } finally {
                docManager.EndUndoGroup();
            }
        }

        internal static int ResolvePattern(int requestedPattern, Random random) {
            if (requestedPattern < RandomPattern || requestedPattern >= PatternCount) {
                throw new ArgumentOutOfRangeException(nameof(requestedPattern));
            }
            ArgumentNullException.ThrowIfNull(random);
            return requestedPattern == RandomPattern
                ? random.Next(PatternCount)
                : requestedPattern;
        }

        internal static List<PitchPoint> GeneratePatternPoints(
            int pattern,
            double durationMs,
            double intensity,
            Random random) {
            if (pattern < 0 || pattern >= PatternCount) {
                throw new ArgumentOutOfRangeException(nameof(pattern));
            }
            if (!double.IsFinite(durationMs) || durationMs < 0) {
                throw new ArgumentOutOfRangeException(nameof(durationMs));
            }
            if (!double.IsFinite(intensity)) {
                throw new ArgumentOutOfRangeException(nameof(intensity));
            }
            ArgumentNullException.ThrowIfNull(random);

            // สเกล OpenUtau: 1.0 = 10 cents, แปลงค่า intensity (0-100 cents) ให้เป็นหน่วย PitchPoint.Y ที่ถูกต้องและไม่เพี้ยน
            float maxDeviation = (float)Math.Clamp(intensity, 0, 100) / 10.0f;
            if (durationMs == 0) {
                return new List<PitchPoint> {
                    new PitchPoint(0, 0, PitchPointShape.io),
                };
            }
            int segments = Math.Clamp(
                (int)Math.Round(durationMs / PointSpacingMs),
                2,
                MaximumSegments);
            var points = new List<PitchPoint>(segments + 1);

            float currentY = 0;
            for (int i = 0; i <= segments; i++) {
                float progress = (float)i / segments;
                float x = (float)(durationMs * progress);
                float y;
                PitchPointShape shape;

                switch (pattern) {
                    case 0: // Wave
                        y = i == 0 || i == segments
                            ? 0
                            : (i % 2 == 0 ? maxDeviation : -maxDeviation);
                        shape = PitchPointShape.io;
                        break;
                    case 1: // Drunk walk
                        if (i == 0 || i == segments) {
                            currentY = 0;
                        } else {
                            float change = (float)(random.NextDouble() * 2 - 1) * (maxDeviation / 1.5f);
                            currentY = Math.Clamp(currentY + change, -maxDeviation, maxDeviation);
                        }
                        y = currentY;
                        shape = PitchPointShape.io;
                        break;
                    case 2: // Drop
                        y = -maxDeviation * progress;
                        shape = PitchPointShape.o;
                        break;
                    case 3: // Rise
                        y = maxDeviation * progress;
                        shape = PitchPointShape.o;
                        break;
                    case 4: // Triangle
                        y = progress <= 0.5f
                            ? maxDeviation * progress * 2
                            : maxDeviation * (1 - progress) * 2;
                        shape = PitchPointShape.l;
                        break;
                    case 5: // Jitter
                        y = i == 0 || i == segments
                            ? 0
                            : (float)(random.NextDouble() * 2 - 1) * maxDeviation;
                        shape = PitchPointShape.l;
                        break;
                    case 6: // Scoop-In (ช้อนเสียงขึ้นต้นโน้ต)
                        y = progress < 0.3f ? -maxDeviation * (1f - progress / 0.3f) : 0f;
                        shape = PitchPointShape.io;
                        break;
                    case 7: // Fall-Off (ทอดเสียงลงท้ายโน้ต)
                        y = progress > 0.65f ? -maxDeviation * ((progress - 0.65f) / 0.35f) : 0f;
                        shape = PitchPointShape.o;
                        break;
                    case 8: // S-Curve Expressive (โค้งตัว S นุ่มนวล)
                        y = (float)Math.Sin(progress * Math.PI * 2.0) * maxDeviation * 0.85f;
                        shape = PitchPointShape.io;
                        break;
                    default: // 9: Thai Melisma Vibrato-Wave (คลื่นเอื้อนธรรมชาติ)
                        y = (i == 0 || i == segments)
                            ? 0f
                            : (float)(Math.Sin(progress * Math.PI * 3.0) * Math.Sin(progress * Math.PI)) * maxDeviation;
                        shape = PitchPointShape.io;
                        break;
                }

                points.Add(new PitchPoint(x, y, shape));
            }
            return points;
        }
    }
}