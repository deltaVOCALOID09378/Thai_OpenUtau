// ============================================================================
// Date         : 02/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : SingerManager.cs
// Version      : 2.2
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Contributors & DELTA SYNTH ]
// File Location: OpenUtau.Core/SingerManager.cs
// Description  : Singer lifecycle, hierarchical DELTA SYNTH sorting, and non-blocking async voicebank discovery with UI dispatcher post support.
// ============================================================================

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using OpenUtau.Classic;
using OpenUtau.Core.Ustx;
using OpenUtau.Core.Util;
using OpenUtau.Core.Vogen;
using Serilog;

namespace OpenUtau.Core {
    public class SingerManager : SingletonBase<SingerManager> {
        private readonly ConcurrentQueue<USinger> reloadQueue = new ConcurrentQueue<USinger>();
        private readonly object searchLock = new object();
        private CancellationTokenSource reloadCancellation;
        private HashSet<USinger> singersUsed = new HashSet<USinger>();

        static SingerManager() {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        public Dictionary<string, USinger> Singers { get; private set; } = new Dictionary<string, USinger>();
        public Dictionary<USingerType, List<USinger>> SingerGroups { get; private set; } = new Dictionary<USingerType, List<USinger>>();
        public List<USinger> DeltaSynthSingers { get; private set; } = new List<USinger>();

        public void Initialize() {
            SearchAllSingers();
        }

        public void SearchAllSingers() {
            Log.Information("Searching singers.");
            try {
                if (!string.IsNullOrWhiteSpace(PathManager.Inst.SingersPath)) {
                    Directory.CreateDirectory(PathManager.Inst.SingersPath);
                }
            } catch (Exception e) {
                Log.Warning(e, "Unable to create default SingersPath: {Path}", PathManager.Inst.SingersPath);
            }

            var stopWatch = Stopwatch.StartNew();

            IEnumerable<USinger> classicSingers = Array.Empty<USinger>();
            IEnumerable<USinger> vogenSingers = Array.Empty<USinger>();

            try {
                classicSingers = ClassicSingerLoader.FindAllSingers() ?? Array.Empty<USinger>();
            } catch (Exception e) {
                Log.Error(e, "Failed while scanning classic/AI singers.");
            }

            try {
                vogenSingers = VogenSingerLoader.FindAllSingers() ?? Array.Empty<USinger>();
            } catch (Exception e) {
                Log.Error(e, "Failed while scanning Vogen singers.");
            }

            var validSingers = classicSingers
                .Concat(vogenSingers)
                .Where(s => s != null && !string.IsNullOrWhiteSpace(s.Id))
                .Distinct()
                .ToList();

            var singerDict = new Dictionary<string, USinger>(StringComparer.Ordinal);
            foreach (var singer in validSingers) {
                if (!singerDict.TryAdd(singer.Id, singer)) {
                    Log.Warning("Duplicate singer Id detected and skipped: {Id} ({Location})", singer.Id, singer.Location);
                }
            }

            var uniqueSingers = singerDict.Values.ToList();
            var newSingerGroups = uniqueSingers
                .GroupBy(s => s.SingerType)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(s => s.IsDeltaSynthSinger)
                          .ThenBy(s => s.DefaultPhonemizer ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                          .ThenBy(s => s.LocalizedName ?? s.Name ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
                          .ToList());

            var newDeltaSynthSingers = uniqueSingers
                .Where(s => s.IsDeltaSynthSinger)
                .OrderBy(s => s.DefaultPhonemizer ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ThenBy(s => s.SingerType)
                .ThenBy(s => s.LocalizedName ?? s.Name ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            lock (searchLock) {
                Singers = singerDict;
                SingerGroups = newSingerGroups;
                DeltaSynthSingers = newDeltaSynthSingers;
            }

            stopWatch.Stop();
            Log.Information("Search all singers: {Elapsed} (Total: {Total}, DELTA SYNTH: {DeltaCount})",
                stopWatch.Elapsed, Singers.Count, DeltaSynthSingers.Count);
        }

        public async Task SearchAllSingersAsync(CancellationToken cancellationToken = default) {
            await Task.Run(() => {
                cancellationToken.ThrowIfCancellationRequested();
                SearchAllSingers();
            }, cancellationToken).ConfigureAwait(false);
            if (!cancellationToken.IsCancellationRequested) {
                PostToUI(() => DocManager.Inst.ExecuteCmd(new SingersRefreshedNotification()));
            }
        }

        public USinger GetSinger(string name) {
            if (string.IsNullOrWhiteSpace(name)) {
                return null;
            }
            Log.Information("Attach singer to track: {Name}", name);
            string cleanedName = name.Replace("%VOICE%", "").Trim();
            if (Singers.TryGetValue(cleanedName, out var singer)) {
                return singer;
            }
            return null;
        }

        public void ScheduleReload(USinger singer) {
            if (singer == null) {
                return;
            }
            reloadQueue.Enqueue(singer);
            ScheduleReload();
        }

        private void ScheduleReload() {
            var newCancellation = new CancellationTokenSource();
            var oldCancellation = Interlocked.Exchange(ref reloadCancellation, newCancellation);
            try {
                oldCancellation?.Cancel();
            } catch (ObjectDisposedException) {
            }

            _ = Task.Run(async () => {
                try {
                    await Task.Delay(200, newCancellation.Token).ConfigureAwait(false);
                    await Refresh().ConfigureAwait(false);
                } catch (OperationCanceledException) {
                } catch (Exception e) {
                    Log.Error(e, "Unexpected error during scheduled singer reload.");
                } finally {
                    Interlocked.CompareExchange(ref reloadCancellation, null, newCancellation);
                    newCancellation.Dispose();
                }
            });
        }

        private async Task Refresh() {
            var singersToReload = new HashSet<USinger>();
            while (reloadQueue.TryDequeue(out var queuedSinger)) {
                if (queuedSinger != null) {
                    singersToReload.Add(queuedSinger);
                }
            }

            foreach (var singer in singersToReload) {
                Log.Information("Reloading {Id}", singer.Id);
                PostToUI(() => DocManager.Inst.ExecuteCmd(new ProgressBarNotification(0.0, $"Reloading {singer.Id}")));

                int retries = 5;
                bool reloaded = false;
                while (retries > 0) {
                    retries--;
                    try {
                        singer.Reload();
                        reloaded = true;
                        break;
                    } catch (Exception e) {
                        if (retries == 0) {
                            Log.Error(e, "Failed to reload {Id}", singer.Id);
                        } else {
                            Log.Warning(e, "Retrying reload {Id} ({Remaining} retries left)", singer.Id, retries);
                            await Task.Delay(200).ConfigureAwait(false);
                        }
                    }
                }

                if (reloaded) {
                    Log.Information("Reloaded {Id}", singer.Id);
                    PostToUI(() => {
                        DocManager.Inst.ExecuteCmd(new ProgressBarNotification(0.0, $"Reloaded {singer.Id}"));
                        DocManager.Inst.ExecuteCmd(new OtoChangedNotification(external: true));
                    });
                } else {
                    PostToUI(() => DocManager.Inst.ExecuteCmd(new ProgressBarNotification(0.0, $"Failed to reload {singer.Id}")));
                }
            }
        }

        private static void PostToUI(Action action) {
            var post = DocManager.Inst?.PostOnUIThread;
            if (post != null) {
                post(action);
                return;
            }
            var scheduler = DocManager.Inst?.MainScheduler;
            if (scheduler == null) {
                return;
            }
            Task.Factory.StartNew(action, CancellationToken.None, TaskCreationOptions.None, scheduler);
        }

        public void ReleaseSingersNotInUse(UProject project) {
            if (project?.tracks == null) {
                return;
            }
            var singersInUse = new HashSet<USinger>(
                project.tracks
                    .Select(t => t?.Singer)
                    .Where(s => s != null && s.Found));

            foreach (var singer in singersUsed.Where(s => s != null && !singersInUse.Contains(s))) {
                try {
                    singer.FreeMemory();
                } catch (Exception e) {
                    Log.Warning(e, "Failed to release memory for singer {Id}", singer.Id);
                }
            }
            singersUsed = singersInUse;
        }
    }
}