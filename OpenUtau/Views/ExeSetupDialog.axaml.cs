// ============================================================================
// Date         : 30/11/2569 (30/11/2026 A.D.)
// File Name    : ExeSetupDialog.axaml.cs
// Version      : 1.2
// Author Credit: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine [ Original by OpenUtau Authors ]
// File Location: OpenUtau/Views/ExeSetupDialog.axaml.cs
// Description  : Dialog for installing external resamplers and wavtools.
// Changes      :
//   - v1.2 (30/11/2026): Guarded ExeInstaller.Install against I/O and cloud-file errors with structured logging and ErrorMessageNotification.
// ============================================================================
using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Classic;
using OpenUtau.App.ViewModels;
using OpenUtau.Core;
using Serilog;

namespace OpenUtau.App.Views {
    public partial class ExeSetupDialog : Window {
        public ExeSetupDialog() {
            InitializeComponent();
        }

        public void InstallAsResampler(object sender, RoutedEventArgs arg) {
            InstallExecutable(ExeType.resampler);
        }

        public void InstallAsWavtool(object sender, RoutedEventArgs arg) {
            InstallExecutable(ExeType.wavtool);
        }

        private void InstallExecutable(ExeType exeType) {
            var viewModel = DataContext as ExeSetupViewModel;
            if (viewModel == null) {
                return;
            }
            try {
                ExeInstaller.Install(viewModel.filePath, exeType);
            } catch (Exception ex) {
                Log.Error(ex, "Failed to install {ExeType} from {FilePath}", exeType, viewModel.filePath);
                string displayName = string.IsNullOrWhiteSpace(viewModel.filePath)
                    ? exeType.ToString()
                    : Path.GetFileName(viewModel.filePath);
                DocManager.Inst.ExecuteCmd(new ErrorMessageNotification($"Failed to install {displayName}", ex));
            } finally {
                Close();
            }
        }
    }
}
