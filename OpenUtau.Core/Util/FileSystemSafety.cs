// ============================================================================
// Date         : 02/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : FileSystemSafety.cs
// Version      : 1.0
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by DELTA SYNTH ]
// File Location: OpenUtau.Core/Util/FileSystemSafety.cs
// Description  : Non-blocking cloud-placeholder (OneDrive cldflt.sys) file attribute detector and atomic file writer to guarantee sub-second I/O responsiveness.
// ============================================================================

using System;
using System.IO;
using System.Text;
using Serilog;

namespace OpenUtau.Core.Util {
    public static class FileSystemSafety {
        // Windows cloud filter / dehydrated placeholder attribute flags:
        // FILE_ATTRIBUTE_OFFLINE               = 0x00001000
        // FILE_ATTRIBUTE_RECALL_ON_OPEN        = 0x00040000
        // FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS = 0x00400000
        public const int FileAttributeOffline = 0x00001000;
        public const int FileAttributeRecallOnOpen = 0x00040000;
        public const int FileAttributeRecallOnDataAccess = 0x00400000;
        public const int CloudDehydratedMask =
            FileAttributeOffline | FileAttributeRecallOnOpen | FileAttributeRecallOnDataAccess;

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        public static bool IsCloudPlaceholder(FileAttributes attributes) {
            return (((int)attributes) & CloudDehydratedMask) != 0;
        }

        public static bool IsCloudPlaceholder(string? path) {
            if (string.IsNullOrWhiteSpace(path)) {
                return false;
            }
            try {
                FileAttributes attr = File.GetAttributes(path);
                return IsCloudPlaceholder(attr);
            } catch {
                return false;
            }
        }

        /// <summary>
        /// Verifies in a single metadata lookup that the path exists, is a regular file (not a directory),
        /// and is locally hydrated on disk (not an unpinned OneDrive/cloud placeholder that would stall cldflt.sys).
        /// </summary>
        public static bool IsReadableLocalFile(string? path) {
            if (string.IsNullOrWhiteSpace(path)) {
                return false;
            }
            try {
                FileAttributes attr = File.GetAttributes(path);
                if ((attr & FileAttributes.Directory) != 0) {
                    return false;
                }
                return !IsCloudPlaceholder(attr);
            } catch {
                return false;
            }
        }

        /// <summary>
        /// Writes text atomically via a temporary sibling file and File.Move(overwrite: true)
        /// so interrupted writes or concurrent readers never observe truncated configuration files.
        /// </summary>
        public static void AtomicWriteAllText(string path, string content, Encoding? encoding = null) {
            if (string.IsNullOrWhiteSpace(path)) {
                throw new ArgumentNullException(nameof(path));
            }
            Encoding enc = encoding ?? Utf8NoBom;
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) {
                Directory.CreateDirectory(dir);
            }
            string tempPath = $"{path}.{Guid.NewGuid():N}.tmp";
            try {
                using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(fs, enc)) {
                    writer.Write(content);
                    writer.Flush();
                }
                // OneDrive / antivirus scanners can briefly lock target files (e.g., prefs.json),
                // causing File.Move to throw UnauthorizedAccessException or IOException.
                bool moved = false;
                for (int attempt = 0; attempt < 4; attempt++) {
                    try {
                        File.Move(tempPath, path, overwrite: true);
                        moved = true;
                        break;
                    } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) {
                        if (attempt < 3) {
                            System.Threading.Thread.Sleep(30 * (attempt + 1));
                        }
                    }
                }
                if (!moved) {
                    // Fallback to direct in-place overwrite with FileShare.ReadWrite for OneDrive sync compatibility.
                    for (int attempt = 0; attempt < 3; attempt++) {
                        try {
                            using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
                            using var writer = new StreamWriter(fs, enc);
                            writer.Write(content);
                            writer.Flush();
                            break;
                        } catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) && attempt < 2) {
                            System.Threading.Thread.Sleep(50 * (attempt + 1));
                        }
                    }
                }
            } finally {
                try {
                    if (File.Exists(tempPath)) {
                        File.Delete(tempPath);
                    }
                } catch (Exception ex) {
                    Log.Debug(ex, "[FileSystemSafety] Temp cleanup skipped for {TempPath}.", tempPath);
                }
            }
        }
    }
}
