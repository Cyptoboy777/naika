# NAIKA 0.3 • Windows x64 preview

Use the latest **0.3** asset from https://github.com/Cyptoboy777/naika/releases. The repository root EXE, checksum and test report are historical 0.1 files. The build service generates the new standalone EXE and matching SHA256.txt, report.txt and THIRD-PARTY.txt.

Unsigned. Verify Get-FileHash .\NAIKA.exe -Algorithm SHA256 against the same release. No separate Python or Node installation. Requires Windows 11 x64, .NET Framework 4.8 and an AVX2 CPU. Do not disable Windows security to run it.

## First session

1. Start the EXE. Check F8 registered. Choose Allow control for the listed tools. Lock privacy revokes this setting.
2. Try typing "note Buy tea then save note". Load latest verifies what was saved. Notes are encrypted in the profile. STOP or F8 invalidates the current task. Resume requires confirmation.
3. Select Whisper • తెలుగు or Whisper • English at the bottom. Hold Hold to talk and speak a short command, then release. Mic on enables continuous listening. Say Hey Naika followed by a command. Auto language detection can be unreliable on short utterances. If necessary choose Privacy and review desktop microphone access yourself.
4. Teach voice can map one short utterance per language to a fixed action. Select Stop and record ఆపు. For continuous personal phrases record Hey Naika separately. Features are stored locally. Use F8 when recognition is uncertain. Stop during Whisper decoding can miss speech unless a trained stop template matches. Synthesized replies depend on installed Windows voices, with English status text.
5. Choose a model in Plan + Ask. Ollama expects a local service on port 11434. llama.cpp expects port 8080. For Gemini, Groq, NVIDIA, OpenRouter, Cerebras or OpenAI, enter the API key in the masked box and click Save key. Verify the editable model ID with your provider. Use "do open the calculator and add seven and five" or "do కాలిక్యులేటర్ తెరిచి ఏడు ఐదు కలుపు". Read the outgoing request and the proposed actions. Approve only expected steps. No model call occurs without a prompt. Provider terms, rates and availability vary.

## Live window and input tools

Choose Allow control, then Watch window. Confirm the ten-minute local session and switch within four seconds to your intended Calculator, Notepad, Paint, Chrome or Edge window. Use a disposable blank document for testing. The LIVE line summarizes controls, selection, focus and change count about every 1.2 seconds while available. Stop watch, F8, minimize, mini mode or privacy lock ends observation. No video stream, OCR or screen recording. Only a listed summary may join a model request, visible in the confirmation. The Commands button shows examples.

| Command | Scope |
|---|---|
| move 40 60 | Move to 40% across and 60% down the watched client area |
| click 40 60 | Standard Calculator buttons, compatible Notepad editor or Paint canvas |
| drag 20 50 70 50 | Select in a supported Notepad editor or drag on a supported Paint canvas |
| key ctrl+a | Select all in the focused Notepad editor |
| write Hello | Send Unicode to Notepad after confirmation. A selection may be replaced. |
| key ctrl+tab | Switch browser tab. Also supports ctrl+shift+tab, pageup and pagedown. |

Use voice with the target active, or refocus it during the countdown after typing the command. Do not touch the pointer during a gesture. A target change or unsupported accessibility pattern can abort the task. A click receipt means that Windows accepted the event. Verify the intended effect yourself. Read-only observation and selected focus or window-state operations retry at most twice with delays. Writes, launches, tab changes, scrolling and gestures are never retried automatically.

## Things to try

| Input | Effect |
|---|---|
| open calculator then press 7+5= | Focus Calculator, invoke standard buttons and check for a display. Check the answer yourself. Existing calculator state matters. |
| open notepad then type Hello | After approval, append to an empty RichEdit tab and check length. Stops if the editor cannot be uniquely identified. |
| switch browser then next tab | Select a visible browser tab via accessibility and check selection. |
| switch browser then scroll down | Verify scroll percentage when the page supports ScrollPattern. |
| switch notepad then maximize | Change and verify window state. |
| search solar energy | Send an approved Google search in the default browser. |
| ask QUESTION | Text answer only. |
| note meeting then save note | Local note and verified encrypted copy. |
| హే నైకా కాలిక్యులేటర్ తెరువు తర్వాత సమయం | Telugu command chain. |

## How it works

Voice or text → local parser or selected model → validated list of up to eight commands → review for model plans and typing → per-step permission and cancellation checks → Windows UI Automation or local action → result checks and progress. After bounded recovery fails, the sequence stops. Stop and give a revised instruction to change direction. No automatic replay.

[Skydive](https://openai.com/index/meet-skydive/) is the interaction reference. [NOCA](https://github.com/NVIDIA/NOCA) separates planning, execution and assessment across sandbox and target. This project implements those roles locally with a fixed action vocabulary. It does not embed NOCA, OpenShell or OpenAI internals. For planning, the model receives the task, tool vocabulary and any watched-window summary shown in the request confirmation. Window checks, browser tab selection, scroll and editor detection run locally. This trades visual generality for a smaller privacy boundary. The build includes whisper.cpp and multilingual Whisper base Q5_1. See THIRD-PARTY.txt.

## Build and test

On a Windows development machine with Git, CMake and Visual Studio C++ tools run ./native/build.ps1 then ./build.ps1 in PowerShell. The native build fetches source at a fixed revision and checks the model hash. The managed build alone without native files omits Whisper. Release automation requires the packaged speech tests. Native test audio is the upstream public speech sample. For a native test build provide the voices directory generated by the speech job in .github/workflows/windows.yml. eSpeak NG generates English and Telugu stop and time clips at 135 and 145 words per minute. The release also includes four short synthetic stop and time references for local phrase matching in Whisper modes. Their test uses a second speech rate. This covers the same synthetic speaker, not your voice. Teach your own phrases if needed. Whisper transcripts are reported independently. A successful template check does not certify Whisper accuracy. The Desktop fixture lines in report.txt document which actions were observed on a disposable hosted window.

No verified physical speech, live provider, real cross-app automation, clean install or sustained performance results. External controls depend on app version, language, accessibility support, window state and Windows foreground restrictions. Chrome and Edge paths must be under Program Files. No arbitrary website DOM interaction, unrestricted pointer control, vision model, full desktop autonomy, automatic replanning or free-form terminal access. See SECURITY.md.
