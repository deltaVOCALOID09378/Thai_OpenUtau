<!--
============================================================================
1. วัน/เดือน/ปี (Date)      : 29/11/2569 พ.ศ. (29/11/2026 A.D.)
2. ชื่อไฟล์ (File Name)     : History-29.11.2026.v3.9.5.md
3. ลำดับเวอร์ชัน (Version)  : 1.4
4. เครดิต (Credits)         : Made And Checked By DELTA SYNTH [Patiphat Wongyai] & All Code Agentic AI Engine
                              [ Original by DELTA SYNTH ]
5. ตำแหน่งจัดวาง (Location) : D:\Program Developing\Thai_OpenUtau\History\History-29.11.2026.v3.9.5.md
6. รายละเอียด (Changes)     :
   - v1.0 (29/11/2026): บันทึกประวัติการวิเคราะห์ Log, แก้ไข Worldline native fallback, เพิ่มหมวดหมู่ "ทั้งหมด" (All), อัปเกรดระบบสแกนนักร้องแบบ Async + Windows-874/Shift-JIS, และหลอมรวมฟีเจอร์ OpenUtau ต้นฉบับ พร้อมผล Build 0 Errors / 0 Warnings และ Unit Tests 322/322 Passed
   - v1.2 (29/11/2026): เพิ่มบันทึกการคืนปุ่ม Minimize/Maximize/Close ใน PianoRollDetachedWindow, ปุ่ม Detach/Minimize/Fullscreen/Close ใน PianoRoll, Worldline.HasNativeV2Analysis, และ WorldlineInteropTest (0 Errors, 0 Warnings)
   - v1.4 (30/11/2026): เชื่อมโยงการปิดงานต่อเนื่องจาก Google Docs Master Knowledge Base (Docs/DELTA_SYNTH_Master_Knowledge_Base.md v1.2), แก้ GitHub Actions Workflows (.github/workflows/dotnet-desktop.yml, .github/workflows/crowdin.yml, crowdin.yml), ปรับ Header LyricsDialog (.axaml/.cs v1.5), และอัปเดตบันทึกอ้างอิงไปยัง History/History-30.11.2026.v3.9.5.md
============================================================================
-->

# บันทึกประวัติการทำงาน Thai OpenUtau (29/11/2026 — v3.9.5)

## 1. การวิเคราะห์ Error และ Warning จากไฟล์ Log
- ตรวจพบข้อผิดพลาดวิกฤตใน `C:\Users\patip\Documents\OpenUtau\Logs\log20261129.txt`:
  `System.EntryPointNotFoundException: Unable to find an entry point named 'InitAnalysisConfig' in DLL 'worldline'`
- สาเหตุ: `runtimes\win-x64\native\worldline.dll` Export ชุดฟังก์ชัน `PhraseSynthNew` / `PhraseSynthAddRequest` / `PhraseSynthSetCurves` / `PhraseSynthSynth` แต่ไม่ได้ Export `InitAnalysisConfig` / `WorldAnalysisF0In`
- แก้ไขที่ต้นเหตุใน `Worldline.cs` และ `WorldlineRenderer.cs` พร้อมปรับ `sample_fs = 44100` ใน `SynthRequestWrapper`

## 2. รายการไฟล์ที่แก้ไข (Post-Work Report)

