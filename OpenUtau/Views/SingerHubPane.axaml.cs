// ============================================================================
// Date         : 15/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : SingerHubPane.axaml.cs
// Version      : 1.2
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau/Views/SingerHubPane.axaml.cs
// Description  : Code-behind for Lobby & Dialog SingerHubPane with Install/Update confirmation prompts, safe website launcher, and local voicebank folder launcher.
// ============================================================================

using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenUtau.App.Controls;
using OpenUtau.App.ViewModels;
using OpenUtau.Core;
using OpenUtau.Core.Util;
using ReactiveUI;

namespace OpenUtau.App.Views {
    public partial class SingerHubPane : UserControl {
        int scrollStyleApplyGeneration;

        public SingerHubPane() {
            InitializeComponent();
            AttachedToVisualTree += (_, _) => ScheduleApplyScrollStyle();
            DetachedFromVisualTree += (_, _) => scrollStyleApplyGeneration++;
            MessageBus.Current.Listen<ScrollbarsStyleChangedEvent>()
                .Subscribe(_ => ScheduleApplyScrollStyle());
        }

        void ScheduleApplyScrollStyle() {
            if (!WorkspaceScrollbarHelper.IsInVisualTree(this)) {
                return;
            }
            int generation = ++scrollStyleApplyGeneration;
            Dispatcher.UIThread.Post(() => {
                if (generation != scrollStyleApplyGeneration || !WorkspaceScrollbarHelper.IsInVisualTree(this)) {
                    return;
                }
                ApplyScrollStyle();
            }, DispatcherPriority.Loaded);
        }

        void ApplyScrollStyle() {
            if (!WorkspaceScrollbarHelper.IsInVisualTree(this)) {
                return;
            }
            bool classic = WorkspaceScrollbarHelper.UseClassicScrollbars;
            WorkspaceScrollbarHelper.ApplyScrollViewer(ContentScroll, classic);
            ContentScroll.Padding = new Thickness(0);
            if (!classic) {
                foreach (var bar in ContentScroll.GetVisualDescendants().OfType<ScrollBar>()) {
                    if (bar.Orientation == Orientation.Vertical) {
                        bar.Margin = new Thickness(0, 0, 0, 0);
                        bar.HorizontalAlignment = HorizontalAlignment.Right;
                    }
                }
            }
        }

        static Window? GetOwnerWindow(Visual? visual) {
            if ((visual != null ? TopLevel.GetTopLevel(visual) : null) is Window w) {
                return w;
            }
            var lifetime = Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
            return lifetime?.MainWindow;
        }

        async void OnPrimaryActionClick(object sender, RoutedEventArgs e) {
            try {
                if (DataContext is SingerHubViewModel vm &&
                    sender is Button b &&
                    b.DataContext is SingerHubRowViewModel row &&
                    row.CanInstall) {
                    var owner = GetOwnerWindow(this);
                    if (owner == null) {
                        DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(new InvalidOperationException("No owner window for Singer Hub dialog.")));
                        return;
                    }
                    string caption;
                    string msg;
                    if (row.IsNewVersionAvailable) {
                        caption = ThemeManager.GetString("lunai.confirm.update.caption");
                        msg = string.Format(ThemeManager.GetString("lunai.confirm.update.message"), row.Name, row.Version);
                    } else {
                        caption = ThemeManager.GetString("lunai.confirm.install.caption");
                        msg = string.Format(ThemeManager.GetString("lunai.confirm.install.message"), row.Name);
                    }
                    if (!string.IsNullOrEmpty(row.TosUrl)) {
                        msg += "\n" + ThemeManager.GetString("lunai.confirm.install.tos") + " " + row.TosUrl;
                    }
                    var result = await MessageBox.Show(owner, msg, caption, MessageBox.MessageBoxButtons.YesNo);
                    if (result != MessageBox.MessageBoxResult.Yes) return;
                    await vm.InstallOrUpdateAsync(row);
                }
            } catch (Exception ex) {
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }

        void OnOpenWebsiteClick(object? sender, RoutedEventArgs e) {
            OpenHttpUrl((sender as Control)?.DataContext as SingerHubRowViewModel, row => row.PageUrl);
        }

        void OnOpenFolderClick(object? sender, RoutedEventArgs e) {
            var row = (sender as Control)?.DataContext as SingerHubRowViewModel;
            if (row == null || string.IsNullOrWhiteSpace(row.FolderPath)) {
                return;
            }
            try {
                if (Directory.Exists(row.FolderPath)) {
                    OS.OpenFolder(row.FolderPath);
                }
            } catch (Exception ex) {
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }

        static void OpenHttpUrl(SingerHubRowViewModel? row, Func<SingerHubRowViewModel, string> urlSelector) {
            if (row == null) {
                return;
            }
            var url = urlSelector(row);
            if (string.IsNullOrEmpty(url)) {
                return;
            }
            try {
                if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) {
                    return;
                }
                if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) {
                    return;
                }
                OS.OpenWeb(uri.ToString());
            } catch (Exception ex) {
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }
    }
}
