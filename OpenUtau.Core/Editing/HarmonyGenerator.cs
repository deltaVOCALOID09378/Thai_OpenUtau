// ============================================================================
// 1. วัน/เดือน/ปี พ.ศ. กับ ปี ค.ศ.: 20 ธันวาคม 2569 / 20 December 2026
// 2. ชื่อไฟล์: HarmonyGenerator.cs
// 3. ลำดับเวอร์ชัน: 1.1
// 4. รายชื่อเครดิต: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau ]
// 5. ตำแหน่งที่จัดวาง: OpenUtau.Core/Editing/HarmonyGenerator.cs
// 6. รายละเอียดการแก้ไขงาน: เพิ่มการตรวจ null และขอบเขต trackNo พร้อม Overload รองรับปรับระดับเสียง (volumeOffsetDb) และกระจายสเตอริโอซ้าย-ขวา (autoPanSpread) สำหรับแทร็กเสียงประสานอัตโนมัติ
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using OpenUtau.Core.Ustx;

namespace OpenUtau.Core.Editing {
    public static class HarmonyGenerator {
        public static IReadOnlyList<int> CreateHarmonyTracks(
            UProject project,
            UVoicePart sourcePart,
            MusicalKey key,
            IReadOnlyList<HarmonyInterval> intervals) {
            return CreateHarmonyTracks(project, sourcePart, key, intervals, volumeOffsetDb: 0.0, autoPanSpread: false);
        }

        public static IReadOnlyList<int> CreateHarmonyTracks(
            UProject project,
            UVoicePart sourcePart,
            MusicalKey key,
            IReadOnlyList<HarmonyInterval> intervals,
            double volumeOffsetDb,
            bool autoPanSpread) {
            if (project == null || sourcePart == null || intervals == null || intervals.Count == 0) {
                return Array.Empty<int>();
            }
            if (sourcePart.trackNo < 0 || sourcePart.trackNo >= project.tracks.Count) {
                return Array.Empty<int>();
            }

            var sourceTrack = project.tracks[sourcePart.trackNo];
            var createdTrackNos = new List<int>(intervals.Count);
            int insertAt = sourcePart.trackNo + 1;

            for (int idx = 0; idx < intervals.Count; idx++) {
                var interval = intervals[idx];
                double pan = sourceTrack.Pan;
                if (autoPanSpread && intervals.Count >= 2) {
                    double step = 30.0;
                    pan = Math.Clamp((idx % 2 == 0 ? -step : step), -100.0, 100.0);
                }

                var track = new UTrack($"{sourceTrack.TrackName} ({IntervalSuffix(interval)})") {
                    TrackNo = insertAt,
                    Singer = sourceTrack.Singer,
                    Phonemizer = sourceTrack.Phonemizer,
                    RendererSettings = sourceTrack.RendererSettings.Clone(),
                    Mute = sourceTrack.Mute,
                    Muted = sourceTrack.Muted,
                    Solo = false,
                    Volume = Math.Clamp(sourceTrack.Volume + volumeOffsetDb, -24.0, 6.0),
                    Pan = pan,
                    TrackColor = sourceTrack.TrackColor,
                    TrackExpressions = sourceTrack.TrackExpressions.Select(exp => exp.Clone()).ToList(),
                };
                DocManager.Inst.ExecuteCmd(new AddTrackCommand(project, track));
                var part = (UVoicePart)sourcePart.Clone();
                part.name = sourcePart.name;
                part.trackNo = track.TrackNo;
                foreach (var note in part.notes) {
                    note.tone = ClampTone(KeySignatureHelper.TransposeHarmony(note.tone, key, interval));
                }
                DocManager.Inst.ExecuteCmd(new AddPartCommand(project, part));
                createdTrackNos.Add(track.TrackNo);
                insertAt++;
            }
            return createdTrackNos;
        }

        static int ClampTone(int tone) {
            const int minTone = 1;
            const int maxTone = 12 * 11 - 1;
            return Math.Clamp(tone, minTone, maxTone);
        }

        static string IntervalSuffix(HarmonyInterval interval) => interval switch {
            HarmonyInterval.ThirdAbove => "3+",
            HarmonyInterval.ThirdBelow => "3-",
            HarmonyInterval.FifthAbove => "5+",
            HarmonyInterval.FifthBelow => "5-",
            _ => "Harmony",
        };
    }
}
