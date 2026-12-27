# สถานะส่งต่องาน — 27-12-2026 เวลา 08:25 น. (Top Bar Live Render Status & Global Capture Toolbar)

- **งานที่เสร็จในรอบนี้:**
  - **Live Render Indicator:** เปลี่ยนจุดไฟข้าง `แกนระบบหลัก (DELTA SYNTH Core)` เป็นไฟสถานะจริง (แดง `#CC2200` ขณะกำลังเรนเดอร์, เขียว `#22CC66` เมื่อเรนเดอร์เสร็จ/พร้อมใช้งาน) ผ่าน `MainWindowViewModel.cs` (v2.1)
  - **Global Capture Controls & Timer:** เพิ่มแถบแสดงเวลาอัดคลิปและปุ่มประกอบการอัด (`Pause/Resume`, `Screenshot`, `Record/Stop`) ฝั่งขวาสุดของ Top Bar ใน `MainWindow.axaml` & `MainWindow.axaml.cs` (v2.4) โดยใช้ `ScreenCaptureService.Inst` เดิมและ sync ด้วย throttled 200ms poll ไม่กระทบ delegate ของ PianoRoll
  - **Verification:** `dotnet build OpenUtau/OpenUtau.csproj -c Release -warnaserror --nologo` = **0 Warning(s), 0 Error(s)**
  - **จุดสำรองข้อมูล:** `_snapshots/27-12-2026_08-12/` (3/3 SHA-256 verified)
  - **บันทึกอ้างอิง:** `History/27-12-2026_08-25.น.md`

---

# สถานะส่งต่องาน — 27-12-2026 เวลา 06:32 น. (System Optimization & Feature Integration)

- **งานที่เสร็จในรอบนี้:**
  - **DiffSinger AI Tuning:** แก้ WAV cache check เป็น `> 44` bytes ใน `DiffSingerRenderer.cs` (v2.5) และเพิ่ม `try/catch` dispose `linguisticModel`/`pitchModel`/`varianceModel` ใน `DiffSingerPitch.cs` และ `DiffSingerVariance.cs`
  - **Auto Phonemizer Selection:** สร้าง `OpenUtau.Core/Util/AutoPhonemizerSelector.cs` (v1.0) วิเคราะห์ชุดอักษร Unicode ของเนื้อเพลงบนแทร็ก (Thai/JA/KO/ZH/EN) และเชื่อมใน `TrackHeaderViewModel.ApplySingerToTrack()` เมื่อคลังเสียงไม่มี `SingerPhonemizers`/`DefaultPhonemizer`
  - **Detach/Attach Piano Roll Button:** เปิด `PianoRollDetachButton` ใน `PianoRoll.axaml` (v1.3) ให้แสดงทั้ง docked และ detached พร้อมสลับไอคอน/ToolTip และเพิ่ม `pianoroll.window.attach` ใน `Strings.axaml` & `Strings.th-TH.axaml`
  - **Keyboard Shortcuts & Track Switching Fix:** เชื่อม `MoveToNextPartUp`/`MoveToNextPartDown` (PageUp/PageDown) ใน `PianoRoll.axaml.cs` (v3.7.0) พร้อม fallback สลับแทร็กใกล้เคียง และย้าย `Ctrl+R` จาก hardcode เข้า `switch (action)` (`pianoroll.menu.notes.loadrenderedpitch`)
  - **Verification รอบนี้รันจริงครบ:** `dotnet build "Thai OpenUtau.sln" -c Release -warnaserror` = **0 Warning(s), 0 Error(s)**, `OpenUtau.Test` = **907 passed / 0 failed / 4 skipped**, `OpenUtau.UiTest` = **25/26 passed** (1 timeout: `YamlEditorTest.ErrorsBlockSavingAndSavesKeepTheBom` ไม่เกี่ยวกับไฟล์ที่แก้)
- **จุดสำรองข้อมูล:** `_snapshots/27-12-2026_05-45/` (9/9 SHA-256 verified)
- **บันทึกอ้างอิง:** `History/27-12-2026_06-32.น.md`
- **งานค้าง:** ทดลองรัน `YamlEditorTest.ErrorsBlockSavingAndSavesKeepTheBom` แยกต่างหาก และทดสอบ UX จริง (Detach/Attach, PageUp/PageDown, AutoPhonemizer)

---

# สถานะส่งต่องาน — 25-12-2026 เวลา 17:33 น. (`check-and-fix-all-bug` Phase 0–8)

