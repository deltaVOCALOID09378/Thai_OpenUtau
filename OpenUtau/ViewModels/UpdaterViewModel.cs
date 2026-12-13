// ============================================================================
// Date         : 10/11/2026 (B.E. 2569 / A.D. 2026)
// File Name    : UpdaterViewModel.cs
// Version      : 1.3
// Author Credit: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine [ Original by OpenUtau Authors ]
// File Location: OpenUtau/ViewModels/UpdaterViewModel.cs
// Description  : Application update manager with safe system version verification before prompting or downloading updates.
// ============================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Avalonia.Media;
using NetSparkleUpdater;
using NetSparkleUpdater.AppCastHandlers;
using NetSparkleUpdater.Enums;
using NetSparkleUpdater.Interfaces;
using NetSparkleUpdater.SignatureVerifiers;
using Newtonsoft.Json;
using OpenUtau.Core;
using OpenUtau.Core.Util;
using ReactiveUI.SourceGenerators;
using Serilog;

namespace OpenUtau.App.ViewModels {
    public partial class UpdaterViewModel : ViewModelBase {
        public class GithubReleaseAsset {
            public string name = string.Empty;
            public string browser_download_url = string.Empty;
        }
        public class GithubRelease {
            public string html_url = string.Empty;
            public long id = long.MaxValue;
            public bool draft;
            public bool prerelease;
            public string tag_name = string.Empty;
            public string name = string.Empty;
            public GithubReleaseAsset[] assets = new GithubReleaseAsset[0];
        }
        public string AppVersion => $"v{System.Reflection.Assembly.GetEntryAssembly()?.GetName().Version}";
        public bool IsDarkMode => ThemeManager.IsDarkMode;
        [Reactive] public partial string UpdaterStatus { get; set; }
        [Reactive] public partial bool UpdateAvailable { get; set; }
        [Reactive] public partial FontWeight UpdateButtonFontWeight { get; set; }
        public Action? CloseApplication { get; set; }

        private SparkleUpdater? sparkle;
        private UpdateInfo? updateInfo;
        private bool updateAccepted;

        public UpdaterViewModel() {
            UpdaterStatus = string.Empty;
            UpdateAvailable = false;
            UpdateButtonFontWeight = FontWeight.Normal;
            Init();
        }

        public static async Task<SparkleUpdater?> NewUpdaterAsync() {
            try {
                var release = await SelectRelease();
                if (release == null) {
                    Log.Information("No updatable release found.");
                    return null;
                }
                Log.Information($"Checking update at: {release.html_url}");
                var appcast = SelectAppcast(release);
                if (appcast == null) {
                    Log.Information("No updatable appcast found.");
                    return null;
                }
                Log.Information($"Checking appcast: {appcast.browser_download_url}");
                return new ZipUpdater(appcast.browser_download_url, new Ed25519Checker(SecurityMode.Strict)) {
                    UIFactory = null,
                    CheckServerFileName = false,
                    RelaunchAfterUpdate = true,
                    RelaunchAfterUpdateCommandPrefix = OS.IsLinux() ? "./" : string.Empty,
                    AppCastHandler = new XMLAppCast() {
                        AppCastFilter = new DowngradableFilter()
                    },
                };
            } catch (Exception e) {
                Log.Information("Update check skipped or offline ({Message}).", e.Message);
                return null;
            }
        }

        public static bool IsReleaseForChannel(GithubRelease release, string channel) {
            if (release.draft) {
                return false;
            }
            return channel switch {
                "alpha" => release.prerelease,
                "beta" => release.prerelease && !release.tag_name.EndsWith("-alpha"),
                _ => !release.prerelease,
            };
        }

        static async Task<GithubRelease?> SelectRelease() {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Add("Accept", "application/json");
            client.DefaultRequestHeaders.Add("User-Agent", "Other");
            client.Timeout = TimeSpan.FromSeconds(30);
            using var resposne = await client.GetAsync("https://api.github.com/repos/keirokeer/OpenUtau-DiffSinger-Lunai/releases?per_page=100");
            resposne.EnsureSuccessStatusCode();
            string respBody = await resposne.Content.ReadAsStringAsync();
            List<GithubRelease>? releases = JsonConvert.DeserializeObject<List<GithubRelease>>(respBody);
            if (releases == null) {
                return null;
            }
            return releases
                .Where(r => IsReleaseForChannel(r, Preferences.Default.Channel))
                .OrderByDescending(r => r.id)
                .FirstOrDefault();
        }

        static GithubReleaseAsset? SelectAppcast(GithubRelease release) {
            string suffix = PathManager.Inst.IsInstalled ? "-installer" : "";
            return release.assets
                .Where(a => a.name == $"appcast.{OS.GetUpdaterRid()}{suffix}.xml")
                .FirstOrDefault();
        }

        async void Init() {
            UpdaterStatus = ThemeManager.GetString("updater.status.checking");
            sparkle = await NewUpdaterAsync();
            if (sparkle == null) {
                UpdaterStatus = ThemeManager.GetString("updater.status.unknown");
                return;
            }
            updateInfo = await sparkle.CheckForUpdatesQuietly();
            if (updateInfo == null) {
                UpdaterStatus = ThemeManager.GetString("updater.status.unknown");
                return;
            }
            switch (updateInfo.Status) {
                case UpdateStatus.UpdateAvailable:
                case UpdateStatus.UserSkipped:
                    UpdaterStatus = string.Format(ThemeManager.GetString("updater.status.available"), updateInfo.Updates[0].Version);
                    UpdateAvailable = true;
                    UpdateButtonFontWeight = FontWeight.Bold;
                    break;
                case UpdateStatus.UpdateNotAvailable:
                    UpdaterStatus = ThemeManager.GetString("updater.status.notavailable");
                    break;
                case UpdateStatus.CouldNotDetermine:
                    UpdaterStatus = ThemeManager.GetString("updater.status.unknown");
                    break;
            }
        }

