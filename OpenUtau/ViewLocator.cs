// ============================================================================
// Date         : 20/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : ViewLocator.cs
// Version      : 1.1
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau Contributors ]
// File Location: OpenUtau/ViewLocator.cs
// Description  : Avalonia ViewLocator with null-safe type resolution, Control assignability check, and safe exception fallback.
// ============================================================================

#nullable enable

using System;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using OpenUtau.App.ViewModels;
using Serilog;

namespace OpenUtau.App {
    public class ViewLocator : IDataTemplate {
        public Control? Build(object? data) {
            if (data is null) {
                return null;
            }
            var fullName = data.GetType().FullName;
            if (string.IsNullOrEmpty(fullName)) {
                return new TextBlock { Text = "Not Found: <unknown>" };
            }
            var name = fullName.Replace("ViewModel", "View", StringComparison.Ordinal);
            var type = Type.GetType(name);
            if (type != null && typeof(Control).IsAssignableFrom(type)) {
                try {
                    if (Activator.CreateInstance(type) is Control control) {
                        return control;
                    }
                } catch (Exception ex) {
                    Log.Error(ex, "[ViewLocator] Failed to instantiate view '{ViewName}'.", name);
                    return new TextBlock { Text = "Failed to load: " + name };
                }
            }
            return new TextBlock { Text = "Not Found: " + name };
        }

        public bool Match(object? data) {
            return data is ViewModelBase;
        }
    }
}