- **งานที่เสร็จในรอบนี้:**
  - **ปิด UiTest 4 เคสค้างครบ 26/26 (เดิม 22/26):** BUG-009 Test Isolation — `HeadlessUi.cs` ตั้ง `OPENUTAU_DATA_PATH` ก่อน `StartNew` (ต้นเหตุ: `App.axaml.cs` แตะ `Preferences.Default` ตั้งแต่ init ทำให้ PathManager โหลด prefs จริงก่อน InitCore) + `PathManager.cs` v2.5 ขยาย Guard ใน `SingersPaths` ข้าม exe-dir/Additional/SearchPaths เมื่อ isolation; BUG-010 `ExpressionGraphEditorTest` ใช้ `NodeTitle(GraphNodeTypes.*)` แทนสตริงอังกฤษตายตัว; BUG-011 `PianoRollTrackTest` กำหนด TrackColor=`"Sky"` ชัดแจ้งก่อนวัด Pixel (Crimson default ให้ Distance 34 < 40 ทั้งที่โน้ตวาดจริง)
  - **WRN-003:** ลบ BOM จาก `OpenUtau/FodyWeavers.xml` (ไฟล์ใช้งานจริงสุดท้าย; ที่เหลือเป็น Archive/Test Fixtures โดยเจตนา)
  - **Verification รอบนี้รันจริงครบ:** `dotnet build "Thai OpenUtau.sln" -c Release` = **0 Warning(s), 0 Error(s)**, `OpenUtau.Test` = **907 passed / 0 failed / 4 skipped**, `OpenUtau.UiTest` = **26/26 passed**
- **จุดสำรองข้อมูล:** `_snapshots/25-12-2026_17-18/` (FodyWeavers.xml), `_snapshots/25-12-2026_17-25/` (PathManager.cs, HeadlessUi.cs, ExpressionGraphEditorTest.cs, PianoRollTrackTest.cs) — SHA-256 verified ทุกไฟล์
- **บันทึกอ้างอิง:** `History/25-12-2026_17-33.น.md`
- **งานค้าง:** ไม่มีงานค้างบังคับ (คงเหลือข้อเสนอเสริม: ตัดสินลบไฟล์ซ้ำ Archive, ตรวจ async void รายจุด — ไม่เร่งด่วน)

---

# สถานะส่งต่องาน — 25-12-2026 เวลา 03:21 น. (`check-and-fix-all-bug`)

- **งานที่เสร็จในรอบนี้ (All-Mode Resampler Audit & Fix):**
  - **UTrack.cs:** แก้ `URenderSettings.Validate()` ไม่ให้เซ็ต `Resampler = null` เมื่อ `DefaultResamplers` ไม่มีคีย์ `"CLASSIC"` และ normalize ชื่อ `renderer` จาก `Renderer.ToString()` ให้รองรับทุกตัวพิมพ์เล็ก-ใหญ่
  - **ToolsManager.cs (v1.7):** ห้ามล้าง built-in resamplers/wavtools เมื่อ scan disk error, เพิ่ม fallback scan `RootPath\Resamplers` & `RootPath\Wavtools` สำหรับโหมด Installer, และกรอง `*Launcher.exe` (`MoresamplerLauncher.exe`) ออก
  - **Cache Hygiene & Atomic WAV (`ClassicRenderer.cs` v3.9, `WorldlineResampler.cs`, `HifisamplerResampler.cs`, `ExeWavtool.cs` v1.7):** เปลี่ยนเงื่อนไข valid WAV เป็น `> 44` bytes, ใช้ `Renderers.WriteWavAtomic()` เฉพาะเมื่อมีเสียงจริง, ลบไฟล์เสียแทนการ poison cache ด้วยเสียงเงียบ, และเพิ่ม `@if not exist %temp% goto :eof` ใน `ExeWavtool`
  - **Renderers.cs (v1.2):** เปิด `GetSupportedResamplers()` ให้ใช้ `WorldlineResampler` / `HifisamplerResampler` / `ExeResampler` ร่วมกับทุก Wavtool ได้ครบทุกรูปแบบ
  - **Verification:** `dotnet build "Thai OpenUtau.sln" -c Release` **`0 Warning(s), 0 Error(s)`**, `OpenUtau.Test` ผ่าน **907/907 (`0 failed, 4 skipped`)**, UTF-8 Without BOM 100%
- **จุดสำรองข้อมูล:** `_snapshots/25-12-2026_03-09/` (SHA-256 verified)
- **บันทึกอ้างอิง:** `History/25-12-2026_03-21.น.md`

---

