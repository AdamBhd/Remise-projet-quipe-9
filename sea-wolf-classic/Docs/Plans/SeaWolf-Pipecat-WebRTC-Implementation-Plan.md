# SeaWolf: local Pipecat WebRTC voice client

This is the retained historical implementation brief. Current behavior and usage are documented in [the setup guide](../Pipecat-Voice-Setup.md); its explicit two-mode workflow supersedes the earlier endpoint proposals below.

Prepared 2026-10-30. This is an implementation handoff, based on inspection of the local Unity and Pipecat sources. No voice-client implementation or live connection was tested while preparing this plan.

Implementation update (2026-10-30): the voice client has now been implemented on `feature/seawolf-pipecat-webrtc`, with `com.unity.webrtc` pinned to `3.0.0`. This document preserves the original design and requirements. The [current setup guide](C:/Users/zakik/Documents/Unity/sea-wolf-classic/Docs/Pipecat-Voice-Setup.md) is authoritative for the implemented JSON schema, menus, and build behavior. The microphone always starts muted; there is no `startMuted` override. LAN HTTP is Editor/Development Build only, with an Android allowlist for the configured build-time host; release voice builds require trusted HTTPS. Actual verification results are reported with the implementation handoff.

## Prompt for the implementation chat

Implement this plan in the existing SeaWolf Unity project. Treat the requirements and confirmed decisions below as the brief. Inspect the current checkout and applicable AGENTS.md instructions first, follow the Branch isolation requirements before implementation edits, preserve unrelated work, and complete the client integration and appropriate validation. Use the installed Unity MCP if its tools are available; use project files and Unity's normal build/test tools where needed. Do not assume an MCP configuration proves the editor connection works. Make routine implementation decisions autonomously. Report actual verification separately from checks that need a physical Quest, another computer, or a running Pipecat deployment. Deliver working code, the configured integration, and short setup instructions; do not stop after another plan.

Unity project: `C:\Users\zakik\Documents\Unity\sea-wolf-classic`

Discovered local Pipecat project: `\\wsl.localhost\Ubuntu\home\zakikero\projects\Github\PixelPilot`

Its WSL path is `/home/zakikero/projects/Github/PixelPilot`. This is a compatible local backend found during inspection; its process state, LAN address, and actual deployment machine were not verified. Target its SmallWebRTC contract, with a configurable address so the server can run on another machine on the same router.

## Branch isolation

Use the exact same feature-branch name in every repository changed for this integration:

`feature/seawolf-pipecat-webrtc`

- **Unity / SeaWolf:** create and check out this separate branch before implementation changes to code, assets, packages, or project settings.
- **Pipecat / PixelPilot:** if backend code, configuration, or repository documentation needs changing for this integration, create and check out a separate branch with the identical name before those edits. If the backend needs no repository changes, leave its checkout untouched and report that no Pipecat branch was needed.
- Before branching, inspect each repository's current branch, HEAD, and working-tree status. Use the appropriate existing baseline and record its branch/commit. Inspect any existing branch with this feature name before reusing it; never reset or overwrite it blindly.
- Preserve existing uncommitted work. Creating a branch does not isolate unrelated dirty files: identify those changes and exclude them from feature commits and the reported feature diff. Do not discard, automatically stash, or commit unrelated edits.
- Keep changes in their respective repositories. Make any integration commits on the feature branches, and include each repository's branch name, baseline commit, resulting commit(s), and verification status in the final handoff. Publishing, merging, and deployment are separate from the implementation brief.

This plan update specifies the future branch workflow; it does not create or switch branches now.

## Confirmed user requirements

