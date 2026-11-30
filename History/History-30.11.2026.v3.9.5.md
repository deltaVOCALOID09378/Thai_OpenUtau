<!--
============================================================================
1. วัน/เดือน/ปี (Date)      : 30/11/2569 พ.ศ. (30/11/2026 A.D.)
2. ชื่อไฟล์ (File Name)     : History-30.11.2026.v3.9.5.md
3. ลำดับเวอร์ชัน (Version)  : 1.0
4. เครดิต (Credits)         : Made And Checked By DELTA SYNTH [Patiphat Wongyai] & All Code Agentic AI Engine
                              [ Original by DELTA SYNTH ]
5. ตำแหน่งจัดวาง (Location) : D:\Program Developing\Thai_OpenUtau\History\History-30.11.2026.v3.9.5.md
6. รายละเอียด (Changes)     :
   - v1.0 (30/11/2026): แก้ไขบิลด์เออเรอร์ใน Program.cs, แก้ไขต้นเหตุการเรนเดอร์ล้มเหลวและแอปแครชจาก Log (ToolsManager, ExeInstaller, ExeSetupDialog, PluginLoader, DeltaSingerProfileResolver, Onnx), แก้สคริปต์ .bat ระดับ Root, และจัดเก็บไฟล์ที่ไม่ได้ใช้งานตามโปรโตคอล /agent-workspace-archive
============================================================================
-->

# บันทึกประวัติการทำงาน Thai OpenUtau (30/11/2026 — v3.9.5)

