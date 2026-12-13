// ============================================================================
// Date         : 02/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : PianoRollDetachedWindow.axaml.cs
// Version      : 1.2
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Authors ]
// File Location: OpenUtau/Views/PianoRollDetachedWindow.axaml.cs
// Description  : Detached PianoRoll window host with instant-hide closing and non-blocking async preference persistence.
// ============================================================================
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Input;
using OpenUtau.App.Controls;
using OpenUtau.Core;
using OpenUtau.Core.Util;

namespace OpenUtau.App.Views {
    public partial class PianoRollDetachedWindow : Window {
        private const double TikTokAspectRatio = 9.0 / 16.0;

        private readonly PianoRoll pianoRoll;
        private bool forceClose;
        private WindowNotificationManager? notificationManager;
        private bool tikTokMode;
        private bool skipSaveSize;
        private bool inTikTokResizeLock;

        public PianoRollDetachedWindow() : this(new PianoRoll()) { }

        public PianoRollDetachedWindow(PianoRoll pianoRoll) {
            InitializeComponent();
            this.pianoRoll = pianoRoll;
            DataContext = pianoRoll.DataContext;

            PianoRollContainer.Content = pianoRoll;
            Opened += (_, _) => pianoRoll.NotifyDetachedLayoutChanged();

            if (Preferences.Default.PianorollWindowSize.TryGetPosition(out int x, out int y)) {
                Position = new PixelPoint(x, y);
            }
            var ws = Preferences.Default.PianorollWindowSize;
            Width = ws.Width;
            Height = ws.Height;
            WindowState = (WindowState)ws.State;
            notificationManager = new WindowNotificationManager(this) {
                Position = NotificationPosition.BottomCenter,
                MaxItems = 3
            };
        }

        public void WindowGotFocus(object sender, FocusChangedEventArgs e) {
            if (e.Source is PianoRollDetachedWindow) {
                pianoRoll.Focus();
            }
        }

        public bool Toast(ToastNotification toast) {
            if (this.IsActive && notificationManager != null) {
                notificationManager.Show(ToastControl.GetNotification(toast, this));
                return true;
            }
            return false;
        }

        public void WindowClosing(object? sender, WindowClosingEventArgs e) {
            bool savePending = false;
            if (!skipSaveSize && WindowState != WindowState.Maximized && WindowState != WindowState.Minimized) {
                Preferences.Default.PianorollWindowSize.Set(Width, Height, Position.X, Position.Y, (int)WindowState);
                savePending = true;
            }
            Hide();
            if (savePending) {
                _ = Preferences.SaveAsync();
            }
            e.Cancel = !forceClose;
        }

        public void WindowDeactivated(object sender, EventArgs args) {
            pianoRoll.LyricBox?.EndEdit();
        }

        public void SetTikTokMode(bool enable) {
            tikTokMode = enable;
            skipSaveSize = enable;
            if (enable) {
                inTikTokResizeLock = true;
                Width = 640;
                Height = 1138;
                inTikTokResizeLock = false;
                Resized += OnTikTokResized;
            } else {
                Resized -= OnTikTokResized;
                var ws = Preferences.Default.PianorollWindowSize;
                inTikTokResizeLock = true;
                Width = ws.Width;
                Height = ws.Height;
                if (ws.TryGetPosition(out int x, out int y)) {
                    Position = new PixelPoint(x, y);
                }
                WindowState = (WindowState)ws.State;
                inTikTokResizeLock = false;
            }
        }

        private void OnTikTokResized(object? sender, WindowResizedEventArgs e) {
            if (!tikTokMode || inTikTokResizeLock) return;
            var cs = e.ClientSize;
            double w = cs.Width;
            double h = cs.Height;
            double targetH = w / TikTokAspectRatio;
            double targetW = h * TikTokAspectRatio;
            if (Math.Abs(h - targetH) > Math.Abs(w - targetW)) {
                w = targetW;
            } else {
                h = targetH;
            }
            if (Math.Abs(w - cs.Width) > 0.5 || Math.Abs(h - cs.Height) > 0.5) {
                inTikTokResizeLock = true;
                ClientSize = new Avalonia.Size(w, h);
                inTikTokResizeLock = false;
            }
        }

        public void ForceClose() {
            PianoRollContainer.Content = null;
            forceClose = true;
            Close();
        }
    }
}
