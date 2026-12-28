// ============================================================================
// 1. วัน/เดือน/ปี พ.ศ. กับ ปี ค.ศ.: 20 ธันวาคม 2569 / 20 December 2026
// 2. ชื่อไฟล์: LyricCleanerUtil.cs
// 3. ลำดับเวอร์ชัน: 1.1
// 4. รายชื่อเครดิต: Made And Checked By DELTA SYNTH & Gemini AI [ Original by Patiphat Wongyai (Delta) ]
// 5. ตำแหน่งที่จัดวาง: OpenUtau.Core/Editing/LyricCleanerUtil.cs
// 6. รายละเอียดการแก้ไขงาน: แก้บั๊ก Replace("r"/"R"/"br") ที่ตัดตัวอักษรในคำอังกฤษ/โรมาจิ, ใช้ Compiled Regex, รองรับภาษาไทย/อังกฤษ/ญี่ปุ่น/เกาหลี/จีน และแก้ catch ใน ProcessTempFile ให้จับ DecoderFallbackException เฉพาะเจาะจง
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenUtau.Core.Util {
    public static class LyricCleanerUtil {
        private static readonly string[] SymbolTokens = { "弱", "囁", "↑", "↓", "←", "→" };
        private static readonly Regex StandaloneMarkerRegex = new(@"(?i)(?:^|\s)(?:br|r)(?=\s|$)", RegexOptions.Compiled);
        private static readonly Regex ValidLyricRegex = new(@"([a-zA-Z0-9฀-๿぀-ヿ一-鿿가-힯\s\-\+]+)", RegexOptions.Compiled);
        private static readonly Regex MultiSpaceRegex = new(@"\s+", RegexOptions.Compiled);

        public static string CleanLyric(string? lyric) {
            if (string.IsNullOrWhiteSpace(lyric)) return string.Empty;

            string cleaned = lyric;
            foreach (var token in SymbolTokens) {
                cleaned = cleaned.Replace(token, string.Empty);
            }

            // ลบเฉพาะคำเดี่ยว R / r / br / BR โดยไม่ทำลายตัว r ในคำจริง เช่น ra, dream, break
            cleaned = StandaloneMarkerRegex.Replace(cleaned, " ");
            cleaned = MultiSpaceRegex.Replace(cleaned, " ").Trim();

            Match match = ValidLyricRegex.Match(cleaned);
            if (match.Success) {
                return match.Groups[1].Value.Trim();
            }
            return cleaned;
        }

        public static List<string> CleanLyricsBatch(IEnumerable<string?> lyrics) {
            if (lyrics == null) return new List<string>();
            return lyrics.Select(CleanLyric).ToList();
        }

        public static void ProcessTempFile(string filepath) {
            if (string.IsNullOrWhiteSpace(filepath) || !File.Exists(filepath)) return;

            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            string[] lines;
            Encoding enc = new UTF8Encoding(false);

            try {
                lines = File.ReadAllLines(filepath, new UTF8Encoding(false, true));
            } catch (DecoderFallbackException) {
                enc = Encoding.GetEncoding("shift_jis");
                lines = File.ReadAllLines(filepath, enc);
            }

            var newContent = new List<string>(lines.Length);
            foreach (string line in lines) {
                if (line.StartsWith("Lyric=", StringComparison.Ordinal)) {
                    string[] parts = line.Split('=', 2);
                    if (parts.Length == 2) {
                        string cleanedVal = CleanLyric(parts[1]);
                        newContent.Add($"Lyric={cleanedVal}");
                    } else {
                        newContent.Add(line);
                    }
                } else {
                    newContent.Add(line);
                }
            }

            File.WriteAllLines(filepath, newContent, enc);
        }
    }
}
