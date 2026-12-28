// ============================================================================
// 1. วัน/เดือน/ปี พ.ศ. กับ ปี ค.ศ.: 20 ธันวาคม 2569 / 20 December 2026
// 2. ชื่อไฟล์โค้ด: AutoPitchwriterDialog.axaml.cs
// 3. ลำดับเวอร์ชันของไฟล์: 1.6
// 4. ตำแหน่งที่จัดวางไฟล์: OpenUtau/Views/AutoPitchwriterDialog.axaml.cs
// 5. หน้าที่: ลอจิกควบคุมหน้าต่าง AutoPitchwriter รองรับโหมด Smart Melodic AI, Original Canon, 6 Shapes และพารามิเตอร์ต้นฉบับ Canon ภาษาไทย
// 6. เครดิตผู้สร้าง: Made And Checked By DELTA SYNTH & All Agentic AI | Original by Canon AutoPitchwriter
// ============================================================================

#nullable enable

using System;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace OpenUtau.App.Views {
    public partial class AutoPitchwriterDialog : Window {
        public Action<AutoPitchwriterOptions>? onFinish;

        public AutoPitchwriterDialog() {
            InitializeComponent();
        }

        private void OnDefaultClick(object sender, RoutedEventArgs e) {
            if (rbSmartMode != null) rbSmartMode.IsChecked = true;
            if (chkNaturalVibrato != null) chkNaturalVibrato.IsChecked = true;
            if (chkThunderbolt != null) chkThunderbolt.IsChecked = true;
            if (chkPitchDropRise != null) chkPitchDropRise.IsChecked = true;
            if (chkSlope != null) chkSlope.IsChecked = true;
            if (chkWarpShape != null) chkWarpShape.IsChecked = true;
            if (chkUPitchDrop != null) chkUPitchDrop.IsChecked = true;
            if (chkPitchDent != null) chkPitchDent.IsChecked = true;
            if (txtPortamentoStart != null) txtPortamentoStart.Text = "-25";
            if (txtPortamentoLength != null) txtPortamentoLength.Text = "50";

            // Canon AutoPitchwriter default values
            if (chkMergeVowel != null) chkMergeVowel.IsChecked = false;
            if (txtMergeVowelThreshold != null) txtMergeVowelThreshold.Text = "120";
            if (chkMergeVowelOnly != null) chkMergeVowelOnly.IsChecked = false;
            if (txtBeatOffset != null) txtBeatOffset.Text = "0";
            if (txtVibratoCycle != null) txtVibratoCycle.Text = "1.0";
            if (chkAddMoreVibrato != null) chkAddMoreVibrato.IsChecked = false;
            if (chkPitchRangeSplit != null) chkPitchRangeSplit.IsChecked = false;
            if (txtHighPitch != null) txtHighPitch.Text = "68";
            if (txtLowPitch != null) txtLowPitch.Text = "60";
            if (chkFitToScale != null) chkFitToScale.IsChecked = false;
            if (cmbKeyMode != null) cmbKeyMode.SelectedIndex = 0;
        }

        private void OnRunClick(object sender, RoutedEventArgs e) {
            if (!double.TryParse(txtPortamentoStart?.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double start)) {
                start = -25;
            }
            if (!double.TryParse(txtPortamentoLength?.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double length)) {
                length = 50;
            }
            if (!int.TryParse(txtMergeVowelThreshold?.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int mergeVowelThreshold)) {
                mergeVowelThreshold = 120;
            }
            if (!int.TryParse(txtBeatOffset?.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int beatOffset)) {
                beatOffset = 0;
            }
            if (!double.TryParse(txtVibratoCycle?.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double vibratoCycle) || vibratoCycle <= 0) {
                vibratoCycle = 1.0;
            }
            if (!int.TryParse(txtHighPitch?.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int highPitch)) {
                highPitch = 68;
            }
            if (!int.TryParse(txtLowPitch?.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int lowPitch)) {
                lowPitch = 60;
            }

            var options = new AutoPitchwriterOptions {
                SmartMelodicMode = rbSmartMode?.IsChecked ?? true,
                UseOriginalCanonExe = rbOriginalCanon?.IsChecked ?? false,
                ApplyNaturalVibrato = chkNaturalVibrato?.IsChecked ?? true,
                Thunderbolt = chkThunderbolt?.IsChecked ?? false,
                PitchDropRise = chkPitchDropRise?.IsChecked ?? false,
                Slope = chkSlope?.IsChecked ?? false,
                WShape = chkWarpShape?.IsChecked ?? false,
                UPitchDrop = chkUPitchDrop?.IsChecked ?? false,
                PitchDent = chkPitchDent?.IsChecked ?? false,
                PortamentoStart = start,
                PortamentoLength = length,
                MergeVowelToOneSyllable = chkMergeVowel?.IsChecked ?? false,
                MergeVowelThreshold = mergeVowelThreshold,
                MergeVowelOnly = chkMergeVowelOnly?.IsChecked ?? false,
                BeatOffsetTicks = beatOffset,
                VibratoCycleMultiplier = vibratoCycle,
                AddMoreVibrato = chkAddMoreVibrato?.IsChecked ?? false,
                UsePitchRangeSplit = chkPitchRangeSplit?.IsChecked ?? false,
                HighPitchThreshold = highPitch,
                LowPitchThreshold = lowPitch,
                FitToScale = chkFitToScale?.IsChecked ?? false,
                KeyModeIndex = cmbKeyMode?.SelectedIndex ?? 0
            };

            onFinish?.Invoke(options);
            Close();
        }
    }

    public class AutoPitchwriterOptions {
        public bool SmartMelodicMode { get; set; } = true;
        public bool UseOriginalCanonExe { get; set; } = false;
        public bool ApplyNaturalVibrato { get; set; } = true;
        public bool Thunderbolt { get; set; }
        public bool PitchDropRise { get; set; }
        public bool Slope { get; set; }
        public bool WShape { get; set; }
        public bool WarpShape { get => WShape; set => WShape = value; }
        public bool UPitchDrop { get; set; }
        public bool PitchDent { get; set; }
        public double PortamentoStart { get; set; } = -25;
        public double PortamentoLength { get; set; } = 50;

        // Additional Canon AutoPitchwriter Parameters
        public bool MergeVowelToOneSyllable { get; set; } = false;
        public int MergeVowelThreshold { get; set; } = 120;
        public bool MergeVowelOnly { get; set; } = false;
        public int BeatOffsetTicks { get; set; } = 0;
        public double VibratoCycleMultiplier { get; set; } = 1.0;
        public bool AddMoreVibrato { get; set; } = false;
        public bool UsePitchRangeSplit { get; set; } = false;
        public int HighPitchThreshold { get; set; } = 68;
        public int LowPitchThreshold { get; set; } = 60;
        public bool FitToScale { get; set; } = false;
        public int KeyModeIndex { get; set; } = 0;
    }
}
