# NAIKA 0.2 • Windows x64 preview

Use the latest **0.2** asset from https://github.com/Cyptoboy777/naika/releases. The repository root EXE, checksum and test report are historical 0.1 files. The build service generates the new standalone EXE and matching SHA256.txt, report.txt and THIRD-PARTY.txt.

Unsigned. Verify Get-FileHash .\NAIKA.exe -Algorithm SHA256 against the same release. No separate Python or Node installation. Requires Windows 11 x64, .NET Framework 4.8 and an AVX2 CPU. Do not disable Windows security to run it.

## First session

1. Start the EXE. Check F8 registered. Choose Allow control for the listed tools. Lock privacy revokes this setting.
2. Try typing "note Buy tea then save note". Load latest verifies what was saved. Notes are encrypted in the profile. STOP or F8 invalidates the current task. Resume requires confirmation.
3. Select Whisper • తెలుగు or Whisper • English at the bottom. Hold Hold to talk and speak a short command, then release. Mic on enables continuous listening. Say Hey Naika followed by a command. Auto language detection can be unreliable on short utterances. If necessary choose Privacy and review desktop microphone access yourself.
4. Teach voice can map one short utterance per language to a fixed action. Select Stop and record ఆపు. For continuous personal phrases record Hey Naika separately. Features are stored locally. Use F8 when recognition is uncertain. Stop during Whisper decoding can miss speech unless a trained stop template matches. Synthesized replies depend on installed Windows voices, with English status text.
5. Choose a model in Plan + Ask. Ollama expects a local service on port 11434. llama.cpp expects port 8080. For Gemini, Groq, NVIDIA, OpenRouter, Cerebras or OpenAI, enter the API key in the masked box and click Save key. Verify the editable model ID with your provider. Use "do open the calculator and add seven and five" or "do కాలిక్యులేటర్ తెరిచి ఏడు ఐదు కలుపు". Read the outgoing request and the proposed actions. Approve only expected steps. No model call occurs without a prompt. Provider terms, rates and availability vary.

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

Voice or text → local parser or selected model → validated list of up to eight commands → review for model plans and typing → per-step permission and cancellation checks → Windows UI Automation or local action → result checks and progress. A failed step stops the sequence. Stop and give a revised instruction to change direction. No automatic replay.

[Skydive](https://openai.com/index/meet-skydive/) is the interaction reference. [NOCA](https://github.com/NVIDIA/NOCA) separates planning, execution and assessment across sandbox and target. This project implements those roles locally with a fixed action vocabulary. It does not embed NOCA, OpenShell or OpenAI internals. The model receives the task and command vocabulary only. Window checks, browser tab selection, scroll and editor detection run locally. This trades visual generality for a smaller privacy boundary. The build includes whisper.cpp and multilingual Whisper base Q5_1. See THIRD-PARTY.txt.

## Build and test

On a Windows development machine with Git, CMake and Visual Studio C++ tools run ./native/build.ps1 then ./build.ps1 in PowerShell. The native build fetches source at a fixed revision and checks the model hash. The managed build alone without native files omits Whisper. Release automation requires the packaged speech tests. Native test audio is the upstream public speech sample. The Telugu decoder startup test uses a synthetic tone and measures no linguistic accuracy.

No verified physical speech, live provider, real cross-app automation, clean install or sustained performance results. External controls depend on app version, language, accessibility support, window state and Windows foreground restrictions. Chrome and Edge paths must be under Program Files. No arbitrary website DOM interaction, general pointer control, vision model, full desktop autonomy, automatic replanning or free-form terminal access. See SECURITY.md.
