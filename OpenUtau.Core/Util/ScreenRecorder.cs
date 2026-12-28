// ========================================================================
// Date: 22/12/2569 (BE) / 22/12/2026 (CE)
// File: ScreenRecorder.cs
// Version: 1.2.0
// Made And Checked By DELTA SYNTH [Patiphat Wongyai] & All Code Agentic AI Engine
// [ Original by "OpenUtau Authors" ]
// Location: OpenUtau.Core/Util/ScreenRecorder.cs
// Description: Background full-screen recorder utility using FFmpeg with resolution-calibrated Windows h264_mf / libx264 quality profiles and Lanczos scaling.
// ========================================================================

using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace OpenUtau.Core.Util {
    public class ScreenRecorder {
        [DllImport("ntdll.dll", PreserveSig = false, ExactSpelling = true)]
        private static extern void NtSuspendProcess(IntPtr processHandle);

        [DllImport("ntdll.dll", PreserveSig = false, ExactSpelling = true)]
        private static extern void NtResumeProcess(IntPtr processHandle);

        private Process? process;
        private string? outputPath;

        public bool IsRecording { get; private set; }
        public bool IsPaused { get; private set; }

        public ScreenRecorder() {
        }

        private static string ResolveFfmpegPath() {
            string exe = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "ffmpeg.exe" : "ffmpeg";
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string localPath = Path.Combine(baseDir, exe);
            if (File.Exists(localPath)) return localPath;

            if (!string.IsNullOrEmpty(PathManager.Inst.RootPath)) {
                string rootExe = Path.Combine(PathManager.Inst.RootPath, exe);
                if (File.Exists(rootExe)) return rootExe;

                string nativeExe = Path.Combine(PathManager.Inst.RootPath, "runtimes", RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "win-x64" : "linux-x64", "native", exe);
                if (File.Exists(nativeExe)) return nativeExe;

                string toolsExe = Path.Combine(PathManager.Inst.RootPath, "Tools", exe);
                if (File.Exists(toolsExe)) return toolsExe;
            }

            return exe;
        }

        private static (int targetHeight, int bitrateKbps, int maxrateKbps, int mfQuality, int x264Crf, string x264Preset) ResolveCaptureQuality() {
            string preset = Preferences.Default.CaptureResolutionPreset?.ToLowerInvariant().Trim() ?? string.Empty;
            int targetHeight = preset switch {
                "240" => 240,
                "480" => 480,
                "720" => 720,
                "1080" => 1080,
                "2k" or "1440" => 1440,
                "2160" or "4k" => 2160,
                _ => Preferences.Default.CaptureResolution switch {
                    240 => 240,
                    480 => 480,
                    720 => 720,
                    1080 => 1080,
                    1440 or 2048 => 1440,
                    2160 or 4096 => 2160,
                    _ => 1080
                }
            };

            return targetHeight switch {
                <= 240 => (240, 1500, 2200, 76, 22, "veryfast"),
                <= 480 => (480, 3500, 5000, 82, 20, "veryfast"),
                <= 720 => (720, 8000, 12000, 86, 18, "veryfast"),
                <= 1080 => (1080, 14000, 20000, 90, 17, "veryfast"),
                <= 1440 => (1440, 24000, 34000, 93, 16, "veryfast"),
                _ => (2160, 42000, 58000, 95, 15, "superfast")
            };
        }

        public void StartRecord(string outputFilePath) {
            if (IsRecording) return;
            outputPath = outputFilePath;

            var (targetHeight, bitrateKbps, maxrateKbps, mfQuality, x264Crf, x264Preset) = ResolveCaptureQuality();
            string scaleFilter = $"scale=-2:{targetHeight}:flags=lanczos";

            process = new Process();
            process.StartInfo.FileName = ResolveFfmpegPath();
            
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) {
                process.StartInfo.Arguments = $"-y -f gdigrab -framerate 30 -i desktop -vf \"{scaleFilter}\" -c:v h264_mf -rate_control quality -quality {mfQuality} -scenario archive -b:v {bitrateKbps}k -maxrate {maxrateKbps}k -pix_fmt yuv420p -movflags +faststart \"{outputPath}\"";
            } else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) {
                process.StartInfo.Arguments = $"-y -f avfoundation -framerate 30 -i \"1\" -vf \"{scaleFilter}\" -c:v libx264 -preset {x264Preset} -crf {x264Crf} -maxrate {maxrateKbps}k -bufsize {maxrateKbps * 2}k -pix_fmt yuv420p -movflags +faststart \"{outputPath}\"";
            } else {
                process.StartInfo.Arguments = $"-y -f x11grab -framerate 30 -i :0.0 -vf \"{scaleFilter}\" -c:v libx264 -preset {x264Preset} -crf {x264Crf} -maxrate {maxrateKbps}k -bufsize {maxrateKbps * 2}k -pix_fmt yuv420p -movflags +faststart \"{outputPath}\"";
            }

            process.StartInfo.UseShellExecute = false;
            process.StartInfo.CreateNoWindow = true;
            process.StartInfo.RedirectStandardInput = true;
            process.StartInfo.RedirectStandardError = true;
            process.ErrorDataReceived += (_, _) => { };
            
            try {
                process.Start();
                process.BeginErrorReadLine();
                IsRecording = true;
                IsPaused = false;
                DocManager.Inst.ExecuteCmd(new ProgressBarNotification(0, "Recording started..."));
            } catch (Exception e) {
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification("Failed to start FFmpeg. Ensure ffmpeg is installed and in your PATH.", e));
                process = null;
            }
        }

        public void PauseRecord() {
            if (!IsRecording || IsPaused || process == null) return;
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) {
                try {
                    NtSuspendProcess(process.Handle);
                    IsPaused = true;
                    DocManager.Inst.ExecuteCmd(new ProgressBarNotification(0, "Recording paused."));
                } catch (Exception e) {
                    DocManager.Inst.ExecuteCmd(new ErrorMessageNotification("Failed to pause recording.", e));
                }
            } else {
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification("Pause is only supported on Windows."));
            }
        }

        public void ResumeRecord() {
            if (!IsRecording || !IsPaused || process == null) return;
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) {
                try {
                    NtResumeProcess(process.Handle);
                    IsPaused = false;
                    DocManager.Inst.ExecuteCmd(new ProgressBarNotification(0, "Recording resumed..."));
                } catch (Exception e) {
                    DocManager.Inst.ExecuteCmd(new ErrorMessageNotification("Failed to resume recording.", e));
                }
            }
        }

        public void StopRecord() {
            if (!IsRecording || process == null) return;
            
            if (IsPaused) {
                ResumeRecord();
            }

            try {
                DocManager.Inst.ExecuteCmd(new ProgressBarNotification(0, "Saving recording..."));
                process.StandardInput.WriteLine("q");
                process.WaitForExit(5000);
            } catch { }
            finally {
                try {
                    if (!process.HasExited) {
                        process.Kill();
                    }
                } catch { }
                
                process.Dispose();
                process = null;
                IsRecording = false;
                IsPaused = false;
                DocManager.Inst.ExecuteCmd(new ProgressBarNotification(0, "Recording saved."));
            }
        }
    }
}
