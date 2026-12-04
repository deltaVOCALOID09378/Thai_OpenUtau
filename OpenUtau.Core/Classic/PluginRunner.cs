// ============================================================================
// Date         : 02/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : PluginRunner.cs
// Version      : 1.2
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau.Core/Classic/PluginRunner.cs
// Description  : Legacy UTAU plugin runner with isolated temp exchange file and non-blocking CachePath guard.
// ============================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using OpenUtau.Core;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;
using Serilog;

namespace OpenUtau.Classic {
    public class PluginRunner {
        private readonly Action<ReplaceNoteEventArgs> OnReplaceNote;
        private readonly Action<PluginErrorEventArgs> OnError;
        private readonly PathManager PathManager;

        public static PluginRunner from(PathManager pathManager, DocManager docManager) {
            return new PluginRunner(pathManager, ReplaceNoteMethod(docManager), ShowErrorMessageMethod(docManager));
        }

        private static Action<ReplaceNoteEventArgs> ReplaceNoteMethod(DocManager docManager) {
            return new Action<ReplaceNoteEventArgs>((args) => {
                void Apply() {
                    docManager.StartUndoGroup("command.batch.plugin");
                    docManager.ExecuteCmd(new RemoveNoteCommand(args.Part, args.ToRemove));
                    docManager.ExecuteCmd(new AddNoteCommand(args.Part, args.ToAdd));
                    docManager.EndUndoGroup();
                }
                if (docManager.PostOnUIThread != null) {
                    docManager.PostOnUIThread(Apply);
                } else {
                    Apply();
                }
            });
        }

        private static Action<PluginErrorEventArgs> ShowErrorMessageMethod(DocManager docManager) {
            return new Action<PluginErrorEventArgs>((args) => {
                void ShowError() {
                    docManager.ExecuteCmd(new ErrorMessageNotification(args.Message, args.Exception));
                }
                if (docManager.PostOnUIThread != null) {
                    docManager.PostOnUIThread(ShowError);
                } else {
                    ShowError();
                }
            });
        }

        /// <summary>
        /// for test
        /// </summary>
        /// <param name="pathManager"></param>
        /// <param name="onReplaceNote"></param>
        /// <param name="onError"></param>
        public PluginRunner(PathManager pathManager, Action<ReplaceNoteEventArgs> onReplaceNote, Action<PluginErrorEventArgs> onError) {
            PathManager = pathManager;
            OnReplaceNote = onReplaceNote;
            OnError = onError;
        }

        public async Task Execute(UProject project, UVoicePart part, UNote? first, UNote? last, IPlugin plugin) {
            if (first == null || last == null) {
                return;
            }
            string? tempFile = null;
            try {
                try {
                    if (!FileSystemSafety.IsCloudPlaceholder(PathManager.CachePath)) {
                        Directory.CreateDirectory(PathManager.CachePath);
                    }
                } catch (Exception cacheEx) {
                    Log.Debug(cacheEx, "[PluginRunner] CachePath creation skipped; temp exchange file uses system temp directory.");
                }
                // Keep the exchange file outside CachePath. CachePath can be cleared from the UI
                // while a plugin is running, and on Windows it may also be synchronized by OneDrive.
                tempFile = Path.GetTempFileName();
                var (sequence, beforeHash) = await Task.Run(() => {
                    var seq = Ust.WritePlugin(project, part, first, last, tempFile, encoding: plugin.Encoding);
                    var hash = HashFile(tempFile);
                    return (seq, hash);
                });
                await plugin.Run(tempFile);
                byte[]? afterHash = await Task.Run(() => HashFile(tempFile));
                if (beforeHash == null || afterHash == null || Enumerable.SequenceEqual(beforeHash, afterHash)) {
                    Log.Information("Legacy plugin temp file has not changed.");
                    return;
                }
                Log.Information("Legacy plugin temp file has changed.");
                
                var (toRemove, toAdd) = await Task.Run(() => 
                    Ust.ParsePlugin(project, part, first, last, sequence, tempFile, encoding: plugin.Encoding)
                );
                
                OnReplaceNote(new ReplaceNoteEventArgs(part, toRemove, toAdd));
            } catch (Exception e) {
                OnError(new PluginErrorEventArgs("Failed to execute plugin", e));
            } finally {
                if (tempFile != null && File.Exists(tempFile)) {
                    try {
                        File.Delete(tempFile);
                    } catch (Exception e) {
                        Log.Warning(e, "Failed to clean up legacy plugin temp file {TempFile}", tempFile);
                    }
                }
            }
        }


        private byte[]? HashFile(string filePath) {
            using (var md5 = MD5.Create()) {
                using (var stream = File.OpenRead(filePath)) {
                    return md5.ComputeHash(stream);
                }
            }
        }

        public class ReplaceNoteEventArgs : EventArgs {
            public readonly UVoicePart Part;
            public readonly List<UNote> ToRemove;
            public readonly List<UNote> ToAdd;

            public ReplaceNoteEventArgs(UVoicePart part, List<UNote> toRemove, List<UNote> toAdd) {
                Part = part;
                ToRemove = toRemove;
                ToAdd = toAdd;
            }
        }

        public class PluginErrorEventArgs : EventArgs {
            public readonly string Message;
            public readonly Exception Exception;

            public PluginErrorEventArgs(string message, Exception exception) {
                Exception = exception;
                Message = message;
            }
        }
    }
}
