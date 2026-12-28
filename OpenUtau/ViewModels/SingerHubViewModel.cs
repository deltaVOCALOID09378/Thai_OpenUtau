// ============================================================================
// Date         : 20/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : SingerHubViewModel.cs
// Version      : 1.3
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by DELTA SYNTH ]
// File Location: OpenUtau/ViewModels/SingerHubViewModel.cs
// Description  : Lobby & Dialog Singer Hub ViewModel with deduplicated DELTA SYNTH registry, parallel remote fetch, FileSystemSafety-guarded concurrent thumbnail decoding, rich metadata badges, and local singer visibility.
// ============================================================================

#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenUtau.Core;
using OpenUtau.Core.SingerHub;
using OpenUtau.Core.Util;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace OpenUtau.App.ViewModels {

    public sealed class VersionStatusSegment {
        public string Text { get; init; } = string.Empty;
        public bool Bold { get; init; }
        public FontWeight SegmentFontWeight => Bold ? FontWeight.Bold : FontWeight.Normal;
    }

    public partial class SingerHubRowViewModel : ViewModelBase {
        public const string SingersBaseUrl = "https://lunaiproject.github.io/singers/";
        public const string UfrVoicebankBaseUrl = "https://utaufrance.com/voicebank/";

        static readonly IBrush DiffSingerBadgeBg = new SolidColorBrush(Color.Parse("#1C314D"));
        static readonly IBrush DiffSingerBadgeFg = new SolidColorBrush(Color.Parse("#93C5FD"));
        static readonly IBrush UtauBadgeBg = new SolidColorBrush(Color.Parse("#312545"));
        static readonly IBrush UtauBadgeFg = new SolidColorBrush(Color.Parse("#D8B4FE"));

        static readonly IBrush StatusUpdateBg = new SolidColorBrush(Color.Parse("#452A08"));
        static readonly IBrush StatusUpdateFg = new SolidColorBrush(Color.Parse("#FCD34D"));
        static readonly IBrush StatusInstalledBg = new SolidColorBrush(Color.Parse("#0F3524"));
        static readonly IBrush StatusInstalledFg = new SolidColorBrush(Color.Parse("#6EE7B7"));
        static readonly IBrush StatusPrivateBg = new SolidColorBrush(Color.Parse("#3B1C24"));
        static readonly IBrush StatusPrivateFg = new SolidColorBrush(Color.Parse("#FDA4AF"));
        static readonly IBrush StatusUnreleasedBg = new SolidColorBrush(Color.Parse("#232A3B"));
        static readonly IBrush StatusUnreleasedFg = new SolidColorBrush(Color.Parse("#CBD5E1"));
        static readonly IBrush StatusAvailableBg = new SolidColorBrush(Color.Parse("#2B2B2B"));
        static readonly IBrush StatusAvailableFg = new SolidColorBrush(Color.Parse("#C4C4C4"));

        static readonly IBrush DotInstalledBrush = new SolidColorBrush(Color.Parse("#22C55E"));
        static readonly IBrush DotUpdateBrush = new SolidColorBrush(Color.Parse("#F59E0B"));

        static readonly IBrush[] AvatarFallbackPalette = {
            new SolidColorBrush(Color.Parse("#3B1B18")),
            new SolidColorBrush(Color.Parse("#1D2E45")),
            new SolidColorBrush(Color.Parse("#2B213D")),
            new SolidColorBrush(Color.Parse("#19342B")),
            new SolidColorBrush(Color.Parse("#382A16")),
            new SolidColorBrush(Color.Parse("#2C2630")),
        };

        public SingerHubEntry? Registry { get; }
        public string Name { get; }
        public string NameTh { get; }
        public string Version { get; }
        public string Host { get; }
        public bool IsLunai { get; }
        public bool IsDeltaSynth => string.Equals(Host, "delta", StringComparison.OrdinalIgnoreCase) || string.Equals(Host, "deltasynth", StringComparison.OrdinalIgnoreCase);
        public string GroupType { get; } = string.Empty;
        public string Engine { get; } = string.Empty;
        public string Genre { get; } = string.Empty;
        public string Voicer { get; } = string.Empty;

        public bool IsPrivate => IsDeltaSynth && (
            string.Equals(GroupType, "Collaboration", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(GroupType, "The Drawer Kingdom", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(GroupType, "The DELTA SYNTH Partner", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(GroupType, "TYU Project", StringComparison.OrdinalIgnoreCase));
        public bool IsUnreleased => IsDeltaSynth && !IsPrivate && (
            string.IsNullOrEmpty(Registry?.DownloadUrl) ||
            string.Equals(Registry?.DownloadUrl?.Trim(), "none", StringComparison.OrdinalIgnoreCase));

        public string IconUrl { get; }
        public string IconFallbackUrl { get; }
        public string PageUrl { get; }
        public string Company { get; }
        public string TosUrl { get; }
        public string TypeDisplay { get; }
        public string Initials { get; }
        public IBrush AvatarFallbackBrush { get; }
        public IBrush TypeBadgeBackground => string.Equals(TypeDisplay, "DiffSinger", StringComparison.OrdinalIgnoreCase) ? DiffSingerBadgeBg : UtauBadgeBg;
        public IBrush TypeBadgeForeground => string.Equals(TypeDisplay, "DiffSinger", StringComparison.OrdinalIgnoreCase) ? DiffSingerBadgeFg : UtauBadgeFg;

        [Reactive] public partial Bitmap? IconBitmap { get; set; }
        [Reactive] public partial bool IsInstalled { get; set; }
        [Reactive] public partial string InstalledVersion { get; set; } = string.Empty;
        [Reactive] public partial string FolderPath { get; set; } = string.Empty;

        public bool HasIcon => IconBitmap != null;
        public bool HasPageLink => !string.IsNullOrEmpty(PageUrl);
        public bool HasCompany => !string.IsNullOrEmpty(Company);
        public bool HasRegistry => Registry != null;
        public bool CanOpenFolder => IsInstalled && !string.IsNullOrWhiteSpace(FolderPath);

        public string MetadataSubtitle {
            get {
                var parts = new List<string>(3);
                if (!string.IsNullOrWhiteSpace(Engine)) {
                    parts.Add(Engine);
                }
                if (!string.IsNullOrWhiteSpace(Genre)) {
                    parts.Add(Genre);
                } else if (!string.IsNullOrWhiteSpace(Voicer)) {
                    parts.Add(Voicer);
                }
                return string.Join(" • ", parts);
            }
        }
        public bool HasMetadataSubtitle => !string.IsNullOrEmpty(MetadataSubtitle);

        public bool CanInstall => !IsPrivate && !IsUnreleased && HasRegistry && HasDownloadUrl && (!IsInstalled || SingerHubClient.CompareVersions(InstalledVersion, Version) < 0);
        public string PrimaryActionText => IsNewVersionAvailable
            ? ThemeManager.GetString("lunai.update")
            : ThemeManager.GetString("lunai.install");

        bool HasDownloadUrl {
            get {
                if (Registry == null) return false;
                var url = (Registry.DownloadUrl ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(url) || url.Equals("none", StringComparison.OrdinalIgnoreCase)) return false;
                if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
                return string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
            }
        }

        public bool IsNewVersionAvailable => IsInstalled && HasRegistry && !string.IsNullOrEmpty(InstalledVersion) && !string.IsNullOrEmpty(Version) && SingerHubClient.CompareVersions(InstalledVersion, Version) < 0;

        public bool ShowAvatarStatusDot => IsInstalled;
        public IBrush AvatarStatusDotBrush => IsNewVersionAvailable ? DotUpdateBrush : DotInstalledBrush;

        public string StatusBadgeText {
            get {
                if (IsNewVersionAvailable) return ThemeManager.GetString("lunai.outdated");
                if (IsInstalled) return ThemeManager.GetString("lunai.installed");
                if (IsPrivate) return ThemeManager.GetString("lunai.private");
                if (IsUnreleased) return ThemeManager.GetString("lunai.unreleased");
                return ThemeManager.GetString("lunai.notinstalled");
            }
        }

        public IBrush StatusBadgeBackground {
            get {
                if (IsNewVersionAvailable) return StatusUpdateBg;
                if (IsInstalled) return StatusInstalledBg;
                if (IsPrivate) return StatusPrivateBg;
                if (IsUnreleased) return StatusUnreleasedBg;
                return StatusAvailableBg;
            }
        }

        public IBrush StatusBadgeForeground {
            get {
                if (IsNewVersionAvailable) return StatusUpdateFg;
                if (IsInstalled) return StatusInstalledFg;
                if (IsPrivate) return StatusPrivateFg;
                if (IsUnreleased) return StatusUnreleasedFg;
                return StatusAvailableFg;
            }
        }

        static string Ver(string? v) => string.IsNullOrEmpty(v) ? ThemeManager.GetString("lunai.unknownversion") : "v" + v;

        static string BuildInitials(string name) {
            if (string.IsNullOrWhiteSpace(name)) {
                return "?";
            }
            string clean = name.Split('(')[0].Trim();
            if (string.IsNullOrEmpty(clean)) {
                clean = name.Trim();
            }
            var tokens = clean.Split(new[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length >= 2) {
                return $"{char.ToUpperInvariant(tokens[0][0])}{char.ToUpperInvariant(tokens[1][0])}";
            }
            return clean.Length >= 2
                ? clean.Substring(0, 2).ToUpperInvariant()
                : clean.ToUpperInvariant();
        }

        static IBrush PickAvatarBrush(string name, bool isDeltaSynth) {
            if (isDeltaSynth) {
                return AvatarFallbackPalette[0];
            }
            int hash = 0;
            foreach (char c in name) {
                hash = unchecked((hash * 31) + c);
            }
            int idx = (hash & 0x7FFFFFFF) % AvatarFallbackPalette.Length;
            return AvatarFallbackPalette[idx];
        }

        public IEnumerable<VersionStatusSegment> VersionStatusSegments {
            get {
                var list = new List<VersionStatusSegment>();
                if (IsDeltaSynth) {
                    if (IsPrivate) {
                        list.Add(new VersionStatusSegment {
                            Text = ThemeManager.GetString("lunai.deltasynth.private.terms") + Environment.NewLine + ThemeManager.GetString("lunai.deltasynth.private.contact"),
                            Bold = false
                        });
                        if (IsInstalled) {
                            list.Add(new VersionStatusSegment {
                                Text = Environment.NewLine + "[" + ThemeManager.GetString("lunai.installed") + ": " + Ver(InstalledVersion) + "]",
                                Bold = true
                            });
                        }
                        return list;
                    } else if (IsUnreleased) {
                        list.Add(new VersionStatusSegment {
                            Text = ThemeManager.GetString("lunai.deltasynth.unreleased"),
                            Bold = false
                        });
                        if (IsInstalled) {
                            list.Add(new VersionStatusSegment {
                                Text = Environment.NewLine + "[" + ThemeManager.GetString("lunai.installed") + ": " + Ver(InstalledVersion) + "]",
                                Bold = true
                            });
                        }
                        return list;
                    }
                }

                if (HasRegistry) {
                    var latestVer = Ver(Version);
                    if (!IsInstalled) {
                        list.Add(new VersionStatusSegment { Text = ThemeManager.GetString("lunai.latest") + ": ", Bold = false });
                        list.Add(new VersionStatusSegment { Text = latestVer, Bold = true });
                    } else if (IsNewVersionAvailable) {
                        var instVer = Ver(InstalledVersion);
                        list.Add(new VersionStatusSegment { Text = instVer, Bold = true });
                        list.Add(new VersionStatusSegment { Text = " → ", Bold = false });
                        list.Add(new VersionStatusSegment { Text = latestVer, Bold = true });
                    } else {
                        list.Add(new VersionStatusSegment { Text = ThemeManager.GetString("lunai.uptodate") + " (", Bold = false });
                        list.Add(new VersionStatusSegment { Text = latestVer, Bold = true });
                        list.Add(new VersionStatusSegment { Text = ")", Bold = false });
                    }
                } else if (IsInstalled) {
                    list.Add(new VersionStatusSegment { Text = ThemeManager.GetString("lunai.installed") + ": ", Bold = false });
                    list.Add(new VersionStatusSegment { Text = Ver(InstalledVersion), Bold = true });
                }
                return list;
            }
        }

        public SingerHubRowViewModel(SingerHubEntry entry) {
            Registry = entry;
            Name = entry.Name?.Trim() ?? string.Empty;
            NameTh = entry.NameTh?.Trim() ?? string.Empty;
            Version = entry.Version?.Trim() ?? string.Empty;
            Host = (entry.Host ?? "lunai").Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(Host)) Host = "lunai";
            IsLunai = Host == "lunai";
            GroupType = (entry.GroupType ?? string.Empty).Trim();
            Engine = (entry.Engine ?? string.Empty).Trim();
            Genre = (entry.Genre ?? string.Empty).Trim();
            Voicer = (entry.Voicer ?? string.Empty).Trim();
            var code = (entry.Code ?? string.Empty).Trim();
            var codeLower = code.ToLowerInvariant();
            var icon = (entry.Icon ?? string.Empty).Trim();

            if (Host == "ufr") {
                PageUrl = string.IsNullOrEmpty(code) ? string.Empty : (UfrVoicebankBaseUrl + codeLower + "/");
                IconUrl = icon;
                IconFallbackUrl = string.Empty;
            } else if (Host == "brapa") {
                IconUrl = icon;
                IconFallbackUrl = string.Empty;
                var page = (entry.Tos ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(page) || page.Equals("none", StringComparison.OrdinalIgnoreCase)) {
                    PageUrl = "https://www.teambrapa.com.br/";
                } else {
                    PageUrl = page;
                }
            } else if (Host == "delta" || Host == "deltasynth") {
                var page = (entry.Tos ?? string.Empty).Trim();
                PageUrl = (!string.IsNullOrEmpty(page) && !page.Equals("none", StringComparison.OrdinalIgnoreCase)) ? page : "https://deltasynth.com";
                IconUrl = icon;
                IconFallbackUrl = string.Empty;
            } else {
                if (!string.IsNullOrEmpty(codeLower)) {
                    var singerBase = SingersBaseUrl + codeLower + "/";
                    IconUrl = singerBase + "iconou.png";
                    IconFallbackUrl = singerBase + "icon.png";
                    PageUrl = singerBase;
                } else {
                    IconUrl = string.Empty;
                    IconFallbackUrl = string.Empty;
                    PageUrl = string.Empty;
                }
            }

            Company = string.IsNullOrWhiteSpace(entry.Company)
                ? (Host == "ufr"
                    ? "Utau French Resources"
                    : Host == "brapa"
                        ? "Team Brapa"
                        : (Host == "delta" || Host == "deltasynth")
                            ? "DELTA SYNTH"
                            : "LUNAI Project")
                : entry.Company.Trim();
            var tos = (entry.Tos ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(tos) || tos.Equals("none", StringComparison.OrdinalIgnoreCase)) {
                TosUrl = Host == "lunai" ? "https://lunaiproject.github.io/termsofuse" : (Host == "delta" || Host == "deltasynth" ? "https://deltasynth.com/termsofuse" : string.Empty);
            } else {
                TosUrl = tos;
            }
            var rawType = (entry.Type ?? string.Empty).Trim();
            TypeDisplay = rawType.Equals("utau", StringComparison.OrdinalIgnoreCase) ? "UTAU" : "DiffSinger";
            Initials = BuildInitials(Name);
            AvatarFallbackBrush = PickAvatarBrush(Name, IsDeltaSynth);

            this.WhenAnyValue(x => x.IconBitmap)
                .Subscribe(_ => this.RaisePropertyChanged(nameof(HasIcon)));

            this.WhenAnyValue(x => x.IsInstalled, x => x.InstalledVersion, x => x.Version, x => x.FolderPath)
                .Subscribe(_ => {
                    this.RaisePropertyChanged(nameof(CanInstall));
                    this.RaisePropertyChanged(nameof(CanOpenFolder));
                    this.RaisePropertyChanged(nameof(PrimaryActionText));
                    this.RaisePropertyChanged(nameof(IsNewVersionAvailable));
                    this.RaisePropertyChanged(nameof(ShowAvatarStatusDot));
                    this.RaisePropertyChanged(nameof(AvatarStatusDotBrush));
                    this.RaisePropertyChanged(nameof(StatusBadgeText));
                    this.RaisePropertyChanged(nameof(StatusBadgeBackground));
                    this.RaisePropertyChanged(nameof(StatusBadgeForeground));
                    this.RaisePropertyChanged(nameof(VersionStatusSegments));
                });
        }

        public SingerHubRowViewModel(string name, string version, string folderPath, bool isLunai) {
            Registry = null;
            Name = name;
            NameTh = string.Empty;
            Version = version;
            Host = string.Empty;
            IsLunai = isLunai;
            GroupType = string.Empty;
            IconUrl = string.Empty;
            IconFallbackUrl = string.Empty;
            PageUrl = string.Empty;
            Company = "Local Voicebank";
            TosUrl = isLunai ? "https://lunaiproject.github.io/termsofuse" : string.Empty;
            TypeDisplay = isLunai ? "DiffSinger" : "UTAU";
            Initials = BuildInitials(Name);
            AvatarFallbackBrush = PickAvatarBrush(Name, false);
            FolderPath = folderPath;
            IsInstalled = true;
            InstalledVersion = version;

            this.WhenAnyValue(x => x.IconBitmap)
                .Subscribe(_ => this.RaisePropertyChanged(nameof(HasIcon)));
        }

        public void SetInstalled(string installedVersion, string folderPath) {
            IsInstalled = true;
            InstalledVersion = installedVersion;
            FolderPath = folderPath;
            this.RaisePropertyChanged(nameof(CanInstall));
            this.RaisePropertyChanged(nameof(CanOpenFolder));
            this.RaisePropertyChanged(nameof(PrimaryActionText));
            this.RaisePropertyChanged(nameof(IsNewVersionAvailable));
            this.RaisePropertyChanged(nameof(ShowAvatarStatusDot));
            this.RaisePropertyChanged(nameof(AvatarStatusDotBrush));
            this.RaisePropertyChanged(nameof(StatusBadgeText));
            this.RaisePropertyChanged(nameof(StatusBadgeBackground));
            this.RaisePropertyChanged(nameof(StatusBadgeForeground));
            this.RaisePropertyChanged(nameof(VersionStatusSegments));
        }
    }

    public sealed class SingerHubSectionViewModel {
        public string Header { get; init; } = string.Empty;
        public List<SingerHubRowViewModel> Rows { get; init; } = new List<SingerHubRowViewModel>();
        public int Count => Rows.Count;
        public IBrush AccentBrush { get; init; } = new SolidColorBrush(Color.Parse("#CC2200"));
    }

    public partial class SingerHubViewModel : ViewModelBase {
        static readonly IBrush SectionUpdateAccent = new SolidColorBrush(Color.Parse("#F59E0B"));
        static readonly IBrush SectionInstalledAccent = new SolidColorBrush(Color.Parse("#22C55E"));
        static readonly IBrush SectionAvailableAccent = new SolidColorBrush(Color.Parse("#CC2200"));

        static readonly HttpClient SharedIconHttpClient = CreateIconHttpClient();

        readonly SingerHubClient client = new SingerHubClient();
        readonly ConcurrentDictionary<string, Bitmap> iconCache = new ConcurrentDictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        CancellationTokenSource? iconLoadCts;

        public ObservableCollection<SingerHubRowViewModel> Rows { get; } = new ObservableCollection<SingerHubRowViewModel>();
        public ObservableCollection<SingerHubRowViewModel> FilteredRows { get; } = new ObservableCollection<SingerHubRowViewModel>();
        public ObservableCollection<SingerHubSectionViewModel> Sections { get; } = new ObservableCollection<SingerHubSectionViewModel>();

        [Reactive] public partial string Status { get; set; } = string.Empty;
        [Reactive] public partial string SearchText { get; set; } = string.Empty;
        [Reactive] public partial int SelectedTabIndex { get; set; }
        [Reactive] public partial bool IsLoading { get; set; }
        [Reactive] public partial int TotalVisibleCount { get; set; }
        [Reactive] public partial int InstalledCount { get; set; }
        [Reactive] public partial bool IsEmpty { get; set; }

        public ReactiveCommand<RxVoid, RxVoid> RefreshCommand { get; }
        public ReactiveCommand<SingerHubRowViewModel, RxVoid> InstallOrUpdateCommand { get; }
        public ReactiveCommand<SingerHubRowViewModel, RxVoid> UninstallCommand { get; }

        static HttpClient CreateIconHttpClient() {
            var http = new HttpClient {
                Timeout = TimeSpan.FromSeconds(8),
            };
            http.DefaultRequestHeaders.Add("User-Agent", "OpenUtau-LUNAI");
            return http;
        }

        public SingerHubViewModel() {
            RefreshCommand = ReactiveCommand.CreateFromTask(RefreshAsync);
            InstallOrUpdateCommand = ReactiveCommand.CreateFromTask<SingerHubRowViewModel>(InstallOrUpdateAsync);
            UninstallCommand = ReactiveCommand.CreateFromTask<SingerHubRowViewModel>(UninstallAsync);
            this.WhenAnyValue(x => x.SearchText, x => x.SelectedTabIndex).Subscribe(_ => ApplyFilter());
            Dispatcher.UIThread.Post(() => _ = RefreshAsync(), DispatcherPriority.Background);
        }

        void ApplyFilter() {
            var q = Rows.AsEnumerable();
            if (SelectedTabIndex == 0) q = q.Where(r => r.HasRegistry || r.IsInstalled);
            else if (SelectedTabIndex == 1) q = q.Where(r => r.Host == "lunai");
            else if (SelectedTabIndex == 2) q = q.Where(r => r.Host == "ufr");
            else if (SelectedTabIndex == 3) q = q.Where(r => r.Host == "brapa");
            else if (SelectedTabIndex == 4) q = q.Where(r => r.IsDeltaSynth);

            if (!string.IsNullOrWhiteSpace(SearchText)) {
                string term = SearchText.Trim();
                q = q.Where(r =>
                    (r.Name ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (r.NameTh ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (r.Company ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (r.Engine ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (r.Genre ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (r.Voicer ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    (r.TypeDisplay ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase));
            }
            var list = q.ToList();

            FilteredRows.Clear();
            foreach (var r in list) FilteredRows.Add(r);

            var updates = list.Where(r => r.IsNewVersionAvailable).ToList();
            var installed = list.Where(r => r.IsInstalled && !r.IsNewVersionAvailable).ToList();
            var notInstalled = list.Where(r => !r.IsInstalled).ToList();

            Sections.Clear();
            if (updates.Count > 0) {
                Sections.Add(new SingerHubSectionViewModel {
                    Header = ThemeManager.GetString("lunai.section.updatesavailable"),
                    Rows = updates,
                    AccentBrush = SectionUpdateAccent,
                });
            }
            if (installed.Count > 0) {
                Sections.Add(new SingerHubSectionViewModel {
                    Header = ThemeManager.GetString("lunai.section.installed"),
                    Rows = installed,
                    AccentBrush = SectionInstalledAccent,
                });
            }
            if (notInstalled.Count > 0) {
                Sections.Add(new SingerHubSectionViewModel {
                    Header = ThemeManager.GetString("lunai.section.notinstalled"),
                    Rows = notInstalled,
                    AccentBrush = SectionAvailableAccent,
                });
            }

            TotalVisibleCount = list.Count;
            InstalledCount = Rows.Count(r => r.IsInstalled);
            IsEmpty = !IsLoading && list.Count == 0;
        }

        static string NormalizeName(string s) => (s ?? string.Empty).Trim();

        static Bitmap? TryDecodeLocalThumbnail(string filePath) {
            if (string.IsNullOrWhiteSpace(filePath) || !FileSystemSafety.IsReadableLocalFile(filePath)) {
                return null;
            }
            try {
                using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                return Bitmap.DecodeToWidth(fs, 128, BitmapInterpolationMode.MediumQuality);
            } catch (Exception ex) {
                Serilog.Log.Debug(ex, "[SingerHubViewModel] Failed to decode local thumbnail: {Path}", filePath);
                return null;
            }
        }

        async Task LoadIconsAsync(IReadOnlyList<SingerHubRowViewModel> rows, CancellationToken ct) {
            using var gate = new SemaphoreSlim(6, 6);
            var tasks = rows.Select(async row => {
                if (ct.IsCancellationRequested) {
                    return;
                }
                await gate.WaitAsync(ct).ConfigureAwait(false);
                try {
                    if (ct.IsCancellationRequested) {
                        return;
                    }

                    // 1. Check in-memory cache first.
                    Bitmap? cachedBitmap = null;
                    foreach (var url in IconUrlsFor(row)) {
                        if (iconCache.TryGetValue(url, out var cached)) {
                            cachedBitmap = cached;
                            break;
                        }
                    }
                    if (cachedBitmap != null) {
                        await Dispatcher.UIThread.InvokeAsync(() => row.IconBitmap = cachedBitmap);
                        return;
                    }

                    // 2. Resolve local avatar image (profile cache or voicebank folder) with cloud-placeholder guard.
                    if (row.IsDeltaSynth || row.IsInstalled) {
                        var localAvatar = DeltaSingerProfileResolver.ResolveAvatar(row.Name, row.FolderPath, null);
                        if (string.IsNullOrEmpty(localAvatar)) {
                            var rawName = row.Name.Split('(')[0].Trim();
                            localAvatar = DeltaSingerProfileResolver.FindMatchingProfileImage(rawName);
                        }
                        if (!string.IsNullOrEmpty(localAvatar)) {
                            if (iconCache.TryGetValue(localAvatar, out var cachedLocal)) {
                                await Dispatcher.UIThread.InvokeAsync(() => row.IconBitmap = cachedLocal);
                                return;
                            }
                            var bmp = TryDecodeLocalThumbnail(localAvatar);
                            if (bmp != null) {
                                iconCache[localAvatar] = bmp;
                                if (!string.IsNullOrEmpty(row.IconUrl)) {
                                    iconCache[row.IconUrl] = bmp;
                                }
                                await Dispatcher.UIThread.InvokeAsync(() => row.IconBitmap = bmp);
                                return;
                            }
                        }
                    }

                    // 3. Check if IconUrl resolves to a readable local file directly.
                    foreach (var url in IconUrlsFor(row)) {
                        string? localPath = null;
                        if (FileSystemSafety.IsReadableLocalFile(url)) {
                            localPath = url;
                        } else if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.IsFile && FileSystemSafety.IsReadableLocalFile(uri.LocalPath)) {
                            localPath = uri.LocalPath;
                        }
                        if (!string.IsNullOrEmpty(localPath)) {
                            var bmp = TryDecodeLocalThumbnail(localPath);
                            if (bmp != null) {
                                iconCache[url] = bmp;
                                await Dispatcher.UIThread.InvokeAsync(() => row.IconBitmap = bmp);
                                return;
                            }
                        }
                    }

                    // 4. Download remote avatar over HTTP/HTTPS and decode thumbnail off the UI thread.
                    byte[]? bytes = null;
                    string? loadedUrl = null;
                    foreach (var url in IconUrlsFor(row)) {
                        if (ct.IsCancellationRequested) {
                            return;
                        }
                        if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                            !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) {
                            continue;
                        }
                        try {
                            using var response = await SharedIconHttpClient.GetAsync(url, ct).ConfigureAwait(false);
                            if (!response.IsSuccessStatusCode) {
                                continue;
                            }
                            bytes = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
                            loadedUrl = url;
                            break;
                        } catch (Exception ex) {
                            Serilog.Log.Debug(ex, "[SingerHubViewModel] Avatar download failed for {Url}; trying fallback.", url);
                        }
                    }
                    if (bytes == null || loadedUrl == null || ct.IsCancellationRequested) {
                        return;
                    }

                    Bitmap? remoteBmp = null;
                    try {
                        using var ms = new MemoryStream(bytes);
                        remoteBmp = Bitmap.DecodeToWidth(ms, 128, BitmapInterpolationMode.MediumQuality);
                    } catch (Exception ex) {
                        Serilog.Log.Debug(ex, "[SingerHubViewModel] Failed to decode remote avatar from {Url}.", loadedUrl);
                        return;
                    }
                    if (remoteBmp != null && !ct.IsCancellationRequested) {
                        iconCache[loadedUrl] = remoteBmp;
                        await Dispatcher.UIThread.InvokeAsync(() => row.IconBitmap = remoteBmp);
                    } else {
                        remoteBmp?.Dispose();
                    }
                } catch (Exception ex) {
                    Serilog.Log.Debug(ex, "[SingerHubViewModel] Non-critical avatar load error for {Name}.", row.Name);
                } finally {
                    gate.Release();
                }
            });

            try {
                await Task.WhenAll(tasks).ConfigureAwait(false);
            } catch (OperationCanceledException) {
            }
        }

        static IEnumerable<string> IconUrlsFor(SingerHubRowViewModel row) {
            if (!string.IsNullOrEmpty(row.IconUrl)) {
                yield return row.IconUrl;
            }
            if (!string.IsNullOrEmpty(row.IconFallbackUrl)
                && !string.Equals(row.IconFallbackUrl, row.IconUrl, StringComparison.OrdinalIgnoreCase)) {
                yield return row.IconFallbackUrl;
            }
        }

        async Task<List<SingerHubEntry>> FetchRegistrySafeAsync(string? registryUrl = null) {
            try {
                return await client.FetchRegistryAsync(registryUrl).ConfigureAwait(false);
            } catch (Exception e) {
                Serilog.Log.Information("Singer Hub registry unavailable from {Url} ({Message})", registryUrl ?? SingerHubClient.DefaultRegistryUrl, e.Message);
                return new List<SingerHubEntry>();
            }
        }

        public async Task RefreshAsync() {
            IsLoading = true;
            IsEmpty = false;
            try {
                Status = ThemeManager.GetString("lunai.status.fetching");

                // Fetch remote registries concurrently so offline or slow endpoints never compound latency.
                var defaultTask = FetchRegistrySafeAsync();
                var ufrTask = FetchRegistrySafeAsync("https://utaufrance.com/ufr-pack/singers.json");
                var brapaTask = FetchRegistrySafeAsync("https://www.teambrapa.com.br/singers.json");
                var deltaList = DeltaSynthSingerRegistry.GetOfficialEntries();

                await Task.WhenAll(defaultTask, ufrTask, brapaTask);

                var rawRegistry = deltaList
                    .Concat(defaultTask.Result)
                    .Concat(ufrTask.Result)
                    .Concat(brapaTask.Result);

                // Deduplicate entries by (host, code/name) so no singer appears twice.
                var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var registry = new List<SingerHubEntry>();
                foreach (var entry in rawRegistry) {
                    string host = (entry.Host ?? "lunai").Trim();
                    string idKey = !string.IsNullOrWhiteSpace(entry.Code) ? entry.Code.Trim() : NormalizeName(entry.Name);
                    string dedupeKey = $"{host}:{idKey}";
                    if (seenKeys.Add(dedupeKey)) {
                        registry.Add(entry);
                    }
                }

                Status = ThemeManager.GetString("lunai.status.listing");
                var installed = await client.GetInstalledAsync(registry);

                var installedByName = installed
                    .GroupBy(i => NormalizeName(i.DisplayName), StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(
                        g => g.Key,
                        g => g.OrderByDescending(x => x.Version, Comparer<string>.Create((a, b) => SingerHubClient.CompareVersions(a, b))).First(),
                        StringComparer.OrdinalIgnoreCase);

                var rows = new List<SingerHubRowViewModel>(registry.Count + installedByName.Count);

                foreach (var entry in registry) {
                    var row = new SingerHubRowViewModel(entry);
                    var key = NormalizeName(entry.Name);
                    if (installedByName.TryGetValue(key, out var info)) {
                        row.SetInstalled(info.Version, info.FolderPath);
                        installedByName.Remove(key);
                    }
                    if (!row.IsInstalled && !string.IsNullOrWhiteSpace(entry.Code) && installedByName.TryGetValue(NormalizeName(entry.Code), out var codeInfo)) {
                        row.SetInstalled(codeInfo.Version, codeInfo.FolderPath);
                        installedByName.Remove(NormalizeName(entry.Code));
                    }
                    if (!row.IsInstalled && row.IsDeltaSynth) {
                        var rawName = entry.Name.Split('(')[0].Trim();
                        if (installedByName.TryGetValue(NormalizeName(rawName), out var rawInfo)) {
                            row.SetInstalled(rawInfo.Version, rawInfo.FolderPath);
                            installedByName.Remove(NormalizeName(rawName));
                        }
                    }
                    rows.Add(row);
                }

                foreach (var info in installedByName.Values) {
                    var row = new SingerHubRowViewModel(info.DisplayName, info.Version, info.FolderPath, false);
                    rows.Add(row);
                }

                var ordered = rows
                    .OrderBy(r => {
                        if (r.IsInstalled && r.IsNewVersionAvailable) return 0;
                        if (r.IsInstalled) return 1;
                        return 2;
                    })
                    .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                Rows.Clear();
                foreach (var r in ordered) Rows.Add(r);

                IsLoading = false;
                ApplyFilter();

                var prevCts = iconLoadCts;
                iconLoadCts = new CancellationTokenSource();
                prevCts?.Cancel();
                prevCts?.Dispose();
                _ = LoadIconsAsync(ordered, iconLoadCts.Token);

                var hadRemote = defaultTask.Result.Count > 0 || ufrTask.Result.Count > 0 || brapaTask.Result.Count > 0;
                Status = (hadRemote || registry.Count > 0)
                    ? ThemeManager.GetString("lunai.status.ready")
                    : ThemeManager.GetString("lunai.status.offline");
            } catch (Exception e) {
                IsLoading = false;
                Status = ThemeManager.GetString("lunai.status.error");
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(e));
            }
        }

        public async Task InstallOrUpdateAsync(SingerHubRowViewModel row) {
            if (row.Registry == null) {
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(new InvalidOperationException("No registry entry.")));
                return;
            }
            if (!row.CanInstall) return;
            try {
                var baseStatus = string.Format(ThemeManager.GetString("lunai.status.installing"), row.Name);
                Status = baseStatus;
                var progress = new Progress<int>(p => Status = $"{baseStatus} ({p}%)");
                var existingPath = row.IsInstalled && !string.IsNullOrEmpty(row.FolderPath) ? row.FolderPath : null;
                await client.InstallOrUpdateAsync(row.Registry.DownloadUrl, existingPath, row.Host, progress);
                await Dispatcher.UIThread.InvokeAsync(() => SingerManager.Inst.SearchAllSingers());
                await RefreshAsync();
                Status = ThemeManager.GetString("lunai.status.installfinished");
            } catch (Exception e) {
                Status = ThemeManager.GetString("lunai.status.installfailed");
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(e));
            }
        }

        public async Task UninstallAsync(SingerHubRowViewModel row) {
            if (!row.IsInstalled) return;
            try {
                Status = string.Format(ThemeManager.GetString("lunai.status.uninstalling"), row.Name);
                await client.UninstallAsync(row.FolderPath);
                await Dispatcher.UIThread.InvokeAsync(() => SingerManager.Inst.SearchAllSingers());
                await RefreshAsync();
                Status = ThemeManager.GetString("lunai.status.uninstallfinished");
            } catch (Exception e) {
                Status = ThemeManager.GetString("lunai.status.uninstallfailed");
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(e));
            }
        }
    }
}
