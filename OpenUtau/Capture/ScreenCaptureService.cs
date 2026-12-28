// ========================================================================
// Date: 22/12/2569 (BE) / 22/12/2026 (CE)
// File: ScreenCaptureService.cs
// Version: 3.3.0
// Made And Checked By DELTA SYNTH [Patiphat Wongyai] & All Code Agentic AI Engine
// [ Original by "OpenUtau Authors" ]
// Location: OpenUtau/Capture/ScreenCaptureService.cs
// Description: Zero-lag off-UI-thread screen capture & video recording engine for Thai OpenUtau with resolution-calibrated quality/bitrate profiles (240p-4K), 1:1 BitBlt + Lanczos scaling, manual Pause/Resume/Stop, instant elapsed timer, zero auto-stop, and deadlock-free FFmpeg streaming.
// ========================================================================

using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenUtau.Core;
using OpenUtau.Core.Util;
using Serilog;

namespace OpenUtau.App.Capture {
    /// <summary>
    /// เอนจินบันทึกภาพหน้าจอและถ่ายคลิปวิดีโอความเร็วสูงแบบไม่หน่วง UI Thread
    /// (Zero-Lag Off-UI-Thread Screen Capture &amp; Video Recording Engine)
    /// รองรับการกดพัก (Pause) / อัดต่อ (Resume) / หยุด (Stop) ด้วยตัวเอง 100% ห้ามหยุดอัตโนมัติโดยพลการ
    /// </summary>
    public class ScreenCaptureService {
        private static ScreenCaptureService? instance;
        public static ScreenCaptureService Inst => instance ??= new ScreenCaptureService();

        private readonly object stateLock = new object();
        private readonly object rectLock = new object();

        private Process? ffmpegProcess;
        private Stream? ffmpegStdin;
        private DispatcherTimer? uiSyncTimer;
        private DispatcherTimer? fallbackRenderTimer;
        private RenderTargetBitmap? fallbackRtb;
        private Control? targetControl;
        private string currentOutputFile = string.Empty;

        private volatile bool isRecording;
        private volatile bool isPaused;
        private int isStartingFlag;
        private int isStoppingFlag;

        private BlockingCollection<byte[]>? fallbackFrameQueue;
        private Task? captureWorkerTask;
        private CancellationTokenSource? cts;
        private Stopwatch? recordingStopwatch;

        // Cached screen rectangle of targetControl in physical screen pixels (updated cheaply on UI thread)
        private int captureX;
        private int captureY;
        private int captureWidth;
        private int captureHeight;
        private volatile bool isTargetVisible = true;

        public bool IsRecording => isRecording;
        public bool IsPaused => isPaused;
        public DateTime? RecordingStartedAt { get; private set; }
        public TimeSpan ElapsedTime => recordingStopwatch?.Elapsed ?? TimeSpan.Zero;

        public Action<string>? OnStatusChanged { get; set; }
        public Action<bool>? OnRecordingStateChanged { get; set; }
        public Action<bool>? OnRecordingPausedChanged { get; set; }
        public Action? BeforeRenderFrame { get; set; }
        public Action? AfterRenderFrame { get; set; }
        public Action<TimeSpan>? OnRecordingDurationTick { get; set; }

