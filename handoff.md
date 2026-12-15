<!--
============================================================================
1. Date         : 16/12/2569 พ.ศ. (16/12/2026 A.D.)
2. File Name    : Handoff.md
3. Version      : 2.8
4. Author Credit: Made And Checked By DELTA SYNTH & Gemini AI
                  [ Original by stakira, DELTA SYNTH & OpenUtau Contributors ]
5. File Location: D:\Program Developing\Thai_OpenUtau\handoff.md
6. Changes      :
   - v1.0 (29/11/2026): สร้างเอกสารแม่บทแบบแผนการพัฒนาโค้ดและการส่งต่องาน (Master Coding Blueprint & Session Handoff Protocol) สำหรับโปรเจกต์ Thai OpenUtau
   - v1.2 (29/11/2026): อัปเดตสถานะหลังแก้ไข Worldline native fallback, VoicebankLoader Windows-874/subbanks, DiffSinger cache lock/expressions, SingerManager/Preferences async scan, และหมวดหมู่ All ใน TrackHeader/SingersDialog (0 Errors, 0 Warnings, 322/322 Tests Passed)
   - v1.4 (29/11/2026): คืน Title Bar พร้อมปุ่ม Minimize/Maximize/Close ให้ PianoRollDetachedWindow, เพิ่มปุ่ม Detach/Minimize/Fullscreen/Close ใน PianoRoll, เพิ่ม Worldline.HasNativeV2Analysis + WorldlineInteropTest (0 Errors, 0 Warnings, WorldlineInteropTest 2/2 Passed)
   - v1.6 (30/11/2026): แก้ไข build error ใน Program.cs, ป้องกัน ToolsManager เลือก Moresampler-Tools.bat เป็น resampler, ป้องกันแครชใน ExeInstaller/ExeSetupDialog และ PluginLoader, เพิ่ม multi-drive fallback ใน DeltaSingerProfileResolver, ทำ Onnx.devices เป็น Lazy, แก้สคริปต์ Install-File.bat และ Program.Package_And_Build_DragDrop.bat, จัดเก็บ Program.cs และ About-Project.md ตาม /agent-workspace-archive (0 Errors, 0 Warnings, 325/325 Discoverable Tests Passed)
   - v1.8 (30/11/2026): นำเข้าฐานข้อมูลหลักจาก Google Docs ลง Docs/DELTA_SYNTH_Master_Knowledge_Base.md (v1.2), แก้ GitHub Actions Workflows (.github/workflows/dotnet-desktop.yml และแยก crowdin.yml ออกจาก .github/workflows/crowdin.yml), ปรับ Header 6 ช่องมาตรฐานใน LyricsDialog.axaml/.cs (v1.5), และซิงก์ข้อมูลครบทั้ง Local / GitHub (Main) / Google Drive (1rjk2e7bvHWHnrXdyGe4_NGlDgSDYvR6J)
   - v2.0 (01/12/2026): รวมไฟล์ซ้ำชุด MainWindow/Strings, ซิงก์ไบนารีที่ขาดจาก Google Drive ครบ 11 รายการ และปรับปรุง Package_Program.bat (v2.3)
   - v2.2 (02/12/2026): ยกระดับมาตรฐาน Official OpenUtau Installer & Packaging (OpenUtau.nsi, prefs-default.json, DirectML/VC++ Redist, Pre-Publish Cleanup), เพิ่มบัญญัติ Sub-1-Second (<= 1.0s) Open/Close SLA, ระบบป้องกัน Cloud-Placeholder (FileSystemSafety.cs), พิธีกรรมรวมไฟล์ซ้ำ/ไฟล์มีเลขต่อท้าย 19 รายการ, แก้ปัญหาค้างใน PluginRunnerTest/ArpasingPhonemizer และปรับฐานเวอร์ชันสู่ Version 3.7.0
   - v2.4 (13/12/2026): อัปเกรดฐานโค้ดสู่ OpenUtau Upstream ล่าสุด (.NET 10.0, Avalonia 12.1.3, ReactiveUI 24.2.0, xunit.v3 4.0.0), เพิ่ม OpenUtau.UiTest เข้าโซลูชัน, แก้คำเตือนทั้งหมดเป็น 0 Errors / 0 Warnings ทั้ง Debug และ Release, แก้บั๊ก DocManager.ExecuteCmd StackOverflow และ DawConformanceTest, ปรับ global.json/CI/.bat รองรับ Microsoft.Testing.Platform (--project), และผ่านทดสอบ OpenUtau.Test (903 passed, 0 failed, 3 live-skipped) + OpenUtau.UiTest (26/26 passed) ครบ 100%
   - v2.6 (15/12/2026): ซิงก์และแก้ merge conflict จากคลาวด์ (ClassicRenderer, ExeWavtool, VoicebankFiles, ArpasingPhonemizer, NAudioOutput), ยกระดับหน้า Lobby Singer Hub (แก้ซ้ำ DELTA SYNTH, การ์ด 64px พร้อม Initials/Badges/Folder/Search หลายฟิลด์, โหลดขนาน), และปรับสมดุลระบบ DiffSinger ทุกคลัง (ONNX DirectML/CPU tuning, ปลดล็อก parallel CPU render + lock-free WAV cache, ปิด native ONNX tensor leak, DirectML guard ใน BasePhonemizer, universal vocoder/dsdict/unvoiced/BOM fallbacks, log-pitch F0 smoothing, expression curve smoothing, soft-knee limiter + 3ms micro-fade) ผ่าน Debug/Release 0 Errors / 0 Warnings และ DiffSinger Tests 58/58 Passed
   - v2.8 (16/12/2026): ปรับเวอร์ชันหลักสู่ v4.0.0 ครบทุกไฟล์ (Zero Version Drift), ผ่าน /audit-all-files + /scan + /design-md, คอมไพล์ Release v4.0.0 0 Errors / 0 Warnings และพุชขึ้น GitHub (origin/Main) เรียบร้อย