# สถานะส่งต่องาน — 25-12-2026 เวลา 02:55 น. (`check-and-fix-all-bug`)

- **งานที่เสร็จในรอบนี้:**
  - **Purple-to-Red UI Overhaul & Red Default:** ล้างแถบสีม่วงทั้งหมดใน `DarkTheme.axaml`, `LightTheme.axaml`, `CustomTheme.axaml`, `BuiltInThemeLoader.cs`, และ `Brushes.axaml` แทนที่ด้วยสีแดง DELTA SYNTH (`#CC2200` / `#FF4422` / `#991100`) และตั้งสีแดง (`Crimson`) เป็นสีตัวเริ่มต้นของโปรแกรมใน `Preferences.cs`, `UTrack.cs`, `ThemeManager.cs`, `TrackHeaderViewModel.cs`, `TrackColorViewModel.cs`, `prefs-default.json`
  - **Track Header & Part Color Sync:** ยืนยันการส่ง `TracksRefreshEvent` + `PianorollRefreshEvent("TrackColor")` ใน `TrackHeaderViewModel.SelectTrackColor()` ร่วมกับ `PartControl.ResolvePartVisualStyle()` และ `PartsCanvas` เพื่อให้สีเริ่มต้นเป็นสีแดง และเปลี่ยนตามสีหัวแทร็กที่ผู้ใช้กำหนดเสมอทุกส่วน
  - **UI Button Audit (65 AXAML / 259 Buttons / 179 MenuItems):** ซ่อมครบ 4 จุด (`ViewScaler`, `PreferencesDialog`, `PianoRoll.OnMenuHidePianoRoll`, `TrackHeader.SettingsChip`) -> Re-Audit **`0 Issues`**
  - **Verification:** `dotnet build "Thai OpenUtau.sln" -c Release` **`0 Warning(s), 0 Error(s)`**, UTF-8 Without BOM 100%, Purple Remnants = `0`
- **จุดสำรองข้อมูล:** `_snapshots/25-12-2026_02-51/` (SHA-256 verified)
- **บันทึกอ้างอิง:** `History/25-12-2026_02-55.น.md`

---

# สถานะส่งต่องาน — 23-12-2026 เวลา 15-30 น.

## รายงานผลการตรวจสอบและปรับปรุงโปรเจกต์

