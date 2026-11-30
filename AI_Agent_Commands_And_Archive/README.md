<!--
  Date         : 30/11/2569 (30/11/2026 A.D.)
  File Name    : README.md
  Version      : 1.2
  Author Credit: Made And Checked By DELTA SYNTH & All Code Agentic AI Engine [ Original by DELTA SYNTH ]
  File Location: AI_Agent_Commands_And_Archive/README.md
  Summary      : Workspace Hygiene & Archive Index synchronized with v3.9.5 root cleanup.
-->

# AI Agent Commands & Workspace Archive — Thai OpenUtau

> **DELTA SYNTH Architecture Standard**  
> **Baseline Version:** `v3.9.5` (`30/11/2026`)  
> **Status:** Active & Enforced  
> **Standard:** Preserve → Strengthen → Optimize → Verify  
> **Engine:** DELTA SYNTH & All Code Agentic AI Engine  

---

## 1. Overview (ภาพรวม)

* **TH:** แฟ้มจัดเก็บสารบบคำสั่ง สคริปต์เฉพาะกิจ ไฟล์สำรอง และบันทึกประวัติการรันคำสั่งของ Agent AI สำหรับโปรเจกต์ `Thai_OpenUtau` เพื่อรักษาไดเรกทอรีราก (Root Directory) ให้สะอาด ปลอดภัย และมีประสิทธิภาพสูงสุดตามหลักการ **Preserve Before Replace** และข้อกำหนดระเบียบ `agent-workspace-archive`
* **EN:** The designated archival repository for AI Agent command runners, utility scripts, auxiliary backups, and execution logs in `Thai_OpenUtau`. This enforces strict root workspace hygiene, ensuring only active production entry points and configuration files reside in the root directory while preserving historical records safely.

---

## 2. Directory Structure & File Index (โครงสร้างสารบบและดัชนีไฟล์)

