# Project Documentation — Thai OpenUtau (v4.0.0)
> Generated: 2026-12-16T00:05:19+07:00 | Mode: DELTA SCAN (v4.0.0 release alignment)

## Tech Stack
- **Runtime:** `.NET 10.0` (`net10.0`, `net10.0-windows`, `win-x64`, `RollForward=LatestMajor`, `PublishReadyToRun=true`)
- **Languages:** C# 12.0, C++20 (Native Worldline DSP)
- **UI Framework:** Avalonia UI `12.1.3` + ReactiveUI `24.2.0` (`ReactiveUI.SourceGenerators 3.2.0`) + Leelawadee UI Typography
- **AI / DSP Runtime:** Microsoft.ML.OnnxRuntime (DirectML / CUDA / WebGPU / CPU), DirectML, NAudio `2.2.1`, MiniAudio, `SDL3.dll`, C++ `worldline.dll`, `Hifisampler`, `Moresampler`
- **Testing:** `xunit.v3 4.0.0` + `Microsoft.Testing.Platform` (`global.json`), Avalonia Headless UI Test (`OpenUtau.UiTest`)

## Dependencies
- **Core:** `Microsoft.ML.OnnxRuntime`, `NAudio`, `NWaves`, `NumSharp`, `K4os.Hash.xxHash`, `YamlDotNet`, `Newtonsoft.Json`, `SharpCompress`, `Serilog`, `System.Security.Cryptography.Xml/Pkcs`
- **UI:** `Avalonia 12.1.3`, `Avalonia.Themes.Fluent`, `Avalonia.Controls.DataGrid`, `Avalonia.Controls.ColorPicker`, `AvaloniaEdit`, `ReactiveUI 24.2.0`, `ReactiveUI.Avalonia 12.1.2`, `NetSparkleUpdater.SparkleUpdater 2.2.3`
- **Testing:** `xunit.v3 4.0.0`, `Avalonia.Headless.XUnit`

## Architecture Pattern
- **4-Layer Modular MVVM + Engine Architecture** (`Presentation UI` → `Core Engine & Renderers` → `Phonemizers & G2P` → `Native DSP / ONNX / Packaging`)
- Strict separation between **UTAU Classic/VCCV** and **DiffSinger** pipelines, and between **Phonemizers (G2P only)** and **UI / Batch Edits**.

## Folder Structure
- `OpenUtau/` (291 source files) — Avalonia Desktop UI, Lobby/Welcome + Singer Hub (`SingerHubPane`, `MainWindow`), Piano Roll, Track Header, Expression Graph Editor, Theme Editor, Localization (`Strings.*.axaml`).
- `OpenUtau.Core/` (334 source files) — `DocManager`, `PlaybackManager`, `SingerManager`, `PackageManager`, `Render/`, `Classic/` (`ClassicRenderer`, `WorldlineRenderer`, `Hifisampler`, `ExeResampler`, `ExeWavtool`, `VoicebankFiles`), `DiffSinger/` (`DiffSingerRenderer`, `DiffSingerSinger`, `DsPitch`, `DsVariance`, `DiffSingerSpeakerEmbedManager`, `DiffSingerCache`, `DiffSingerUnvoicedConsonantPatch`, `DiffSingerBasePhonemizer`), `DeltaSingers/`, `Analysis/`, `Audio/`, `Format/`, `Util/` (`Onnx`, `FileSystemSafety`, `Preferences`, `PathManager`).
- `OpenUtau.Plugin.Builtin/` (81 source files) — Built-in multilingual phonemizers (`ThaiVCCVPhonemizer`, `ThaiArpasingPhonemizer`, `ArpasingPhonemizer`, `EnunuOnnx`, etc.) and embedded dictionaries.
- `OpenUtau.Test/` (119 source files) — Unit & regression tests (`906` tests total, `58` DiffSinger tests).
- `OpenUtau.UiTest/` (7 source files) — Headless Avalonia UI tests (`26` tests).
- `cpp/` (53 source files) — Native C++ `worldline` DSP library and build scripts.
- `Docs/`, `History/`, `Publish/`, `Published/`, `Dictionaries/`, `Resamplers/`, `runtimes/` — Documentation, session archives, self-contained builds, dictionaries, native binaries.

## Code Style Conventions
- Mandatory 6-field DELTA SYNTH header on modified/created files (`Date`, `File Name`, `Version +0.2`, `Author Credit`, `File Location`, `Changes`).
- `UTF-8 Without BOM` encoding across all source files; zero Thai comments inside C# code bodies; English-only `.bat` scripts.
- `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` in `OpenUtau.csproj`; zero compiler warnings across all 5 projects.
- Bilingual UI keys paired in `OpenUtau/Strings/Strings.axaml` and `OpenUtau/Strings/Strings.th-TH.axaml`.

