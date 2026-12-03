# Synthetic native WebRTC validation

These files exercise the production transport with synthetic audio in a separate temporary Unity project. They are outside Assets and are never automatically imported or run by SeaWolf. The fixture does not start Pipecat, load a model, use API credentials, or access a physical microphone.

## What this checks

The harness copies the production arcade settings, voice config, protocol, language synchronization, microphone, and voice client. After Unity enters Play Mode, it injects a synthetic 440 Hz AudioSource into PipecatMicrophone and runs the production client's Connect coroutine against a real aiortc peer. It checks SDP/ICE, Opus and bidirectional audio-track negotiation, data-channel RTVI readiness, keepalive, and actual decoded microphone content through mute/unmute/mute. It checks English and French on one peer, the microphone gate during a change, and the saved language sent on reconnect. It also exercises nested coroutine exception/finally handling, nonfatal RTVI error retention, replacement-track recovery, callback hard mute, invalidated-track readiness, and repeated cleanup. Runtime destination checks verify that invalid addresses and failed preference writes preserve a ready conversation, while a valid saved destination reloads configuration, releases the old native peer/channel/microphone, and permits a fresh muted fixture connection. The fixture deliberately does not implement server-side trackStatus audio gating, so a client that merely changes its icon or sends a mute message will fail.

This targeted test bypasses microphone permission/device acquisition, physical-device health checks, configuration-file polling, and the automatic retry/bootstrap loop. It tries the public push-to-talk press API, with a private unmute fallback when the batch editor has no focus, and uses the public release API to verify immediate mute. Error regressions also invoke the private microphone-state helper. It does not verify the right-grip hardware binding, the badge in VR, hardware microphone selection, real bot responses, audible playback, Quest performance, or a production LAN/firewall deployment. The fixture's returning audio track is silent.

The isolated workspace uses a unique `SeaWolfValidation/SeaWolfVoiceInterop-<GUID>` company/product pair and checks that identity before writing preferences. Its `pipecat-client.json` is separate from SeaWolf's real runtime preferences and is removed on test completion. The valid-destination check temporarily simulates application suspension so reloading cannot connect to the saved port7860 destination or start a physical microphone. It then reinjects the synthetic source and fixture endpoint before reconnecting.

The production client now references arcade command execution. `VoiceCommandTestStub.cs` supplies a failure-returning, side-effect-free handler only in the isolated project; the real `PipecatVoiceCommands` class and the game/scene graph are not copied. Launch-game, open-menu, volume and persisted language actions are not covered by this transport test.

## Run the fixture

Use an existing Python environment with the versions listed in requirements.txt, such as the compatible Pipecat WebRTC environment. Alternatively make a separate disposable virtual environment and install those requirements. No dependencies need to be installed in the SeaWolf repository itself.

From the SeaWolf repository root, in one terminal:

```powershell
python -m venv "$env:TEMP\seawolf-voice-fixture-env"
& "$env:TEMP\seawolf-voice-fixture-env\Scripts\python.exe" -m pip install -r .\Tools\VoiceValidation\requirements.txt
& "$env:TEMP\seawolf-voice-fixture-env\Scripts\python.exe" .\Tools\VoiceValidation\AiortcFixture.py
```

The fixture defaults to 127.0.0.1:17860. Keep that terminal running during the test and stop it with Ctrl+C afterward. Use a fresh fixture process for each run because the counters describe one session. It exposes `/api/offer` and `/stats`; it has no real agent or authentication.

If using the existing Linux/WSL Pipecat environment, invoke that environment's Python with the mounted path to AiortcFixture.py. `--host 0.0.0.0 --port 17860` is available for the WSL-to-Windows test path or another deliberately reachable test host. HTTP reachability and UDP ICE reachability are separate; do not change router/firewall settings merely to run this test. Use a trusted test network if binding beyond loopback.

## Run the isolated Unity check

From another PowerShell terminal at the SeaWolf repository root:

```powershell
.\Tools\VoiceValidation\Run-NativeInterop.ps1 `
  -UnityEditor 'C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe'
```

Change UnityEditor to the matching installed Unity executable. The helper creates a fresh temporary project, pins Unity WebRTC 3.0.0 and Newtonsoft 3.2.2, copies the production settings and voice classes needed for the transport test plus the explicit command-handler stub, and adds NativeInteropChecks.cs as an isolated editor harness. It does not copy or invoke SeaWolf's application bootstrap, UI, input, or default resources. First-time package resolution needs access to the Unity package registry unless those packages are cached.

The helper starts a hidden batch editor with `-force-audio` and returns immediately with the process ID, workspace, log path, and result path. It never starts a second editor on the open SeaWolf checkout. The test normally finishes within a minute after package import and exits the editor itself. Read `client-interop-result.txt` in the returned workspace; its first line must be PASS. A compile/startup failure may instead leave only Editor-interop.log, which should be inspected. There is a 90-second in-test deadline after Play Mode starts.

For a separate fixture host or test port, pass `-FixtureUrl http://<reachable-test-host>:17860`. The helper sends this value to the child editor through `SEAWOLF_WEBRTC_FIXTURE_URL`; the production project's configuration is not changed. Stop the fixture after the editor exits. Temporary workspaces are retained for inspection and can be removed manually later.

