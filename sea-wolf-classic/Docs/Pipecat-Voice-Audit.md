# SeaWolf / Pipecat voice audit — 2026-11-02

The Unity voice implementation has been reviewed and hardened on `feature/seawolf-pipecat-webrtc`. The paired PixelPilot backend was audited without modifying its code. The feature is suitable for continued desktop testing; a physical standalone Quest connection is not yet verified. The most significant remaining deployment concern is the current WSL media route.

## Scope and method

Reviewed automatic bootstrap, microphone permission/capture/transmission, native peer and data-channel lifecycle, complete offer/answer ICE, RTVI readiness and errors, retries and teardown, persisted configuration, Android network policy, supported targets, B/M input, badge/camera handling, and backend admission/startup/disconnect behavior. Review used the installed Unity WebRTC 3.0.0 and Pipecat 1.12.0 source, independent code review, regression tests, native Unity/aiortc interop, and backend lifecycle reproductions.

The current checkout specifies Unity 6000.6.7f1. Existing edits to rendering assets, the TMP fallback font, package manifests, and ProjectVersion were preserved. No model inference, recorded user audio, real conversation, firewall/router/WSL configuration change, or credential use was needed for this audit.

## Findings fixed in Unity

| Priority | Problem and trigger | Change and evidence |
| --- | --- | --- |
| P2 | A first-run JSON file copied the packaged mode/host into permanent overrides. Rebuilding for a different laptop address could keep using the previous address, conflicting with the new Android host policy. | Generated files now contain audio/timeouts and inherit packaged connection settings. Existing deliberate overrides remain honored. Regressions cover changed packaged host, changed mode, retained volume, and explicit overrides. See `PipecatClientConfig.InitialPreferences`. |
| P2 | An exception from device/native WebRTC work could terminate a connection coroutine or queued callback without reaching normal mute/cleanup/retry. | `GuardOperation` drains nested iterators and unwinds their finally blocks; callback exceptions enter the normal failure path. Native tests inject nested and callback failures. |
| P2 | Pausing during the OS permission dialog could cancel preparation; resumed preparation mistook an outstanding request for a prior denial. | Android retains the pending request/callback/deadline on the component. macOS retains its authorization operation. Platform conditional code compiles; actual dialog behavior still needs devices. |
| P2 | A distinct replacement remote audio track immediately reused the old renderer's AudioSource. The package asynchronously destroys the old filter, potentially removing the newly reused renderer. | A replacement track now triggers a muted reconnect instead of rebinding that filter. The production replacement handler is exercised by a native regression. |
| P2 | A non-null but ended/disposed audio track could satisfy readiness. A cached green state could also allow a toggle after transport loss. | Readiness requires live local and remote tracks. Unmute rechecks current transport health. Native validation confirms an invalidated remote track cannot satisfy readiness. |
| P2 | Every RTVI error restarted the conversation, including errors explicitly marked `fatal: false`. | Recoverable errors log a generic warning and retain the session. Fatal errors use reconnect handling; correlated readiness rejection is a protocol failure; stale request errors are ignored. Protocol and live-native regressions cover these distinctions. |
| P2 | A native error while muting/disposing could interrupt release, leave UI claiming transmission, or skip remaining microphone cleanup. | Capture pauses before native mute; `SetSending` reports success. Teardown clears ownership first and independently releases the remaining resources. Repeated cleanup and callback hard mute pass native checks. |
| P2 | Headset presence was checked once per second and an XR device disconnect was not handled. | Presence is checked each active-mic frame; a cached valid headset identity handles disconnection and invalidation. No disconnected-device characteristics lookup is used. Physical headset timing still needs verification. |
| P2 | Android Optimized Frame Pacing was enabled despite the installed WebRTC requirement to disable it. Unsupported build targets could proceed toward a missing native plugin. | `androidUseSwappy` is now 0; build preflight rejects unsupported targets. ARM64/IL2CPP, microphone and internet declarations were already present. This aligns the configuration with package requirements; it does not prove a device crash is resolved. |

Implementation references: `Assets/Scripts/Voice/PipecatVoiceClient.cs`, `PipecatMicrophone.cs`, `PipecatProtocol.cs`, `PipecatClientConfig.cs`; `Assets/Editor/PipecatVoiceBuildPolicy.cs`; `ProjectSettings/ProjectSettings.asset`.

