// ============================================================================
// 1. วัน/เดือน/ปี พ.ศ. กับ ปี ค.ศ.: 20 ธันวาคม 2569 / 20 December 2026
// 2. ชื่อไฟล์: PhoneticAssistant.axaml.cs
// 3. ลำดับเวอร์ชัน: 1.1
// 4. รายชื่อเครดิต: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau ]
// 5. ตำแหน่งที่จัดวาง: OpenUtau/Views/PhoneticAssistant.axaml.cs
// 6. รายละเอียดการแก้ไขงาน: แก้ไขปุ่ม OnCopy ให้ใช้ async/await Clipboard.SetTextAsync อย่างปลอดภัยพร้อม try/catch และตรวจสอบ null
// ============================================================================

using System;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using OpenUtau.App.ViewModels;
using OpenUtau.Core;
using Serilog;

namespace OpenUtau.App.Views {
    public partial class PhoneticAssistant : Window {
        PhoneticAssistantViewModel viewModel;
        public PhoneticAssistant() {
            InitializeComponent();
            DataContext = viewModel = new PhoneticAssistantViewModel();
        }

        public async void OnCopy(object sender, RoutedEventArgs e) {
            try {
                if (Clipboard != null && !string.IsNullOrEmpty(viewModel?.Phonemes)) {
                    await Clipboard.SetTextAsync(viewModel.Phonemes);
                }
            } catch (Exception ex) {
                Log.Error(ex, "Failed to copy phonemes to clipboard");
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification(ex));
            }
        }
    }
}
