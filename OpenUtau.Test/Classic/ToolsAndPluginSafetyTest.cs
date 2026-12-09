// ============================================================================
// Date         : 02/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : ToolsAndPluginSafetyTest.cs
// Version      : 1.2
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by DELTA SYNTH ]
// File Location: OpenUtau.Test/Classic/ToolsAndPluginSafetyTest.cs
// Description  : Regression tests for FileSystemSafety cloud-placeholder detection, atomic file writes, ToolsManager script exclusion, PluginLoader resilience, and ExeInstaller guards.
// ============================================================================

using System;
using System.IO;
using System.Text;
using Classic;
using OpenUtau.Classic;
using OpenUtau.Core;
using OpenUtau.Core.Util;
using Xunit;

namespace OpenUtau.Test.Classic {
    public class ToolsAndPluginSafetyTest {
        public ToolsAndPluginSafetyTest() {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }

        [Fact]
        public void FileSystemSafety_DetectsCloudPlaceholdersAndValidatesLocalFiles() {
            var hydratedAttr = FileAttributes.Archive;
            var oneDriveDehydratedAttr = (FileAttributes)0x00401620; // RecallOnDataAccess | Offline | ReparsePoint | SparseFile | Archive
            var recallOnOpenAttr = (FileAttributes)FileSystemSafety.FileAttributeRecallOnOpen;

            Assert.False(FileSystemSafety.IsCloudPlaceholder(hydratedAttr));
            Assert.True(FileSystemSafety.IsCloudPlaceholder(oneDriveDehydratedAttr));
            Assert.True(FileSystemSafety.IsCloudPlaceholder(recallOnOpenAttr));
            Assert.False(FileSystemSafety.IsReadableLocalFile(null));
            Assert.False(FileSystemSafety.IsReadableLocalFile(string.Empty));

            string tempDir = Path.Combine(Path.GetTempPath(), "OpenUtauFsSafety_" + Guid.NewGuid().ToString("N"));
            string tempFile = Path.Combine(tempDir, "prefs.json");
            try {
                FileSystemSafety.AtomicWriteAllText(tempFile, "{\"ThemeName\":\"Dark\"}");
                Assert.True(FileSystemSafety.IsReadableLocalFile(tempFile));
                Assert.False(FileSystemSafety.IsReadableLocalFile(tempDir));
                Assert.Equal("{\"ThemeName\":\"Dark\"}", File.ReadAllText(tempFile, Encoding.UTF8));

                FileSystemSafety.AtomicWriteAllText(tempFile, "{\"ThemeName\":\"Light\"}");
                Assert.Equal("{\"ThemeName\":\"Light\"}", File.ReadAllText(tempFile, Encoding.UTF8));
            } finally {
                if (Directory.Exists(tempDir)) {
                    Directory.Delete(tempDir, recursive: true);
                }
            }
        }

        [Fact]
        public void IsHelperOrToolScript_RejectsHelperScriptsAndAcceptsResamplers() {
            string basePath = Path.Combine(Path.GetTempPath(), "OpenUtauResamplersTest");

            Assert.True(ToolsManager.IsHelperOrToolScript(
                Path.Combine(basePath, "moresampler", "Moresampler-Tools.bat"), basePath));
            Assert.True(ToolsManager.IsHelperOrToolScript(
                Path.Combine(basePath, "moresampler", "tools", "helper.bat"), basePath));
            Assert.True(ToolsManager.IsHelperOrToolScript(
                Path.Combine(basePath, "moresampler", "tools", "logs", "run.bat"), basePath));
            Assert.True(ToolsManager.IsHelperOrToolScript(
                Path.Combine(basePath, "Program.moresampler_coordinator.py"), basePath));

            Assert.False(ToolsManager.IsHelperOrToolScript(
                Path.Combine(basePath, "moresampler.exe"), basePath));
            Assert.False(ToolsManager.IsHelperOrToolScript(
                Path.Combine(basePath, "moresampler", "moresampler.exe"), basePath));
            Assert.False(ToolsManager.IsHelperOrToolScript(
                Path.Combine(basePath, "custom_resampler.bat"), basePath));
        }

        [Fact]
        public void PluginLoader_SkipsMissingExecutablesAndMalformedManifests() {
            string tempRoot = Path.Combine(Path.GetTempPath(), "OpenUtauPluginLoaderTest_" + Guid.NewGuid().ToString("N"));
            try {
                string missingExeDir = Path.Combine(tempRoot, "MissingExePlugin");
                Directory.CreateDirectory(missingExeDir);
                File.WriteAllText(
                    Path.Combine(missingExeDir, "plugin.txt"),
                    "name=Auto Pitch Writer Ver.1.7.0\r\nexecute=AutoPitchwriter.exe\r\n",
                    Encoding.ASCII);

                string malformedDir = Path.Combine(tempRoot, "MalformedPlugin");
                Directory.CreateDirectory(malformedDir);
                File.WriteAllText(
                    Path.Combine(malformedDir, "plugin.txt"),
                    "invalid_content_without_required_fields\r\n",
                    Encoding.ASCII);

                string validDir = Path.Combine(tempRoot, "ValidPlugin");
                Directory.CreateDirectory(validDir);
                File.WriteAllBytes(Path.Combine(validDir, "valid_tool.exe"), Array.Empty<byte>());
                File.WriteAllText(
                    Path.Combine(validDir, "plugin.txt"),
                    "name = Valid Test Plugin\r\nexecute = .\\valid_tool.exe\r\n",
                    Encoding.ASCII);

                OpenUtau.Classic.Plugin[] loaded = PluginLoader.LoadAll(tempRoot);

                Assert.Single(loaded);
                Assert.Equal("Valid Test Plugin", loaded[0].Name);
                Assert.Equal(Path.Combine(validDir, "valid_tool.exe"), loaded[0].Executable);
            } finally {
                if (Directory.Exists(tempRoot)) {
                    Directory.Delete(tempRoot, recursive: true);
                }
            }
        }

        [Fact]
        public void ExeInstaller_ValidatesSourceAndHandlesSameDestinationCleanly() {
            string missingPath = Path.Combine(Path.GetTempPath(), "nonexistent_" + Guid.NewGuid().ToString("N") + ".exe");
            Assert.Throws<FileNotFoundException>(() => ExeInstaller.Install(missingPath, ExeType.resampler));

            string uniqueName = $"test_resampler_{Guid.NewGuid():N}.exe";
            string tempRoot = Path.Combine(Path.GetTempPath(), "OpenUtauExeInstallerTest_" + Guid.NewGuid().ToString("N"));
            string tempSourceDir = Path.Combine(tempRoot, "src");
            string tempDestDir = Path.Combine(tempRoot, "dest");
            string srcFile = Path.Combine(tempSourceDir, uniqueName);
            string installedFile = Path.Combine(tempDestDir, uniqueName);

            try {
                Directory.CreateDirectory(tempSourceDir);
                File.WriteAllBytes(srcFile, new byte[] { 0x4D, 0x5A });

                string firstResult = ExeInstaller.InstallToDirectory(srcFile, tempDestDir);
                Assert.Equal(Path.GetFullPath(installedFile), firstResult);
                Assert.True(File.Exists(installedFile));

                // Re-installing from the destination path itself must not throw IOException.
                string secondResult = ExeInstaller.InstallToDirectory(installedFile, tempDestDir);
                Assert.Equal(Path.GetFullPath(installedFile), secondResult);
                Assert.True(File.Exists(installedFile));
            } finally {
                if (Directory.Exists(tempRoot)) {
                    Directory.Delete(tempRoot, recursive: true);
                }
            }
        }
    }
}