The Android/platform guidance was checked against [Unity WebRTC 3.0 requirements](https://docs.unity3d.com/Packages/com.unity.webrtc@3.0/manual/requirements.html). The package's cited [Android issue 437](https://github.com/Unity-Technologies/com.unity.webrtc/issues/437) contains reports across older engines/devices; it is not proof of a current SeaWolf crash. macOS support is Apple Silicon; Intel Mac and WebGL support must not be promised by this native client.

## Remaining backend findings

These are concrete findings in PixelPilot, not Unity cleanup changes. All backend tests still pass, which shows these cases need additional lifecycle coverage.

| Priority | Finding and reproduction | Recommended follow-up |
| --- | --- | --- |
| P2 | `bot/voice_pipeline.py:186–187` waits for Ollama/model creation before registering disconnect handling at 272. A mocked disconnect while creation was suspended was missed; releasing creation still ran the worker once with zero cancellation calls. The admission slot remains occupied unnecessarily. | Register/record disconnect before model loading, check the recorded state before starting the worker, and cancel/clean startup when possible. |
| P2 | `bot/bot.py:99–106` sends busy and immediately disconnects. The runner normally starts the bot before the data channel opens. An actual installed connection queued the busy message, then disconnect cleared the queue without delivering it. Unity sees generic connection failure rather than the busy reason. | Reject admission before SDP where practical, or wait boundedly for channel delivery before closing. Keep the one-active-session guarantee. |
| P2 | Model constructors at `bot/voice_pipeline.py:75–101` run before worker setup/start deadlines at 211–212. `_load_in_thread` at 46–61 has no overall deadline and deliberately waits for native loading even during cancellation. | Add an overall startup/admission deadline and a defined strategy for a stuck native loader; a coroutine timeout alone does not safely stop a native thread. |

## Deployment and migration findings

1. **Standalone Quest → current WSL deployment is not established.** Windows Ethernet was `10.0.0.159`; WSL was `172.26.245.18`. A temporary real SmallWebRTC answer using the default empty ICE-server list advertised only `10.255.255.254` and `172.26.245.18`, not the Windows router-facing address. This is strong evidence that selecting the laptop's HTTP address alone is insufficient. Actual failure cannot be asserted without the headset/routes, but a directly reachable backend or a verified mirrored/routed arrangement is required before claiming this scenario works. No network settings were changed.
2. **Earlier generated JSON can still pin an old address.** Old automatically generated connection fields are indistinguishable from intentionally edited ones. They were preserved. On an existing install, remove only `connectionMode` and `lanServerAddress` from its runtime JSON to inherit the packaged selection, or update them deliberately. Editor menus affect the Editor file; they do not change a headset file. Android HTTP overrides must still match the host baked into its network policy.
3. **Echo/noise handling needs hardware validation.** `bot/audio_filters.py:165–169` selects no server filter for WebRTC `auto`; the YAML comment assumes browser processing. Unity uses native capture, with no demonstrated browser-equivalent AEC. Laptop speakers or Quest speaker bleed can trigger unwanted VAD/transcription. Start with headphones and test the intended headset audio path; RNNoise provides noise reduction, not acoustic echo cancellation.
4. **APK/toolchain proof remains outstanding.** The new editor has AndroidPlayer installed and an external Android SDK exists, but no bundled SDK/NDK and no external NDK were found in the inspected standard locations. An Android build was not attempted or claimed. A complete configured toolchain and actual Quest are needed for the final gate.
5. **Connection green is a transport indicator.** It requires connected ICE/peer, an open channel, matching bot-ready, prepared local audio and a live remote audio track. It does not prove that speech recognition, model generation, synthesis or the selected output device succeeds. The backend continues to allow one active client; the same listener supports either test mode.

HTTP is intentionally limited to Editor/Development Builds and a selected Android LAN host. This is the existing trusted-LAN test design; release TLS/authentication and internet deployment are outside this cleanup.

## Validation performed

| Check | Result |
| --- | --- |
| Configuration/protocol/mode/build-policy suite, Unity 6000.6.7f1 | PASS: 75 cases, zero failures |
| Full current SeaWolf runtime compilation against current editor assemblies | PASS; only existing obsolete-search warnings in GameTimer/PeriscopeController |
| Android and macOS voice permission conditional compilation | PASS against current editor reference assemblies; this is not an APK or macOS player test |
| Native Unity → aiortc synthetic audio transport | PASS: complete SDP/ICE, bidirectional track negotiation, RTVI ready, keepalive, startup mute/unmute/remute |
| Added native recovery checks | PASS: nested iterator error/finally disposal, recoverable RTVI error retention, replacement-track failure/mute, callback hard mute, invalidated-track readiness, repeated cleanup |
| Backend regression suite | PASS: 67 tests; targeted Ruff checks also passed |
| Quest B / keyboard M static input review | Correct right-hand SecondaryButton bindings; no remaining serialized B/anyKey conflicts found |

The native fixture uses synthetic audio, returns a silent audio track, and does not start the real agent or capture a physical microphone. It bypasses permission/device acquisition, hardware health, auto-bootstrap and the full retry loop. Hardware permission prompts, headset disconnection events, audible remote playback, spoken STT/LLM/TTS, full scene traversal and sustained network recovery are not established by this run. Earlier real-backend silent readiness tests remain historical evidence, not a new full conversation test.

Reproducible tools and summarized evidence are retained under `Tools/VoiceValidation/`. Raw Unity startup logs, tokens, caches, binaries, and audio recordings are not committed.