- Connect automatically when the SeaWolf application/launcher starts, including Editor Play Mode. Assume the Pipecat service has already been started. Do not launch Python, Ollama, or the bot from Unity.
- Keep the voice connection available through the hub, menus, and games.
- Use native WebRTC audio with Pipecat SmallWebRTCTransport over the local network. No public hosting, cloud WebRTC provider, browser window, or embedded WebView is required.
- Show a very small status light and microphone symbol. Green means the voice connection is usable; yellow means it is connecting, unavailable, or cannot be used. Keep the interface minimal.
- Right Quest controller B and keyboard M TOGGLE the microphone on/off. This is not hold-to-talk. Start each application session muted.
- Play the agent's spoken responses through the player's headset/speakers.
- Make the server's LAN address configurable. The user should not need a code edit or a manual Connect button for normal subsequent launches.

## Verified project facts and integration points

Recheck these before implementation because either repository can change.

| Area | Inspected state |
| --- | --- |
| Unity | `6000.6.0f1` |
| Input | Input System `1.20.0`; shared defaults in `Assets/Scripts/ArcadeInputBindings.cs` |
| XR | OpenXR `1.18.0`, Meta OpenXR `2.6.1`, XR Interaction Toolkit `3.6.1`, Meta XR Core `207.0.0` |
| Launch | First enabled build scene is `Assets/Scenes/Hub_Arcade.unity` |
| Lifetime | `ArcadeGameManager.cs` already uses a persistent singleton and SubsystemRegistration reset; domain reload is intentionally disabled |
| UI | `HubUI.cs` builds World Space canvases using the project's colors and TMP text |
| WebRTC | `com.unity.webrtc` is absent from the manifest and inspected package cache |
| Quest | Android target architecture value is ARM64; preserve the existing XR Android manifest |
| Permissions | macOS microphone description already exists: `communication avec LLM`; Android custom manifest does not explicitly list RECORD_AUDIO/INTERNET, so inspect the final merged manifest |
| Backend | PixelPilot pins `pipecat-ai[...] == 1.12.0` and constructs SmallWebRTCTransport with audio input and output enabled |
| Backend lifecycle | One active/starting voice session per process; a second peer receives `{label: pixelpilot, type: busy}` and is disconnected |
| Backend wake policy | Inspected `bot/config.yaml` has `wake.enabled: false`; do not introduce a wake-word requirement |
| Backend readiness | PipelineWorker defaults to automatic RTVI support and answers client-ready with bot-ready; `/status` alone does not prove model readiness |
| Backend idle policy | `runtime.webrtc_idle_timeout_secs: 300.0`; transport pings are not a substitute for user speech or an application idle policy |

Existing unrelated Unity changes were present in `Assets/Settings/UniversalRP.asset` and `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset`. Preserve them and recheck Git status before any changes.

### Resolve the existing B-button conflict

B currently appears in both `CreateBackAction()` and `CreateExitAction()`. These are used by `HubSetup`, `ReturnToArcade`, and `ArcadeSettingsPanel`. The input action asset also has an unhanded `secondaryButton` Jump binding, which can include B.

Reserve right B for voice. Remove its competing navigation/gameplay bindings where active. Map XR Back to left Y, retain left Y/Menu for Exit as appropriate, and preserve Backspace/Escape and existing gamepad navigation. Audit active action maps and scene/prefab overrides as well as shared defaults; two InputActions do not automatically consume one another. Keep unrelated unused template bindings untouched when they cannot receive input. Update actual control hints, catalogue assets, comments, and tooltips that currently advertise B as Back. Pressing B must never toggle the mic and navigate or jump at the same time.

## LAN configuration and deployment contract

Provide an Inspector-editable default configuration asset plus a small JSON override in `Application.persistentDataPath/pipecat-client.json`. Document its actual platform path and a practical Quest installation method after discovering the app identifier. Configuration precedence: valid persisted overrides, then the serialized defaults. Do not store secrets in these assets or logs.

Example configuration shape; choose final names consistently in code and docs:

```json
{
  "serverBaseUrl": "http://192.168.1.50:7860",
  "offerPath": "/api/offer",
  "autoConnect": true,
  "microphoneDeviceName": "",
  "outputVolume": 1.0,
  "iceGatheringTimeoutSeconds": 15,
  "signalingTimeoutSeconds": 15,
  "agentReadyTimeoutSeconds": 90,
  "retryMaxDelaySeconds": 30,
  "iceServers": []
}
```

