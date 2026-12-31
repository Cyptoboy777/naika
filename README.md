# NAIKA • Windows x64 developer preview

Unsigned, early build. No Python, Node, installation service, startup task or administrator access required. Review SECURITY.md before use. Windows 11 x64 with .NET Framework 4.8, System.Speech and an installed English desktop recognizer is the intended environment. Do not bypass Windows security warnings.

## Run

1. Download the executable and matching SHA256.txt from the same build. Compare Get-FileHash .\NAIKA.exe -Algorithm SHA256 with that file. A checksum is not publisher authentication.
2. Open NAIKA.exe normally. If F8 cannot register, resolve the conflict and restart. Click Allow control for local actions. A DPAPI-protected preference remembers the decision. Revoke with Lock privacy.
3. Click Mic on for continuous mode or hold Hold to talk and wait for Listening. Windows must allow microphone access to desktop applications. Release allows a short recognition tail. Minimizing disables the microphone. Double-click the tray icon to restore. Close the window to exit.
4. Try “Hey Naika open calculator”, “Hey Naika check screen” or “Hey Naika time”. Stop while listening, press F8 or click STOP. Click Resume and confirm to start accepting new tasks. The mic stays off until requested. Typed commands also work. Try help, open notepad, note Buy tea, save note, open folder and ఆపు. Load latest reads the newest encrypted copy. The folder contains encrypted data, not plain text documents.
5. For questions select a provider and verify the model ID with your provider. Defaults are editable examples. For a remote provider enter a key in the masked field and click Save key. Use ask QUESTION. Local routes expect an already running compatible service on 127.0.0.1 port 11434 or 8080. No model is installed by this app. Search TERMS opens the default browser. Check the exact outgoing text before accepting. Dictation support depends on the desktop speech engine. No provider is contacted at startup.

## Design

English speech grammar or typed text → exact intent and payload → permission gate with cancellation epoch → fixed local action or approved request → verification → UI and optional Windows speech. The planner cannot accept actions from model output. Window counts use UI Automation with no titles. Launch assessment retries window detection five times and can see an already open window. Browser and folder requests are acknowledged without claiming navigation success. Notes are read back after encryption. Provider routes cap output at 256 tokens with limited HTTP 429 retries. Session history stores action type and time.

## Build and QA

Run ./build.ps1 in PowerShell on Windows. The script uses the in-box x64 framework compiler, starts NAIKA.exe --test and generates a fresh checksum and report. Compiler output hashes vary. See report.txt for local measurements. Test working set and CPU cover the synthetic test process, not sustained use. Form construction excludes OS startup. Synthetic speech is a separate diagnostic. A passing test exit does not establish speech access. No live keys, paid requests or actual microphone recordings were used.

## Scope still open

English recognizer initialization was denied in local QA. Telugu and mixed speech, natural bilingual voices, acoustic filtering and physical interruption are unverified or absent. Telugu support is limited to typed aliases. No unrestricted mouse, keyboard, drag, DOM, terminal, VS Code, document organizer, screenshot analysis, native NOCA, autonomous multi-step development, adaptive skills, vision routing, usage accounting or cross-provider fallback. No live provider, physical F8, clean-machine, real browser, external launch, sustained resource or full device tests. Review UPSTREAM.md for the preliminary dependency screen. This is not a production release.