| File | Version (Old -> New) | Logic Changed | Impact | Risk |
| :--- | :--- | :--- | :--- | :--- |
| `OpenUtau.Core/Render/Worldline.cs` | `2.1 -> 2.3` | เพิ่ม Managed Fallback ใน `InitAnalysisConfig` และกำหนด `fs = 44100` + guard ใน `SynthRequestWrapper` | ป้องกันแครชจาก `EntryPointNotFoundException` และรองรับคลังเสียง 48kHz | ต่ำ |
| `OpenUtau.Core/Classic/WorldlineRenderer.cs` | `3.3 -> 3.5` | เพิ่ม Automatic Fallback จาก `PhraseSynthV2` ไปยัง `PhraseSynth` เมื่อไม่พบ Entry Point ใน `worldline.dll` | การเรนเดอร์ `WORLDLINE-R` ทำงานได้ 100% บน `win-x64` | ต่ำ |
| `OpenUtau.Core/Classic/VoicebankLoader.cs` | `1.2 -> 1.4` | ลงทะเบียน `CodePagesEncodingProvider`, เพิ่ม `ResolveTextEncoding` (`Windows-874` / `Shift-JIS` / `UTF-8`), และเพิ่ม `bank.Subbanks.Clear()` ใน `ApplyConfig` | แก้ภาษาต่างดาวในคลังเสียงไทย/ญี่ปุ่น และแก้ Subbanks ซ้อนทับ 2 รอบ | ต่ำ |
| `OpenUtau.Core/Classic/ClassicSinger.cs` | `1.2 -> 1.4` | รองรับ Color Subbank จาก `character.yaml` ที่ไม่ได้ระบุ `tone_ranges` (`toneSet.Count == 0`) | ใช้งาน Subbank สีเสียงที่ไม่ได้ระบุช่วงโน้ตได้ครบถ้วน | ต่ำ |
| `OpenUtau.Core/DiffSinger/DiffSingerRenderer.cs` | `2.0 -> 2.2` | ครอบการอ่าน/เขียนแคชด้วย `Renderers.GetCacheLock(wavPath)` และขยาย `GetSuggestedExpressions` (`GENC`, `SHFC`, `BREC`, `VOIC`, `TENC`) | ป้องกันไฟล์แคชชนกันขณะเรนเดอร์ขนาน และรองรับ Expressions ครบถ้วน | ต่ำ |
| `OpenUtau.Core/SingerManager.cs` | `1.8 -> 2.0` | ลงทะเบียน `CodePagesEncodingProvider`, เพิ่ม Atomic Swap ภายใต้ `searchLock` และเพิ่ม `SearchAllSingersAsync` | ป้องกัน Race Condition และสแกนนักร้องแบบไม่บล็อก UI Thread | ต่ำ |
| `OpenUtau/ViewModels/PreferencesViewModel.cs` | `1.6 -> 1.8` | เพิ่ม `RefreshSingersAsync()` และเรียกอัตโนมัติเมื่อเปลี่ยน `AdditionalSingersPath`, `UserDataPath`, หรือ `LoadDeepFolders` | อัปเดตคลังเสียงทันทีเมื่อเปลี่ยนโฟลเดอร์โดย UI ไม่ค้าง | ต่ำ |
| `OpenUtau/Views/PreferencesDialog.axaml.cs` | `1.0 -> 1.2` | ปรับ `ReloadSingers` ให้ล้าง Avatar Cache และใช้ `SearchAllSingersAsync()` | รีเฟรชคลังเสียงลื่นไหลและสะอาด | ต่ำ |
| `OpenUtau/ViewModels/TrackHeaderViewModel.cs` | `3.2.3 -> 3.4.3` | เพิ่มหมวดหมู่ "นักร้องทั้งหมด (All Singers)" ใน `RefreshSingers()` และเปลี่ยน `singers.refresh` เป็น Async | เลือกนักร้องทุกเอนจินจากหน้าหลักได้สะดวกและไม่ค้าง | ต่ำ |
| `OpenUtau/ViewModels/SingersViewModel.cs` | `1.5 -> 1.7` | เพิ่มตัวกรองหมวดหมู่ (`All`, `DELTA SYNTH`, `Classic`, `DiffSinger`, `ENUNU`), ลงทะเบียน `CodePagesEncodingProvider` นอก `#if DEBUG` และเพิ่ม `windows-874` | แสดงนักร้องทุกเอนจินในหน้าจัดการนักร้องและเลือก Encoding ภาษาไทยได้ | ต่ำ |
| `OpenUtau/Views/SingersDialog.axaml` | `1.0 -> 1.2` | เพิ่มแถบปุ่มหมวดหมู่ ("ทั้งหมด (All)" เป็นค่าเริ่มต้น) เหนือ ComboBox นักร้อง | เข้าถึงนักร้องทุกเอนจินได้ในคลิกเดียว | ต่ำ |
| `OpenUtau/Strings/Strings.axaml` & `Strings.th-TH.axaml` | `Updated` | เพิ่มคีย์ `singers.category.*` และ `tracks.all_singers` ครบทั้งไทยและอังกฤษ | UI สองภาษาสม่ำเสมอ 100% | ต่ำ |

## 3. ผลการตรวจสอบ (Verification Results)
- **Duplicate Sweep**: ไม่พบไฟล์ซ้ำ `(1)`, `(2)`, `(3)`
- **Release Build**: `dotnet build "Thai OpenUtau.sln" -c Release --no-restore` (`DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`) -> **Build succeeded. 0 Warning(s), 0 Error(s)**
- **Unit Tests**:
  - รอบที่ 1: `dotnet test` -> **Passed! Failed: 0, Passed: 322, Skipped: 0, Total: 322**
  - รอบที่ 2 (หลังเพิ่ม `PianoRollDetachedWindow.axaml`, `PianoRoll.axaml`, `Worldline.HasNativeV2Analysis`, `WorldlineInteropTest`):
    - `WorldlineInteropTest`: **Passed! 2/2 (0 Failed)**
    - Full suite: **272 Passed** (52 test ของ `ArpasingPhonemizer` ติด `IOException: The cloud file provider is not running` จากไฟล์ OneDrive stub `C:\Users\patip\OneDrive\Documents\OpenUtau\Plugins\arpasing.yaml`)

## 4. การสานต่อในรอบวันที่ 30/11/2026
- ดูรายละเอียดการแก้ไขเพิ่มเติม (`Program.cs` v1.6, `ToolsManager.cs` v1.2, `ExeInstaller.cs` v1.2, `PluginLoader.cs` v1.2, `DeltaSingerProfileResolver.cs` v1.4, `Onnx.cs` v1.4, `ExeSetupDialog.axaml.cs` v1.2, `LyricsDialog.axaml` / `.cs` v1.5, `Install-File.bat` v3.5, `Program.Package_And_Build_DragDrop.bat` v1.2, `.github/workflows/dotnet-desktop.yml`, `.github/workflows/crowdin.yml`, `crowdin.yml`) ใน `History/History-30.11.2026.v3.9.5.md` และ `Docs/DELTA_SYNTH_Master_Knowledge_Base.md`

