# NAIKA • Windows x64

Use the latest release asset from https://github.com/Cyptoboy777/naika/releases. The repository root EXE, checksum and test report are historical 0.1 files. The build service generates the new standalone EXE and matching SHA256.txt, report.txt and THIRD-PARTY.txt.

Unsigned. Verify Get-FileHash .\NAIKA.exe -Algorithm SHA256 against the same release. No separate Python or Node installation. Requires Windows 11 x64, .NET Framework 4.8 and an AVX2 CPU. Do not disable Windows security to run it.

## 1.2.0 • Natural Telugu + English

Hold to talk for one request up to 23 seconds. Natural mode uses Whisper large-v3-turbo Q5 locally with a Telugu language prior. It does not consult personal phrases or synthetic audio. For English-only speech use Whisper English. The embedded model adds about 574 MB and uses CPU, so initial extraction and transcription take time. Keep speaking until you finish and release the button. Press F8 for an immediate stop, since voice stop is unavailable during decoding.

The transcript appears in the input field when it is free. Check it before approving a provider request. Use Ask after correcting text. Basic local greetings and time work offline. General answers require a selected model and your approval. Speak uses installed Windows voices. Turn on Voice actions to allow spoken commands in Natural mode. Control permissions still apply.

Use “VS Code open cheyyi” as a standalone command. Confirm the executable path to open a new window. This does not run terminal commands. Telugu OCR recognizes selected waiting, error and sensitive screen markers when Windows OCR provides the text. Stable windows are checked less often. Temporary errors are re-read twice without repeating clicks.



## 1.1 interaction

Read the scrollable reply above the microphone in full or Mini mode. Try “hello”, “nee peru enti”, “date cheppu”, or “ఇప్పుడు టైం ఎంత చెప్పు”. Local replies need no key. Use Ask for free-form questions. For example, type “AI అంటే ఏమిటి?” and select Ask. Other answers require a running local model or a configured provider and approval. Answers stay in the text panel. Use Run for supported commands, including “open settings” and “open file explorer”. Re-enable control once for the expanded launch permission. A launch request does not verify the destination.



## First session

1. Start the EXE. Check F8 registered. Choose Allow control for the listed tools. Lock privacy revokes this setting.
2. Try typing "note Buy tea then save note". Load latest verifies what was saved. Notes are encrypted in the profile. STOP or F8 invalidates the current task. Resume requires confirmation.
3. Choose Natural • తెలుగు + EN and hold to talk, or use Mic on and start with Hey Naika. Test recognition with your own microphone.
4. Optional Teach voice is isolated to Personal phrases mode. The other speech modes do not use your voice templates.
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

Try “ఈ project ఎలా improve చేయాలి?” or enable Voice actions for “Notepad open cheyyi”. Recognition and code switching are imperfect.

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

Run native/build.ps1, prepare voices with qa/speech.py as in the Windows workflow, then run build.ps1. The test set uses four cropped 16 kHz conversational clips from Sarvam AI Indic DiarBench (https://huggingface.co/datasets/sarvamai/indic-diarbench, CC BY 4.0 https://creativecommons.org/licenses/by/4.0/). No clips are embedded. The report compares normalized word sequences after stripping parenthetical glosses. Transliteration and spelling differences count as errors. The small sample does not estimate accuracy on your microphone.

See the matching release report for synthetic audio and real app checks. Physical microphone, live provider, clean install and sustained performance remain unverified. External controls depend on app version, language, accessibility support, window state and Windows foreground restrictions. Chrome and Edge paths must be under Program Files. No arbitrary website DOM interaction, unrestricted pointer control, vision model, full desktop autonomy, automatic replanning or free-form terminal access. See SECURITY.md.
