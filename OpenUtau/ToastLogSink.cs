// ============================================================================
// Date         : 20/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : ToastLogSink.cs
// Version      : 1.1
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Contributors ]
// File Location: OpenUtau/ToastLogSink.cs
// Description  : Serilog ILogEventSink forwarding Warning/Error/Fatal messages to ToastViewModel with startup/shutdown and re-entrancy guards.
// ============================================================================

#nullable enable

using System;
using System.Diagnostics;
using Avalonia;
using Avalonia.Threading;
using OpenUtau.App.ViewModels;
using Serilog.Core;
using Serilog.Events;

namespace OpenUtau.App {
    public class ToastLogSink : ILogEventSink {
        public static ToastLogSink Inst { get; } = new ToastLogSink();

        public void Emit(LogEvent logEvent) {
            if (logEvent == null || Application.Current == null) {
                return;
            }

            string? severity = null;
            if (logEvent.Level == LogEventLevel.Error || logEvent.Level == LogEventLevel.Fatal) {
                severity = "Error";
            } else if (logEvent.Level == LogEventLevel.Warning) {
                severity = "Warning";
            } else {
                return;
            }

            try {
                var message = logEvent.RenderMessage();
                if (severity == "Error" && logEvent.Exception != null && !string.IsNullOrWhiteSpace(logEvent.Exception.Message)) {
                    message += $"\n{logEvent.Exception.Message}";
                }

                Dispatcher.UIThread.Post(() => {
                    try {
                        ToastViewModel.Inst?.ShowMessage(message, severity);
                    } catch (Exception uiEx) {
                        // Never re-log to Serilog inside an ILogEventSink to avoid infinite recursion.
                        Debug.WriteLine($"[ToastLogSink] UI toast display failed: {uiEx.Message}");
                    }
                });
            } catch (Exception ex) {
                Debug.WriteLine($"[ToastLogSink] Failed to dispatch log toast: {ex.Message}");
            }
        }
    }
}