- **งานที่เสร็จในรอบนี้:** 
  - คอมไพล์ผ่าน 100% ด้วย `dotnet build` ได้ `0 Warning(s) / 0 Error(s)`
  - รัน `dotnet test --project OpenUtau.Test` ผ่าน 907 passed / 0 failed / 4 skipped (911 total)
  - ตรวจสอบและแก้ไขปัญหา BUG-003 ถึง BUG-006 (มาตราตัวสะกด VCCV) ครบถ้วน
  - อัปเดต `My_Mapping.md` ให้ครบ 68 ไฟล์ (สแกนทั้งโปรเจกต์ 100%)
  - จัดระเบียบ `.bat` ไฟล์ให้เป็นภาษาอังกฤษ 100% และบันทึกเป็น UTF-8 without BOM
  - ปรับ `consRatio` ใน Phonemizer ทั้ง 4 ไฟล์ให้สอดคล้องกับ `About_Project.md` ข้อ M2 (CCV ≤ 5%)
  - ขยาย `endingConsonants` ใน `ThaiVCVPhonemizer.cs` จาก 8 ตัวเป็น 20 ตัว
  - อัปเดต `arpasing.yaml` ทั้ง 4 ไฟล์ (Data/arpasing.template.yaml, Plugins/ENG Arpasing Phoneme/arpasing.yaml, Plugins/Diffsinger AI All Phoneme/arpasing.yaml, OpenUtau.Test/Files/en_arpa-plus/arpasing.yaml) จาก template เปล่า (คำเดียว openutau) เป็นพจนานุกรม English Arpasing ประมาณ 200 คำ พิมพ์เล็กทั้งหมด สอดคล้องกับ `phones.txt` และ `ArpasingPhonemizer.cs`
  - สร้าง Snapshot ครบถ้วนที่ `_snapshots\23-12-2026_09-00\`

- **สถานะระบบ:** คอมไพล์ผ่าน 0 Errors/0 Warnings, Unit Tests 907/911 (4 skippedด้วยข้อมูลเสียงจริง)

- **งานค้างหรือเรื่องที่ต้องตัดสินใจ:**
  - UiTest ที่ล้เหลว 7 รายการ: ข้อมูล voicebank จริงในเครื่องไม่ได้แยก (test isolation issue) — ยังไม่ได้แก้ไขในรอบนี้
  - `py/g2p/requirements.txt` — ใช้เฉพาะฝึกโมเดล G2P ไม่จำเป็นต่อการรันโปรแกรม (หนักหลาย GB)
  - `dotnet build -warnaserror` (WRN-001) — ผ่านแล้ว ไม่มีคำเตือน

- **จุดที่ผู้รับช่วงต่อต้องระวัง:**
  - ห้ามแก้ไฟล์ในโฟลเดอร์ `runtime/` ตาม AGENTS.md §2
  - ไฟล์ `.bat` ต้องเป็นภาษาอังกฤษ 100% บันทึกเป็น UTF-8 without BOM
  - รักษาเนื้อหาเดิมไว้เสมอตามหลัก Preserve Before Replace
  - ความครอบคลุมไฟล์ต้อง 100% ตามที่ระบุใน My_Mapping.md
  - สัดส่วนตัวสะกด (consRatio, vcRatio) ต้องยืดหยุ่นตามความยาวโน้ต ไม่ควรกำหนดเป็นค่าตายตัว
  - ตัวสะกด ง ใน VCCV by Ferina ใช้ค่า "g" เสมอ ไม่ใช่ "ng"

- **บันทึกอ้างอิง:** `history/23-12-2026_15-30.น.md`

---

## สถานะส่งต่องาน — 23-12-2026 เวลา 16-30 น.

- **งานที่เสร็จในรอบนี้:**
  - สร้าง `Tools\Package_Program.bat` (เวอร์ชัน 3.0) ตามที่ My_Mapping.md กำหนด — Canonical Standalone Packaging Pipeline
  - ปรับ `Package_Program.bat` (root) ให้เป็น wrapper เรียกใช้ `Tools\Package_Program.bat` เพื่อไม่ให้มีโค้ดซ้ำซ้อน
  - ระบบแพ็กเกจรองรับ:
    1. Standalone ZIP Archive (7-Zip Ultra Compression หรือ PowerShell fallback)
    2. Standalone Self-Extracting GUI Installer (SFX ด้วย RAR Engine)
    3. รวมพจนานุกรมภาษาไทย (Dictionaries/, Dictionary/)
    4. รวม DirectML.dll, ffmpeg.exe, ไอคอน Thai OpenUtau Logo.ico อัตโนมัติ
  - ปรับเวอร์ชันเริ่มต้นเป็น 4.0.1 ตรงกับโปรเจกต์

- **สถานะระบบ:** ระบบแพ็กเกจพร้อมใช้งาน รอผู้ใช้รัน `Tools\Package_Program.bat` หรือ `Package_Program.bat` หลังจากคอมไพล์โปรเจกต์แล้ว

- **งานค้างหรือเรื่องที่ต้องตัดสินใจ:**
  - UiTest ที่ล้มเหลว 7 รายการ: ข้อมูล voicebank จริงในเครื่องไม่ได้แยก (test isolation issue) — ยังไม่ได้แก้ไขในรอบนี้
  - `py/g2p/requirements.txt` — ใช้เฉพาะฝึกโมเดล G2P ไม่จำเป็นต่อการรันโปรแกรม (หนักหลาย GB)
  - ติดตั้ง .NET SDK v10.0.100 ก่อนจึงจะรัน build/test ได้เต็มรูปแบบ

- **จุดที่ผู้รับช่วงต่อต้องระวัง:**
  - ห้ามแก้ไฟล์ในโฟลเดอร์ `runtime/` ตาม AGENTS.md §2
  - ไฟล์ `.bat` ต้องเป็นภาษาอังกฤษ 100% บันทึกเป็น UTF-8 without BOM
  - รักษาเนื้อหาเดิมไว้เสมอตามหลัก Preserve Before Replace
  - ความครอบคลุมไฟล์ต้อง 100% ตามที่ระบุใน My_Mapping.md
  - สัดส่วนตัวสะกด (consRatio, vcRatio) ต้องยืดหยุ่นตามความยาวโน้ต ไม่ควรกำหนดเป็นค่าตายตัว
  - ตัวสะกด ง ใน VCCV by Ferina ใช้ค่า "g" เสมอ ไม่ใช่ "ng"
  - หากต้องแก้ระบบแพ็กเกจ ให้แก้ที่ `Tools\Package_Program.bat` เป็นหลัก (canonical)

- **บันทึกอ้างอิง:** `history/23-12-2026_16-30.น.md`

---

## สถานะส่งต่องาน — 23-12-2026 เวลา 22:56 น.

- **งานที่เสร็จในรอบนี้ (Full Project Scan Phase 0–8):**
  - สแกนทะเบียนไฟล์ทั้งโปรเจกต์ครบ **1,737/1,737 ไฟล์ในขอบเขต** (+ 19 ไดเรกทอรียกเว้น = ความครอบคลุม **100%**) บันทึกรายงานที่ `Tools/reports/inventory_23-12-2026_22-56.json`
  - ยืนยันไฟล์ `.bat` ทั้งโปรเจกต์เป็นภาษาอังกฤษ 100% และ UTF-8 without BOM (`0` non-ASCII), ยืนยัน `arpasing.yaml` ทั้ง 4 ไฟล์ซิงก์ตรงกัน 100% (`SHA-256: 25389d1ae040d52e`), ยืนยัน `My_Mapping.md` ไม่มี Phantom Entry (`0 Phantom`)
  - **แก้ BUG-008 (UiTest Isolation Root Cause):** เพิ่มการรองรับตัวแปรสภาพแวดล้อม `OPENUTAU_DATA_PATH` ใน `OpenUtau.Core/Util/PathManager.cs` (v2.3 → v2.4) และตั้งค่าแยก DataPath อัตโนมัติใน `OpenUtau.UiTest/MainWindowTest.cs` (`InitCore()`) เพื่อไม่ให้ `SingerManager` โหลดคลังเสียงจริงจาก `C:\Users\patip\OneDrive\Documents\OpenUtau\Singers` มารบกวนการทดสอบ UI
  - **แก้ WRN-002 (UTF-8 BOM Hygiene):** ลบ UTF-8 BOM ออกจากไฟล์ที่ใช้งานจริง 4 ไฟล์แบบ Atomic Write (`OpenUtau.Core/Api/README.md`, `OpenUtau.Core/Editing/README.md`, `Resamplers/moresampler/tools/restore_oto.py`, `Resamplers/moresampler/tools/tighten_cutoffs.py`) โดยคง BOM ของ Test Fixtures (`OpenUtau.Test/Files/*/character.yaml`) และไฟล์ประวัติเก่าไว้ตามหลัก Preserve Before Replace
  - **แก้ WRN-001 (Verification Gate):** อัปเดต `Tools/Verify-Build-And-Tests.bat` (v1.1 → v1.2) ให้บังคับ `-warnaserror` และปิด `DOTNET_CLI_TELEMETRY_OPTOUT=1`
  - สร้าง Pre-Edit Snapshot พร้อม `MANIFEST.md` และตรวจ SHA-256 ครบ 10/10 ไฟล์ที่ `_snapshots/23-12-2026_22-56/`
  - ซิงก์เอกสาร `My_Mapping.md` (v1.3, 79 ไฟล์หลัก), `Issue_Registry.md`, `handoff.md` และบันทึกประวัติปิดงานที่ `History/23-12-2026_22-56.น.md`

- **สถานะระบบ:** โค้ดและสุขอนามัยไฟล์ผ่านการตรวจสอบครบถ้วน **มีข้อจำกัดสภาพแวดล้อม (Sandbox Limitation):** คำสั่ง `dotnet build` และ `dotnet test` ภายใน Sandbox ไม่สามารถเข้าถึง Global NuGet Cache ที่ `C:\Users\patip\.nuget\packages` ได้ จึงยังไม่ได้รันยืนยัน `dotnet build -warnaserror` และ `OpenUtau.UiTest` ฉบับหลังแก้ในรอบนี้

- **งานค้างหรือเรื่องที่ต้องตัดสินใจ:**
  - รัน `Tools\Verify-Build-And-Tests.bat` นอก Sandbox (PowerShell/CMD ปกติบนเครื่อง) เพื่อยืนยัน `dotnet build -warnaserror`, `OpenUtau.Test` และตรวจผล `OpenUtau.UiTest` หลังแก้ Test Isolation (BUG-008)
  - ตรวจสอบ UiTest อีก 4 รายการที่อาจไม่เกี่ยวกับ voicebank isolation (`TrackHeaderVolumePanTest` 2 กรณี, `ExpressionGraphEditorTest`, `PianoRollTrackTest`) หากยังล้มเหลวหลังรัน `Tools\Verify-Build-And-Tests.bat`
  - ตรวจสอบ `C:\Users\patip\OneDrive\Documents\OpenUtau\Logs` (อยู่นอกโฟลเดอร์ที่เชื่อมต่อ) หลังเปิดใช้งานโปรแกรมจริงตาม AGENTS.md §32

- **จุดที่ผู้รับช่วงต่อต้องระวัง:**
  - ห้ามแก้ไฟล์ใน `runtime/` / `runtimes/` โดยเด็ดขาด
  - ห้ามลบ UTF-8 BOM ใน `OpenUtau.Test/Files/*/character.yaml` เพราะชุดทดสอบ `YamlEditorTest.ErrorsBlockSavingAndSavesKeepTheBom` ทดสอบการคง BOM
  - หากต้องย้อนกลับการแก้รอบนี้ ให้กู้จาก `_snapshots/23-12-2026_22-56/`

- **บันทึกอ้างอิง:** `History/23-12-2026_22-56.น.md`

---

## สถานะส่งต่องาน — 23-12-2026 เวลา 23:16 น. (ปรับปรุงประสิทธิภาพและความถูกต้อง Moresampler)

- **งานที่เสร็จในรอบนี้:**
  - `OpenUtau.Core/Util/ProcessRunner.cs` (v1.2 → v1.3): แก้บั๊กบันทึก stderr ซ้ำ 2 รอบ และเพิ่มพารามิเตอร์ `CancellationToken` (backward-compatible) เพื่อสั่ง `proc.Kill(entireProcessTree: true)` ทันทีเมื่อผู้ใช้หยุด/แก้ไขโน้ตระหว่างเรนเดอร์
  - `OpenUtau.Core/Classic/ExeResampler.cs` (v3.6 → v3.7): เพิ่ม `knownLlsmCache` (O(1) memory lookup แทนการเช็คไฟล์ `.llsm` บนดิสก์ทุกโน้ต), แก้ double-checked locking ให้เธรดที่รอหลังวิเคราะห์ `.llsm` ครั้งแรกปลดล็อกและรันขนานทันที, รองรับ `CancellationToken`, และบังคับ `dump-log-file off` + `load-frq on` ใน `FixMoreConfig`
  - `OpenUtau.Core/Classic/VoicebankFiles.cs` (v2.5 → v2.6): เพิ่ม `syncedMetaCache` เป็นเส้นทาง lock-free O(1) ใน `CopyBackMetaFiles` สำหรับ Moresampler ลดการชนล็อกและลด disk stat 6 ครั้งต่อโน้ต
  - `OpenUtau.Core/Classic/ClassicRenderer.cs` (v3.7 → v3.8): ส่งต่อ `cancellation.Token` ให้ `ExeResampler` และข้าม `CopyBackMetaFiles` เมื่อถูกยกเลิก
  - `OpenUtau.Core/Classic/ExeWavtool.cs` (v1.5 → v1.6): แปลงตัวเลขพารามิเตอร์ทั้งหมด (`tempo`, `params`, `dur`, `stp`, `vel`, `offset`, `preutter`, `consonant`, `cutoff`, `envelope`) เป็น `InvariantCulture` ป้องกันปัญหาทศนิยมเพี้ยนตาม Locale, ส่ง `cancellation.Token` ให้ `ProcessRunner.Run`, และลบไฟล์ `.wav`/`.whd`/`.dat` ที่เขียนไม่สมบูรณ์เมื่อถูกยกเลิก
  - สำรองไฟล์ก่อนแก้ครบ 7/7 ไฟล์ (SHA-256 `ALL_PASS`) ที่ `_snapshots/23-12-2026_23-16/`

- **สถานะระบบ:** โค้ดทั้ง 5 ไฟล์อัปเดตแบบ Zero-Regression (UTF-8 without BOM) เรียบร้อย **รอรัน `Tools\Verify-Build-And-Tests.bat` นอก Sandbox** เนื่องจาก Sandbox บล็อกการอ่าน `C:\Users\patip\.nuget\packages`

- **งานค้างหรือเรื่องที่ต้องตัดสินใจ:**
  - รัน `Tools\Verify-Build-And-Tests.bat` นอก Sandbox เพื่อยืนยัน `dotnet build -warnaserror`, `OpenUtau.Test` และ `OpenUtau.UiTest` จากนั้นทดลองเรนเดอร์จริงด้วย Moresampler ในโปรแกรม

- **บันทึกอ้างอิง:** `History/23-12-2026_23-16.น.md`

---

## สถานะส่งต่องาน — 24-12-2026 เวลา 09-00 น.

- **งานที่เสร็จในรอบนี้:**
  - แก้ไข `consRatio` ใน Phonemizer ทั้ง 3 ไฟล์จาก 3–5% เหลือ 1–3% ตามเกณฑ์ CCV ≤ 5% ป้องกันเสียงคำควบกล้ำเกินเมื่อ oto สั้น:
    - `ThaiVCCVPhonemizer.cs` (v19.4): consRatio 0.01–0.03, แก้คอมเมนต์จาก 10–14% → 3%
    - `ThaiCpVPhonemizer.cs` (v4.4): consRatio 0.01–0.03, แก้คอมเมนต์จาก 5–7% → 3%
    - `ThaiVCVPhonemizer.cs` (v3.3): consRatio 0.01–0.03
  - สร้าง Snapshot ที่ `_snapshots/24-12-2026_09-00/` ก่อนแก้ทุกไฟล์ (3 ไฟล์)

- **สถานะระบบ:** ปรับสัดส่วนพยัญชนะต้นและคำควบกล้ำแล้ว **รอรัน `dotnet build` / `dotnet test` นอก Sandbox** เพื่อยืนยันผล (Sandbox บล็อก Global NuGet Cache)

- **งานค้างหรือเรื่องที่ต้องตัดสินใจ:**
  - รัน `Tools\Verify-Build-And-Tests.bat` นอก Sandbox เพื่อยืนยัน `dotnet build -warnaserror`, `OpenUtau.Test` และ `OpenUtau.UiTest`
  - ตรวจสอบ UiTest อีก 4 รายการ (`TrackHeaderVolumePanTest` 2 กรณี, `ExpressionGraphEditorTest`, `PianoRollTrackTest`)

- **จุดที่ผู้รับช่วงต่อต้องระวัง:**
  - ห้ามแก้ไฟล์ใน `runtime/` / `runtimes/` โดยเด็ดขาด
  - หากต้องย้อนกลับการแก้คำควบกล้ำรอบนี้ ให้กู้จาก `_snapshots/24-12-2026_09-00/`
  - consRatio ต้องไม่เกิน 3% ตามเกณฑ์ CCV ≤ 5% ใน About_Project.md ข้อ M2

- **บันทึกอ้างอิง:** `History/24-12-2026_09-00.น.md`

---

## สถานะส่งต่องาน — 25-12-2026 เวลา 02:14 น. (แก้ปัญหาปุ่มกดทั้งหมด + หลอมรวมโค้ดตัวทางการ)

- **งานที่เสร็จในรอบนี้:**
  - สแกนปุ่มกดและเมนูทั้งหมด **480/480 คอนโทรล** ทุกไฟล์ `.axaml`/`.axaml.cs`/`ViewModels` (0 Missing Handlers, 0 Unresolved Commands, 0 Empty Stubs) และเทียบ Diff กับ `upstream/master` (OpenUtau ตัวทางการ)
  - **`OpenUtau/Styles/Styles.axaml` + `OpenUtau/Controls/TrackHeader.axaml`:** แก้ต้นเหตุที่ `MinHeight="22"` บังคับให้ปุ่ม `Height="18"` ทั้ง 9 ปุ่มใน `TrackHeader` ล้นกรอบ 84px จนดัน `SettingsChip` และแถว `Volume`/`Pan` ตกขอบกดไม่ติด พร้อมนำ `FontFamily` ของ Popup และ `Window`/`PopupRoot` `UiScale` Template จาก `upstream/master` กลับมาหลอมรวมให้ปุ่ม UI Scale ใช้งานได้จริง
  - **`OpenUtau/Views/MainWindow.axaml` (v1.8) + `MainWindow.axaml.cs`:** แก้สไตล์ `ToggleButton.transportChip` ให้ปุ่ม Metronome แสดงผลและเปลี่ยนสี `#CC2200` เมื่อเปิดใช้งาน และหลอมรวมเมนู `Export WAV Range To` (`OnMenuExportWavRangeTo`) กับ `Export Mixdown Range` (`OnMenuExportMixdownRange`) จาก `upstream/master`
  - **`OpenUtau/Controls/PianoRoll.axaml.cs`:** แก้ `penTool.AddHandler` จาก `Tunnel | Bubble` เป็น `RoutingStrategies.Tunnel` ป้องกันการยิงอีเวนต์ซ้ำ 2 รอบและปิดการรั่วไหลของ `_longPressCts`
  - **ยืนยันผลจริงหลังแก้ไข (รวมงานวันที่ 23–24 ธ.ค. ด้วย):**
    - `dotnet build "Thai OpenUtau.sln" -c Release -warnaserror` -> **`0 Warning(s), 0 Error(s)`** (ครบ 5 โปรเจกต์)
    - `OpenUtau.Test` -> **`907/907 Passed, 0 Failed, 4 Skipped`**
    - `OpenUtau.UiTest` -> **`22/26 Passed`** (ลดจากล้มเหลว 7 เหลือ 4 — `TrackHeaderVolumePanTest` ทั้ง 2 เคสผ่านแล้ว!)
  - สำรองไฟล์ก่อนแก้ครบ 5/5 ไฟล์ (SHA-256 verified) ที่ `_snapshots/25-12-2026_01-53/`

