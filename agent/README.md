# Personal AI Agent

## 1. Workflow and routing

1. Launch the app from a writable folder. It creates My_AI_Drive beside the source or executable. Private mode, safe approvals and no screen capture are the defaults on every launch. Select Settings to choose a model. Each submitted task has a fresh model history. The visible chat is a session log.
2. The Tk main thread handles the task box, approval dialogs, screen preview, stop control and log. A worker handles one task at a time. Opting into vision captures the primary monitor at planning and assessment boundaries. Browser actions update the preview from a separate headless browser. This is a sequence of frames, not screen recording.
3. The planner sends the goal, recent observations, enabled function schemas and optional PNG to the configured model. It may answer directly or request one action. File and page contents are untrusted. Models do not receive a Python function or shell handle.
4. The executor validates the function name, argument types and mode. Safe mode asks before every tool. Writes, moves, deletes, runs, browser navigation, form edits, clicks, typing and cloud transfers require approval even with safe mode off. Closing an approval rejects it. You can see the exact code before execution.
5. The assessor receives a bounded result and optional new frame. File writes compare bytes. Form fills compare values. Nonzero script results trigger a correction. The assessor can finish, continue, ask the planner to correct a failure, or stop on uncertainty. An identical mutation is never retried in the same task. Each task has at most 12 actions and two replans. This limit also prevents some legitimate repeated actions.
6. Move the pointer to the primary screen's top-left corner to request stop. Esc works in the GUI. STOP also dismisses pending approvals. The worker discards late model replies and checks cancellation before each next action. An in-flight request or browser operation can remain active until its timeout. Stop cannot recall a sent request, undo a click or guarantee immediate termination.

### Source layout

| File | Role |
|---|---|
| requirements.txt | Python dependencies for execution and building |
| llm_router.py | Loopback routing, explicit cloud endpoints, OS credentials, PNG and tool payloads, per-key cooldowns |
| tools.py | File workspace, Playwright, container runner, desktop preview and input |
| agent_core.py | Bounded planner, executor and assessor loop |
| app_gui.py | Native Tk window, settings, read-only folder grants, approvals and stop |
| test_agent.py | Offline unit tests with temporary workspaces and mocked inference |
| build_exe.py | Tests, browser install, PyInstaller one-file build and SHA-256 |
| My_AI_Drive/ | Created on first run, never packaged |

### Private inference

Install Ollama separately and use a locally installed model supporting OpenAI-compatible tools. For example, while online run `ollama pull qwen2.5:7b` if your computer can run it. This is a text model. Keep vision off until selecting a model supporting both images and tool calls. For a smaller computer select a smaller compatible local model if needed.

Disable Ollama cloud features by setting OLLAMA_NO_CLOUD=1 for the Ollama service and restarting it. With the tray app stopped, one way to run a local server in PowerShell is

```powershell
$env:OLLAMA_NO_CLOUD = "1"
ollama serve
```

On macOS or Linux use `OLLAMA_NO_CLOUD=1 ollama serve`. Select Private and use http://localhost:11434/v1 in Settings. The router normalizes localhost to 127.0.0.1 and refuses remote endpoints, proxies, automatic redirects and cloud fallback. Web tools are disabled. For strict network isolation disconnect the PC or enforce OS firewall rules. A loopback endpoint cannot prove what another process does, and controlling other desktop applications can trigger their own traffic. Leave screen control off when other apps may send information.

### Cloud inference

Uncheck Private. Enter an exact model ID in each enabled provider row and paste authorized comma-separated keys into the masked field. Only include models you have checked for pricing and tool support. An empty model disables that provider. Enable images only for multimodal models. No universal free tier is assumed. Accounts may have shared quotas. Do not use additional keys to bypass account or project limits.

| Provider order | Optional environment key list | Optional initial model setting |
|---|---|---|
| Gemini | GEMINI_API_KEYS | GEMINI_MODEL |
| NVIDIA NIM | NVIDIA_API_KEYS | NVIDIA_MODEL |
| Groq | GROQ_API_KEYS | GROQ_MODEL |
| OpenRouter | OPENROUTER_API_KEYS | OPENROUTER_MODEL |

Newly entered keys override environment values for this session. Environment values take precedence over the OS store on restart. Settings JSON in ~/.personal_ai_agent contains only endpoint and model settings. The optional credential store accepts Windows Credential Manager, macOS Keychain or Linux Secret Service. If unavailable, leave persistence off. To remove saved keys enter a single minus sign in that field and save. Remove any environment variable separately. Cloud approval shows the request and any image. Rejection ends the task. Another provider needs separate approval. A 429 honors Retry-After seconds or a date, defaulting to 60 seconds. Each key gets at most one attempt per request. The router moves on instead of waiting when all keys are cooling down. Session cooldowns reset at exit.

## 2. Local tools and guardrails