## 1. การวิเคราะห์ Error และ Warning จาก Build, Logs และ Root Workspace
1. **Build Error ใน `OpenUtau/Program.cs`:** พบโค้ดส่วนเกินนอก `namespace OpenUtau.App` (บรรทัด 426–438) ทำให้คอมไพล์ล้มเหลวด้วย `CS8803` และ `CS0106` (ทั้งที่ `CodePagesEncodingProvider` และ `SearchAllSingersAsync` มีอยู่แล้วในตำแหน่งที่ถูกต้อง)
2. **Resampler Timeout / Silence Fallback (`log20261129.txt`):** `ToolsManager` โหลด `Resamplers\moresampler\Moresampler-Tools.bat` เป็น `ExeResampler` และเลือกเป็นค่าเริ่มต้นของ `Moresampler` ทำให้เปิดเมนู Interactive ค้างจนโดน `ProcessRunner` Timeout และตกลงไปสร้าง Silence Fallback WAV
3. **Unhandled App Crash (`ExeSetupDialog.axaml.cs` & `ExeInstaller.cs`):** การติดตั้ง `.exe` ที่ติด `IOException` (เช่น OneDrive Cloud Stub `TIPS.exe`) หรือปลายทางซ้ำกับต้นทางไม่มี `try/catch` และไม่รีเฟรช `ToolsManager` ทำให้โปรแกรมปิดตัวกะทันหัน
4. **Legacy Plugin Missing Executable (`PluginLoader.cs`):** `Auto Pitch Writer Ver.1.7.0` ถูกโหลดแม้ไม่มี `AutoPitchwriter.exe` จริงบนดิสก์ รวมถึง `Array.ForEach(s, temp => temp.Trim())` ไม่ได้ Trim ค่าจริง
5. **Hardcoded Drive & Empty Catch (`DeltaSingerProfileResolver.cs`):** ค้นหาเฉพาะ `E:\All Voicebank in DELTA SYNTH` ทั้งที่คลังเสียงอยู่บน `D:\` ทำให้แจ้งเตือนไม่พบโฟลเดอร์
6. **Startup/Test Discovery Overhead (`Onnx.cs`):** `Onnx.devices` รัน `OrtEnv.Instance().GetEpDevices()` แบบ Eager ใน static constructor เมื่อ `Preferences.Load()` เรียก `Onnx.getRunnerOptions()`
7. **Batch Scripts (`Install-File.bat` & `Program.Package_And_Build_DragDrop.bat`):** วงเล็บไม่ escape ในบล็อก `if (...)`, คำสั่ง `wmic` ที่ถูกถอดออกทำให้ชื่อ Log เป็น `20261129__00000`, และเครื่องหมาย `&` ใน `:LogMessage` ถูกตีความเป็นคำสั่ง `'SFX' is not recognized`
8. **Workspace Archive Hygiene (`/agent-workspace-archive`):** ย้าย `Program.cs` (สคริปต์ทดสอบชั่วคราว) และ `About-Project.md` (เอกสารซ้ำซ้อน v3.9.3) ออกจาก Root ไปยัง `AI_Agent_Commands_And_Archive/Unused_Files/` พร้อมอัปเดตดัชนีใน `AI_Agent_Commands_And_Archive/README.md`

## 2. รายการไฟล์ที่แก้ไข (Post-Work Report)

| File | Version (Old -> New) | Logic Changed | Impact | Risk |
| :--- | :--- | :--- | :--- | :--- |
| `OpenUtau/Program.cs` | `1.4 -> 1.6` | ลบโค้ดส่วนเกินท้ายไฟล์นอก namespace | แก้ Build Error `CS8803`/`CS0106` | ต่ำ |
| `OpenUtau.Core/Classic/ToolsManager.cs` | `1.0 -> 1.2` | เพิ่ม `IsHelperOrToolScript`, คัดเฉพาะ executable สำหรับ Moresampler, แก้ข้อความ log wavtool | ป้องกันเรียก `Moresampler-Tools.bat` เป็น resampler | ต่ำ |
| `OpenUtau.Core/Classic/ExeInstaller.cs` | `1.0 -> 1.2` | แยก `InstallToDirectory`, ตรวจไฟล์ต้นทาง, สร้างโฟลเดอร์, ป้องกัน copy ทับตัวเอง, รีเฟรช `ToolsManager`, guard `MainScheduler` | ป้องกันแครชและอัปเดตรายการทันที | ต่ำ |
| `OpenUtau/Views/ExeSetupDialog.axaml.cs` | `1.0 -> 1.2` | ครอบ `ExeInstaller.Install` ด้วย `try/catch` และแจ้ง `ErrorMessageNotification` | ป้องกันแอปเด้งปิดเมื่อติดตั้ง Resampler/Wavtool ล้มเหลว | ต่ำ |
| `OpenUtau.Core/Classic/PluginLoader.cs` | `1.0 -> 1.2` | แก้ Trim ในอาเรย์, ตรวจ `File.Exists(Executable)`, แยก error รายไฟล์ | ข้ามปลั๊กอินที่ไฟล์หายโดยไม่ล่มปลั๊กอินอื่น | ต่ำ |
| `OpenUtau.Core/DeltaSingers/DeltaSingerProfileResolver.cs` | `1.2 -> 1.4` | เพิ่ม `ResolveAssetDirectory` (`D:\`, `E:\`, `C:\`, `F:\`) และ `ResolveVoicebanksRoot`, เก็บ `sourceDir` ใน cache, แทนที่ empty catch ด้วย `Log.Warning` | รองรับคลังเสียงข้ามไดรฟ์และตรวจสอบ log ได้ | ต่ำ |
| `OpenUtau.Core/Util/Onnx.cs` | `1.2 -> 1.4` | เปลี่ยน `devices` เป็น `Lazy<Dictionary<int, OrtEpDevice>>` | ลดงาน DirectML enumeration ช่วง startup เมื่อเรียกเฉพาะ `getRunnerOptions()` | ต่ำ |
| `Install-File.bat` | `3.3 -> 3.5` | Escape `^(` `^)` ในบล็อก `if (...)` และปรับแบนเนอร์เป็น `v3.5` | ป้องกัน CMD parser ปิดบล็อกก่อนกำหนด | ต่ำ |
| `Program.Package_And_Build_DragDrop.bat` | `1.0 -> 1.2` | เปลี่ยน `wmic` เป็น PowerShell `Get-Date`, เพิ่ม `DOTNET_ROLL_FORWARD=LatestMajor`, ใช้ `echo(!LOG_MSG!` ใน `:LogMessage`/`:LogWarning`/`:LogError` | แก้ Log timestamp และแก้ `'SFX' is not recognized` | ต่ำ |
| `OpenUtau.Test/Classic/ToolsAndPluginSafetyTest.cs` | `New -> 1.0` | เพิ่ม Unit Test 3 เคสสำหรับ `ToolsManager`, `PluginLoader`, `ExeInstaller` | ยืนยันการป้องกัน Regression | ต่ำ |
| `OpenUtau.Test/DeltaSingers/DeltaSingerProfileResolverTest.cs` | `1.0 -> 1.2` | เพิ่ม Unit Test `ResolveVoicebanksRoot` | ยืนยัน fallback path แบบ deterministic | ต่ำ |
| `AI_Agent_Commands_And_Archive/README.md` | `1.0 -> 1.2` | อัปเดตสารบบไฟล์หลังย้าย `Program.cs` และ `About-Project.md` | ดัชนี Archive ตรงกับไฟล์จริง 100% | ต่ำ |

## 3. ผลการตรวจสอบ (Verification Results)
- **Release Build:** `dotnet build "Thai OpenUtau.sln" -c Release --no-restore --disable-build-servers` -> **Build succeeded. 0 Warning(s), 0 Error(s)**
- **Unit Tests (`.NET 8.0.34` via `XunitFrontController`):**
  - Targeted Regression Tests (`ToolsAndPluginSafetyTest` 3, `DeltaSingerProfileResolverTest` 5, `WorldlineInteropTest` 2): **10/10 Passed (0 Failed, 0 Skipped)**
  - Sequential Class Verification (`diag_xunit2` on `.NET 8.0.34`): **268/268 Passed (0 Failed, 0 Skipped)** สำหรับคลาสที่ไม่ติดข้อจำกัดสภาพแวดล้อม (`OpenUtau.Classic.PluginRunnerTest` timeout ช่วง discovery, `OpenUtau.Plugins.ArpasingPhonemizerTest` timeout จาก OneDrive stub, และ `OpenUtau.Plugins.EnToJaTest` ติด `AccessViolationException` ใน `OnnxRuntime` เมื่อรันนอก `OpenUtau.Test\bin`)
- **Batch Smoke Tests:** ทดสอบการรัน `Install-File.bat` บนโฟลเดอร์จำลองและตัวช่วย Log ของ `Program.Package_And_Build_DragDrop.bat` กับสตริงที่มี `&` -> **Passed (Exit code 0)**
- **Standalone Note:** โฟลเดอร์ `E:\Program Files\Thai_OpenUtau_v3.9.5_Standalone` ยังคงเป็นไบนารีจากวันที่ `29/11/2026` (ไม่ได้แก้ไขตามกติกา; สามารถอัปเดตได้โดยรัน `Release_Cycle.bat`)