```
AI_Agent_Commands_And_Archive/
├── Command_Runners/                                  # สคริปต์และตัวรันคำสั่งสำหรับ Agent และระบบ Automation
│   ├── apply_all_delta_synth_fixes.py                # สคริปต์ Python ประยุกต์ชุดแก้ไข DELTA SYNTH
│   ├── DELTA_SYNTH_Auto_Build_And_Sync.bat           # สคริปต์อัตโนมัติสำหรับคอมไพล์และซิงก์โปรเจกต์
│   ├── Publish_Thai_OpenUtau_v3.2.0.bat              # สคริปต์เผยแพร่เวอร์ชัน v3.2.0 ในอดีต
│   ├── Pull Request.bat                              # สคริปต์ Git เช็กเอาต์และดึง Main branch สำหรับ Release
│   ├── Pull Request-1.bat                            # สคริปต์ Git ดึง Head ของ Pull Requests ต่างๆ
│   ├── run.bat                                       # สคริปต์ตรวจสอบการคอมไพล์และโครงสร้างคำศัพท์ VCCV
│   ├── Run_All_Fixes_And_Sync.bat                    # สคริปต์รันชุดแก้ไขทั้งหมดและซิงก์ในอดีต
│   ├── Setup_And_Test_Thai_OpenUtau_v3.2.0.bat       # สคริปต์ติดตั้งและทดสอบเวอร์ชัน v3.2.0
│   ├── update_audio_output.py                        # สคริปต์ Agent ปรับปรุงโมดูล Audio Output
│   └── update_preferences_vm.py                      # สคริปต์ Agent ปรับปรุงโมดูล Preferences ViewModel
├── Unused_Files/                                     # บันทึกประวัติและไฟล์สำรองที่ไม่ถูกเรียกใช้งานหลัก
│   ├── About-Project.md                              # เอกสารสรุปโครงการร่างเดิม v3.9.3 (ฉบับหลักปัจจุบันคือ About_Project.md)
│   ├── All File of (Thai OpenUtau Type5).txt         # รายการไฟล์ Type5 เดิม
│   ├── AutoPitchContextualEngine.v1.2.bak.cs         # สำเนาสำรอง AutoPitchContextualEngine v1.2
│   ├── AutoPitchRandomizerDialog.v1.0.bak.axaml.cs   # สำเนาสำรอง AutoPitchRandomizerDialog v1.0
│   ├── DocManager.v1.1.bak.cs                        # สำเนาสำรอง DocManager v1.1
│   ├── LunaiFiles.txt                                # รายการไฟล์ระบบเสียง Lunai
│   ├── NoteEditStates.v3.1.bak.cs                    # สำเนาสำรอง NoteEditStates v3.1
│   ├── NoteEditStates.v3.2.0.bak.cs                  # สำเนาสำรอง NoteEditStates v3.2.0
│   ├── OpenUtau.slnx                                 # โครงสร้าง Solution แบบ XML เดิม (ใช้ Thai OpenUtau.sln เป็นหลัก)
│   ├── PianoRoll.v3.2.0.bak.axaml.cs                 # สำเนาสำรอง PianoRoll v3.2.0
│   ├── PianoRoll.v3.2.0.dup.bak.axaml.cs             # สำเนาซ้ำซ้อน PianoRoll v3.2.0
│   ├── Program.cs                                    # สคริปต์ทดสอบ NAudio DirectSoundOut ที่ไม่ได้อ้างอิงในโปรเจกต์
│   ├── SingersViewModel.v1.2.bak.cs                  # สำเนาสำรอง SingersViewModel v1.2
│   ├── Strings.th-TH.v3.8.bak.axaml                  # สำเนาสำรองไฟล์ภาษาไทย v3.8
│   ├── Strings.v3.8.bak.axaml                        # สำเนาสำรองไฟล์ภาษาอังกฤษ v3.8
│   ├── Strings.xaml                                  # ไฟล์สตริงภาษาไทยสำรอง
│   ├── version.v95.0.17.bak.txt                      # สำเนาสำรองไฟล์เลขเวอร์ชันเดิม
│   └── VoicebankLoader.v1.0.bak.cs                   # สำเนาสำรอง VoicebankLoader v1.0
└── README.md                                         # เอกสารกำกับสารบบการจัดเก็บ (ฉบับนี้)
```

---

## 3. Maintenance Rules (กฎระเบียบการบำรุงรักษา)

1. **Root Directory Hygiene:**
   - ไดเรกทอรีราก (Root Directory) มีเฉพาะไฟล์คอนฟิกหลัก (`.editorconfig`, `.gitattributes`, `.gitignore`, `Directory.Build.props`, `global.json`, `protect.cedar`), ตัวเปิดระบบและตัวติดตั้งทางการ (`Start-The-Program.bat`, `Auto Compiler.bat`, `Build_All_Installers.bat`, `Compile_Full_Program.bat`, `Package_Program.bat`, `Program.Package_And_Build_DragDrop.bat`, `Release_Cycle.bat`, `Install-File.bat`, `Clean-Files.bat`, `Clear-Cache.bat`), และเอกสารมาตรฐาน (`README.md`, `About_Project.md`, `AGENT.md`, `AGENTS.md`, `GEMINI.md`, `handoff.md`, `SECURITY.md`, `Thai_OpenUtau_Engineering_Dossier.pdf`, `version.txt`)
   - แพ็กเกจและบันทึกผลลัพธ์ถูกจัดเก็บใน `Published/` และ `Docs/History/` / `History/`
2. **Command Runners Isolation:**
   - หาก Agent มีความจำเป็นต้องสร้างสคริปต์ทดสอบ วิเคราะห์ หรืออัปเดตระบบ ให้สร้างและทำงานภายใน `AI_Agent_Commands_And_Archive/Command_Runners/`
3. **Build & Execution Isolation:**
   - ไฟล์ที่อยู่ใน `Unused_Files/` จะไม่ถูกโหลดหรือคอมไพล์โดยตรงจาก `dotnet build` ที่ระดับ Root
   - รักษาสถานะ Zero Known Defects และรักษาความเข้ากันได้ของระบบ 100%