## Older agents without language switching

Unity probes `get-language` after the ordinary RTVI ready handshake. A matching
`error-response`, or three unanswered five-second probes, enables ordinary
push-to-talk in a legacy mode. The indicator reads **LANGUAGE NOT SYNCED**
(**LANGUE NON SYNCHRONISÉE**). The agent keeps its own language behavior;
Unity neither confirms a language nor sends `set-language` in this mode.
Changing the game's language still changes the game interface.

A grip held while startup input was blocked must be released before speaking.
Reconnect checks capabilities again. A valid late response to the last probe
restores normal synchronization, including applying the saved language.
Once support has been confirmed, failed switches and state-query failures
retain the existing microphone gate and recovery path; they do not select
legacy mode.

To test the silent older-agent path, start a fresh fixture with
`--language-mode ignore`, then run `Run-NativeInterop.ps1` with
`-LegacyAgent` and the matching `-FixtureUrl`. `--language-mode reject`
instead returns a correlated unsupported-request error. The normal
`supported` fixture mode and harness continue to test full language switching.
Legacy checks require decoded synthetic microphone audio before and after
changing the game's language, bounded probe traffic, and no unsupported
`set-language` packets. They do not run an older LLM or test a physical headset.

## Observed result

See RESULTS.md for the actual validation performed during implementation. A passing synthetic test establishes the described transport and mute path; it is not a substitute for a real Pipecat conversation or hardware Quest testing.

## Check the actual paired backend

For the normal two-project flow, no fixture is needed: run `uv run bot.py` in PixelPilot's bot directory, then press Play in SeaWolf. To repeat the isolated native readiness check against that actual backend, keep it running and invoke:

```powershell
.\Tools\VoiceValidation\Run-NativeInterop.ps1 -UnityEditor 'C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe' -RealBackend
```

This selects `PairedBackendChecks.cs` instead of the synthetic fixture harness. It deliberately loads stale connection settings and confirms the fixed localhost7860 contract, then requires the real bot-ready handshake, a live WebRTC audio track, and English → French → English acknowledgements on the same peer. The source stays silent; microphone acquisition and spoken inference are not tested. Model assets must already be available to the backend. Results are written to `paired-backend-result.txt` in the new isolated workspace. The test never starts or stops your backend. Its temporary JSON and validation company/product identity are GUID-specific and separate from the game's runtime file. The same command stub applies here, so this check does not test arcade tool execution.


For the explicit LAN mode, the same real-backend harness accepts `-RealBackend -ConnectionMode LocalNetwork -LanServerAddress <reachable-laptop-host>`. Supply a host only, without a scheme or port. The harness loads the selected mode through the normal mode-aware configuration path before connecting. A pass proves that particular test host route; a Windows-to-WSL private route is not proof of physical Quest reachability. Normal application mode selection is in **SeaWolf / Voice / Connection Mode**, not these validation arguments.

## Player context and spoken language actions

The paired feature is implemented on `feat/player-context-improvement` in both repositories.
Read [the Unity handoff](../../Docs/PLAYER_CONTEXT_IMPROVEMENT_README.md) and its linked
PixelPilot implementation report before assessing coverage.

```powershell
.\Tools\VoiceValidation\Run-PlayerContextChecks.ps1
.\Tools\VoiceValidation\Compile-PlayerContext.ps1
```

The first command compiles the production protocol, language/context coordinators and
scene resolver in a .NET 8+ console harness. It uses the imported project's cached
Newtonsoft assembly and shared `player-context-fixtures.json`. It does not invoke Unity
native APIs, PlayerPrefs, a microphone or scene loading. All 52 protocol/state checks
passed during implementation. Generated build files are kept under a fresh temporary path.

The compiler helper checks the full current runtime source tree using installed Unity
compiler files and an existing `Library/Bee` response file. It does not start an editor,
import assets or prove a player build. It requires the current single-runtime-assembly
layout and an existing imported project's references.

`Assets/Editor/PipecatPlayerContextValidation.cs` adds the licensed-editor menu command
**SeaWolf / Voice / Validate Player Context and Language Actions**. It exercises the real
canonical setter and PlayerPrefs readback, then restores the original preference. It also
checks real catalog IDs and config-reference retention through missing/valid/invalid
JSON overrides. Its source compiled, but it could not run because the installed editor
had no active licence (exit 198).

The PixelPilot `verify_player_context.py` verifier passed over a real WebRTC connection
with seven snapshots and English/French action completion. It uses typed requests and a
simulated Unity preference. Its passing result is not Unity persistence, human STT,
real-model adherence or headset evidence. Actual Play Mode transitions, domain-reload-disabled
reuse, restart retention and Quest audio remain explicit acceptance checks.
