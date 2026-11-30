&lt;!--
============================================================================
1. วัน/เดือน/ปี (Date)      : 30/11/2569 พ.ศ. (30/11/2026 A.D.)
2. ชื่อไฟล์ (File Name)     : Handoff.md
3. ลำดับเวอร์ชัน (Version)  : 1.8
4. เครดิต (Credits)         : Made And Checked By DELTA SYNTH [Patiphat Wongyai] &amp; All Code Agentic AI Engine
                              [ Original by stakira, DELTA SYNTH &amp; OpenUtau Contributors ]
5. ตำแหน่งจัดวาง (Location) : D:\Program Developing\Thai_OpenUtau\Handoff.md
6. รายละเอียด (Changes)     :
   - v1.0 (29/11/2026): สร้างเอกสารแม่บทแบบแผนการพัฒนาโค้ดและการส่งต่องาน (Master Coding Blueprint &amp; Session Handoff Protocol) สำหรับโปรเจกต์ Thai OpenUtau
   - v1.2 (29/11/2026): อัปเดตสถานะหลังแก้ไข Worldline native fallback, VoicebankLoader Windows-874/subbanks, DiffSinger cache lock/expressions, SingerManager/Preferences async scan, และหมวดหมู่ All ใน TrackHeader/SingersDialog (0 Errors, 0 Warnings, 322/322 Tests Passed)
   - v1.4 (29/11/2026): คืน Title Bar พร้อมปุ่ม Minimize/Maximize/Close ให้ PianoRollDetachedWindow, เพิ่มปุ่ม Detach/Minimize/Fullscreen/Close ใน PianoRoll, เพิ่ม Worldline.HasNativeV2Analysis + WorldlineInteropTest (0 Errors, 0 Warnings, WorldlineInteropTest 2/2 Passed)
   - v1.6 (30/11/2026): แก้ไข build error ใน Program.cs, ป้องกัน ToolsManager เลือก Moresampler-Tools.bat เป็น resampler, ป้องกันแครชใน ExeInstaller/ExeSetupDialog และ PluginLoader, เพิ่ม multi-drive fallback ใน DeltaSingerProfileResolver, ทำ Onnx.devices เป็น Lazy, แก้สคริปต์ Install-File.bat และ Program.Package_And_Build_DragDrop.bat, จัดเก็บ Program.cs และ About-Project.md ตาม /agent-workspace-archive (0 Errors, 0 Warnings, 325/325 Discoverable Tests Passed)
   - v1.8 (30/11/2026): นำเข้าฐานข้อมูลหลักจาก Google Docs ลง Docs/DELTA_SYNTH_Master_Knowledge_Base.md (v1.2), แก้ GitHub Actions Workflows (.github/workflows/dotnet-desktop.yml และแยก crowdin.yml ออกจาก .github/workflows/crowdin.yml), ปรับ Header 6 ช่องมาตรฐานใน LyricsDialog.axaml/.cs (v1.5), และซิงก์ข้อมูลครบทั้ง Local / GitHub (Main) / Google Drive (1rjk2e7bvHWHnrXdyGe4_NGlDgSDYvR6J)