The example IP is a placeholder, not the user's verified address. A blank/invalid address must produce a yellow badge and useful diagnostic, without attempting random hosts. Use `http://127.0.0.1:7860` only when the client and server really share a host. On a standalone Quest or another laptop, localhost refers to that device, so configure the Pipecat machine's LAN IP or resolvable local hostname. The source-folder path is not the network connection address. Never use `0.0.0.0` as the client destination.

For a native-host LAN deployment, the documented Pipecat startup command is, from its bot directory:

```bash
uv run bot.py -t webrtc --host 0.0.0.0 --port 7860
```

The server is assumed running during normal Unity startup. Binding the HTTP server is only one part of networking: allow LAN signaling on TCP 7860 and the actual UDP path used by ICE in the host firewall, and avoid guest Wi-Fi/client isolation. Prefer a stable address or DHCP reservation. Configure no public STUN/TURN service by default for a straightforward same-LAN deployment; leave ICE servers configurable for environments that need them. This client must not depend on a public STUN server to work on an isolated LAN.

PixelPilot is currently stored in WSL. Do not assume Windows localhost forwarding or a TCP port proxy makes its UDP media candidates reachable from Quest. If the service runs in WSL, verify an appropriate mirrored/routed networking setup and host/WSL firewall permissions, or document running it on a directly reachable LAN host. Observe the negotiated candidate pair; do not rewrite SDP addresses blindly. Do not change router/firewall/WSL system settings automatically as part of coding the client.

Native Unity microphone permissions are separate from browser secure-context rules. LAN HTTP signaling can be the development path; configure Unity's Android HTTP policy and, if needed, a suitably scoped network-security rule so the chosen build actually permits it. Preserve existing manifest entries and restrict any cleartext exception to the intended LAN deployment. Do not disable certificate validation. Explain the release-build policy if it differs from Editor/development builds.

No public internet exposure or router port forwarding is part of this feature.

## Native WebRTC package decision

Start by evaluating the official `com.unity.webrtc` package, with `3.0.0` as a candidate, and pin the exact validated version in manifest/lockfile. Check the current package distribution, APIs, native binaries, and known issues before adopting it.

The inspected official 3.0 requirements list Unity 6000.3, Windows x64, Apple Silicon macOS, and Android ARM64. The project is 6000.6, so treat compatibility as an early validation task, not a guarantee. Prove a basic peer/audio path in this project's version and Quest build configuration before constructing the full UI. Do not downgrade Unity, replace XR packages, or broadly change graphics/frame-pacing settings without a demonstrated need. Consult the selected package's Android requirements and document any targeted adjustment.

Primary targets: Windows Editor/standalone and native Quest ARM64/IL2CPP. Keep the client portable to Apple Silicon macOS, including microphone permission handling. Intel Mac support must be checked against available native binaries rather than promised. An actual macOS build/test requires a Mac. WebGL and browser clients are outside scope.

