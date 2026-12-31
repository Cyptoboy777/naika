# From a spoken goal to a verified Windows action

## Public reference and local design

OpenAI describes [Skydive](https://openai.com/index/meet-skydive/) as a real-time computer interface. Desktop video continuously feeds a multimodal model, speech reaches it as audio tokens, and the user can interrupt actions with the mouse. Sensitive actions have review points. This describes public behavior. It does not establish the implementation of private model weights, prompts, protocols or training systems.

[NVIDIA NOCA](https://github.com/NVIDIA/NOCA) is a research toolkit. Its CLI separates model routing and credentials from an OpenShell agent sandbox and controllers in a target session. The planner, executor and assessor can be studied independently. That topology is useful for experiments but additional infrastructure would be necessary to reproduce it on a personal PC. NAIKA uses the separation of roles without a VM. The local process holds both permissions and the provider client, so it does not offer NOCA's isolation.

| Interaction | Windows preview | Consequence |
|---|---|---|
| Speak a task | WinMM, short voice segments, [whisper.cpp](https://github.com/ggml-org/whisper.cpp) or trained templates | Audio stays on the PC. Waiting for a pause and CPU inference adds latency. |
| Understand intent | Local grammar first. Approved model requests use a chat-completions endpoint and a bounded JSON array | No screen or microphone streams leave the device. The planner receives only an approved summary of window state, without labels or page text. |
| Select tools | Validate the whole plan, show generated steps, issue a cancellation ticket and check each action | A plan cannot enable control, run arbitrary commands or submit web forms. |
| Observe a result | Foreground checks, periodic UI Automation summaries, selection and note verification | Targeted checks can verify a selected tab or note. They cannot judge the quality of arbitrary screen output. |
| Stop and redirect | Dedicated F8 thread, STOP button, voice when active, explicit resume | Unlike pointer takeover, moving the mouse does not stop automation. A blocking call can finish. |
| Recover | Retry transient observations and idempotent focus/state steps twice, limit HTTP retries and halt on uncertainty | Wrong guesses are not automatically repeated. User supplies a corrected goal. |

## Model path

A request such as “do open calculator and add seven and five” can be sent after confirmation to [Gemini](https://ai.google.dev/gemini-api/docs/openai), [Ollama](https://docs.ollama.com/api/openai-compatibility), or another configured compatible route. The requested output is ["open calculator","press 7+5="]. Responses are untrusted. Unknown tools, control characters and invalid key sequences invalidate the whole plan. Provider compliance varies. Test a local deterministic command before diagnosing a provider.

## Acceptance checks that still require an interactive desktop

Use synthetic data and a fresh blank document. Verify that an empty Notepad tab receives exactly the approved text. Move focus and close the target mid-task, then check that no other app receives input. Run a calculator sequence with a known initial display. Use two public browser tabs and verify selection and scrolling. Test the actual microphone in each language, false wakes with background speech, interruption during a model call, and real F8 during typing. Measure end-to-end time and process memory including the native child process. These checks are outstanding, not inferred from unit tests.
