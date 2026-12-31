# NAIKA • Windows x64

Use the latest release asset from https://github.com/Cyptoboy777/naika/releases. The repository root EXE, checksum and test report are historical 0.1 files. The build service generates the new standalone EXE and matching SHA256.txt, report.txt and THIRD-PARTY.txt.

Unsigned. Verify Get-FileHash .\NAIKA.exe -Algorithm SHA256 against the same release. No separate Python or Node installation. Requires Windows 11 x64, .NET Framework 4.8 and an AVX2 CPU. Do not disable Windows security to run it.

## 1.4.0 • Voice workspace

Click the floating Control computer bar or press Ctrl+Shift+Space. Allow control on first use. Green indicates active recording. Speak directly after enabling the microphone. The same shortcut mutes it. F8 stops both windows. The workspace receives short 16 kHz mono clips by an anonymous local pipe and uses Shruti Telugu offline. Keep the bar visible in a private room. Nearby speech can be interpreted as a command. Cloud mode still requires approval for each text or image transfer. Speech cannot approve a request.

With a task running, a new recognized utterance supersedes the current plan. Pending prompts are rejected. Already sent actions cannot be undone. Remaining work is replanned with up to five recent tool observations. An uninterruptible call may take time to finish. For example, while approval to create old.txt is pending, say “ఫైల్ పేరు revised.txt గా మార్చు”. Inspect the new filename before approving. If recognition changes the filename, reject and type it instead. Free-form tasks need a configured model. The bundled Telugu speech synthesizer is robotic. Recognition is suppressed during playback to avoid echo. Turn off Speak before opening the workspace to disable playback.

