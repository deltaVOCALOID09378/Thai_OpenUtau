// ============================================================================
// Date         : 02/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : PluginLoader.cs
// Version      : 1.4
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau.Core/Classic/PluginLoader.cs
// Description  : Loads legacy UTAU plugins from plugin.txt manifests with FileSystemSafety cloud-placeholder protection and per-plugin fault isolation.
// ============================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using OpenUtau.Core.Util;
using Serilog;

namespace OpenUtau.Classic {
    class PluginLoader {
        public static Plugin[] LoadAll(string basePath) {
            try {
                Directory.CreateDirectory(basePath);
            } catch (Exception ex) {
                Log.Warning(ex, "[PluginLoader] Could not create plugin directory {BasePath}.", basePath);
                return Array.Empty<Plugin>();
            }
            var encoding = Encoding.GetEncoding("shift_jis");
            return Directory.EnumerateFiles(basePath, "plugin.txt", new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true })
                .AsParallel()
                .Select(filePath => {
                    if (!FileSystemSafety.IsReadableLocalFile(filePath)) {
                        Log.Warning("[PluginLoader] Skipped dehydrated cloud-placeholder manifest: {FilePath}. Suggested action: Pin Plugins locally in OneDrive.", filePath);
                        return null;
                    }
                    try {
                        return ParsePluginTxt(filePath, encoding);
                    } catch (Exception ex) {
                        Log.Warning(ex, "Failed to load legacy plugin manifest: {FilePath}", filePath);
                        return null;
                    }
                })
                .OfType<Plugin>()
                .ToArray();
        }

        private static Plugin? ParsePluginTxt(string filePath, Encoding encoding) {
            using (var stream = File.OpenRead(filePath)) {
                using (var reader = new StreamReader(stream, encoding)) {
                    var plugin = new Plugin();
                    var otherLines = new List<string>();
                    while (!reader.EndOfStream) {
                        string? rawLine = reader.ReadLine();
                        if (rawLine == null) {
                            continue;
                        }
                        string line = rawLine.Trim();
                        var s = line.Split(new char[] { '=' }, 2);
                        if (s.Length != 2) {
                            s = line.Split(new char[] { ':' }, 2);
                        }
                        for (int i = 0; i < s.Length; i++) {
                            s[i] = s[i].Trim();
                        }
                        if (s.Length == 2) {
                            s[0] = s[0].ToLowerInvariant();
                            if (s[0] == "name") {
                                Regex reg = new Regex("(.+)\\(&([A-Za-z0-9])\\)");
                                var match = reg.Match(s[1]);
                                if (match.Success) {
                                    plugin.Shortcut = match.Groups[2].Value;
                                    plugin.Name = match.Groups[1].Value + " (" + plugin.Shortcut + ")";
                                } else {
                                    plugin.Name = s[1];
                                }
                            } else if (s[0] == "execute") {
                                string execute = s[1];
                                if (execute.StartsWith(".\\")) {
                                    execute = execute.Substring(2);
                                }
                                plugin.Executable = Path.Combine(Path.GetDirectoryName(filePath) ?? string.Empty, execute);
                            } else if (s[0] == "notes" && s[1] == "all") {
                                plugin.AllNotes = true;
                            } else if (s[0] == "shell" && s[1] == "use") {
                                plugin.UseShell = true;
                            } else if (s[0] == "encoding") {
                                plugin.Encoding = s[1];
                            } else {
                                otherLines.Add(line);
                            }
                        } else {
                            otherLines.Add(line);
                        }
                    }
                    if (string.IsNullOrWhiteSpace(plugin.Name) || string.IsNullOrWhiteSpace(plugin.Executable)) {
                        throw new FileFormatException($"Failed to load {filePath} using encoding {encoding.EncodingName}");
                    }
                    if ((!plugin.UseShell || Path.IsPathRooted(plugin.Executable)) && !FileSystemSafety.IsReadableLocalFile(plugin.Executable)) {
                        Log.Warning("Skipping legacy plugin {Name}: executable missing or unpinned cloud placeholder at {Executable}", plugin.Name, plugin.Executable);
                        return null;
                    }
                    Log.Information($"Loaded plugin {plugin.Name} {plugin.Executable}");
                    return plugin;
                }
            }
        }
    }
}