## Modularity Practices
- Core synthesis engines implement `IRenderer` (`ClassicRenderer`, `WorldlineRenderer`, `DiffSingerRenderer`, `EnunuRenderer`, `VogenRenderer`, `VoicevoxRenderer`).
- Cross-cutting file safety lives in `OpenUtau.Core/Util/FileSystemSafety.cs` (`IsReadableLocalFile`, `IsCloudPlaceholder`, `AtomicWriteAllText`).
- ONNX execution provider selection, DirectML serialization (`EnterDmlScope()`), and CPU session tuning are centralized in `OpenUtau.Core/Util/Onnx.cs`.

## Data Architecture
- Project files: `.ustx` (YAML), import/export `.ust`, `.vsqx`, `.mid`, `.ds`, `.musicxml`.
- Voicebanks: Classic `character.txt`/`character.yaml`/`oto.ini` + DiffSinger `dsconfig.yaml`/`phonemes.txt`/`dsdict*.yaml`/`*.onnx`/`*.emb` + `dsvocoder/vocoder.yaml`.
- Caching: Disk WAV cache (`ds-*.wav`, `cat-*.wav`) and atomic binary tensor cache (`ds-*.tensorcache`) guarded by `Renderers.GetCacheLock`.

## Cross-Cutting Concerns
- **Cloud-Placeholder Protection:** `FileSystemSafety.IsReadableLocalFile` guards OneDrive dehydrated files to keep open/close `< 1.0s`.
- **DirectML Concurrency Safety:** `Onnx.EnterDmlScope()` serializes GPU session create/run/dispose; `DiffSingerSinger.SessionRwLock` enables parallel CPU inference while blocking concurrent `FreeMemory()` disposal.
- **Error Handling & Audio Safety:** Graceful silence fallbacks, finite F0 bounds, NaN/Inf scrub, soft-knee limiter, and 3 ms cosine edge fade.

## Service Communication
- Local DAW Integration bridge (`DawIntegration`), `VLabelerClient`, `SetParamClient`, and HTTPS-only registry/update fetches (`SingerHubClient`, `PackageManager`, `NetSparkleUpdater`).

## Test Coverage
- **Testing Framework:** `xunit.v3 4.0.0` via `Microsoft.Testing.Platform` (`dotnet test --project ...`).
- **Verified Results (2026-12-15):**
  - `OpenUtau.Core.DiffSinger*` suite: **58 passed, 0 failed, 0 skipped** (includes 5 new tests in `DiffSingerBalanceAndPolishTest.cs`).
  - Full `OpenUtau.Test`: **902 passed, 0 failed, 4 skipped** (privilege/live-env gated).
  - `OpenUtau.UiTest`: 22/26 passed on developer workstation (4 upstream tests sensitive to local installed voicebanks/Thai locale/Dark theme).
- **Key Untested Areas:** Live end-to-end ONNX GPU rendering with real voicebanks in CI (requires large model fixtures & GPU runner).

## Entry Points
- Solution: `Thai OpenUtau.sln`
- Desktop Entry: `OpenUtau/Program.cs` → `OpenUtau/App.axaml.cs` → `OpenUtau/Views/SplashWindow.axaml.cs` → `OpenUtau/Views/MainWindow.axaml.cs`
- Build & Release Scripts: `Compile_Full_Program.bat`, `Package_Program.bat`, `Program.Package_And_Build_DragDrop.bat`, `Release_Cycle.bat`, `OpenUtau.nsi`

## Changed Files
- `OpenUtau.Core/Util/Onnx.cs`
- `OpenUtau.Core/DiffSinger/DiffSingerRenderer.cs`
- `OpenUtau.Core/DiffSinger/DiffSingerSinger.cs`
- `OpenUtau.Core/DiffSinger/DiffSingerSpeakerEmbedManager.cs`
- `OpenUtau.Core/DiffSinger/DiffSingerPitch.cs`
- `OpenUtau.Core/DiffSinger/DiffSingerVariance.cs`
- `OpenUtau.Core/DiffSinger/DiffSingerBasePhonemizer.cs`
- `OpenUtau.Core/DiffSinger/Phonemizers/DiffSingerG2pPhonemizer.cs`
- `OpenUtau.Core/DiffSinger/DiffSingerCache.cs`
- `OpenUtau.Core/DiffSinger/DiffSingerUnvoicedConsonantPatch.cs`
- `OpenUtau.Core/DiffSinger/DiffSingerUtils.cs`
- `OpenUtau.Test/Core/DiffSinger/DiffSingerBalanceAndPolishTest.cs`
- `OpenUtau/ViewModels/SingerHubViewModel.cs`
- `OpenUtau/Views/SingerHubPane.axaml` & `OpenUtau/Views/SingerHubPane.axaml.cs`
- `OpenUtau/Views/MainWindow.axaml`
- `OpenUtau/Strings/Strings.axaml` & `OpenUtau/Strings/Strings.th-TH.axaml`
- `OpenUtau.Core/Classic/{ClassicRenderer,ExeWavtool,VoicebankFiles}.cs`
- `OpenUtau.Core/Audio/NAudioOutput.cs`
- `OpenUtau.Plugin.Builtin/ArpasingPhonemizer.cs`

## Last Scanned
2026-12-15T23:59:45+07:00