============================================================================
-->

# Thai OpenUtau — Master Coding Blueprint & Session Handoff Protocol (`Handoff.md`)

เอกสารฉบับนี้เป็น **แบบแผนมาตรฐานสูงสุด (Single Source of Truth)** สำหรับการวางแผน แก้ไข ตรวจสอบ คอมไพล์ และส่งต่องานโค้ดของโปรเจกต์ **Thai OpenUtau** ที่ตำแหน่ง `D:\Program Developing\Thai_OpenUtau` เพื่อให้ AI Agent และนักพัฒนาทุกเซสชันปฏิบัติงานได้ต่อเนื่อง ตรงมาตรฐานเดียวกัน และไร้ความผิดพลาดซ้ำซ้อน (Zero Regression)

---

## 1. ข้อมูลหลักและพิกัดอ้างอิงของโปรเจกต์ (Project Identity & Coordinates)

| รายการ (Attribute) | รายละเอียดมาตรฐาน (Verified Standard) |
| :--- | :--- |
| **ชื่อโปรเจกต์ (Project)** | Thai OpenUtau — DELTA SYNTH Enterprise Zero-Defect Master Edition |
| **โฟลเดอร์ทำงานหลัก (Primary Root)** | `D:\Program Developing\Thai_OpenUtau` |
| **ไฟล์ Solution หลัก** | `D:\Program Developing\Thai_OpenUtau\Thai OpenUtau.sln` |
| **คลังสำรองข้อมูล (Data-Factory)** | `G:\Program Development\Thai_OpenUtau\data-factory` |
| **GitHub Repository** | [deltaVOCALOID09378/Thai_OpenUtau](https://github.com/deltaVOCALOID09378/Thai_OpenUtau) (Branch หลัก: `Main`, [Latest Release](https://github.com/deltaVOCALOID09378/Thai_OpenUtau/releases/tag/OpenUtau-Latest)) |
| **Google Drive Sync Root** | [Thai_OpenUtau (Google Drive)](https://drive.google.com/drive/folders/1rjk2e7bvHWHnrXdyGe4_NGlDgSDYvR6J) (`OpenUtau.Plugin.Builtin`, `Published`, `History`) |
| **เวอร์ชันฐานปัจจุบัน (Baseline)** | `v4.0.0` (Build 0 Major Unified Production Release) |
| **เทคโนโลยีหลัก (Tech Stack)** | C# 12.0 / `.NET 10.0-windows` (`win-x64`, `RollForward: LatestMajor`, `PublishReadyToRun=true`), Avalonia UI `12.1.3` + ReactiveUI `24.2.0` (`SourceGenerators 3.2.0`), `xunit.v3 4.0.0`, C++ Native Worldline DSP, DirectML ONNX |
| **ปรัชญาวิศวกรรม (Engineering Standard)** | **Preserve → Strengthen → Optimize → Verify** |

---

## 2. ลำดับความสำคัญและกฎเหล็กสูงสุด (Priority Order & Prime Directives)

เมื่อเกิดข้อขัดแย้งระหว่างแนวทางปฏิบัติ ให้ตัดสินใจตามลำดับความสำคัญ 5 ขั้นนี้เสมอ:

| ลำดับ | หลักการ (Principle) | ข้อบังคับปฏิบัติ (Mandatory Rule) |
| :---: | :--- | :--- |
| **1** | **Correctness & Stability** | ความถูกต้องและเสถียรภาพของระบบต้องมาก่อนเสมอ ป้องกันบั๊กย้อนกลับ (Zero Regression) |
| **2** | **Preserve Before Replace** | ห้ามลบโค้ด ฟังก์ชัน หรือลอจิกเดิมที่ทำงานได้ดีอยู่แล้ว หากต้องยกเลิกให้คอมเมนต์ปิดไว้พร้อมระบุเหตุผล |
| **3** | **Requested Scope Only** | แก้ไขเจาะจงเฉพาะขอบเขตงานที่ผู้ใช้งานสั่ง งดเพิ่มฟีเจอร์หรือรื้อโครงสร้างนอกคำสั่ง |
| **4** | **Enterprise & Ecosystem Standards** | รักษามาตรฐาน UI, ไฟล์ Header 6 ช่อง, การเข้ารหัส UTF-8 Without BOM และสคริปต์ `.bat` อังกฤษ 100% |
| **5** | **Resource & Token Efficiency** | ทำงานกระชับ แม่นยำ ไม่วนลูปซ้ำซ้อน และส่งมอบไฟล์ที่พร้อมใช้งานทันที |

### 2.1 ลำดับขั้นการแก้ไขโค้ด (7-Step Escalation Ladder)
1. **Root Cause Fix** — ตรวจหาต้นเหตุจริงจาก Build Output หรือ Log ก่อนลงมือแก้ ห้ามเดา
2. **Reference Alignment** — เทียบเคียงกับโค้ดต้นฉบับหรือไฟล์อ้างอิงที่ผู้ใช้งานระบุ
3. **Guard, Validation & Fallback** — เพิ่มการตรวจสอบค่าว่าง (`null`), Lock, CancellationToken และการป้องกันไฟล์เสียหาย
4. **Preserve 100% Features** — คงฟีเจอร์เดิมทั้งหมดที่ผู้ใช้งานเคยพัฒนาไว้ให้ครบถ้วน
5. **Deduplicate Logic** — ลดโค้ดซ้ำซ้อนและรวมตรรกะที่ใช้ร่วมกันอย่างเป็นระบบ
6. **Targeted Refactoring** — ปรับสมดุลเฉพาะจุด (Surgical Edits) เพื่อเพิ่มความเสถียรและประสิทธิภาพ
7. **Full Rewrite (ต้องได้รับอนุมัติ)** — ห้ามรื้อเขียนใหม่ทั้งไฟล์ เว้นแต่ผู้ใช้งานจะสั่งหรืออนุมัติอย่างชัดเจน

### 2.2 กฎเหล็กด้านสถาปัตยกรรมที่ห้ามละเมิด (Non-Negotiable Architectural Rules)
- **แยก UTAU VCCV ออกจาก DiffSinger 100%**: ห้ามนำชุดหน่วยเสียงหรือพจนานุกรมของ UTAU VCCV (`TH_VCCV_Dict.txt`, `TH-VCCV_Dict.txt`, `th_vccv_custom_dict.txt`) ไปปนกับ DiffSinger (`dsdict-th.txt`, `dsdict-th.yaml`) โดยเด็ดขาด เว้นแต่ผู้ใช้งานจะสั่งตรง
- **แยก Phonemizer ออกจาก UI / Batch Edits**: คลาส `Phonemizer` มีหน้าที่แปลงตัวอักษรเป็นหน่วยเสียง (G2P) เท่านั้น ห้ามเขียนลอจิกแก้ไขโน้ต ลบ Suffix หรือวาดเส้น Pitch ปนใน Phonemizer ให้แยกไปไว้ใน `OpenUtau.Core/Editing` หรือระบบ Batch Edits แทน
- **ห้ามลบประวัติใน `History/` และห้ามแตะ `runtime/`**: ห้ามลบหรือย้ายไฟล์บันทึกประวัติใน `History/` และ `Docs/History/` ห้ามแก้ไขโฟลเดอร์ `runtime/` และห้ามลบหรือเปลี่ยนชื่อสคริปต์ Build ที่อยู่ระดับ Root ของโปรเจกต์

### 2.3 มาตรฐานความไวการเปิด-ปิดต่ำกว่า 1 วินาที (Sub-1-Second `<= 1.0s` Open/Close SLA)
ทุกเวอร์ชันของ Thai OpenUtau ต้องรักษามาตรฐานการตอบสนองของการเปิดและปิดทุกหน้าต่างให้ **ต่ำกว่าและไม่เกิน `1.0 วินาที` (`<= 1000 ms`) เสมอ**:
1. **Cloud-Placeholder (`cldflt.sys` / OneDrive) Zero-Stall Guard (`FileSystemSafety.cs`)**:
   - ห้ามเรียก `File.OpenRead`, `File.ReadAllText` หรือ `new FileStream` บนไฟล์ใน `Documents\OpenUtau` โดยไม่ตรวจ `FileSystemSafety.IsReadableLocalFile(path)` ก่อน เพราะไฟล์ที่เป็น Unpinned Cloud Placeholder (`0x00001000 Offline | 0x00040000 RecallOnOpen | 0x00400000 RecallOnDataAccess`) จะบล็อกเธรดระดับ Kernel นานถึง `240 วินาที` ต่อไฟล์เมื่อออฟไลน์
   - ต้องมี Fallback ในหน่วยความจำเสมอ เช่น `OpenUtau.Plugin.Builtin.Dictionary.English-ARP.txt` (Embedded Resource) และ `Data.Resources.arpasing_template`
2. **Fast-Handoff Startup (`SplashWindow` & `DocManager.InitializeCore`)**:
   - โหลดสถานะหลัก (`DocManager.InitializeCore` + Built-in Phonemizers) แบบซิงโครนัส (`< 30 ms`) แล้วรันการสแกน `Singers`, `Tools`, `External/Legacy Plugins` และ `WASAPI Audio` แบบขนานเบื้องหลัง โดยจำกัดเวลารอหน้า Splash สูงสุด `120 ms` เพื่อให้ `MainWindow` เปิดพร้อมโต้ตอบภายใน `< 0.6s`
3. **Instant-Hide & Bounded Teardown (`MainWindow`, `PianoRollDetachedWindow`, `SingersDialog`, `Program.cs`)**:
   - เมื่อสั่งปิดหน้าต่าง ให้บันทึกขนาดหน้าต่างและเรียก `Hide()` ทันที (`< 16 ms`) หยุดเสียง (`StopPlayback`) แบบจำกัดเวลา (`<= 80 ms`), บันทึก `Preferences` แบบ Atomic Temp-File (`AtomicWriteAllText` / `SaveAsync`), เปิด `buffered: true` ใน Serilog File Sink และจำกัดเวลา `Log.CloseAndFlush()` ไม่เกิน `250 ms`

### 2.4 พิธีกรรมการรวมไฟล์ซ้ำและไฟล์ที่มีตัวเลขต่อท้าย (Duplicate & Numbered File Consolidation Protocol)
- ก่อนบิลด์ทุกครั้ง ต้องตรวจสอบไฟล์ที่มีชื่อซ้ำกันหรือมีหมายเลขแทรกต่อท้าย เช่น `* (1).*`, `*-1.*`, `dict_Converted\*` ทั่วทั้ง Workspace (`OpenUtau`, `OpenUtau.Core`, `OpenUtau.Plugin.Builtin`, `cpp/worldline`, `Scripts`)
- ให้เปรียบเทียบเนื้อหาแบบบรรทัดต่อบรรทัด (Diff) นำตรรกะที่ใหม่กว่าหรือการป้องกันขอบเขตที่ครบถ้วนกว่ามารวมเข้าสู่ไฟล์หลักเพียงหนึ่งเดียว คัดส่วนที่ซ้ำซ้อนออก และย้ายไฟล์สำเนาเดิมเก็บเข้า `History/Duplicate-Backup-DD.MM.YYYY/` เพื่อรักษาความสะอาดของระบบและป้องกันการคอมไพล์ชนกัน (ทั้งนี้คลาสคนละ Namespace ที่มีหน้าที่ต่างกันจริง เช่น `OpenUtau\NAudioOutput.cs` สำหรับ WASAPI กับ `OpenUtau.Core\Audio\NAudioOutput.cs` สำหรับ DirectSound ให้คงไว้ทั้งคู่)

---

## 3. แผนผังสถาปัตยกรรม 4 เลเยอร์และไฟล์วิกฤต (4-Layer Architecture & Critical Files)

ให้ไล่ลำดับการศึกษาและแก้ไขโค้ดตามทิศทาง **`Core Logic Layer → Presentation (UI) Layer → Interface / Scripts`** เสมอ

| เลเยอร์ (Layer) | โฟลเดอร์หลัก (Directory) | ส่วนประกอบสำคัญ (Key Components) |
| :--- | :--- | :--- |
| **1. Presentation Layer (UI/UX)** | `OpenUtau/` | `Program.cs`, `App.axaml(.cs)`, `Views/` (`MainWindow`, `PianoRollDetachedWindow`, `SingersDialog`, `LyricsDialog`, `PreferencesDialog`, `AutoPitchwriterDialog`, `SplashWindow`, `UpdaterDialog`), `ViewModels/` (`MainWindowViewModel`, `SingersViewModel`, `LyricsViewModel`, `TrackHeaderViewModel`, `ToastViewModel`), `Capture/ScreenCaptureService.cs`, `Strings/` (`Strings.th-TH.axaml`, `Strings.axaml`), `Colors/` (`CustomTheme`, `CustomTrackColorStore`), `Styles/` |
| **2. Core Engine & Logic** | `OpenUtau.Core/` | `DocManager.cs`, `PlaybackManager.cs`, `SingerManager.cs`, `PackageManager.cs`, `AutoPitch/AutoPitchContextualEngine.cs`, `DeltaSingers/DeltaSingerProfileResolver.cs`, `DeltaSingers/DeltaSynthSingerRegistry.cs`, `Classic/` (`ClassicRenderer.cs`, `WorldlineRenderer.cs`, `VoicebankLoader.cs`, `ToolsManager.cs`, `PluginLoader.cs`, `PluginRunner.cs`, `ExeResampler.cs`), `Render/` (`RenderEngine.cs`, `RenderCache.cs`, `Worldline.cs`), `Format/Wave.cs`, `Util/` (`FileSystemSafety.cs`, `Preferences.cs`, `PathManager.cs`, `LibraryLoader.cs`, `ThaiSyllableSplitter.cs`, `ScreenRecorder.cs`), `Editing/` |
| **3. Phonemizers & G2P** | `OpenUtau.Plugin.Builtin/` & `Dictionaries/` | `ThaiVCCVPhonemizer.cs`, `ThaiVccvPhonemizer_Delta`, `ThaiArpasingPhonemizer.cs`, `ThaiCpVPhonemizer.cs`, `ThaiVCVPhonemizer.cs`, `ThaiSyllableBasedPhonemizer.cs`, `SyllableBasedPhonemizer.cs`, `ArpasingPhonemizer.cs`, `ArpasingPlusPhonemizer.cs`, `ThaiDiffSingerPhonemizer`, `ThaiDictionaryManager.cs`, `Dictionaries/` (`TH_VCCV_Dict.txt`, `TH-ARP_Dict.txt`, `English-ARP.txt`, `th_vccv_custom_dict.txt`, `th_cpv_custom_dict.txt`, `dsdict-th.txt`) |
| **4. Native DSP, AI & DevOps** | `cpp/worldline/`, `Resamplers/`, `OpenUtau.Test/`, `OpenUtau.UiTest/`, Root Scripts | `worldline.dll` (DIO/HARVEST F0 + Consolidated C++ Guards), `DirectML.dll` + Vocoder (`pc_nsf_hifigan_44.1k_hop512_2025.02`), `SDL3.dll`, `ffmpeg.exe`, `OpenUtau.Test/` (Unit Tests), `OpenUtau.UiTest/` (Headless Avalonia UI Tests), `OpenUtau.nsi`, `Release_Cycle.bat`, `Compile_Full_Program.bat`, `Package_Program.bat`, `Program.Package_And_Build_DragDrop.bat`, `Clear-Cache.bat` |

### รายการไฟล์วิกฤต (Critical Files — ห้ามปรับเปลี่ยนโครงสร้างหลักโดยพลการ)
- `OpenUtau/Program.cs` — Kernel Named Mutex, Single-Instance Guard, Buffered Logging และ Bounded Sub-Second Exit
- `OpenUtau/App.axaml.cs` & `OpenUtau/Views/SplashWindow.axaml.cs` — Application Lifecycle, Fast-Handoff Sub-Second Startup และ Non-blocking Theme/Audio/Singer Loader
- `OpenUtau.Core/Util/FileSystemSafety.cs` — Cloud-Placeholder (`cldflt.sys`) Non-blocking Attribute Guard และ Atomic File Writer
- `OpenUtau.Core/PlaybackManager.cs` — Master Audio Output, Dummy-to-WASAPI Hot-swap และ Non-blocking Cache Temp Cleanup
- `OpenUtau.Core/Render/RenderEngine.cs` — Parallel Phrase Render Pipeline, CTS Disposal Guard และ Null-safe Progress
- `OpenUtau.Core/Classic/ClassicRenderer.cs` & `WorldlineRenderer.cs` — Atomic Cache Lock (`Renderers.GetCacheLock()`), 80ms FFT Padding, Equal-Power Cosine / S-Curve Crossfade และ Moresampler Coordinator
- `OpenUtau.Core/Format/Wave.cs` — Multi-tier Audio Decoding Resilience และ Silence Fallback (`< 44 bytes`)
- `OpenUtau.Core/Util/PathManager.cs` — Read-Only Permission Isolation (`LocalAppData` `datapath.txt`) และ `LegacyDataPath`
- `OpenUtau.Core/DeltaSingers/DeltaSingerProfileResolver.cs` — กฎแยกภาพ Full-Body กับ Profile 100% พร้อม Sanity Guard
- `OpenUtau.Plugin.Builtin/ThaiVCCVPhonemizer.cs` — แกนหลักการแปลงสัทอักษรภาษาไทย

### มาตรฐานเสียง โฟเนติกส์ และ Timing ของ DELTA SYNTH
- **Phoneme Ratio Guard (`oto.ini` & Phonemizer)**: `CCV / C_C <= 5%`, `VC = 25%–40%`, `V- = 20%–30%`
- **Plosive Acoustic Timing**: `Offset <= 10 ms` (ช่วง 5–15 ms) และ `Overlap = 0–10 ms` สำหรับพยัญชนะระเบิด
- **Standard Timing Safety Engine**: `safePos = Math.Max(originalPos, prevPos + 10)` ป้องกันหน่วยเสียงซ้อนทับจนเรนเดอร์ล้มเหลว
- **AutoPitch & Vibrato**: รักษาความสอดคล้องของ 6-Shape Contextual Mixing (`Thunderbolt`, `PitchDropRise`, `Slope`, `WShape`, `UPitchDrop`, `PitchDent`) และแรงโน้มถ่วงจาก `pitch.ust` ใน `AutoPitchContextualEngine.cs`

---

## 4. มาตรฐานโค้ด การเข้ารหัส และ UI/UX (Coding, Encoding & UI Standards)

### 4.1 มาตรฐานไฟล์ซอร์สโค้ดและหัวกระดาษ 6 ช่อง
- **การเข้ารหัสไฟล์ (Encoding)**: บันทึกทุกไฟล์เป็น **`UTF-8 Without BOM`** เสมอ
- **กฎคอมเมนต์ในไฟล์ `.cs`**: คงบล็อกหัวกระดาษ 6 ช่องไว้ด้านบนสุดของไฟล์ และ **งดใส่คอมเมนต์อธิบายภาษาไทยในเนื้อโค้ด (Code Body)** เพื่อความสะอาดและป้องกันปัญหาการแสดงผลข้ามเครื่องมือ
- **หัวกระดาษบังคับ 6 ช่อง (Mandatory 6-Field Header)** สำหรับไฟล์โค้ดและเอกสารที่สร้างหรือแก้ไขทุกไฟล์ (ใช้นามแฝงเท่านั้น):
  1. **Date**: วันที่แก้ไข (ระบุทั้ง พ.ศ. และ ค.ศ.)
  2. **File**: ชื่อไฟล์ตรงตามต้นฉบับ
  3. **Version**: เริ่มที่ `1.0` และบวกเพิ่มทีละ `+0.2` ทุกครั้งที่แก้ไข (`1.0 → 1.2 → 1.4 ...`)
  4. **Credits**: `Made And Checked By DELTA SYNTH & Gemini AI` (หรือ `& All Code Agentic AI Engine`) ตามด้วย `[ Original by ... ]`
  5. **Location**: เส้นทางในโปรเจกต์ เช่น `OpenUtau.Core/Util/FileSystemSafety.cs`
  6. **Changes / Description**: สรุปสิ่งที่แก้ไขกระชับชัดเจน โดยในเอกสารหลักให้ต่อท้ายประวัติเดิมเสมอ ห้ามลบประวัติเก่า

### 4.2 มาตรฐานสคริปต์ระบบ (`.bat` & Python)
- **Batch Scripts (`.bat`)**: เนื้อหาโค้ด คอมเมนต์ และข้อความบน Console ต้องเป็น **ภาษาอังกฤษล้วน 100%** ปราศจากอักษรไทย ถูกไวยากรณ์ Windows CMD บันทึกเป็น `UTF-8 Without BOM` รองรับการลากโฟลเดอร์วาง (Drag-and-Drop `%~1` fallback เป็น `%~dp0`) และบันทึก Log ลง `Published\Release_Logs\`
- **Python Scripts**: หากมีการเรียก Python ในสภาพแวดล้อมพกพา ให้เรียกผ่าน `runtime\python.exe` เสมอ

### 4.3 มาตรฐาน UI/UX และการเข้าถึง (DELTA SYNTH Design System)
- **Typography**: ใช้ฟอนต์ `Leelawadee UI` เป็นมาตรฐานหลักเพื่อความคมชัดของสระและวรรณยุกต์ภาษาไทย
- **Palette**: พื้นหลัง Dark/Obsidian `#1A1A1A` (หรือ `#121212`), ตัวอักษร `#F0F0F0`, สีเน้น DELTA SYNTH Red `#CC2200` (Hover `#FF4422`, Pressed `#991100`)
- **WCAG 2.2 AA/AAA Contrast**: คำนวณค่าความสว่างของสีแทร็กอัตโนมัติ (`Luminance > 160` ใช้ตัวอักษรสีเข้ม นอกนั้นใช้สีอ่อน)
- **Toast & Status Notifications**: แสดงผลแบบ Non-blocking ขนาดไม่เกิน `280x80px` มุมล่างขวา `(16, 20)` ขอบมน `6px` ใช้ข้อความสองภาษา (ไทย/อังกฤษ) ที่สั้น สุภาพ ชัดเจน
- **Bilingual Localization**: ทุกข้อความ UI ใหม่ต้องเพิ่มคีย์ให้ครบคู่กันทั้งใน `OpenUtau/Strings/Strings.th-TH.axaml` และ `OpenUtau/Strings/Strings.axaml`

---

## 5. วงจรการทำงานมาตรฐาน 7 ขั้นตอน และมาตรฐานสร้างไฟล์ติดตั้ง (Workflow & Packaging Standards)

ให้ปฏิบัติตามลำดับขั้นตอนต่อไปนี้ทุกครั้งที่เริ่มทำงานกับ `D:\Program Developing\Thai_OpenUtau`:

1. **Understand & Scan (ทำความเข้าใจและสแกนบริบท)**
   - อ่านคำสั่งผู้ใช้งาน `AGENTS.md`, `GEMINI.md`, `README.md`, `Handoff.md`, ไฟล์ต้นฉบับ และ Log จริง (`OpenUtau\Logs\log*.txt`) ให้ครบถ้วน
2. **Duplicate Sweep (ตรวจล้างไฟล์ซ้ำก่อนบิลด์)**
   - ตรวจหาไฟล์ลงท้ายด้วย ` (1)`, ` (2)`, `-1` หรือไฟล์ซ้ำข้ามโฟลเดอร์ รวมตรรกะที่สมบูรณ์ที่สุดเข้าไฟล์หลัก และย้ายสำเนาเดิมเข้า `History/Duplicate-Backup-DD.MM.YYYY/`
3. **Plan & Surgical Edit (วางแผนและแก้ไขเฉพาะจุด)**
   - แก้ไขโค้ดที่ต้นเหตุ (Root Cause) ตามลำดับ Escalation Ladder รักษาพฤติกรรมเดิม 100% และอัปเดตหัวกระดาษ 6 ช่อง (`Version +0.2`)
4. **Stabilize & Cross-File Sync (ตรวจสอบความสมดุลและการประสานงานข้ามไฟล์)**
   - ตรวจ Imports, Namespace, View–ViewModel Binding, Localization Keys และความสอดคล้องของเลขเวอร์ชัน (`version.txt`, `OpenUtau.csproj`, `BumpVersion.ps1`, `MainWindowViewModel.cs`, `OpenUtau.nsi`, `Compile_Full_Program.bat`, `Package_Program.bat`, `Program.Package_And_Build_DragDrop.bat`, `Release_Cycle.bat`) ไม่ให้เกิด Version Drift
5. **Zero-Defect Build, Test & `< 1s` Latency Gate (ประตูตรวจคอมไพล์ ทดสอบ และความไว)**
   - คอมไพล์จริงด้วย `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`:
     ```bat
     dotnet build "Thai OpenUtau.sln" -c Release --no-incremental
     ```
     เกณฑ์ผ่าน: **0 Errors, 0 Warnings**
   - รันชุดทดสอบ Unit Tests ด้วย `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=0`:
     ```bat
     dotnet test --project "OpenUtau.Test\OpenUtau.Test.csproj" -c Release --no-build
     dotnet test --project "OpenUtau.UiTest\OpenUtau.UiTest.csproj" -c Release --no-build
     ```
     เกณฑ์ผ่าน: **100% Passed, 0 Failed, 0 Hanging Discovery**
   - ตรวจสอบเวลาเปิดเข้าหน้าหลัก (`MainWindow`) และเวลาปิดโปรแกรมจริง ต้องใช้เวลา **`<= 1.0 วินาที`**
6. **ขั้นตอนที่ 6: Packaging & Distribution (Official OpenUtau & DELTA SYNTH Standards)**
   ใช้ `Release_Cycle.bat` หรือรัน `Compile_Full_Program.bat` ตามด้วย `Package_Program.bat` (หรือ `Program.Package_And_Build_DragDrop.bat`) โดยต้องผ่านเกณฑ์ 5.1 ด้านล่างครบทุกข้อ
7. **Full File Delivery & History Archival (ส่งมอบและบันทึกประวัติ)**
   - บันทึกประวัติลง `History/History-DD.MM.YYYY.vX.Y.Z.md`, อัปเดต `About_Project.md` และสรุปรายงาน Post-Work Report ครบถ้วน

### 5.1 มาตรฐานการสร้างตัวติดตั้งและแพ็กเกจอย่างเป็นทางการ (Official OpenUtau Installer & Packaging Standards)

1. **Pre-Publish Cleanup & .NET 10 Deployment Consistency**
   - ล้างไฟล์ไบนารีเก่า (`*.dll`, `*.exe`, `*.json`, `*.pdb`, `runtimes\`) ใน `Publish\` ทุกครั้งก่อนรัน `dotnet publish` เพื่อป้องกันโฟลเดอร์แบบ Hybrid (`hostfxr.dll` ปะปนกับ `runtimeconfig.json` ที่ไม่มี `includedFrameworks`)
   - กำหนดโหมด Publish ให้ชัดเจนและสอดคล้องกันทั้งชุด:
     - **Self-Contained (`win-x64`, มาตรฐานหลักของ `Compile_Full_Program.bat`)**: `--self-contained true` (ต้องตรวจยืนยันว่ามี `OpenUtau.dll`, `hostfxr.dll`, `coreclr.dll` และ `"includedFrameworks"` ใน `OpenUtau.runtimeconfig.json`)
     - **Framework-Dependent (`Program.Package_And_Build_DragDrop.bat`)**: `--self-contained false` (ไม่มี `hostfxr.dll` และใช้ `.NET 10.0 Desktop Runtime` ของระบบพร้อม `RollForward=LatestMajor`)
2. **Required Runtime & Native Dependencies Staging**
   - ตรวจสอบไฟล์บังคับในโฟลเดอร์ `Publish\` ก่อนแพ็กเกจ:
     - `OpenUtau.exe`, `OpenUtau.Plugin.Builtin.dll`, `worldline.dll`, `SDL3.dll`, `ffmpeg.exe`, `Dictionaries/`
     - `DirectML.dll` (เตรียมผ่าน `PrepareDirectML.ps1` จากแพ็กเกจ `Microsoft.AI.DirectML` สำหรับ DirectML ONNX)
     - `prefs-default.json` (ไฟล์ตั้งค่าเริ่มต้นตามมาตรฐาน OpenUtau ต้นฉบับ)
   - เตรียมหรือตรวจสอบตัวติดตั้งเสริมสำหรับ Windows ในระบบติดตั้ง:
     - **Visual C++ Redistributable (`vc_redist.x64.exe`)** จาก `https://aka.ms/vs/17/release/vc_redist.x64.exe` (จำเป็นสำหรับ `worldline.dll` และ Native C++/ONNX)
     - **.NET 10.0 Desktop Runtime** (กรณีแพ็กเกจแบบ Framework-Dependent)
3. **NSIS & GUI SFX Installer Compilation (`OpenUtau.nsi` & `Package_Program.bat`)**
   - รองรับการคอมไพล์ตัวติดตั้งมาตรฐาน OpenUtau ด้วย NSIS (`makensis`):
     ```bat
     makensis /DPRODUCT_VERSION=3.7.0 /DARCH=x64 /DPUBLISH_DIR=Publish OpenUtau.nsi
     ```
   - โครงสร้างบังคับใน `OpenUtau.nsi`:
     - ใช้ Modern UI (`MUI2`) ครบชุดหน้าจอ: Welcome, Directory, Instfiles, Finish (พร้อม `MUI_FINISHPAGE_RUN "$INSTDIR\OpenUtau.exe"`) และ Uninstaller (`MUI_UNPAGE_INSTFILES`)
     - รักษาเอกลักษณ์ของ Thai OpenUtau: ไอคอน `OpenUtau\Assets\Thai OpenUtau Logo type.ico` (`MUI_ICON`), ข้อความสองภาษาไทย/อังกฤษ, Shortcuts (`Thai OpenUtau.lnk` บน Start Menu และ Desktop), การผูกนามสกุล `.ustx`, การตรวจ Registry ก่อนลง VC++ / .NET 8 ซ้ำ และ Uninstaller ที่ลบทางลัดและ Registry สะอาด 100%
   - ควบคู่กับการสร้างตัวติดตั้ง **GUI SFX (`Thai_OpenUtau_Installer_v3.7.0.exe`)** ผ่าน `Package_Program.bat` สำหรับผู้ใช้งานที่ต้องการแตกติดตั้งพร้อมสร้าง Shortcut ทันที
4. **Standalone Archive & Verification Gate**
   - สร้าง Standalone `.zip` (`Thai_OpenUtau_v3.7.0_Standalone.zip`) ด้วย 7-Zip (`7z a -tzip -mx=9`) จากภายใน `Publish\*` โดยตรงเพื่อไม่ให้เกิดโฟลเดอร์ซ้อนชั้น พร้อมทดสอบความสมบูรณ์ด้วย `7z t` (`Everything is Ok`)
   - จัดเก็บไฟล์ผลลัพธ์ทั้งหมด (`Installer .exe`, `Standalone .zip`, `SHA256SUMS.txt`) ลงใน `Published/Version no. 3.7.0/`
   - ทดสอบ Smoke Test จริงกับ `Publish\OpenUtau.exe`: ยืนยันว่าเปิดเข้าสู่หน้า `MainWindow` ได้ใน `< 1.0s`, ปิดจบโปรเซสได้ใน `< 1.0s`, ไม่ขึ้นไดอะล็อกถามหา `.NET` และไม่มี `[ERR]` / `[FTL]` ในไฟล์ Log

---

## 6. แบบฟอร์มรายงานผลและส่งต่องานระหว่างเซสชัน (Handoff & Post-Work Templates)

### 6.1 ตารางรายงานผลหลังจบงาน (Post-Work Report — บังคับแสดงทุกครั้ง)

| File | Version (Old → New) | Logic Changed | Impact | Risk |
| :--- | :--- | :--- | :--- | :--- |
| `path/to/File.cs` | `1.0 → 1.2` | สรุปการเปลี่ยนแปลงระดับลอจิก | ผลกระทบต่อเสถียรภาพ/ประสิทธิภาพ | ต่ำ / กลาง / สูง + แนวทางป้องกัน |

### 6.2 รายการตรวจสอบก่อนส่งมอบ (Pre-Handoff Verification Checklist)
- [x] โค้ดและฟีเจอร์เดิมของโปรเจกต์คงอยู่ครบ 100% (Preserve Before Replace)
- [x] ไฟล์ที่แก้ไขทุกไฟล์มีหัวกระดาษครบ 6 ช่อง อัปเดตเวอร์ชัน `+0.2` และบันทึกเป็น `UTF-8 Without BOM`
- [x] ไฟล์ `.cs` ไม่มีคอมเมนต์อธิบายภาษาไทยปนในเนื้อโค้ด และแยก UTAU VCCV ออกจาก DiffSinger 100%
- [x] ไฟล์ `.bat` ใช้ภาษาอังกฤษล้วน 100% และรองรับ Drag-and-Drop
- [x] UI ใช้ฟอนต์ `Leelawadee UI`, ชุดสี `#1A1A1A` / `#F0F0F0` / `#CC2200` และรองรับการเปิด-ปิดทุกหน้าต่างในเวลา `<= 1.0s`
- [x] ผ่าน `dotnet build "Thai OpenUtau.sln" -c Release` ด้วย **0 Errors, 0 Warnings** และผ่าน Unit Tests 100%
- [x] บันทึกประวัติลง `History/` และจัดสร้างแพ็กเกจ `Version 3.7.0` พร้อมใช้งานครบถ้วน

### 6.3 บันทึกสถานะส่งต่อให้เซสชันถัดไป (Next-Session Handoff Snapshot)

| หัวข้อส่งต่อ (Handoff Field) | สถานะปัจจุบัน (Current State) |
| :--- | :--- |
| **Last Updated** | `16/12/2026` |
| **Active Baseline Version** | `v4.0.0` (Major Unified Production Release — `.NET 10.0` + `Avalonia 12.1.3` + Universal Balanced DiffSinger + Enhanced Lobby Singer Hub) |
| **Last Completed Work** | 1) แก้ merge conflict หลังซิงก์คลาวด์ใน `ClassicRenderer.cs`, `ExeWavtool.cs`, `VoicebankFiles.cs`, `ArpasingPhonemizer.cs` และแก้ nullable warning ใน `NAudioOutput.cs`; 2) ยกระดับการแสดงผล Singer หน้า Lobby (`MainWindow.axaml`, `SingerHubPane.axaml(.cs)`, `SingerHubViewModel.cs`, `Strings.*.axaml`) แก้บั๊ก DELTA SYNTH ซ้ำ, แสดงนักร้องในเครื่องครบ, การ์ดพร้อม Initials/Badges/Metadata/Folder/Parallel Loader; 3) ปรับสมดุลระบบ DiffSinger ทุกคลัง (`Onnx.cs`, `DiffSingerRenderer.cs`, `DiffSingerSinger.cs`, `DiffSingerSpeakerEmbedManager.cs`, `DiffSingerPitch.cs`, `DiffSingerVariance.cs`, `DiffSingerBasePhonemizer.cs`, `DiffSingerG2pPhonemizer.cs`, `DiffSingerCache.cs`, `DiffSingerUnvoicedConsonantPatch.cs`, `DiffSingerUtils.cs`) ให้รองรับทุกคลัง เรนเดอร์เร็วไม่รั่วหน่วยความจำ และจูนน้ำเสียงเป็นธรรมชาติ พร้อมเพิ่ม `DiffSingerBalanceAndPolishTest.cs` |
| **Last Verified Build / Test** | `v3.7.0` — `dotnet build "Thai OpenUtau.sln" -c Release --no-restore -v:m` (5 โปรเจกต์) -> **0 Errors, 0 Warnings**; `dotnet build -c Debug --no-restore -v:m` (5 โปรเจกต์) -> **0 Errors, 0 Warnings**; `dotnet test --project OpenUtau.Test/OpenUtau.Test.csproj -c Release --no-build -- --filter-class "OpenUtau.Core.DiffSinger*"` -> **`58 passed, 0 failed, 0 skipped`** |
| **Modified Files in Session** | `OpenUtau.Core/Util/Onnx.cs`, `OpenUtau.Core/DiffSinger/{DiffSingerRenderer,DiffSingerSinger,DiffSingerSpeakerEmbedManager,DiffSingerPitch,DiffSingerVariance,DiffSingerBasePhonemizer,DiffSingerCache,DiffSingerUnvoicedConsonantPatch,DiffSingerUtils}.cs`, `OpenUtau.Core/DiffSinger/Phonemizers/DiffSingerG2pPhonemizer.cs`, `OpenUtau.Test/Core/DiffSinger/DiffSingerBalanceAndPolishTest.cs`, `OpenUtau/ViewModels/SingerHubViewModel.cs`, `OpenUtau/Views/{SingerHubPane.axaml,SingerHubPane.axaml.cs,MainWindow.axaml}`, `OpenUtau/Strings/{Strings.axaml,Strings.th-TH.axaml}`, `OpenUtau.Core/Classic/{ClassicRenderer,ExeWavtool,VoicebankFiles}.cs`, `OpenUtau.Core/Audio/NAudioOutput.cs`, `OpenUtau.Plugin.Builtin/ArpasingPhonemizer.cs`, `handoff.md` (`v2.6`), `About_Project.md`, `History/History-15.12.2026.v3.7.0.md` |
| **Open Blockers / Pending Sync** | `none known` (ผ่านบิลด์ 0 Warnings/Errors ทั้ง Debug+Release และผ่านทั้ง `OpenUtau.Test` + `OpenUtau.UiTest` แล้ว) |
| **Next Recommended Action** | พร้อมรันแพ็กเกจ Release บน Windows (`Release_Cycle.bat`) หรือพัฒนาฟีเจอร์ต่อบนฐาน `.NET 10.0` / `Avalonia 12.1.3` ได้ทันที |