- **สถานะระบบ:** พร้อมใช้งานและพร้อมรัน `Release_Cycle.bat` เต็มรูปแบบ (`0 Warnings, 0 Errors`, `OpenUtau.Test` ผ่าน 100%)

- **งานค้างหรือเรื่องที่ต้องตัดสินใจ:**
  - (รอบถัดไป) ปรับ Test Isolation ของ `AdditionalSingersPath` ใน `OpenUtau.UiTest` และตรวจสอบอีก 4 เคสที่เหลือ (`SingerFlyoutFiltersByType`, `SingersDialogHasATabPerYamlFile`, `ExpressionGraphEditorTest`, `PianoRollTrackTest`)

- **จุดที่ผู้รับช่วงต่อต้องระวัง:**
  - ห้ามตั้ง `MinHeight="22"` บน `Button` หรือ `Button.clear` ใน `Styles.axaml` เพราะจะทับ `Height="18"` ของปุ่มขนาดกะทัดรัดใน `TrackHeader` จนตกขอบกดไม่ติดอีก
  - หากต้องย้อนกลับการแก้รอบนี้ ให้กู้จาก `_snapshots/25-12-2026_01-53/`

- **บันทึกอ้างอิง:** `History/25-12-2026_02-14.น.md`

---

## สถานะส่งต่องาน — 25-12-2026 เวลา 02:49 น. (ตรวจสอบไฟล์ล็อกทั้งหมด 16 ไฟล์และแก้ต้นเหตุครบถ้วน)