        #region Win32 GDI Fast Off-UI-Thread Capture Interop
        private const uint SRCCOPY = 0x00CC0020;
        private const int HALFTONE = 4;
        private const uint DIB_RGB_COLORS = 0;
        private const uint BI_RGB = 0;

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO {
            public BITMAPINFOHEADER bmiHeader;
            public uint bmiColors;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(
            IntPtr hdc,
            ref BITMAPINFO pbmi,
            uint iUsage,
            out IntPtr ppvBits,
            IntPtr hSection,
            uint dwOffset);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(
            IntPtr hdcDest,
            int nXDest,
            int nYDest,
            int nWidth,
            int nHeight,
            IntPtr hdcSrc,
            int nXSrc,
            int nYSrc,
            uint dwRop);

        [DllImport("gdi32.dll")]
        private static extern int SetStretchBltMode(IntPtr hdc, int mode);

        [DllImport("gdi32.dll")]
        private static extern bool SetBrushOrgEx(IntPtr hdc, int x, int y, IntPtr lppt);

        [DllImport("gdi32.dll")]
        private static extern bool StretchBlt(
            IntPtr hdcDest,
            int nXOriginDest,
            int nYOriginDest,
            int nWidthDest,
            int nHeightDest,
            IntPtr hdcSrc,
            int nXOriginSrc,
            int nYOriginSrc,
            int nWidthSrc,
            int nHeightSrc,
            uint dwRop);
        #endregion

        public static string FormatElapsed(TimeSpan elapsed) {
            if (elapsed.TotalHours >= 1.0) {
                return $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
            }
            return $"{(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00}";
        }

        /// <summary>
        /// คำนวณและดึงตำแหน่งโฟลเดอร์สำหรับส่งออกไฟล์ที่ปลอดภัย
        /// รองรับทั้ง Custom Path ใน Preferences และ Default Path ในโฟลเดอร์ Videos
        /// </summary>
        public string GetResolvedScreenshotLocation() {
            return Preferences.ResolveDefaultScreenshotLocation();
        }

        public string GetResolvedVideoRenderLocation() {
            return Preferences.ResolveDefaultVideoRenderLocation();
        }

        public string GetResolvedExportLocation() {
            return GetResolvedVideoRenderLocation();
        }

        /// <summary>
        /// สร้างชื่อไฟล์ตามรูปแบบ Timestamp หรือ Custom Format จาก Preferences
        /// </summary>
        public string GenerateFilename(string extension, string? projectName = null) {
            string format = Preferences.Default.CaptureFilenameFormat;
            if (string.IsNullOrWhiteSpace(format)) {
                format = "ThaiOpenUtau-name-dd-MM-yyyy-HH-mm-ss";
            }

            string name = projectName ?? DocManager.Inst.Project?.name ?? "ThaiOpenUtau";
            if (string.IsNullOrWhiteSpace(name)) {
                name = "ThaiOpenUtau";
            }

            foreach (char c in Path.GetInvalidFileNameChars()) {
                name = name.Replace(c, '_');
            }

            DateTime now = DateTime.Now;
            string filename = format;
            filename = Regex.Replace(filename, @"\bname\b", name, RegexOptions.IgnoreCase);
            filename = filename.Replace("dd", now.ToString("dd"));
            filename = filename.Replace("MM", now.ToString("MM"));
            filename = filename.Replace("yyyy", now.ToString("yyyy"));
            filename = filename.Replace("yy", now.ToString("yy"));
            filename = filename.Replace("HH", now.ToString("HH"));
            filename = filename.Replace("hh", now.ToString("HH"));
            filename = filename.Replace("mm", now.ToString("mm"));
            filename = filename.Replace("ss", now.ToString("ss"));

            filename = filename.Replace(":", "-").Replace("/", "-").Replace("\\", "-");
            foreach (char c in Path.GetInvalidFileNameChars()) {
                filename = filename.Replace(c, '-');
            }

            if (!extension.StartsWith(".")) {
                extension = "." + extension;
            }

            return filename + extension;
        }

        /// <summary>
        /// คำนวณมิติความละเอียดตามมาตรฐานที่กำหนด: 240p, 480p, 720p, 1080p, 2K (1440p), 2160p / 4K
        /// </summary>
        public (int width, int height, double scale) CalculateTargetDimensions(Control control) {
            double boundsWidth = control.Bounds.Width;
            double boundsHeight = control.Bounds.Height;
            if (boundsWidth <= 0) boundsWidth = 1920;
            if (boundsHeight <= 0) boundsHeight = 1080;

            int targetHeight = 1080;
            string preset = Preferences.Default.CaptureResolutionPreset?.ToLowerInvariant().Trim() ?? "";
            if (preset == "240") targetHeight = 240;
            else if (preset == "480") targetHeight = 480;
            else if (preset == "720") targetHeight = 720;
            else if (preset == "1080") targetHeight = 1080;
            else if (preset == "2k" || preset == "1440") targetHeight = 1440;
            else if (preset == "2160") targetHeight = 2160;
            else if (preset == "4k") targetHeight = 2160;
            else {
                targetHeight = Preferences.Default.CaptureResolution switch {
                    240 => 240,
                    480 => 480,
                    720 => 720,
                    1080 => 1080,
                    1440 or 2048 => 1440,
                    2160 or 4096 => 2160,
                    _ => 1080
                };
            }

            double scale = (double)targetHeight / boundsHeight;
            int targetWidth = (int)Math.Round(boundsWidth * scale);

            // บังคับให้เป็นเลขคู่เสมอตามข้อกำหนดของ H.264 Video Encoder
            if (targetWidth % 2 != 0) targetWidth++;
            if (targetHeight % 2 != 0) targetHeight++;

            return (targetWidth, targetHeight, scale);
        }

        /// <summary>
        /// ถ่ายภาพหน้าจอ Piano Roll ในทันที (Capture Screenshot Lossless PNG)
        /// ปลอดภัย 100% บน UI Thread พร้อมซ่อนแถบปุ่มแคปชั่วคราวขณะถ่าย
        /// </summary>
        public async Task<string?> CapturePictureAsync(Control control) {
            try {
                string exportDir = GetResolvedScreenshotLocation();
                Directory.CreateDirectory(exportDir);

                string filename = GenerateFilename(".png");
                string fullPath = Path.Combine(exportDir, filename);

                var (width, height, scale) = CalculateTargetDimensions(control);
                var dpi = new Vector(96 * scale, 96 * scale);

                BeforeRenderFrame?.Invoke();
                try {
                    using (var rtb = new RenderTargetBitmap(new PixelSize(width, height), dpi)) {
                        rtb.Render(control);
                        using (var fs = File.Create(fullPath)) {
                            rtb.Save(fs, PngBitmapEncoderOptions.Default);
                        }
                    }
                } finally {
                    AfterRenderFrame?.Invoke();
                }

                await Task.CompletedTask;

                Log.Information("Piano Roll screenshot captured: {FullPath}", fullPath);
                DocManager.Inst.ExecuteCmd(new UserMessageNotification($"📸 แคปภาพสำเร็จ: {filename}"));
                OnStatusChanged?.Invoke($"Saved picture: {filename}");
                return fullPath;
            } catch (Exception ex) {
                Log.Error(ex, "Failed to capture Piano Roll picture");
                DocManager.Inst.ExecuteCmd(new UserMessageNotification("เกิดข้อผิดพลาดในการบันทึกภาพ"));
                OnStatusChanged?.Invoke("Failed to capture picture");
                return null;
            }
        }

        /// <summary>
        /// ตรวจสอบและค้นหา ffmpeg executable ภายในสภาพแวดล้อมระบบ
        /// </summary>
        public string? FindFfmpeg() {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string exe = OS.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
            string p1 = Path.Combine(baseDir, exe);
            if (File.Exists(p1)) return p1;

            if (!string.IsNullOrEmpty(PathManager.Inst.RootPath)) {
                string p2 = Path.Combine(PathManager.Inst.RootPath, exe);
                if (File.Exists(p2)) return p2;

                string p3 = Path.Combine(PathManager.Inst.RootPath, "runtimes", OS.IsWindows() ? "win-x64" : "linux-x64", "native", exe);
                if (File.Exists(p3)) return p3;

                string p4 = Path.Combine(PathManager.Inst.RootPath, "Tools", exe);
                if (File.Exists(p4)) return p4;
            }

            string? envPath = Environment.GetEnvironmentVariable("PATH");
            if (envPath != null) {
                foreach (string dir in envPath.Split(Path.PathSeparator)) {
                    try {
                        string candidate = Path.Combine(dir.Trim(), exe);
                        if (File.Exists(candidate)) return candidate;
                    } catch { }
                }
            }

            return null;
        }

        private void UpdateCaptureRectFromUiThread() {
            var ctrl = targetControl;
            if (ctrl == null) {
                isTargetVisible = false;
                return;
            }

            try {
                var topLevel = TopLevel.GetTopLevel(ctrl);
                if (topLevel is Window win && win.WindowState == WindowState.Minimized) {
                    isTargetVisible = false;
                    return;
                }

                double w = ctrl.Bounds.Width;
                double h = ctrl.Bounds.Height;
                if (w <= 1 || h <= 1 || !ctrl.IsVisible) {
                    isTargetVisible = false;
                    return;
                }

                PixelPoint topLeft = ctrl.PointToScreen(new Point(0, 0));
                PixelPoint bottomRight = ctrl.PointToScreen(new Point(w, h));
                int pw = bottomRight.X - topLeft.X;
                int ph = bottomRight.Y - topLeft.Y;

                if (pw <= 1 || ph <= 1) {
                    isTargetVisible = false;
                    return;
                }

                lock (rectLock) {
                    captureX = topLeft.X;
                    captureY = topLeft.Y;
                    captureWidth = pw;
                    captureHeight = ph;
                }
                isTargetVisible = true;
            } catch {
                isTargetVisible = false;
            }
        }

        private enum VideoEncoderProfile {
            HardwareMfQuality,
            HardwareMfBitrate,
            SoftwareLibx264
        }

        internal readonly record struct CaptureQualityProfile(
            int BitrateKbps,
            int MaxrateKbps,
            int MfQuality,
            int X264Crf,
            string X264Preset);

        /// <summary>
        /// จัดชุดบิตเรตและเรทคุณภาพ (Quality / CRF / Preset) ให้สัมพันธ์กับความละเอียดและเฟรมเรตที่ผู้ใช้เลือก
        /// </summary>
        internal static CaptureQualityProfile GetCaptureQualityProfile(int width, int height, int fps) {
            int refHeight = Math.Max(1, height);
            (int baseBitrate, int baseMaxrate, int mfQuality, int x264Crf, string x264Preset) = refHeight switch {
                <= 240 => (1500, 2200, 76, 22, "veryfast"),
                <= 480 => (3500, 5000, 82, 20, "veryfast"),
                <= 720 => (8000, 12000, 86, 18, "veryfast"),
                <= 1080 => (14000, 20000, 90, 17, "veryfast"),
                <= 1440 => (24000, 34000, 93, 16, "veryfast"),
                _ => (42000, 58000, 95, 15, "superfast")
            };

            // ปรับชดเชยหากหน้าจอกว้างกว่า 16:9 (Ultrawide) หรือเฟรมเรตสูงกว่า 30fps
            double aspectScale = Math.Clamp((double)Math.Max(1, width) / (refHeight * 16.0 / 9.0), 0.85, 1.40);
            double fpsScale = fps > 30 ? Math.Min(1.50, 1.0 + (fps - 30) / 60.0) : 1.0;
            double totalScale = aspectScale * fpsScale;

            int bitrateKbps = (int)Math.Round(baseBitrate * totalScale);
            int maxrateKbps = (int)Math.Round(baseMaxrate * totalScale);
            return new CaptureQualityProfile(bitrateKbps, maxrateKbps, mfQuality, x264Crf, x264Preset);
        }

        private static string BuildFfmpegArguments(
            string outputFile,
            string ext,
            int inputWidth,
            int inputHeight,
            int outWidth,
            int outHeight,
            int fps,
            bool rawVideoInput,
            VideoEncoderProfile encoderProfile) {

            string inputArgs = rawVideoInput
                ? $"-y -f rawvideo -pix_fmt bgra -s {inputWidth}x{inputHeight} -r {fps} -i -"
                : $"-y -f image2pipe -vcodec png -r {fps} -i -";

            bool needsScale = rawVideoInput && (inputWidth != outWidth || inputHeight != outHeight);
            string scaleFilter = needsScale ? $"scale={outWidth}:{outHeight}:flags=lanczos" : string.Empty;

            if (ext.Equals("gif", StringComparison.OrdinalIgnoreCase)) {
                int gifFps = Math.Min(fps, 20);
                string gifPrefix = needsScale ? $"{scaleFilter},fps={gifFps}" : $"fps={gifFps}";
                return $"{inputArgs} -vf \"{gifPrefix},split[s0][s1];[s0]palettegen[p];[s1][p]paletteuse\" \"{outputFile}\"";
            }

            string vfArg = needsScale ? $"-vf \"{scaleFilter}\" " : string.Empty;
            string faststart = ext.Equals("mp4", StringComparison.OrdinalIgnoreCase) ? "-movflags +faststart " : string.Empty;
            CaptureQualityProfile quality = GetCaptureQualityProfile(outWidth, outHeight, fps);

            return encoderProfile switch {
                VideoEncoderProfile.HardwareMfQuality =>
                    $"{inputArgs} {vfArg}-c:v h264_mf -rate_control quality -quality {quality.MfQuality} -scenario archive -b:v {quality.BitrateKbps}k -maxrate {quality.MaxrateKbps}k -pix_fmt yuv420p {faststart}\"{outputFile}\"",
                VideoEncoderProfile.HardwareMfBitrate =>
                    $"{inputArgs} {vfArg}-c:v h264_mf -b:v {quality.BitrateKbps}k -maxrate {quality.MaxrateKbps}k -pix_fmt yuv420p {faststart}\"{outputFile}\"",
                _ =>
                    $"{inputArgs} {vfArg}-c:v libx264 -preset {quality.X264Preset} -crf {quality.X264Crf} -maxrate {quality.MaxrateKbps}k -bufsize {quality.MaxrateKbps * 2}k -pix_fmt yuv420p {faststart}\"{outputFile}\""
            };
        }

        private Process? LaunchFfmpegProcess(string ffmpegPath, string args, out string lastErrorLine) {
            string capturedError = string.Empty;
            var psi = new ProcessStartInfo {
                FileName = ffmpegPath,
                Arguments = args,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };

            var proc = new Process { StartInfo = psi };
            proc.ErrorDataReceived += (_, e) => {
                if (!string.IsNullOrEmpty(e.Data)) {
                    capturedError = e.Data;
                    Log.Debug("[FFmpeg] {Line}", e.Data);
                }
            };
            proc.OutputDataReceived += (_, e) => {
                if (!string.IsNullOrEmpty(e.Data)) {
                    Log.Debug("[FFmpeg-Out] {Line}", e.Data);
                }
            };

            proc.Start();
            // ระบาย Stderr และ Stdout ตลอดเวลาเพื่อป้องกัน OS Pipe Buffer เต็มจน FFmpeg ค้างหรือหยุดเอง
            proc.BeginErrorReadLine();
            proc.BeginOutputReadLine();

            // ตรวจสอบอย่างรวดเร็วว่าเอนโค้ดเดอร์เริ่มต้นได้จริงไม่เด้งออกทันที
            Thread.Sleep(120);
            lastErrorLine = capturedError;
            if (proc.HasExited) {
                Log.Warning("FFmpeg exited immediately (ExitCode={Code}): {Error}", proc.ExitCode, capturedError);
                try { proc.Dispose(); } catch { }
                return null;
            }

            return proc;
        }

        /// <summary>
        /// เริ่มต้นการบันทึกวิดีโอแบบ Zero-Lag Off-UI-Thread
        /// แสดงเวลาทันทีที่เริ่มอัด และห้ามหยุดการอัดเองโดยพลการเด็ดขาด (ผู้ใช้ควบคุม Pause/Resume/Stop เอง)
        /// </summary>
        public bool StartRecording(Control? control, int fps = 30) {
            if (control == null) return false;
            if (Interlocked.Exchange(ref isStartingFlag, 1) != 0) return false;
            try {
                lock (stateLock) {
                    if (isRecording || Volatile.Read(ref isStoppingFlag) != 0) return false;
                }

                fps = Math.Clamp(fps, 15, 60);
                targetControl = control;

                string? ffmpegPath = FindFfmpeg();
                if (string.IsNullOrEmpty(ffmpegPath)) {
                    Log.Warning("FFmpeg executable not found. Video recording requires ffmpeg.exe.");
                    DocManager.Inst.ExecuteCmd(new UserMessageNotification("⚠️ ไม่พบ FFmpeg ในระบบ กรุณาวาง ffmpeg.exe ในโฟลเดอร์โปรแกรม"));
                    OnStatusChanged?.Invoke("FFmpeg not found! Place ffmpeg.exe next to OpenUtau.dll");
                    return false;
                }

                try {
                string exportDir = GetResolvedVideoRenderLocation();
                Directory.CreateDirectory(exportDir);

                string ext = Preferences.Default.CaptureVideoFormat?.TrimStart('.') ?? "mp4";
                if (string.IsNullOrWhiteSpace(ext)) ext = "mp4";
                string filename = GenerateFilename("." + ext);
                currentOutputFile = Path.Combine(exportDir, filename);

                var (width, height, scale) = CalculateTargetDimensions(control);
                bool useWindowsGdiCapture = OS.IsWindows();
                bool preferHardwareMf = OS.IsWindows() && !ext.Equals("gif", StringComparison.OrdinalIgnoreCase);

                int gdiInputWidth = width;
                int gdiInputHeight = height;
                if (useWindowsGdiCapture) {
                    UpdateCaptureRectFromUiThread();
                    lock (rectLock) {
                        if (captureWidth > 1 && captureHeight > 1) {
                            // จับภาพที่ความละเอียดจริงบนหน้าจอแบบ 1:1 (ปัดเป็นเลขคู่) แล้วให้ FFmpeg ทำ Lanczos Scaling แทน GDI StretchBlt
                            gdiInputWidth = (captureWidth % 2 == 0) ? captureWidth : captureWidth - 1;
                            gdiInputHeight = (captureHeight % 2 == 0) ? captureHeight : captureHeight - 1;
                            if (gdiInputWidth < 2) gdiInputWidth = width;
                            if (gdiInputHeight < 2) gdiInputHeight = height;
                        }
                    }
                }

                Process? proc = null;
                string lastErr = string.Empty;
                if (preferHardwareMf) {
                    string mfQualityArgs = BuildFfmpegArguments(
                        currentOutputFile, ext, gdiInputWidth, gdiInputHeight, width, height, fps, useWindowsGdiCapture, VideoEncoderProfile.HardwareMfQuality);
                    proc = LaunchFfmpegProcess(ffmpegPath, mfQualityArgs, out lastErr);

                    if (proc == null) {
                        Log.Information("Falling back from h264_mf quality mode to h264_mf high-bitrate mode.");
                        string mfBitrateArgs = BuildFfmpegArguments(
                            currentOutputFile, ext, gdiInputWidth, gdiInputHeight, width, height, fps, useWindowsGdiCapture, VideoEncoderProfile.HardwareMfBitrate);
                        proc = LaunchFfmpegProcess(ffmpegPath, mfBitrateArgs, out lastErr);
                    }
                }

                // หาก h264_mf ไม่รองรับบนการ์ดจอหรือความละเอียดนี้ ให้สลับไปใช้ libx264 คุณภาพสูงอัตโนมัติทันที
                if (proc == null) {
                    if (preferHardwareMf) {
                        Log.Information("Falling back from h264_mf to libx264 encoder.");
                    }
                    string softwareArgs = BuildFfmpegArguments(
                        currentOutputFile, ext, gdiInputWidth, gdiInputHeight, width, height, fps, useWindowsGdiCapture, VideoEncoderProfile.SoftwareLibx264);
                    proc = LaunchFfmpegProcess(ffmpegPath, softwareArgs, out lastErr);
                }

                if (proc == null) {
                    Log.Error("FFmpeg failed to start recording: {Error}", lastErr);
                    DocManager.Inst.ExecuteCmd(new UserMessageNotification("⚠️ ไม่สามารถเริ่มเอนจิน FFmpeg ได้ กรุณาตรวจสอบไฟล์ ffmpeg.exe"));
                    return false;
                }

                ffmpegProcess = proc;
                ffmpegStdin = new BufferedStream(ffmpegProcess.StandardInput.BaseStream, 4 * 1024 * 1024);

                isRecording = true;
                isPaused = false;
                RecordingStartedAt = DateTime.Now;
                recordingStopwatch = Stopwatch.StartNew();
                cts = new CancellationTokenSource();
                var token = cts.Token;

                if (useWindowsGdiCapture) {
                    // โหมด Windows: จับภาพ GDI BitBlt 1:1 บน Background Thread 100% — ภาระบน UI Thread = 0 ms
                    captureWorkerTask = Task.Factory.StartNew(
                        () => RunWindowsGdiCaptureLoop(gdiInputWidth, gdiInputHeight, fps, token),
                        token,
                        TaskCreationOptions.LongRunning,
                        TaskScheduler.Default);
                } else {
                    // โหมด Cross-Platform (macOS/Linux): ใช้คิวแยก Thread และ Render บน Background Priority เพื่อไม่ให้ UI กระตุก
                    fallbackFrameQueue = new BlockingCollection<byte[]>(new ConcurrentQueue<byte[]>(), boundedCapacity: 16);
                    captureWorkerTask = Task.Factory.StartNew(
                        () => RunFallbackEncodeWorker(token),
                        token,
                        TaskCreationOptions.LongRunning,
                        TaskScheduler.Default);

                    var dpi = new Vector(96 * scale, 96 * scale);
                    fallbackRtb?.Dispose();
                    fallbackRtb = new RenderTargetBitmap(new PixelSize(width, height), dpi);
                    int isCapturingFrame = 0;

                    fallbackRenderTimer = new DispatcherTimer(DispatcherPriority.Background) {
                        Interval = TimeSpan.FromMilliseconds(1000.0 / Math.Min(fps, 30))
                    };
                    fallbackRenderTimer.Tick += (_, _) => {
                        var rtb = fallbackRtb;
                        if (!isRecording || isPaused || rtb == null || targetControl == null || fallbackFrameQueue == null || fallbackFrameQueue.IsAddingCompleted) {
                            return;
                        }
                        if (Interlocked.Exchange(ref isCapturingFrame, 1) != 0) return;
                        try {
                            rtb.Render(targetControl);
                            using var ms = new MemoryStream();
                            rtb.Save(ms, PngBitmapEncoderOptions.Default);
                            fallbackFrameQueue.TryAdd(ms.ToArray());
                        } catch (Exception ex) {
                            Log.Debug(ex, "Fallback frame capture tick skipped");
                        } finally {
                            Interlocked.Exchange(ref isCapturingFrame, 0);
                        }
                    };
                    fallbackRenderTimer.Start();
                }

                // ตัวจับเวลาอัปเดตตัวเลขเวลาอัด + พิกัดหน้าต่างแบบเบาบางมาก (Background Priority ทุก 200ms)
                uiSyncTimer = new DispatcherTimer(DispatcherPriority.Background) {
                    Interval = TimeSpan.FromMilliseconds(200)
                };
                uiSyncTimer.Tick += (_, _) => {
                    if (!isRecording) return;
                    if (useWindowsGdiCapture) {
                        UpdateCaptureRectFromUiThread();
                    }
                    OnRecordingDurationTick?.Invoke(ElapsedTime);
                };
                uiSyncTimer.Start();

                // แจ้ง UI ทันทีที่เริ่มอัด ให้แสดงเวลา 00:00 และปุ่ม Pause/Stop ทันทีโดยไม่รอ Tick แรก
                OnRecordingStateChanged?.Invoke(true);
                OnRecordingPausedChanged?.Invoke(false);
                OnRecordingDurationTick?.Invoke(TimeSpan.Zero);

                string startClock = RecordingStartedAt.Value.ToString("HH:mm:ss");
                CaptureQualityProfile activeQuality = GetCaptureQualityProfile(width, height, fps);
                double bitrateMbps = Math.Round(activeQuality.BitrateKbps / 1000.0, 1);
                DocManager.Inst.ExecuteCmd(new UserMessageNotification(
                    $"🔴 เริ่มบันทึกวิดีโอ ({width}x{height} @ {fps}fps | {bitrateMbps:0.0} Mbps Q{activeQuality.MfQuality} | เริ่มเวลา {startClock})"));
                OnStatusChanged?.Invoke($"Recording started at {startClock} ({width}x{height} @ {bitrateMbps:0.0} Mbps)");
                Log.Information("Piano Roll recording started: {CurrentOutputFile} ({Width}x{Height}@{Fps}fps, {BitrateKbps}kbps, Q{MfQuality})", currentOutputFile, width, height, fps, activeQuality.BitrateKbps, activeQuality.MfQuality);
                    return true;
                } catch (Exception ex) {
                    Log.Error(ex, "Failed to start recording");
                    CleanupFailedStart();
                    DocManager.Inst.ExecuteCmd(new UserMessageNotification("เกิดข้อผิดพลาดในการเริ่มต้นบันทึกวิดีโอ"));
                    return false;
                }
            } finally {
                Interlocked.Exchange(ref isStartingFlag, 0);
            }
        }

        /// <summary>
        /// ลูปจับภาพหน้าจอบน Background Thread สำหรับ Windows (Zero UI Thread Load, Zero Per-Frame GC Allocation)
        /// ห้ามหยุดการอัดเองโดยพลการ — จะทำงานต่อเนื่องจนกว่าผู้ใช้จะกด Stop
        /// </summary>
        private void RunWindowsGdiCaptureLoop(int outWidth, int outHeight, int fps, CancellationToken token) {
            IntPtr screenDcRef = GetDC(IntPtr.Zero);
            IntPtr memDc = CreateCompatibleDC(screenDcRef);
            ReleaseDC(IntPtr.Zero, screenDcRef);

            if (memDc == IntPtr.Zero) {
                Log.Error("Failed to create compatible DC for screen capture.");
                return;
            }

            var bmi = new BITMAPINFO {
                bmiHeader = new BITMAPINFOHEADER {
                    biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                    biWidth = outWidth,
                    biHeight = -outHeight, // Top-down DIB (BGRA32)
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = BI_RGB
                }
            };

            IntPtr hBitmap = CreateDIBSection(memDc, ref bmi, DIB_RGB_COLORS, out IntPtr dibBits, IntPtr.Zero, 0);
            if (hBitmap == IntPtr.Zero || dibBits == IntPtr.Zero) {
                DeleteDC(memDc);
                Log.Error("Failed to allocate DIB section for screen capture.");
                return;
            }

            IntPtr oldObj = SelectObject(memDc, hBitmap);
            SetStretchBltMode(memDc, HALFTONE);
            SetBrushOrgEx(memDc, 0, 0, IntPtr.Zero);

            // จองบัฟเฟอร์เพียงครั้งเดียวตลอดเซสชัน ลดภาระ GC เป็นศูนย์
            byte[] frameBuffer = new byte[outWidth * outHeight * 4];
            long ticksPerFrame = Math.Max(1, Stopwatch.Frequency / fps);
            var paceWatch = Stopwatch.StartNew();
            long nextFrameTick = paceWatch.ElapsedTicks;
            bool pipeErrorLogged = false;

            try {
                while (!token.IsCancellationRequested && isRecording) {
                    // เมื่อผู้ใช้กด Pause: หยุดส่งเฟรมชั่วคราวโดยคงท่อ FFmpeg ไว้ (ไม่หยุดคลิปเอง)
                    if (isPaused) {
                        Thread.Sleep(40);
                        nextFrameTick = paceWatch.ElapsedTicks;
                        continue;
                    }

                    // หากหน้าต่างถูกพับเก็บชั่วคราว ให้รออย่างสงบโดยไม่ตัดคลิปทิ้ง
                    if (!isTargetVisible) {
                        Thread.Sleep(60);
                        nextFrameTick = paceWatch.ElapsedTicks;
                        continue;
                    }

                    int sx, sy, sw, sh;
                    lock (rectLock) {
                        sx = captureX;
                        sy = captureY;
                        sw = captureWidth;
                        sh = captureHeight;
                    }

                    if (sw <= 1 || sh <= 1) {
                        Thread.Sleep(60);
                        nextFrameTick = paceWatch.ElapsedTicks;
                        continue;
                    }

                    var stdin = ffmpegStdin;
                    if (stdin == null) {
                        Thread.Sleep(50);
                        continue;
                    }

                    IntPtr screenDc = GetDC(IntPtr.Zero);
                    if (screenDc != IntPtr.Zero) {
                        try {
                            bool ok = (Math.Abs(sw - outWidth) <= 1 && Math.Abs(sh - outHeight) <= 1)
                                ? BitBlt(memDc, 0, 0, outWidth, outHeight, screenDc, sx, sy, SRCCOPY)
                                : StretchBlt(memDc, 0, 0, outWidth, outHeight, screenDc, sx, sy, sw, sh, SRCCOPY);

                            if (ok) {
                                Marshal.Copy(dibBits, frameBuffer, 0, frameBuffer.Length);
                                try {
                                    stdin.Write(frameBuffer, 0, frameBuffer.Length);
                                    pipeErrorLogged = false;
                                } catch (IOException ioEx) {
                                    if (!token.IsCancellationRequested && !pipeErrorLogged) {
                                        pipeErrorLogged = true;
                                        Log.Warning(ioEx, "FFmpeg pipe interrupted while writing frame");
                                    }
                                    Thread.Sleep(50);
                                }
                            }
                        } finally {
                            ReleaseDC(IntPtr.Zero, screenDc);
                        }
                    }

                    // ควบคุมจังหวะเฟรมอย่างแม่นยำโดยไม่กิน CPU เปล่า
                    nextFrameTick += ticksPerFrame;
                    long remainingTicks = nextFrameTick - paceWatch.ElapsedTicks;
                    if (remainingTicks > 0) {
                        int sleepMs = (int)(remainingTicks * 1000 / Stopwatch.Frequency);
                        if (sleepMs > 1) {
                            Thread.Sleep(sleepMs);
                        }
                    } else if (remainingTicks < -ticksPerFrame * 3) {
                        // ป้องกันการไล่ยิงเฟรมรัวๆ หากระบบเพิ่งสลับหน้าต่างกลับมา
                        nextFrameTick = paceWatch.ElapsedTicks;
                    }
                }
            } catch (OperationCanceledException) {
                // Normal shutdown
            } catch (Exception ex) {
                Log.Error(ex, "Unexpected error in Windows GDI screen capture loop");
            } finally {
                SelectObject(memDc, oldObj);
                DeleteObject(hBitmap);
                DeleteDC(memDc);
            }
        }

        private void RunFallbackEncodeWorker(CancellationToken token) {
            try {
                while (!token.IsCancellationRequested || (fallbackFrameQueue != null && fallbackFrameQueue.Count > 0)) {
                    if (fallbackFrameQueue != null && fallbackFrameQueue.TryTake(out var frameBytes, 80)) {
                        var stdin = ffmpegStdin;
                        if (stdin != null) {
                            stdin.Write(frameBytes, 0, frameBytes.Length);
                        }
                    }
                }
            } catch (OperationCanceledException) {
                // Normal shutdown
            } catch (Exception ex) {
                Log.Error(ex, "Error streaming frame to FFmpeg fallback worker pipe");
            }
        }

        /// <summary>
        /// พักการบันทึกวิดีโอชั่วคราวด้วยตัวเอง (ไม่ปิดไฟล์และไม่หยุดคลิป)
        /// </summary>
        public void PauseRecording() {
            if (!isRecording || isPaused) return;
            isPaused = true;
            recordingStopwatch?.Stop();

            TimeSpan elapsed = ElapsedTime;
            string formatted = FormatElapsed(elapsed);
            OnRecordingPausedChanged?.Invoke(true);
            OnRecordingDurationTick?.Invoke(elapsed);
            DocManager.Inst.ExecuteCmd(new UserMessageNotification($"⏸️ พักการบันทึกวิดีโอชั่วคราว ({formatted}) — กดอัดต่อหรือหยุดได้เอง"));
            OnStatusChanged?.Invoke($"Recording paused at {formatted}");
            Log.Information("Piano Roll recording paused at {Elapsed}", formatted);
        }

        /// <summary>
        /// บันทึกวิดีโอต่อจากจุดที่พักไว้แบบไร้รอยต่อ
        /// </summary>
        public void ResumeRecording() {
            if (!isRecording || !isPaused) return;
            isPaused = false;
            recordingStopwatch?.Start();

            TimeSpan elapsed = ElapsedTime;
            string formatted = FormatElapsed(elapsed);
            OnRecordingPausedChanged?.Invoke(false);
            OnRecordingDurationTick?.Invoke(elapsed);
            DocManager.Inst.ExecuteCmd(new UserMessageNotification($"▶️ บันทึกวิดีโอต่อ ({formatted})"));
            OnStatusChanged?.Invoke($"Recording resumed at {formatted}");
            Log.Information("Piano Roll recording resumed at {Elapsed}", formatted);
        }

        /// <summary>
        /// สลับสถานะระหว่าง พักชั่วคราว (Pause) และ อัดต่อ (Resume)
        /// </summary>
        public void TogglePauseRecording() {
            if (!isRecording) return;
            if (isPaused) {
                ResumeRecording();
            } else {
                PauseRecording();
            }
        }

        private void CleanupFailedStart() {
            isRecording = false;
            isPaused = false;
            RecordingStartedAt = null;
            uiSyncTimer?.Stop();
            uiSyncTimer = null;
            fallbackRenderTimer?.Stop();
            fallbackRenderTimer = null;
            try { fallbackRtb?.Dispose(); } catch { }
            fallbackRtb = null;
            recordingStopwatch?.Stop();
            recordingStopwatch = null;
            try { cts?.Cancel(); } catch { }
            try { cts?.Dispose(); } catch { }
            cts = null;
            try { ffmpegStdin?.Close(); } catch { }
            ffmpegStdin = null;
            try {
                if (ffmpegProcess != null) {
                    if (!ffmpegProcess.HasExited) ffmpegProcess.Kill();
                    ffmpegProcess.Dispose();
                }
            } catch { }
            ffmpegProcess = null;
        }

        /// <summary>
        /// หยุดการบันทึกวิดีโอตามคำสั่งผู้ใช้ ปิดท่อสตรีมและบันทึกไฟล์บน Background Thread โดยไม่ทำให้ UI ค้าง
        /// </summary>
        public async Task<string> StopRecordingAsync() {
            if (!isRecording) return string.Empty;
            if (Interlocked.Exchange(ref isStoppingFlag, 1) != 0) return string.Empty;

            string outputPath = currentOutputFile;
            TimeSpan finalElapsed = ElapsedTime;

            try {
                isRecording = false;
                isPaused = false;

                uiSyncTimer?.Stop();
                uiSyncTimer = null;
                fallbackRenderTimer?.Stop();
                fallbackRenderTimer = null;
                try { fallbackRtb?.Dispose(); } catch { }
                fallbackRtb = null;
                recordingStopwatch?.Stop();
                recordingStopwatch = null;
                RecordingStartedAt = null;

                fallbackFrameQueue?.CompleteAdding();
                try { cts?.Cancel(); } catch { }

                var worker = captureWorkerTask;
                captureWorkerTask = null;
                if (worker != null) {
                    try {
                        await Task.WhenAny(worker, Task.Delay(3000));
                    } catch { }
                }

                var stdinToClose = ffmpegStdin;
                ffmpegStdin = null;
                var procToClose = ffmpegProcess;
                ffmpegProcess = null;

                // ปิดท่อและรอ FFmpeg เขียนหัวไฟล์ MP4 บน Background Thread เพื่อไม่ให้ UI ค้างแม้แต่วินาทีเดียว
                await Task.Run(() => {
                    try {
                        if (stdinToClose != null) {
                            try { stdinToClose.Flush(); } catch { }
                            try { stdinToClose.Close(); } catch { }
                            try { stdinToClose.Dispose(); } catch { }
                        }

                        if (procToClose != null) {
                            if (!procToClose.WaitForExit(15000)) {
                                Log.Warning("FFmpeg did not exit within 15s, terminating.");
                                try { procToClose.Kill(); } catch { }
                            }
                            procToClose.Dispose();
                        }
                    } catch (Exception ex) {
                        Log.Error(ex, "Error finalizing FFmpeg process");
                    }
                });

                try { cts?.Dispose(); } catch { }
                cts = null;
                try { fallbackFrameQueue?.Dispose(); } catch { }
                fallbackFrameQueue = null;

                string durationStr = FormatElapsed(finalElapsed);
                Log.Information("Piano Roll recording saved: {CurrentOutputFile} (Duration: {Duration})", outputPath, durationStr);

                Dispatcher.UIThread.Post(() => {
                    OnRecordingPausedChanged?.Invoke(false);
                    OnRecordingStateChanged?.Invoke(false);
                    DocManager.Inst.ExecuteCmd(new UserMessageNotification(
                        $"🎬 บันทึกวิดีโอสำเร็จ ({durationStr}): {Path.GetFileName(outputPath)}"));
                    OnStatusChanged?.Invoke($"Saved video: {Path.GetFileName(outputPath)}");
                });
            } catch (Exception ex) {
                Log.Error(ex, "Error finalizing video recording");
                Dispatcher.UIThread.Post(() => {
                    OnRecordingPausedChanged?.Invoke(false);
                    OnRecordingStateChanged?.Invoke(false);
                    DocManager.Inst.ExecuteCmd(new UserMessageNotification("เกิดข้อผิดพลาดในการบันทึกวิดีโอ"));
                });
            } finally {
                Interlocked.Exchange(ref isStoppingFlag, 0);
            }

            return outputPath;
        }
    }
}