============================================================================
--&gt;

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
| **GitHub Repository** | [deltaVOCALOID09378/Thai_OpenUtau](https://github.com/deltaVOCALOID09378/Thai_OpenUtau) (Branch หลัก: `Main`, [Latest Release](https://www.google.com/search?q=https://github.com/deltaVOCALOID09378/Thai_OpenUtau/releases/tag/OpenUtau-Latest)) |
| **Google Drive Sync Root** | [Thai\_OpenUtau (Google Drive)](https://www.google.com/search?q=https://drive.google.com/drive/folders/1rjk2e7bvHWHnrXdyGe4_NGlDgSDYvR6J) (`OpenUtau.Plugin.Builtin`, `Published`, `History`) |
| **เวอร์ชันฐานปัจจุบัน (Baseline)** | `v3.9.5` (Build 5 Master) |
| **เทคโนโลยีหลัก (Tech Stack)** | C# / `.NET 8.0-windows` (`win-x64`, `RollForward: LatestMajor`, `PublishReadyToRun=true`), Avalonia UI `11.2.4` + ReactiveUI MVVM, C++ Native Worldline DSP, DirectML ONNX |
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

### ลำดับขั้นการแก้ไขโค้ด (7-Step Escalation Ladder)
1. **Root Cause Fix** — ตรวจหาต้นเหตุจริงจาก Build Output หรือ Log ก่อนลงมือแก้ ห้ามเดา
2. **Reference Alignment** — เทียบเคียงกับโค้ดต้นฉบับหรือไฟล์อ้างอิงที่ผู้ใช้งานระบุ
3. **Guard, Validation & Fallback** — เพิ่มการตรวจสอบค่าว่าง (`null`), Lock, CancellationToken และการป้องกันไฟล์เสียหาย
4. **Preserve 100% Features** — คงฟีเจอร์เดิมทั้งหมดที่ผู้ใช้งานเคยพัฒนาไว้ให้ครบถ้วน
5. **Deduplicate Logic** — ลดโค้ดซ้ำซ้อนและรวมตรรกะที่ใช้ร่วมกันอย่างเป็นระบบ
6. **Targeted Refactoring** — ปรับสมดุลเฉพาะจุด (Surgical Edits) เพื่อเพิ่มความเสถียรและประสิทธิภาพ
7. **Full Rewrite (ต้องได้รับอนุมัติ)** — ห้ามรื้อเขียนใหม่ทั้งไฟล์ เว้นแต่ผู้ใช้งานจะสั่งหรืออนุมัติอย่างชัดเจน

### กฎเหล็กด้านสถาปัตยกรรมที่ห้ามละเมิด (Non-Negotiable Architectural Rules)
- **แยก UTAU VCCV ออกจาก DiffSinger 100%**: ห้ามนำชุดหน่วยเสียงหรือพจนานุกรมของ UTAU VCCV (`TH_VCCV_Dict.txt`, `TH-VCCV_Dict.txt`, `th_vccv_custom_dict.txt`) ไปปนกับ DiffSinger (`dsdict-th.txt`, `dsdict-th.yaml`) โดยเด็ดขาด เว้นแต่ผู้ใช้งานจะสั่งตรง
- **แยก Phonemizer ออกจาก UI / Batch Edits**: คลาส `Phonemizer` มีหน้าที่แปลงตัวอักษรเป็นหน่วยเสียง (G2P) เท่านั้น ห้ามเขียนลอจิกแก้ไขโน้ต ลบ Suffix หรือวาดเส้น Pitch ปนใน Phonemizer ให้แยกไปไว้ใน `OpenUtau.Core/Editing` หรือระบบ Batch Edits แทน
- **ห้ามลบประวัติใน `History/`**: ห้ามลบหรือย้ายไฟล์บันทึกประวัติใน `History/` และ `Docs/History/` รวมถึงห้ามลบหรือเปลี่ยนชื่อสคริปต์ Build ที่อยู่ระดับ Root ของโปรเจกต์

---

## 3. แผนผังสถาปัตยกรรม 4 เลเยอร์และไฟล์วิกฤต (4-Layer Architecture & Critical Files)

ให้ไล่ลำดับการศึกษาและแก้ไขโค้ดตามทิศทาง **`Core Logic Layer → Presentation (UI) Layer → Interface / Scripts`** เสมอ

| เลเยอร์ (Layer) | โฟลเดอร์หลัก (Directory) | ส่วนประกอบสำคัญ (Key Components) |
| :--- | :--- | :--- |
| **1. Presentation Layer (UI/UX)** | `OpenUtau/` | `Program.cs`, `App.axaml(.cs)`, `Views/` (`MainWindow`, `PianoRollWindow`, `SingersDialog`, `LyricsDialog`, `AutoPitchwriterDialog`, `SplashWindow`, `UpdaterDialog`), `ViewModels/` (`SingersViewModel`, `LyricsViewModel`, `TrackHeaderViewModel`, `ToastViewModel`), `Capture/ScreenCaptureService.cs`, `Strings/` (`Strings.th-TH.axaml`, `Strings.axaml`), `Colors/`, `Styles/` |
| **2. Core Engine & Logic** | `OpenUtau.Core/` | `DocManager.cs`, `PlaybackManager.cs`, `SingerManager.cs`, `AutoPitch/AutoPitchContextualEngine.cs`, `DeltaSingers/DeltaSingerProfileResolver.cs`, `DeltaSingers/DeltaSynthSingerRegistry.cs`, `Classic/` (`ClassicRenderer.cs`, `WorldlineRenderer.cs`), `Render/` (`RenderEngine.cs`, `RenderCache.cs`, `Worldline.cs`), `Format/Wave.cs`, `Util/` (`PathManager.cs`, `ThaiSyllableSplitter.cs`, `ScreenRecorder.cs`), `Editing/` |
| **3. Phonemizers & G2P** | `OpenUtau.Plugin.Builtin/` & `Dictionaries/` | `ThaiVCCVPhonemizer.cs`, `ThaiVccvPhonemizer_Delta`, `ThaiArpasingPhonemizer.cs`, `ThaiCpVPhonemizer.cs`, `ThaiVCVPhonemizer.cs`, `ThaiSyllableBasedPhonemizer.cs`, `ThaiDiffSingerPhonemizer`, `ThaiDictionaryManager.cs`, `Dictionaries/` (`TH_VCCV_Dict.txt`, `TH-ARP_Dict.txt`, `th_vccv_custom_dict.txt`, `th_cpv_custom_dict.txt`, `dsdict-th.txt`) |
| **4. Native DSP, AI & DevOps** | `cpp/worldline/`, `Resamplers/`, `OpenUtau.Test/`, Root Scripts | `worldline.dll` (DIO/HARVEST F0), `DirectML.dll` + Vocoder (`pc_nsf_hifigan_44.1k_hop512_128bin_2025.02`), `SDL3.dll`, `ffmpeg.exe`, `OpenUtau.Test/` (Unit Tests), `Release_Cycle.bat`, `Compile_Full_Program.bat`, `Package_Program.bat`, `Program.Package_And_Build_DragDrop.bat`, `Clear-Cache.bat` |

### รายการไฟล์วิกฤต (Critical Files — ห้ามปรับเปลี่ยนโครงสร้างหลักโดยพลการ)
- `OpenUtau/Program.cs` — Kernel Named Mutex, Single-Instance Guard และ Graceful Exit
- `OpenUtau/App.axaml.cs` — Application Lifecycle, Global Culture และ Theme Loader
- `OpenUtau.Core/PlaybackManager.cs` — Master Audio Output (SDL3 Low-Latency) และ Hot-swap Audio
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
- **หัวกระดาษบังคับ 6 ช่อง (Mandatory 6-Field Header)** สำหรับไฟล์โค้ดและเอกสารที่สร้างหรือแก้ไขทุกไฟล์:
  1. **Date**: วันที่แก้ไข (ระบุทั้ง พ.ศ. และ ค.ศ.)
  2. **File**: ชื่อไฟล์ตรงตามต้นฉบับ
  3. **Version**: เริ่มที่ `1.0` และบวกเพิ่มทีละ `+0.2` ทุกครั้งที่แก้ไข (`1.0 → 1.2 → 1.4 ...`)
  4. **Credits**: `Made And Checked By DELTA SYNTH [Patiphat Wongyai] & All Code Agentic AI Engine` ตามด้วย `[ Original by ... ]`
  5. **Location**: เส้นทางเต็มในโปรเจกต์ เช่น `D:\Program Developing\Thai_OpenUtau\...`
  6. **Changes**: สรุปสิ่งที่แก้ไขบรรทัดละ 1 ข้อ โดย **ต่อท้ายประวัติเดิมเสมอ ห้ามลบประวัติเก่า**

### 4.2 มาตรฐานสคริปต์ระบบ (`.bat` & Python)
- **Batch Scripts (`.bat`)**: เนื้อหาโค้ด คอมเมนต์ และข้อความบน Console ต้องเป็น **ภาษาอังกฤษล้วน 100%** ปราศจากอักษรไทย ถูกไวยากรณ์ Windows CMD และรองรับการลากโฟลเดอร์วาง (Drag-and-Drop `%~1` fallback เป็น `%~dp0`)
- **Python Scripts**: หากมีการเรียก Python ในสภาพแวดล้อมพกพา ให้เรียกผ่าน `runtime\python.exe` เสมอ

### 4.3 มาตรฐาน UI/UX และการเข้าถึง (DELTA SYNTH Design System)
- **Typography**: ใช้ฟอนต์ `Leelawadee UI` เป็นมาตรฐานหลักเพื่อความคมชัดของสระและวรรณยุกต์ภาษาไทย
- **Palette**: พื้นหลัง Dark/Obsidian `#1A1A1A` (หรือ `#121212`), ตัวอักษร `#F0F0F0`, สีเน้น DELTA SYNTH Red `#CC2200`
- **WCAG 2.2 AA/AAA Contrast**: คำนวณค่าความสว่างของสีแทร็กอัตโนมัติ (`Luminance > 160` ใช้ตัวอักษรสีเข้ม นอกนั้นใช้สีอ่อน)
- **Toast & Status Notifications**: แสดงผลแบบ Non-blocking ขนาดไม่เกิน `280x80px` ใช้ข้อความสองภาษา (ไทย/อังกฤษ) ที่สุภาพ ชัดเจน ระบุสาเหตุและแนวทางแก้ไขได้ตรงจุด
- **Bilingual Localization**: ทุกข้อความ UI ใหม่ต้องเพิ่มคีย์ให้ครบคู่กันทั้งใน `OpenUtau/Strings/Strings.th-TH.axaml` และ `OpenUtau/Strings/Strings.axaml`

---

## 5. วงจรการทำงานมาตรฐาน 7 ขั้นตอน (7-Stage Standard Coding Workflow)

ให้ปฏิบัติตามลำดับขั้นตอนต่อไปนี้ทุกครั้งที่เริ่มทำงานกับ `D:\Program Developing\Thai_OpenUtau`:

1. **Understand & Scan (ทำความเข้าใจและสแกนบริบท)**
   - อ่านคำสั่งผู้ใช้งาน ไฟล์ต้นฉบับ และ `History/` ที่เกี่ยวข้องให้ครบถ้วน
   - อธิบายแผนการทำงานเป็น **ภาษาไทยก่อนเสมอ** (ใช้คำศัพท์เทคนิคสองภาษา ไทย-อังกฤษ) และระบุรายการไฟล์ที่จะแตะอย่างชัดเจน
2. **Duplicate Sweep (ตรวจล้างไฟล์ซ้ำก่อนบิลด์)**
   - ตรวจหาไฟล์ลงท้ายด้วย ` (1)`, ` (2)`, ` (3)` ใน `OpenUtau`, `OpenUtau.Core`, และ `OpenUtau.Plugin.Builtin`
   - หากพบให้รวมโค้ดส่วนที่ถูกต้องเข้าไฟล์หลัก แล้วสำรองไฟล์ซ้ำเข้า `History/Duplicate-Backup-DD.MM.YYYY/` เพื่อไม่ให้ MSBuild คอมไพล์ชนกัน
3. **Plan & Surgical Edit (วางแผนและแก้ไขเฉพาะจุด)**
   - แก้ไขโค้ดตามลำดับ Escalation Ladder โดยรักษาโครงสร้าง การเยื้องบรรทัด และกลไกเดิมไว้ครบถ้วน
   - อัปเดตหัวกระดาษ 6 ช่อง (`Version +0.2` และต่อท้าย `Changes`)
4. **Stabilize & Cross-File Sync (ตรวจสอบความเชื่อมโยงข้ามไฟล์)**
   - ตรวจ Imports, Namespace, View–ViewModel Binding, Localization Keys และไฟล์ที่เรียกใช้ข้ามโปรเจกต์
   - ตรวจไม่ให้เกิด Version Drift ใน `UpdaterViewModel`, `UpdaterDialog`, `PackageManager`, `OpenUtau.nsi` และ `PrepareDirectML.ps1`
5. **Zero-Defect Build & Test Gate (ประตูตรวจคอมไพล์และทดสอบ)**
   - คอมไพล์จริงด้วยคำสั่ง:
     ```bat
     dotnet build "Thai OpenUtau.sln" -c Release --no-restore
     ```
     เกณฑ์ผ่าน: **0 Errors, 0 Warnings** (ห้ามปิด Warning ด้วยการ suppress โดยไม่แก้ต้นเหตุ)
   - รันชุดทดสอบ Unit Tests:
     ```bat
     dotnet test "OpenUtau.Test\OpenUtau.Test.csproj"
     ```
     เกณฑ์ผ่าน: **100% Passed, 0 Failed**
6. **Packaging & Distribution (เมื่อมีการออกบิลด์ใช้งานจริง)**
   - ใช้ `Release_Cycle.bat` (ไปป์ไลน์ 7 ขั้นตอน) หรือ `Program.Package_And_Build_DragDrop.bat`
   - ตรวจสอบชุดไฟล์ปลายทางใน `Publish/` และ `Published/Version no. [Ver]/` ได้แก่ `OpenUtau.exe`, `worldline.dll`, `DirectML.dll`, `SDL3.dll`, `ffmpeg.exe`, `Dictionaries/`, `.NET 8.0 Desktop Runtime`, ตัวติดตั้ง SFX (ไอคอน `Thai OpenUtau Logo type.ico`), Standalone ZIP (7-Zip Ultra) และ `SHA256SUMS.txt`
7. **Full File Delivery & History Archival (ส่งมอบและบันทึกประวัติ)**
   - ส่งมอบโค้ดเป็น **ไฟล์เต็มฉบับสมบูรณ์พร้อมวางทับ (Full Drop-in Ready)** ห้ามตัดย่อโค้ด
   - จำกัดการส่งมอบไม่เกิน **3 ไฟล์ต่อรอบ** เรียงลำดับ `Core/Logic → UI → Script/Config`
   - บันทึกประวัติลง `History/History-DD.MM.YYYY.Version.md` และอัปเดต `About-Project.md` / `About_Project.md` เมื่อมีการเปลี่ยนแปลงระดับสถาปัตยกรรม

---

## 6. แบบฟอร์มรายงานผลและส่งต่องานระหว่างเซสชัน (Handoff & Post-Work Templates)

### 6.1 ตารางรายงานผลหลังจบงาน (Post-Work Report — บังคับแสดงทุกครั้ง)

| File | Version (Old → New) | Logic Changed | Impact | Risk |
| :--- | :--- | :--- | :--- | :--- |
| `path/to/File.cs` | `1.0 → 1.2` | สรุปการเปลี่ยนแปลงระดับลอจิก | ผลกระทบต่อเสถียรภาพ/ประสิทธิภาพ | ต่ำ / กลาง / สูง + แนวทางป้องกัน |

### 6.2 รายการตรวจสอบก่อนส่งมอบ (Pre-Handoff Verification Checklist)
- [ ] โค้ดและฟีเจอร์เดิมของโปรเจกต์คงอยู่ครบ 100% (Preserve Before Replace)
- [ ] ไฟล์ที่แก้ไขทุกไฟล์มีหัวกระดาษครบ 6 ช่อง อัปเดตเวอร์ชัน `+0.2` และบันทึกเป็น `UTF-8 Without BOM`
- [ ] ไฟล์ `.cs` ไม่มีคอมเมนต์อธิบายภาษาไทยปนในเนื้อโค้ด และแยก UTAU VCCV ออกจาก DiffSinger 100%
- [ ] ไฟล์ `.bat` ใช้ภาษาอังกฤษล้วน 100% และรองรับ Drag-and-Drop
- [ ] UI ใช้ฟอนต์ `Leelawadee UI`, ชุดสี `#1A1A1A` / `#F0F0F0` / `#CC2200` และอัปเดต `Strings.th-TH.axaml` คู่กับ `Strings.axaml`
- [ ] ผ่าน `dotnet build "Thai OpenUtau.sln" -c Release` ด้วย **0 Errors, 0 Warnings** และผ่าน Unit Tests 100%
- [ ] บันทึกประวัติลง `History/` และส่งมอบครบจำนวนไฟล์แบบเต็มฉบับ (Full Drop-in Ready)

### 6.3 บันทึกสถานะส่งต่อให้เซสชันถัดไป (Next-Session Handoff Snapshot)

คัดลอกและอัปเดตบล็อกนี้ท้ายไฟล์ทุกครั้งก่อนจบเซสชันการทำงาน:

| หัวข้อส่งต่อ (Handoff Field) | สถานะปัจจุบัน (Current State) |
| :--- | :--- |
| **Last Updated** | `30/11/2026` |
| **Active Baseline Version** | `v3.9.5` (Master) |
| **Last Completed Work** | นำเข้าฐานข้อมูลหลัก DELTA SYNTH ลง `Docs/DELTA_SYNTH_Master_Knowledge_Base.md` (`v1.2`), แก้ไข `.github/workflows/dotnet-desktop.yml` และแยก `crowdin.yml` ออกจาก `.github/workflows/crowdin.yml`, ปรับหัวกระดาษ 6 ช่องใน `LyricsDialog.axaml` / `LyricsDialog.axaml.cs` (`v1.5`), ต่อยอดจากงานแก้ไข `Program.cs`, `ToolsManager.cs` (`v1.2`), `ExeInstaller.cs` (`v1.2`), `PluginLoader.cs` (`v1.2`), `DeltaSingerProfileResolver.cs` (`v1.4`), `Onnx.cs` (`v1.4`), `ExeSetupDialog.axaml.cs` (`v1.2`), `Install-File.bat` (`v3.5`), `Program.Package_And_Build_DragDrop.bat` (`v1.2`), และซิงก์ Local / GitHub / Google Drive |
| **Last Verified Build / Test** | `v3.9.5` — `dotnet build "Thai OpenUtau.sln" -c Release --no-restore` (`DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`) -> **0 Errors, 0 Warnings**; Regression Suite (`WorldlineInteropTest`, `ToolsAndPluginSafetyTest`, `DeltaSingerProfileResolverTest`) **10/10 Passed (0 Failed)** |
| **Modified Files in Session** | `OpenUtau/Program.cs` (`v1.6`), `OpenUtau.Core/Classic/ToolsManager.cs` (`v1.2`), `OpenUtau.Core/Classic/ExeInstaller.cs` (`v1.2`), `OpenUtau/Views/ExeSetupDialog.axaml.cs` (`v1.2`), `OpenUtau.Core/Classic/PluginLoader.cs` (`v1.2`), `OpenUtau.Core/DeltaSingers/DeltaSingerProfileResolver.cs` (`v1.4`), `OpenUtau.Core/Util/Onnx.cs` (`v1.4`), `OpenUtau/Views/LyricsDialog.axaml` (`v1.5`), `OpenUtau/Views/LyricsDialog.axaml.cs` (`v1.5`), `Install-File.bat` (`v3.5`), `Program.Package_And_Build_DragDrop.bat` (`v1.2`), `.github/workflows/dotnet-desktop.yml`, `.github/workflows/crowdin.yml`, `crowdin.yml`, `OpenUtau.Test/Classic/ToolsAndPluginSafetyTest.cs` (`v1.0`), `OpenUtau.Test/DeltaSingers/DeltaSingerProfileResolverTest.cs` (`v1.2`), `AI_Agent_Commands_And_Archive/README.md` (`v1.2`), `Docs/DELTA_SYNTH_Master_Knowledge_Base.md` (`v1.2`), `Handoff.md` (`v1.8`), `History/History-29.11.2026.v3.9.5.md` (`v1.4`), `History/History-30.11.2026.v3.9.5.md` (`v1.0`) |
| **Open Blockers / Pending Sync** | 1) `E:\Program Files\Thai_OpenUtau_v3.9.5_Standalone` ยังเป็นไบนารีวันที่ 29/11/2026 (ต้องรัน `Release_Cycle.bat` เพื่อแพ็กเกจใหม่); 2) `PluginRunnerTest` ค้างในช่วง xUnit `[ClassData]` discovery เมื่อรันผ่าน `dotnet test` |
| **Next Recommended Action** | รัน `Release_Cycle.bat` เพื่ออัปเดตแพ็กเกจ Standalone (`E:\Program Files\Thai_OpenUtau_v3.9.5_Standalone`) และตรวจสอบสาเหตุ discovery timeout ของ `PluginRunnerTest` ในรอบถัดไป |