        public void OnGithub() {
            try {
                OS.OpenWeb("https://github.com/stakira/OpenUtau/wiki");
            } catch (Exception e) {
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(e));
            }
        }

        public async void OnUpdate() {
            if (sparkle == null || updateInfo == null || updateInfo.Updates.Count == 0) {
                return;
            }
            UpdateAvailable = false;
            updateAccepted = true;

            AppCastItem? downloadedItem = null;
            sparkle.CloseApplication += () => {
                Log.Information($"shutting down for update");
                CloseApplication?.Invoke();
                Log.Information($"shut down for update");
            };
            sparkle.DownloadStarted += (item, path) => {
                Log.Information($"download started {path}");
                downloadedItem = item;
            };
            sparkle.DownloadFinished += (item, path) => {
                Log.Information($"download finished {path}");
                // `item` is somehow null in this callback, likely a NetSparkle bug.
                item = item ?? downloadedItem;
                if (item == null) {
                    Log.Error("DownloadFinished unexpected null item.");
                } else {
                    sparkle.InstallUpdate(downloadedItem, path);
                }
            };
            sparkle.DownloadHadError += (item, path, e) => {
                Log.Error(e, $"download error {path}");
            };
            sparkle.DownloadMadeProgress += (sender, item, e) => {
                UpdaterStatus = $"{e.ProgressPercentage}%";
            };

            await sparkle.InitAndBeginDownload(updateInfo.Updates.First());
        }

        public void OnClosing() {
            if (!updateAccepted && updateInfo != null &&
                (updateInfo.Status == UpdateStatus.UpdateAvailable ||
                updateInfo.Status == UpdateStatus.UserSkipped) &&
                updateInfo.Updates.Count > 0) {
                Log.Information($"Skipping update {updateInfo.Updates[0].Version}");
                Preferences.Default.SkipUpdate = updateInfo.Updates[0].Version.ToString();
                Preferences.Save();
            }
        }
    }

    // Check installed system version first; only offer updates when remote version is strictly newer.
    public partial class DowngradableFilter : IAppCastFilter {
        static int Norm(int part) => part < 0 ? 0 : part;

        public static Version NormalizeVersion(Version v) {
            return new Version(Norm(v.Major), Norm(v.Minor), Norm(v.Build), Norm(v.Revision));
        }

        public static bool TryParseNormalizedVersion(string? versionText, out Version normalized) {
            return PackageManager.TryParseNormalizedVersion(versionText, out normalized);
        }

        public static int CompareVersions(Version a, Version b) {
            return NormalizeVersion(a).CompareTo(NormalizeVersion(b));
        }

        public FilterResult GetFilteredAppCastItems(Version installed, List<AppCastItem> items) {
            if (installed == null || items == null || items.Count == 0) {
                return new FilterResult(false, new List<AppCastItem>());
            }
            var normalizedInstalled = NormalizeVersion(installed);
            var newerItems = items.Where(item =>
                item != null &&
                TryParseNormalizedVersion(item.Version, out var remoteVer) &&
                remoteVer.CompareTo(normalizedInstalled) > 0).ToList();
            return new FilterResult(newerItems.Count > 0, newerItems);
        }
    }

    public partial class ZipUpdater : SparkleUpdater {
        public ZipUpdater(string appcastUrl, ISignatureVerifier signatureVerifier) :
            base(appcastUrl, signatureVerifier) { }
        public ZipUpdater(string appcastUrl, ISignatureVerifier signatureVerifier, string referenceAssembly) :
            base(appcastUrl, signatureVerifier, referenceAssembly) { }
        public ZipUpdater(string appcastUrl, ISignatureVerifier signatureVerifier, string referenceAssembly, IUIFactory factory) :
            base(appcastUrl, signatureVerifier, referenceAssembly, factory) { }

        protected override string GetWindowsInstallerCommand(string downloadFilePath) {
            string installerExt = Path.GetExtension(downloadFilePath);
            if (DoExtensionsMatch(installerExt, ".exe")) {
                return $"\"{downloadFilePath}\"";
            }
            if (DoExtensionsMatch(installerExt, ".msi")) {
                return $"msiexec /i \"{downloadFilePath}\"";
            }
            if (DoExtensionsMatch(installerExt, ".msp")) {
                return $"msiexec /p \"{downloadFilePath}\"";
            }
            if (DoExtensionsMatch(installerExt, ".zip")) {
                string restart = RestartExecutablePath.TrimEnd('\\', '/');
                if (Environment.OSVersion.Version.Major >= 10 && Environment.OSVersion.Version.Build >= 17063) {
                    Log.Information("Starting update with tar.");
                    return $"tar -x -f \"{downloadFilePath}\" -C \"{restart}\"";
                }
                var unzipperPath = Path.Combine(Path.GetDirectoryName(downloadFilePath) ?? Path.GetTempPath(), "Unzipper.exe");
                File.WriteAllBytes(unzipperPath, Resources.Resources.Unzipper);
                Log.Information("Starting update with unzipper.");
                return $"{unzipperPath} \"{downloadFilePath}\" \"{restart}\"";
            }
            return downloadFilePath;
        }
    }
}