Real speech checks use four cropped public Sarvam AI Indic DiarBench Telugu recordings resampled to 16 kHz under CC BY 4.0 (https://huggingface.co/datasets/sarvamai/indic-diarbench, https://creativecommons.org/licenses/by/4.0/). Native script word error counts ignore parenthetical English glosses. These clips test transcription independently from the mid-task UI test, which supplies a Telugu text correction. No user recordings are included. The classic window still uses the original speech implementation.

## 1.3.0 • Agent workspace

Download NAIKA.exe from the release. One Windows executable includes the classic interface, speech model and a PyInstaller workspace with headless Chromium. The first workspace launch extracts temporary files, so allow disk space. Project files live in %LOCALAPPDATA%/NAIKA/My_AI_Drive and are not deleted by Clear data. Agent settings and optional OS keyring entries are separate from classic settings.

Choose Allow control. Enter a task and press Agent workspace, or press Run with the prefix "agent ". The Agent window supports one task at a time and sends answers back to NAIKA. Close the window to return to classic controls. F8 cancels the session. Pending network calls can take time to exit. Stop cannot undo external actions. Use My AI Drive to inspect files.

- Try "create file ideas.txt with Hello from NAIKA" and "list files" without a model.
- For "summarize file ideas.txt" or general plans, choose your local Ollama model in Agent Settings or configure cloud keys and compatible models there.
- In cloud mode try "save page https://example.org/ as example.txt". This shortcut uses HTTPS and writes a new file without sending page text to a model. Safe mode asks before reads. Writes require approval.
- In Settings, enable screen access only with sensitive windows closed. Never approve unknown code. Docker is required for code execution. Details are in [Agent guide](agent/README.md).

The included speech implementation remains the stable 1.1.1 version. Personal recordings and synthetic phrase templates still participate. Human Telugu-English recognition has not been certified.

## 1.1.1

Use “VS Code open cheyyi” as a standalone command. Confirm the executable path to open a new window. This does not run terminal commands. Telugu OCR recognizes selected waiting, error and sensitive screen markers when Windows OCR provides the text. Stable windows are checked less often. Temporary errors are re-read twice without repeating clicks.

In Mixed Auto an unclear direct utterance gets one extra local Whisper pass in Telugu or English. If an alternative appears, review the input before Ask or Run. Stop and privacy lock remain immediate. The extra pass can increase latency. No recording leaves the device.

## 1.1 interaction

Read the scrollable reply above the microphone in full or Mini mode. Try “hello”, “nee peru enti”, “date cheppu”, or “ఇప్పుడు టైం ఎంత చెప్పు”. Local replies need no key. Use Ask for free-form questions. For example, type “AI అంటే ఏమిటి?” and select Ask. Other answers require a running local model or a configured provider and approval. Answers stay in the text panel. Use Run for supported commands, including “open settings” and “open file explorer”. Re-enable control once for the expanded launch permission. A launch request does not verify the destination.

Mixed Auto buffers up to 160 ms before speech and boosts quiet clips before Whisper. Hold to talk for one short request. Review unclear transcripts before choosing Ask or Run. Personal and synthetic phrase matching still precede transcription. Neither synthetic checks nor the text tests measure accuracy on your microphone. Press F8 to stop.

## First session

1. Start the EXE. Check F8 registered. Choose Allow control for the listed tools. Lock privacy revokes this setting.
2. Try typing "note Buy tea then save note". Load latest verifies what was saved. Notes are encrypted in the profile. STOP or F8 invalidates the current task. Resume requires confirmation.
3. Select Whisper • తెలుగు or Whisper • English at the bottom. Press and hold the talk button and speak a short command, then release. Mic on enables continuous listening. Say Hey Naika followed by a command. Auto language detection can be unreliable on short utterances. If necessary choose Privacy and review desktop microphone access yourself.
4. Teach voice can map one short utterance per language to a fixed action. Select Stop and record ఆపు. For continuous personal phrases record Hey Naika separately. Features are stored locally. Use F8 when recognition is uncertain. Stop during Whisper decoding can miss speech unless a trained stop template matches. Synthesized replies depend on installed Windows voices, with English status text.
5. Choose a model in Plan + Ask. Ollama expects a local service on port 11434. llama.cpp expects port 8080. For Gemini, Groq, NVIDIA, OpenRouter, Cerebras or OpenAI, enter the API key in the masked box and click Save key. Verify the editable model ID with your provider. Use "do open the calculator and add seven and five" or "do కాలిక్యులేటర్ తెరిచి ఏడు ఐదు కలుపు". Read the outgoing request and the proposed actions. Approve only expected steps. No model call occurs without a prompt. Provider terms, rates and availability vary.

## Live window and input tools

Choose Allow control, then Watch window. Confirm the ten-minute local session and switch within four seconds to your intended Calculator, Notepad, Paint, Chrome or Edge window. Use a disposable blank document for testing. The LIVE line summarizes controls, selection, focus and change count about every 1.2 seconds while available. Stop watch, F8, minimize, mini mode or privacy lock ends observation. Enable Local vision before watching to run Windows OCR locally on the foreground client area. Other ordinary Windows applications require explicit approval by process. Available actions depend on exposed controls. No video stream or saved screen recording. Only a listed summary may join a model request, visible in the confirmation. The Commands button shows examples.

| Command | Scope |
|---|---|
| find Mountain Sunrise | Local vision checks for requested text and can scroll up to five times. |
| select tab View | Select one matching visible accessible tab and confirm its selection. |
| point to Settings | Move to one uniquely named control without clicking. |
| key pagedown | Navigate a watched app. General apps support limited navigation keys. |
| move 40 60 | Move to 40% across and 60% down the watched client area |
| click 40 60 | Standard Calculator buttons, compatible Notepad editor or Paint canvas |
| drag 20 50 70 50 | Select in a supported Notepad editor or drag on a supported Paint canvas |
| key ctrl+a | Select all in the focused Notepad editor |
| write Hello | Send Unicode to Notepad after confirmation. A selection may be replaced. |
| key ctrl+tab | Switch browser tab. Also supports ctrl+shift+tab, pageup and pagedown. |

Use voice with the target active, or refocus it during the countdown after typing the command. Do not touch the pointer during a gesture. A target change or unsupported accessibility pattern can abort the task. A click receipt means that Windows accepted the event. Verify the intended effect yourself. Read-only observation and selected focus or window-state operations retry at most twice with delays. Writes, launches, tab changes, scrolling and gestures are never retried automatically.

## Telugu-English commands

Use push to talk in Mixed Auto. Examples include "notepad open cheyyi", "time చెప్పు", "next tab కి వెళ్ళు" and "calculator open cheyyi tarvatha time cheppu". Typed commands share the parser. Speech segments are limited to about nine seconds. Whisper transcription can fail even on short phrases. The release includes four mixed synthetic reference phrases for push-to-talk and the active wake window. Reference voices and test voices use different speeds with the same synthesizer. The report distinguishes raw Whisper output from template matches. No general conversational accuracy claim is implied.

Local vision checks the approved foreground window for waiting, protected and error states. It uses Windows OCR, with a fallback to visible accessibility labels if OCR is unavailable or empty. It does not understand every image or app. Use public test content and an installed Windows OCR language. If a window does not expose text, stop and switch off Local vision. The planner receives no raw OCR text. Actions happen in the current user session. Watch approval is temporary.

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

[Skydive](https://openai.com/index/meet-skydive/) is the interaction reference. [NOCA](https://github.com/NVIDIA/NOCA) separates planning, execution and assessment across sandbox and target. This project implements those roles locally with a fixed action vocabulary. It does not embed NOCA, OpenShell or OpenAI internals. For planning, the model receives the task, tool vocabulary and any watched-window summary shown in the request confirmation. Window checks, browser tab selection, scroll and editor detection run locally. This trades visual generality for a smaller privacy boundary. The build includes whisper.cpp and multilingual Whisper small Q5_1. See THIRD-PARTY.txt.

## Build and test

On a Windows development machine with Git, CMake and Visual Studio C++ tools run ./native/build.ps1 then ./build.ps1 in PowerShell. The native build fetches source at a fixed revision and checks the model hash. The managed build alone without native files omits Whisper. Release automation requires the packaged speech tests. Native test audio is the upstream public speech sample. For a native test build provide the voices directory generated by the speech job in .github/workflows/windows.yml. eSpeak NG generates English and Telugu stop and time clips at 135 and 145 words per minute. The release also includes short synthetic stop and time references for local phrase matching in Whisper modes. Their test uses a second speech rate. This covers the same synthetic speaker, not your voice. Teach your own phrases if needed. Whisper transcripts are reported independently. A successful template check does not certify Whisper accuracy. The Desktop fixture lines in report.txt document which actions were observed on a disposable hosted window.

See the matching release report for synthetic audio and real app checks. Physical microphone, live provider, clean install and sustained performance remain unverified. External controls depend on app version, language, accessibility support, window state and Windows foreground restrictions. Chrome and Edge paths must be under Program Files. No arbitrary website DOM interaction, unrestricted pointer control, vision model, full desktop autonomy, automatic replanning or free-form terminal access. See SECURITY.md.
