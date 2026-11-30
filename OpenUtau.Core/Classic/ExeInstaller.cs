// ============================================================================
// Date         : 30/11/2569 (30/11/2026 A.D.)
// File Name    : ExeInstaller.cs
// Version      : 1.2
// Author Credit: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine [ Original by OpenUtau Authors ]
// File Location: OpenUtau.Core/Classic/ExeInstaller.cs
// Description  : Installs external resampler and wavtool executables safely.
// Changes      :
//   - v1.2 (30/11/2026): Added source validation, destination directory creation, same-path copy guard, ToolsManager refresh, null-safe MainScheduler dispatch, and extracted InstallToDirectory helper.
// ============================================================================
using System;
using System.IO;
using System.Threading.Tasks;
using OpenUtau.Classic;
using OpenUtau.Core;

namespace Classic {
    public enum ExeType { resampler, wavtool }
    public class ExeInstaller {
        internal static string InstallToDirectory(string filePath, string destPath) {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) {
                throw new FileNotFoundException(
                    $"Executable file not found: '{filePath}'.",
                    filePath ?? string.Empty);
            }
            if (string.IsNullOrWhiteSpace(destPath)) {
                throw new ArgumentException("Destination directory cannot be empty.", nameof(destPath));
            }

            Directory.CreateDirectory(destPath);
            string fileName = Path.GetFileName(filePath);
            string srcFull = Path.GetFullPath(filePath);
            string dstFull = Path.GetFullPath(Path.Combine(destPath, fileName));
            if (!string.Equals(srcFull, dstFull, StringComparison.OrdinalIgnoreCase)) {
                File.Copy(srcFull, dstFull, true);
            }
            return dstFull;
        }

        public static void Install(string filePath, ExeType exeType) {
            string destPath = exeType == ExeType.wavtool
                ? PathManager.Inst.WavtoolsPath
                : PathManager.Inst.ResamplersPath;
            string installedPath = InstallToDirectory(filePath, destPath);
            string fileName = Path.GetFileName(installedPath);

            if (exeType == ExeType.wavtool) {
                ToolsManager.Inst.SearchWavtools();
            } else {
                ToolsManager.Inst.SearchResamplers();
            }

            var scheduler = DocManager.Inst.MainScheduler;
            if (scheduler != null) {
                new Task(() => {
                    DocManager.Inst.ExecuteCmd(new SingersChangedNotification());
                    DocManager.Inst.ExecuteCmd(new ProgressBarNotification(0, $"Installed {fileName}"));
                }).Start(scheduler);
            }
        }
    }
}