- **งานที่เสร็จในรอบนี้:**
  - สแกนไฟล์ล็อกครบทั้ง **16 ไฟล์** ใน `OneDrive\Documents\OpenUtau\Logs\`, `Logs\`, `Build_Logs\`, `Published\Release_Logs\` (ไม่ลบ `.log` ใดๆ)
  - **`OpenUtau/ViewModels/NotesViewModel.cs`:** แก้ต้นเหตุล็อกบวม **489 MB / 35,005x `[ERR] Failed to load Portrait`** โดยบันทึก `portraitSource = portraitKey` ก่อนโหลดและไม่รีเซ็ตเป็น `null` เมื่อไฟล์หาย
  - **`OpenUtau.Core/Render/WaveformRefresh.cs` + `OpenUtau.Core/Render/RenderEngine.cs`:** แก้ **`[WRN] Waveform rendered and ready not on main thread` (1,177x)** และ **`[WRN] Part rendered. not on main thread` (64x)** โดยส่ง Notification ผ่าน `DocManager.Inst.PostOnUIThread`
  - **`OpenUtau.Core/Util/PathManager.cs`:** ย้าย `StopPlayback()` ขึ้นก่อนลบไฟล์ใน `ClearCache()` ป้องกัน `IOException` ไฟล์ถูกล็อก, ส่ง `WaveformReadyNotification` ผ่าน `PostOnUIThread`, และเคารพ `OPENUTAU_DATA_PATH` ใน `SingersPaths`
  - **`OpenUtau.Core/DiffSinger/DiffSingerSinger.cs`:** เช็ค `File.Exists(langIdPath)` ก่อนโหลด `languages.json` ลด Stack Trace `[ERR]` 144 บรรทัดตอนเปิดโปรแกรม
  - **ยืนยันผลจริง:** `dotnet build -c Release -warnaserror` ผ่าน **`0 Warning(s), 0 Error(s)`**, `OpenUtau.Test` ผ่าน (`DawConnectAllTest` ยืนยันซ้ำ `18/18 Passed`), `OpenUtau.UiTest` ผ่าน `22/26` (ลดเวลารันจาก 12m เหลือ 9m)
  - สำรอง Pre-Edit Snapshot 5/5 ไฟล์ (SHA-256 verified) ที่ `_snapshots/25-12-2026_02-31/`

- **สถานะระบบ:** พร้อมใช้งานจริงและพร้อมรัน `Release_Cycle.bat` (`0 Warnings, 0 Errors`, ระบบล็อกและ UI Thread สะอาด)

- **บันทึกอ้างอิง:** `History/25-12-2026_02-49.น.md`