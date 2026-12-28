// ============================================================================
// Date         : 20/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : ToastViewModel.cs
// Version      : 1.3
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by Patiphat Wongyai (Delta) ]
// File Location: OpenUtau/ViewModels/ToastViewModel.cs
// Description  : Global Toast notification ViewModel with shared static brushes, UI-thread safety on Close/Clear, empty-message guard, and clean DispatcherTimer handler detachment.
// ============================================================================

#nullable enable

using System;
using System.Collections.ObjectModel;
using Avalonia.Threading;
using ReactiveUI;

namespace OpenUtau.App.ViewModels {
    // Holds data for a single Toast notification (message, severity level, brushes).
    public class ToastMessage : ReactiveObject {
        private static readonly Avalonia.Media.IBrush ErrorBackground =
            new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.FromArgb(224, 0xCC, 0x1A, 0x1A));
        private static readonly Avalonia.Media.IBrush DefaultBackground =
            new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.FromArgb(222, 0x1A, 0x1A, 0x1A));
        private static readonly Avalonia.Media.IBrush WhiteForeground =
            new Avalonia.Media.SolidColorBrush(Avalonia.Media.Colors.White);

        public string Message { get; }
        public string Level { get; }
        public bool IsError => Level == "Error" || Level == "Fatal";

        public Avalonia.Media.IBrush Background { get; }
        public Avalonia.Media.IBrush Foreground { get; }

        public ToastMessage(string message, string level) {
            Message = message;
            Level = level;
            Background = IsError ? ErrorBackground : DefaultBackground;
            Foreground = WhiteForeground;
        }
    }

    // Singleton manager for Toast notifications.
    public class ToastViewModel : ViewModelBase {
        private const int MaxVisibleToasts = 8;

        public static ToastViewModel Inst { get; } = new ToastViewModel();

        public ObservableCollection<ToastMessage> Messages { get; } = new ObservableCollection<ToastMessage>();

        private ToastViewModel() { }

        // Translates common technical exceptions into user-friendly Thai guidance.
        public static string ClarifyMessage(string rawMessage) {
            if (string.IsNullOrWhiteSpace(rawMessage)) return rawMessage;
            if (rawMessage.Contains("NoResamplerException") || rawMessage.Contains("Resampler"))
                return "⚠️ ไม่พบ Resampler ที่กำหนด: แนะนำตรวจสอบการตั้งค่า Resamplers หรือเลือกใช้ Worldline";
            if (rawMessage.Contains("NoWavtoolException") || rawMessage.Contains("Wavtool"))
                return "⚠️ ไม่พบ Wavtool: แนะนำตรวจสอบการตั้งค่า Wavtools ใน Preferences";
            if (rawMessage.Contains("UnauthorizedAccessException") || rawMessage.Contains("Access to the path is denied"))
                return "🔒 ไม่สามารถเขียนไฟล์ได้เนื่องจากสิทธิ์ของระบบ: โปรดตรวจสอบสิทธิ์โฟลเดอร์หรือพื้นที่จัดเก็บ";
            if (rawMessage.Contains("Sharing violation") || rawMessage.Contains("used by another process"))
                return "📄 ไฟล์กำลังถูกใช้งานโดยโปรแกรมอื่น: ระบบกำลังรอเพื่อลองใหม่อย่างปลอดภัย";
            if (rawMessage.Contains("FFmpeg not found"))
                return "⚠️ ไม่พบ ffmpeg.exe: โปรดวาง ffmpeg.exe ในโฟลเดอร์โปรแกรมเพื่อเปิดใช้การบันทึกวิดีโอ";
            return rawMessage;
        }

        public void ShowMessage(string message, string level) {
            if (string.IsNullOrWhiteSpace(message)) {
                return;
            }
            string friendlyMessage = ClarifyMessage(message);
            string safeLevel = string.IsNullOrWhiteSpace(level) ? "Information" : level;
            Dispatcher.UIThread.Post(() => {
                while (Messages.Count >= MaxVisibleToasts) {
                    Messages.RemoveAt(0);
                }
                var toast = new ToastMessage(friendlyMessage, safeLevel);
                Messages.Add(toast);

                double durationSeconds = (safeLevel == "Error" || safeLevel == "Fatal") ? 5.0 : 3.0;
                var timer = new DispatcherTimer {
                    Interval = TimeSpan.FromSeconds(durationSeconds)
                };
                EventHandler? onTick = null;
                onTick = (sender, e) => {
                    timer.Stop();
                    if (onTick != null) {
                        timer.Tick -= onTick;
                    }
                    Messages.Remove(toast);
                };
                timer.Tick += onTick;
                timer.Start();
            });
        }

        public void CloseMessage(ToastMessage? message) {
            if (message == null) {
                return;
            }
            if (Dispatcher.UIThread.CheckAccess()) {
                Messages.Remove(message);
            } else {
                Dispatcher.UIThread.Post(() => Messages.Remove(message));
            }
        }

        public void ClearAll() {
            if (Dispatcher.UIThread.CheckAccess()) {
                Messages.Clear();
            } else {
                Dispatcher.UIThread.Post(() => Messages.Clear());
            }
        }
    }
}
