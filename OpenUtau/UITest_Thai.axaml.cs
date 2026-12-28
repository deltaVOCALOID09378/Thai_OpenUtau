// ============================================================================
// Date         : 20/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : UITest_Thai.axaml.cs
// Version      : 1.1
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI
// File Location: OpenUtau/UITest_Thai.axaml.cs
// Description  : Code-behind for Thai font rendering test window with Cancel/OK close handlers.
// ============================================================================

#nullable enable

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace OpenUtau {
    public partial class UITest_Thai : Window {
        public UITest_Thai() {
            InitializeComponent();
        }

        private void InitializeComponent() {
            AvaloniaXamlLoader.Load(this);
        }

        private void OnCancelClick(object? sender, RoutedEventArgs e) {
            Close(false);
        }

        private void OnOkClick(object? sender, RoutedEventArgs e) {
            Close(true);
        }
    }
}