- Start with a disposable file named ideas.txt inside My_AI_Drive. Ask “Read ideas.txt and summarize the three main ideas in Telugu.” The model summarizes UTF-8 text. No PDF, Office parser or OCR is included. Reads and writes are limited to 64 KiB. Use forward slashes and a dot for the root. File search uses names. Deletion is permanent. Keep backups.
- Use Add read-only folder to assign a temporary alias such as @folder1. Ask “List @folder1 and summarize @folder1/notes.txt.” Added folders are read-only until exit. The drive rejects traversal, absolute paths, alternate streams, links, junctions and hard-linked regular files. Do not use directories modified by hostile concurrent processes. Path checks are not an OS sandbox.
- Cloud mode enables an isolated, temporary Playwright Chromium context. Ask “Open https://example.org and extract the heading.” HTTPS port 443 and public addresses only. Page content can contain prompt injection. DNS checks are best effort. Restrict the machine's network separately if needed. Do not use credentials, payments or confidential sites. Filling a field can send data immediately. Browser changes are discarded when the task ends except for actions already sent to sites.
- Code execution requires a separately installed, trusted local Docker engine with Linux containers, using the local Docker pipe or /var/run/docker.sock. Before offline use run `docker pull python:3.12-alpine`. Review the image provenance. Each run has no network, no host mounts, a read-only root, a small temporary directory, an unprivileged user, dropped capabilities, CPU, process and memory limits, and a 15-second time budget. Python and POSIX sh are supported. The agent passes script text on stdin. To debug a file ask it to read the source and submit a corrected script. It cannot import arbitrary drive files. Output is capped when returned, though local temporary output can grow between polls. Regex filtering is supplemental. Containers are not sufficient for adversarial code. Never approve untrusted code. No host-shell fallback exists.
- Desktop operations require screen permission. They affect the primary display. After approval, refocus the intended app within three seconds. The target is not cryptographically bound to a window. If focus changes, stop. Desktop typing is printable ASCII only. Use a disposable account and a single display at 100% scaling for trials. Sensitive windows must stay closed. The screenshot includes everything visible, potentially including this app.

## 3. Start the native GUI

Use a writable folder outside Program Files or a signed macOS bundle. Python 3.12 with Tk is recommended. First-time downloads require internet. Do not run as administrator.

Windows PowerShell, from the extracted folder

```powershell
py -3.12 -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r requirements.txt
.\.venv\Scripts\python.exe -m playwright install chromium
.\.venv\Scripts\python.exe -m unittest -v test_agent
.\.venv\Scripts\python.exe app_gui.py
```

macOS or Linux

```sh
python3.12 -m venv .venv
.venv/bin/python -m pip install -r requirements.txt
.venv/bin/python -m playwright install chromium
.venv/bin/python -m unittest -v test_agent
.venv/bin/python app_gui.py
```

Linux needs Tk, desktop libraries, Chromium system dependencies and an X11 session for PyAutoGUI. Review Playwright's OS dependency instructions before installing platform packages. Wayland input may be blocked. macOS requires Accessibility and Screen Recording permissions for the actual app. macOS app bundles should be treated as read-only. Use the standalone binary in a writable folder for this prototype.

## 4. Package and verify

Windows PowerShell

```powershell
.\.venv\Scripts\python.exe build_exe.py
Get-FileHash .\dist\PersonalAIAgent.exe -Algorithm SHA256
.\dist\PersonalAIAgent.exe
```

On macOS or Linux run `.venv/bin/python build_exe.py` then `./dist/PersonalAIAgent`. Build separately on each target OS and architecture. The script installs Chromium into Playwright's package directory for collection, includes keyring backends and writes dist/SHA256.txt. The bundled app resolves resources using sys._MEIPASS and stores user data outside the temporary extraction directory. Chromium increases binary size and startup time. The executable does not embed Ollama, model weights, Docker, API keys, or all Linux system libraries. No signing, notarization or automatic update mechanism is included.

### Release checklist

1. Test the built executable in a fresh non-admin account with no Python installation. Verify the reported SHA-256 against a separately trusted copy.
2. Disconnect networking and run a real Ollama question and file summary. Stop Ollama and confirm no cloud fallback. Check system network logs.
3. In a disposable folder reject deletion, try an outside path, then approve a temporary test write. Verify file contents independently.
4. On a permitted cloud account test an approved request and review provider billing. Test Chromium extraction, form preview and rejection against a disposable public test page.
5. With Docker installed test `print(6 * 7)` and an infinite loop for timeout. Check container cleanup. Test desktop stop in a blank editor and confirm no next action executes.
6. Before production freeze a reviewed dependency lock with hashes, sign builds, enforce OS isolation, review screenshot exposure and test actual provider capabilities. Unit tests alone cannot certify these properties.

### Reference documentation

[Ollama local-only settings](https://docs.ollama.com/faq) · [Ollama API compatibility](https://docs.ollama.com/api/openai-compatibility) · [Gemini](https://ai.google.dev/gemini-api/docs/openai) · [NVIDIA](https://build.nvidia.com/) · [Groq](https://console.groq.com/docs/openai) · [OpenRouter](https://openrouter.ai/docs/) · [Playwright packaging](https://playwright.dev/python/docs/library) · [Docker network isolation](https://docs.docker.com/engine/network/drivers/none)