Reference: [Unity WebRTC requirements](https://docs.unity3d.com/Packages/com.unity.webrtc@3.0/manual/requirements.html).

## Connection and protocol behavior

Implement a small native C# transport adapter. The Pipecat JavaScript SDK is a protocol reference, not a Unity runtime dependency. Recheck the locally installed Pipecat version rather than blindly copying the latest web client.

The inspected runner exposes `GET /status`, `POST /start`, `POST /api/offer`, and `PATCH /api/offer`. Its direct `/api/offer` handler creates the conversation for a new peer, so use that route for this integration. Do not also call `/start` for the same connection unless the actual deployment requires its session-specific routing. Any such alternative must follow that deployment's returned session contract.

Recommended sequence:

1. Create exactly one persistent voice service, load configuration, initialize input/UI, and show yellow. Request microphone authorization through the appropriate platform API once needed. Keep gameplay responsive throughout.
2. Initialize the selected WebRTC package's update/lifetime machinery exactly as its pinned API requires. Create the peer with configurable ICE servers.
3. Add a bidirectional audio transceiver FIRST, retaining its sender/track while muted. Add an ordered data channel named `chat` before creating the offer. Do not request camera or screen capture. Check the pinned server's transceiver-index assumptions: add an inactive video placeholder only if needed for compatibility, without video capture or streaming.
4. Create/set the local offer. For the simple LAN baseline, use non-trickle ICE: wait for gathering completion within a configurable deadline and POST the final LocalDescription containing candidates. Do not silently send an incomplete offer if gathering times out.
5. Send JSON to `/api/offer`: `{"sdp":"<complete local SDP>","type":"offer","pc_id":null,"restart_pc":false}`. Validate HTTP success and answer fields (`sdp`, `type: answer`, `pc_id`), then set the remote description. Preserve pc_id for the current peer's protocol operations only.
6. If trickle ICE is necessary, implement the pinned PATCH schema explicitly: `{"pc_id":"...","candidates":[{"candidate":"...","sdp_mid":"0","sdp_mline_index":0}]}`. Queue candidates until a valid pc_id exists, and never patch a failed or superseded attempt. Do not mix the two ICE strategies accidentally.
7. Wait for the real peer/ICE connection and an open data channel. Send the audio track status initially muted, and on every toggle: `{"type":"signalling","message":{"type":"trackStatus","receiver_index":0,"enabled":false}}`, changing enabled to the actual state.
8. Implement the server's data-channel keepalive. The inspected connection accepts text beginning with `ping`; the reference client sends `ping: <timestamp>` about once a second. Do not wait for an invented pong response. Stop timers when a peer closes or is replaced.
9. Send the RTVI `client-ready` envelope with a unique id, `label: rtvi-ai`, the compatible installed protocol version, and minimal client metadata. Match `RTVI.PROTOCOL_VERSION` and the installed schemas. Wait for `bot-ready`, and handle RTVI errors plus PixelPilot's busy message. The inspected PipelineWorker supplies RTVI automatically; a broad backend rewrite should not be necessary.
10. Once transport, agent readiness, and local audio prerequisites are satisfied, show green. A completed SDP exchange or stable signaling state alone is insufficient.

Keep transport-level `signalling` messages distinct from RTVI messages. Handle `peerLeft` and any supported `renegotiate` event consistently with the pinned server. Do not claim to support renegotiation by accepting a message and ignoring it. Unknown optional app messages may be logged at debug level and ignored without crashing.

Sources: [SmallWebRTC client connection process](https://docs.pipecat.ai/api-reference/client/js/transports/small-webrtc), [reference transport implementation](https://github.com/pipecat-ai/pipecat-client-web-transports/blob/main/transports/small-webrtc-transport/src/smallWebRTCTransport.ts). The inspected installed Python code is authoritative for this deployment's exact payloads and readiness behavior.

## Audio and microphone behavior

Use Unity Microphone capture and the package's native AudioStreamTrack path. Use dedicated capture and playback components, not the game's mixed AudioListener output. Negotiate Opus normally through WebRTC; the server's 16 kHz input/24 kHz synthesis configuration is not a reason to send raw PCM over HTTP or the data channel. Respect actual device rates/channels and let the transport/server handle conversion, adding resampling only where the chosen API requires it.

For a manual PCM path, feed SetData from the required audio thread with a bounded buffer. Keep Microphone APIs, Unity object operations, and input/UI updates on the appropriate main thread. Avoid per-frame/per-audio-block allocations, unbounded queues, blocking waits, and teardown races. Alternatively use the package's dedicated AudioSource capture pattern after proving microphone audio cannot be heard locally or accidentally muted before transmission.

Handle `OnTrack` and route remote audio to a dedicated non-spatial AudioSource using the package's supported receive API. Keep the agent voice separate from effects/music and provide an Inspector volume. Muting the local mic must not mute the agent's replies.

The mic starts muted before any track can send speech. Toggling off must suppress actual outgoing microphone content immediately, using track gating or a proven silence path, as well as notifying Pipecat; updating the icon or sending trackStatus alone is insufficient. Keep the established peer and negotiated audio slot alive, so toggling requires neither a fresh offer nor a new conversation. Do not play captured microphone audio into the headset/speakers. Do not attach both a direct PCM sender and an automatic sender for the same source.

Request/handle Android RECORD_AUDIO and INTERNET in the merged manifest, Android runtime authorization, and macOS microphone authorization/usage description. Handle denial, unavailable devices, empty device lists, and device loss without breaking the game or repeated prompts.

Use a headset for initial echo validation. Do not assume the selected Unity capture path provides browser-equivalent echo cancellation. Test for game-audio/agent-feedback pickup with laptop speakers and document any remaining limitation; keep optional noise processing out of the first implementation unless required for usable audio.

Reference: [Unity WebRTC audio streaming](https://docs.unity3d.com/Packages/com.unity.webrtc@3.0/manual/audiostreaming.html).

## State, controls, and minimal UI

Keep connection state separate from mic intent/effective capture state. Suggested internal states are Unconfigured, Connecting, Negotiating, WaitingForAgent, Ready, Reconnecting, Unavailable, and Disposed. Expose a stable reason code/message for diagnostics.

| Situation | Light | Microphone symbol |
| --- | --- | --- |
| Starting, gathering ICE, exchanging SDP, or waiting for bot-ready | Yellow | Slashed/muted |
| Fully ready, microphone off | Green | Slashed/muted |
| Fully ready, microphone on | Green | Normal/active |
| Server unreachable, busy, failed ICE, lost connection, or unusable microphone | Yellow | Slashed/disabled |

Green requires peer connection established, usable negotiated audio sender/receiver, open data channel, successful bot-ready, and a prepared authorized local audio path. It does not require the user to unmute or speak first. Record end-to-end audio verification separately; bot-ready is not proof that every future inference will succeed. Clear green promptly on a peer/data-channel/agent failure.

Add one Input System Button action, using the existing binding style:

- Right Quest B: `<XRController>{RightHand}/{SecondaryButton}` (verify the resolved B control with the project's OpenXR profile).
- Keyboard: `<Keyboard>/m`.

Toggle once per press, never every held frame or on release. Own only one enabled action across scene changes. Coalesce coincident bindings into one toggle per frame if necessary. Ignore M while typing into a focused text field. If unavailable, keep the effective microphone muted and do not queue a future surprise unmute. Clear mic intent on disconnect, pause, loss of application focus, device loss, or headset removal when that event is available; require a deliberate toggle after reconnect/resume.

Use a small neutral panel with an LED and a reliable microphone/slash sprite or simple vector UI geometry. Do not depend on an emoji glyph being present in the font. Keep connection color and mic state independent, with a short status label/hint when useful (`Connexion...`, `Connecté`, `Indisponible`; `B / M : micro`, matching the project's language). No chat transcript, settings dashboard, waveform, or extra navigation screen is required.

For desktop, use a corner badge with proper scaling. For XR, use a small World Space canvas visible to both eyes, positioned comfortably near the edge of view; Screen Space Overlay alone is insufficient. Reuse HubUI colors/helpers where appropriate. Rebind to the active XR/main camera on scene changes, XR availability changes, and desktop fallback. Keep the persistent voice service independent of scene-owned cameras, preserve existing AudioListeners, and prevent duplicate badges or orphaned UI. Make placement/scale adjustable.

## Lifetime, retries, and backend idle behavior

Bootstrap once with RuntimeInitializeOnLoadMethod and a persistent root, following existing static-reset conventions for domain-reload-disabled Play Mode. Starting directly in a gameplay scene must still work. Scene transitions must not restart the peer, models, microphone devices, or conversation.

Use cancellable connection attempts, bounded timeouts, and a connection-generation token so stale HTTP/ICE callbacks cannot mutate a newer attempt. Dispose the old peer/tracks/channel/streams, detach handlers, cancel requests/timers, and release microphone ownership exactly once on replacement or quit. Follow the pinned package's global disposal rules; do not dispose a shared runtime still used by another owner.

Retry transient failures automatically, for example after 1, 2, 4, 8, 15, then 30 seconds with small jitter. Keep a single attempt in flight and a yellow badge while waiting. Invalid configuration, permission denial, and deterministic protocol/auth/validation errors need a corrective action rather than rapid retries. Treat busy as recoverable with slower retries; never steal the existing session. Reset backoff only after a stable Ready interval. Pause/resume must not hang the application or leave capture active.

The current 300-second backend idle timeout needs an explicit decision for an always-available launcher. Default client behavior must recover if the backend expires a silent conversation; document that a fresh conversation may then start. For a deployment that must preserve the same conversation through long muted gameplay, provide instructions for a dedicated server config with `runtime.webrtc_idle_timeout_secs: null` and select it using the existing `--config` mechanism. Do not silently disable the backend's safeguards globally or send fake speech to defeat idle detection. Validate an idle interval longer than five minutes.

## Suggested implementation structure

These are responsibilities, not a requirement to create unnecessary abstraction layers. Keep the code proportionate and combine small helpers if clearer.

Under the Unity project's `Assets/Scripts/Voice/`:

- `PipecatClientConfig.cs`: serialized defaults, runtime override loading, endpoint validation.
- `PipecatVoiceBootstrap.cs`: one instance across all launch paths and scene transitions.
- `PipecatVoiceClient.cs`: state machine, automatic connection, cancellation/retry, public mic toggle API.
- `SmallWebRtcSignaling.cs`: signaling DTOs and HTTP exchange with correct error handling.
- `PipecatDataChannel.cs`: transport signaling, keepalive, RTVI readiness, busy/errors.
- `PipecatMicrophone.cs`: permission/device lifecycle, capture, actual mute gating.
- `PipecatAudioPlayback.cs`: remote track playback/lifetime.
- `PipecatVoiceInput.cs`: B/M action ownership and one-toggle-per-press behavior.
- `PipecatVoiceStatusUI.cs`: minimal desktop/XR badge and camera rebinding.

Also add a default config asset under `Assets/Resources/Voice/` or an equally reliable explicit bootstrap configuration, and a reusable badge prefab only if more maintainable than this project's existing runtime UI pattern. Make targeted edits to ArcadeInputBindings and relevant control hints. Add assembly definitions only if useful and compatible with current assemblies. Commit/preserve Unity .meta files through the normal editor/import process. Keep docs outside Assets.

## Implementation order and acceptance checks

1. **Preflight and native compatibility:** inspect Git status/current sources, create or safely reuse `feature/seawolf-pipecat-webrtc` in Unity and in Pipecat if backend edits are required, establish the server contract and LAN target, pin the package, and get a minimal peer/audio smoke test compiling on Unity 6000.6. Build for Quest ARM64/IL2CPP early. An Editor-only success is insufficient.
2. **Transport:** implement direct offer/answer, complete ICE, data channel, muted track status, keepalive, and RTVI readiness. Validate against a running local backend when available. Distinguish HTTP reachability, peer connection, agent ready, and audio flow in diagnostics.
3. **Audio and input:** demonstrate a real spoken round trip and verify actual silence while muted. Add B/M toggles, remove the B conflicts, and keep playback active while muted.
4. **App integration:** persist across launcher/game transitions, add desktop/XR badge, and handle unavailable/offline/denied-permission states without blocking play.
5. **Recovery/platform validation:** exercise retries, pause/resume, backend restarts, idle expiry, repeated Play Mode, and device reconnection. Finish LAN/Quest setup documentation and report the target matrix honestly.

Use focused automated tests for the state/readiness rules, JSON protocol/config parsing, cancellation of stale attempts, retry ownership, and toggle semantics where they can run without physical devices. A narrow fake signaling endpoint may help exercise errors, but mock tests must not be presented as proof of WebRTC interoperability. Avoid speculative test infrastructure.

Manual checks that define completion:

- With the configured backend running, launch the app: it connects automatically and shows green while the mic remains muted. No Connect click is required.
- While only HTTP/SDP has succeeded but ICE or bot-ready has not, the badge remains yellow.
- Press M: exactly one unmute. Hold M: no extra toggles. Press it again: actual outgoing voice stops; incoming agent audio continues.
- Repeat on physical Quest with right B. Verify B causes no Back/Exit/Jump; verify the replacement Back/Exit controls still work.
- Speak while unmuted: the server receives speech and a real agent response is heard. Mute while speaking and verify no continuing microphone content is delivered beyond unavoidable in-flight buffering. No mic self-monitoring, duplicate audio, or transmitted game mix.
- Traverse hub, periscope/menu, each relevant game, and return: retain one peer, one service, one input action, and one badge on the correct camera.
- Start the game with Pipecat offline or an invalid host: yellow, gameplay usable, bounded retries/logs. Start the server later: automatic recovery to green, still muted.
- Stop/restart Pipecat, disconnect Wi-Fi, change focus, suspend/resume Quest, or remove the microphone: clean transition to yellow/recovery; no surprise unmute or frozen game.
- Another browser/client holds PixelPilot's one session: show unavailable/busy and back off, without disrupting it.
- Deny mic permission: useful yellow state and no prompt loop. Grant permission later/relaunch: recover normally.
- Remain connected and muted for more than five minutes: validate/document the selected server idle policy and any recovery/new-session behavior.
- Quest and a separate laptop on the same router work using the server LAN address. Prove UDP media as well as HTTP signaling, particularly if using WSL. Repeat on an offline LAN if that deployment is available.
- Enter/exit Play Mode repeatedly with domain reload disabled: no leftover microphone, duplicate roots, orphaned timers, callbacks after disposal, or new console errors.

## Required implementation handoff back to the user

Deliver the code/assets, concise LAN/Quest configuration instructions, the exact package/version and server protocol assumptions, the B-navigation remap, and the build/test results. Explain how to change the LAN address once and where the runtime JSON lives. Include a small troubleshooting table for HTTP failure, ICE failure, bot-ready timeout, busy, permissions, and missing audio. State any untested physical Quest/macOS checks and remaining platform issues explicitly. Do not claim the plan itself or a mock connection is a working end-to-end integration.

## Paired branch update

For this branch's normal same-computer Editor/desktop/Quest Link test, the implementation now owns `http://127.0.0.1:7860/api/offer`. Start PixelPilot with plain `uv run bot.py`, then press Play in Unity. SeaWolf profile selection, port, transport, and auto-connect defaults are paired; old JSON connection fields cannot change them. No manual address configuration is part of this flow. Native standalone Quest remains a separate LAN/routing deployment; localhost does not refer to the PC from that device. The current setup guide supersedes the earlier generic endpoint-configuration steps in this historical implementation plan.


## Explicit two-mode update

The current implementation replaces unconditional desktop localhost pairing with an explicit `SameComputer` / `LocalNetwork` connection mode. Unity's Voice menu and configuration Inspector select the use case. Same Computer derives localhost7860; Local Network derives the endpoint from `lanServerAddress` on the Pipecat laptop. The Editor helper can fill the current laptop's LAN IPv4 when one suitable interface is unambiguous. The same plain `uv run bot.py` listener serves both. Mode selection is saved to the build's default asset and this Editor's runtime preferences; a headset's independent explicit runtime override is separate. Invalid LAN configuration remains unavailable/yellow and never falls back to loopback. See the current setup guide for the two workflows and the required LAN/WSL media route.
