// ======================================================================
// 1. Date         : 30/11/2569 (30/11/2026 A.D.)
// 2. File Name    : LyricsDialog.axaml.cs
// 3. Version      : 1.5
// 4. Author Credit: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine [ Original by OpenUtau Contributors ]
// 5. File Location: OpenUtau/Views/LyricsDialog.axaml.cs
// 6. Changes      :
//    - v1.3 (11/11/2026): Configured Notepad-style multiline editor behavior (Enter for newline, Ctrl+Enter to apply).
//    - v1.5 (30/11/2026): Standardized English 6-field DELTA SYNTH header and UTF-8 Without BOM encoding.
// ======================================================================

using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using OpenUtau.App.ViewModels;

namespace OpenUtau.App.Views {
    public partial class LyricsDialog : Window {
        public LyricsDialog() {
            InitializeComponent();
            DIALOG_Box.AddHandler(KeyDownEvent, TextBoxKeyDown, RoutingStrategies.Tunnel);
        }

        void OnOpened(object? sender, EventArgs e) {
            DIALOG_Box.Focus();
        }

        void OnCancel(object? sender, RoutedEventArgs e) {
            if (DataContext is LyricsViewModel vm) {
                vm.Cancel();
            }
            Close();
        }

        void OnFinish(object? sender, RoutedEventArgs e) {
            if (DataContext is LyricsViewModel vm) {
                vm.Finish();
            }
            Close();
        }

        private void TextBoxKeyDown(object? sender, KeyEventArgs e) {
            switch (e.Key) {
                case Key.Enter:
                    // Notepad behavior: Enter inserts a newline in multiline text box.
                    // Submitting via keyboard is Ctrl+Enter.
                    if (e.KeyModifiers == KeyModifiers.Control) {
                        OnFinish(sender, e);
                        e.Handled = true;
                    }
                    break;
                case Key.Escape:
                    OnCancel(sender, e);
                    e.Handled = true;
                    break;
                default:
                    break;
            }
        }
    }
}
