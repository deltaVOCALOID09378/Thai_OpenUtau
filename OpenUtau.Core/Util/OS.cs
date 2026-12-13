using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Serilog;

namespace OpenUtau {
    public static class OS {
        public static bool IsWindows() => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
        public static bool IsMacOS() => RuntimeInformation.IsOSPlatform(OSPlatform.OSX);
        public static bool IsLinux() => RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
        public static bool IsAndroid() => OperatingSystem.IsAndroid();
        public static bool IsIOS() => OperatingSystem.IsIOS();


        public static void OpenFolder(string? path) {
            if (string.IsNullOrWhiteSpace(path)) {
                return;
            }
            _ = Task.Run(() => {
                try {
                    if (Directory.Exists(path)) {
                        using var process = Process.Start(new ProcessStartInfo {
                            FileName = GetOpener(),
                            Arguments = GetWrappedPath(path),
                            UseShellExecute = false,
                            CreateNoWindow = true,
                        });
                    }
                } catch (Exception e) {
                    Log.Error(e, $"Failed to open folder: {path}");
                }
            });
        }

        public static void OpenFile(string? path) {
            if (string.IsNullOrWhiteSpace(path)) {
                return;
            }
            _ = Task.Run(() => {
                try {
                    if (File.Exists(path)) {
                        using var process = Process.Start(new ProcessStartInfo {
                            FileName = path,
                            UseShellExecute = true
                        });
                    }
                } catch (Exception e) {
                    Log.Error(e, $"Failed to open file: {path}");
                }
            });
        }

        public static void GotoFile(string? path) {
            if (string.IsNullOrWhiteSpace(path)) {
                return;
            }
            _ = Task.Run(() => {
                try {
                    if (File.Exists(path)) {
                        var wrappedPath = GetWrappedPath(path);
                        if (IsWindows()) {
                            using var process = Process.Start(new ProcessStartInfo {
                                FileName = GetOpener(),
                                Arguments = $"/select,{wrappedPath}",
                                UseShellExecute = false,
                                CreateNoWindow = true,
                            });
                        } else if (IsMacOS()) {
                            using var process = Process.Start(new ProcessStartInfo {
                                FileName = GetOpener(),
                                Arguments = $" -R {wrappedPath}",
                                UseShellExecute = false,
                                CreateNoWindow = true,
                            });
                        } else {
                            OpenFolder(Path.GetDirectoryName(path));
                        }
                    }
                } catch (Exception e) {
                    Log.Error(e, $"Failed to go to file: {path}");
                }
            });
        }

        public static bool IsValidWebUrl(string url) {
            return !string.IsNullOrWhiteSpace(url)
                && Uri.TryCreate(url, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }

        public static void OpenWeb(string url) {
            if (!IsValidWebUrl(url)) {
                throw new ArgumentException("Only HTTP and HTTPS URLs are permitted.", nameof(url));
            }
            var uri = new Uri(url, UriKind.Absolute);
            Process.Start(new ProcessStartInfo {
                FileName = GetOpener(),
                Arguments = uri.AbsoluteUri,
            });
        }

        public static bool AppExists(string path) {
            if (IsMacOS()) {
                return Directory.Exists(path) && path.EndsWith(".app");
            } else {
                return File.Exists(path);
            }
        }

        public static string GetUpdaterRid() {
            if (IsWindows()) {
                if (RuntimeInformation.ProcessArchitecture == Architecture.X86) {
                    return "win-x86";
                }
                if (RuntimeInformation.ProcessArchitecture == Architecture.Arm64) {
                    return "win-arm64";
                }
#if ONNXRUNTIME_CUDA
                return "win-x64-cuda";
#else
                return "win-x64";
#endif
            } else if (IsMacOS()) {
                if (RuntimeInformation.ProcessArchitecture == Architecture.Arm64) {
                    return "osx-arm64";
                }
                return "osx-x64";
            } else if (IsLinux()) {
                if (RuntimeInformation.ProcessArchitecture == Architecture.Arm64) {
                    return "linux-arm64";
                }
                return "linux-x64";
            }
            throw new NotSupportedException();
        }

        public static string? WhereIs(string filename) {
            if (File.Exists(filename)) {
                return Path.GetFullPath(filename);
            }
            var values = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (var path in values.Split(Path.PathSeparator)) {
                var fullPath = Path.Combine(path, filename);
                if (File.Exists(fullPath)) {
                    return fullPath;
                }
            }
            return null;
        }

        private static readonly string[] linuxOpeners = { "xdg-open", "mimeopen", "gnome-open", "open" };
        private static string GetOpener() {
            if (IsWindows()) {
                return "explorer.exe";
            }
            if (IsMacOS()) {
                return "open";
            }
            foreach (var opener in linuxOpeners) {
                string? fullPath = WhereIs(opener);
                if (!string.IsNullOrEmpty(fullPath)) {
                    return fullPath;
                }
            }
            throw new IOException($"None of {string.Join(", ", linuxOpeners)} found.");
        }
        private static string GetWrappedPath(string path) {
            return $"\"{path.Trim('"')}\"";
        }
    }
}
