// ============================================================================
// 1. วัน/เดือน/ปี พ.ศ. กับ ปี ค.ศ.: 20 ธันวาคม 2569 / 20 December 2026
// 2. ชื่อไฟล์: PreferencesRecordPane.axaml.cs
// 3. ลำดับเวอร์ชัน: 1.1
// 4. รายชื่อเครดิต: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau ]
// 5. ตำแหน่งที่จัดวาง: OpenUtau/Views/PreferencesRecordPane.axaml.cs
// 6. รายละเอียดการแก้ไขงาน: เพิ่ม try/catch และ ErrorMessageNotification ให้ปุ่มเลือกโฟลเดอร์ Export Capture
// ============================================================================

using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using OpenUtau.Core;
using Serilog;

namespace OpenUtau.App.Views {
    public partial class PreferencesRecordPane : UserControl {
        public PreferencesRecordPane() {
            InitializeComponent();
        }

        private void InitializeComponent() {
            AvaloniaXamlLoader.Load(this);
        }

        public async void OnSelectCaptureExportLocation(object sender, Avalonia.Interactivity.RoutedEventArgs e) {
            try {
                var topLevel = TopLevel.GetTopLevel(this);
                if (topLevel is Window window) {
                    var path = await FilePicker.OpenFolder(window, "Export Location", null);
                    if (!string.IsNullOrEmpty(path) && Directory.Exists(path)) {
                        if (DataContext is ViewModels.PreferencesViewModel vm) {
                            vm.CaptureExportLocation = path;
                        }
                    }
                }
            } catch (Exception ex) {
                Log.Error(ex, "Failed to select capture export location");
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }
    }
}
