# SeaWolf voice: two connection test modes

The [2026-11-02 voice audit](Pipecat-Voice-Audit.md) records the latest fixes, verification, and remaining backend/deployment findings.

Both repositories use `feature/seawolf-pipecat-webrtc`. Start Pipecat from its `bot` directory with the same command for either test:

```bash
uv run bot.py
```

The branch selects its SeaWolf profile and listens on port 7860. It keeps a silent conversation available through long gameplay. Unity connects automatically, starts with outgoing audio muted, and keeps the voice service across menus and games. Unity does not launch the backend or its existing model services.

## Choose the test case

In Unity, use **SeaWolf → Voice → Connection Mode**, or choose **Select Pipecat Configuration** and use its **Connection mode** dropdown.

| Mode | Where the programs run | Client endpoint |
| --- | --- | --- |
| **Same Computer** | Pipecat and Unity on one computer; includes Editor Play and PC VR / Quest Link | `http://127.0.0.1:7860/api/offer` |
| **Quest to Laptop (LAN)** / **Local Network** | Pipecat on the laptop; Unity on a standalone Quest or another device on that router | `http://<laptop-LAN-address>:7860/api/offer` |

The default is **Same Computer**. Selection is explicit: the app does not guess the test case from the operating system. You can also select LAN mode while testing from the Editor. Android build preflight rejects Same Computer because the headset's localhost is not the laptop.

The Editor menu saves the default asset plus this Editor's mode/host JSON preferences, retaining audio preferences. Changing modes during Play reloads the connection and closes the previous audio path. No additional Python host/port flags are needed. The running launcher's Settings card provides per-install address changes as described below.

### Test 1: same computer

1. Select **Same Computer** (already the default).
2. Start `uv run bot.py` on that computer.
3. Press **Play** in Unity. Wait for green, then toggle outgoing audio using **M** or right-controller **B**.

This mode owns localhost, port 7860, `/api/offer`, RTVI 2.1.0, and automatic connection. Old `serverBaseUrl` or disabled-auto-connect JSON fields cannot redirect it.

### Test 2: standalone Quest and laptop

1. On the computer running Pipecat, open SeaWolf and select **Quest to Laptop (LAN)**.
2. If no laptop address is saved, the selector tries to fill the current computer's active Ethernet/Wi-Fi LAN IPv4 address. The Inspector also has **Use this laptop's LAN address**. If there are multiple possible interfaces, enter the address explicitly instead of guessing.
3. Verify **Pipecat laptop LAN address** identifies the Pipecat host, for example `192.168.1.50`. This is an example, not a fixed project address. Enter only the host/IP; the integration adds HTTP, port 7860, and the offer path. If Unity Editor is running on another computer, enter the actual Pipecat laptop's address rather than using that Editor computer's address.
4. Build/install a **Development Build** for Quest with this selected mode and saved host. Start Pipecat with the same plain command, then launch the Quest app. Grant its microphone permission when requested.
5. Both devices need to be on a reachable local network. Wait for green, then use right-controller **B** to toggle the mic.

A new installation uses the mode and host packaged in the build, so no headset JSON copy is needed for the normal first test. New automatically generated runtime files save audio/timeouts and inherit that packaged selection after upgrades. Earlier versions also generated mode/host fields automatically; those old files can still pin a previous destination. If an already-installed headset has runtime `connectionMode` / `lanServerAddress` fields, update them deliberately or remove just those fields to use the packaged selection. That file is separate from the Editor's. The Editor menu cannot change a remote headset's file. A stable laptop address or router DHCP reservation avoids host changes between tests.

Selecting LAN with no valid address leaves it unconfigured/yellow. It never silently falls back to localhost. `127.0.0.1`, `localhost`, and `::1` identify the current device and are rejected in LAN mode. `0.0.0.0` is the server's listening address, not a client destination.

## Change the agent address in the running launcher

Open the launcher's **Settings / Paramètres** card, then **Voice agent / Agent vocal**. Choose **Quest to laptop (LAN)** and enter the Pipecat laptop's complete private IPv4 address, without `http://`, a port, or a path. Use the on-screen keypad with the controller stick and A/trigger, or type/click on a laptop. The first entered digit replaces the selected address; Backspace, Clear and desktop paste are available.

Choose **Apply and connect / Appliquer et connecter** to save the destination and reconnect immediately. Cancel leaves the connection unchanged. Invalid addresses and failed preference writes keep the current connection. A successful change closes the previous peer and audio paths before starting the new one; the right grip continues to control push-to-talk when ready.

The selection is saved in that installation's `pipecat-client.json`, preserving microphone, volume and timeout preferences. It survives restarts and intentionally overrides the packaged default until changed again. The launcher does not edit the project asset. Desktop also offers **Same computer**; the standalone Quest only offers LAN.

Install a Development APK containing this feature once. Subsequent IPv4 changes do not require rebuilding it. Older APKs that pin Android HTTP to their original build address must be updated first. The newly selected Pipecat host must already accept LAN connections; editing Unity does not configure another computer's firewall or WSL. See [the reproducible Windows/WSL setup](WSL-Quest-LAN-Setup.md) and [portable firewall helper](../Tools/VoiceSetup/README.md).

## LAN reachability and WSL

Mode selection controls which address Unity uses. It does not create a network route. LAN testing needs TCP 7860 for signaling and a reachable UDP path for WebRTC media. Guest Wi-Fi/client isolation, a firewall, or an isolated guest network can prevent this even when both devices share a router. HTTP `/status` success alone does not establish voice connectivity.

PixelPilot currently lives at `/home/zakikero/projects/Github/PixelPilot` inside WSL. Windows localhost forwarding can support the Same Computer test while WSL-private UDP candidates remain unreachable from a standalone Quest. For LAN testing, run Pipecat on a directly reachable laptop interface or use a verified WSL mirrored/routed setup with appropriate host/guest firewall permissions. [WSL-Quest-LAN-Setup.md](WSL-Quest-LAN-Setup.md) provides the configuration sample, parameterized firewall script, restart steps and rollback instructions used for this project. This integration does not change Windows, WSL, firewall, or router settings automatically, and it does not rewrite private SDP addresses blindly.

No public hosting, external WebRTC provider, public STUN server, or router port forwarding is required for a straightforward reachable same-LAN test. The selected address still needs real ICE/media reachability; the app remains yellow until transport and agent readiness succeed.

## Development builds and the Android host policy

These are development-test modes using LAN HTTP. The project permits HTTP only in the Editor and **Development Builds**. A release deployment requires a separate trusted HTTPS design; certificate validation is not disabled.

The Android Gradle hook generates its HTTP policy only after a Development Build is validated. Android cannot express an arbitrary private-IP range with per-domain rules, so the development policy permits cleartext while the voice client validates LAN destinations; the launcher accepts complete private IPv4 addresses only. Unity retains its DevelopmentOnly HTTP setting, release HTTP builds are rejected, and an existing different network-security policy triggers an explicit merge error instead of being overwritten. This allows a new LAN address to be selected inside an updated APK without rebuilding. Same Computer cannot be built as an Android voice configuration.

Android build support/SDK/NDK must be installed before making a Quest build. The selected mode and automatic host helper cannot replace that Unity platform module. The project disables Optimized Frame Pacing to match Unity WebRTC 3.0 requirements and uses ARM64/IL2CPP. This native client supports Windows x64, Linux x64, Apple Silicon macOS, and Android ARM64; Intel Mac and WebGL are unsupported.

## Optional runtime settings

The launcher Settings card and Editor mode menus handle selection without hand-editing JSON. **Open Runtime Configuration** reveals the local file, and its actual path is logged. Typical current paths are:

| Platform | Runtime file |
| --- | --- |
| Windows | `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Sea Wolf Classic\pipecat-client.json` |
| macOS | `~/Library/Application Support/DefaultCompany/Sea Wolf Classic/pipecat-client.json` |
| Quest | `/sdcard/Android/data/<Android-package-id>/files/pipecat-client.json` |

`Application.persistentDataPath` is authoritative. **Copy Quest Configuration Path** derives the effective Android package identifier from Player Settings. It does not guess the app identifier from the folder name.

An explicit LAN override uses the mode and laptop host:

```json
{
  "connectionMode": "LocalNetwork",
  "lanServerAddress": "192.168.1.50",
  "outputVolume": 1.0,
  "microphoneDeviceName": ""
}
```

For local testing, use `"connectionMode": "SameComputer"`. Old JSON without an explicit mode keeps the packaged selection; legacy derived connection fields do not choose an endpoint. Valid volume, microphone selection, and timeout preferences are retained. The microphone always starts muted. Mode changes never auto-unmute it.

**Write Runtime Configuration From Inspector** remains an optional way to replace all saved preferences, with an overwrite confirmation. Normal mode selection updates only mode/host. Editor runtime files are not automatically copied to a headset.

## Controls and badge

| Action/state | Behavior |
| --- | --- |
| Hold right Quest **grip** | Push-to-talk: the microphone transmits only while the grip is held |
| Slashed mic, grey ring (menu, lower-left) | Microphone muted or unavailable; the label says which |
| Normal mic, green ring (menu, lower-left) | Sending microphone audio |
| Agent state (menu, lower-right) | Green "CONNECTÉ"; yellow while connecting, preparing or reconnecting; red when unavailable or misconfigured |
| Right **B**, left **Y / Menu** | Back/Exit navigation |
| Backspace / Escape | Existing desktop navigation |

The right grip is excluded from generic start/restart actions. B and the keyboard have no microphone binding. Losing focus, suspending the app, losing the connection/device, or detected headset removal mutes the microphone. Reconnection does not unmute it by itself; while the grip is held, the microphone turns on as soon as the connection is ready again.

The voice indicators are fixed on the launcher menu's help row (`PipecatMenuVoiceStatus`, attached by `ArcadeMenuUI`): the microphone icon, its state and the push-to-talk key (right grip) in the lower-left, the SeaWolf agent connection state in the lower-right. They fade with the carousel when the settings panel opens; there is no head-following HUD and no indicator during games. It does not intercept clicks or controller input. The microphone and agent playback have separate audio paths, so mic mute does not silence replies. The arcade volume (settings or voice `set_volume`) can go down to 0 % for the games; agent playback and microphone capture ignore `AudioListener.volume`, and the agent plays at `outputVolume × max(arcade volume, 20 %)`, so it stays audible and keeps hearing the player. Use a headset for initial testing; Unity microphone capture should not be assumed to have browser-equivalent acoustic echo cancellation when laptop speakers are used.

## Troubleshooting

| Symptom | Check |
| --- | --- |
| Yellow, address needs configuration | Check the selected mode. LAN mode needs the Pipecat laptop's host/IP, without a scheme, path, or port; loopback is rejected. An explicit runtime mode can override packaged settings. |
| `signaling.http-0` / server unreachable | Confirm the server process, listening address/port, Editor/Development Build HTTP policy, Android host allowlist, hostname resolution, and TCP firewall path. `/status` checks HTTP availability, not model or media readiness. |
| ICE gathering or connection timeout | Check that both peers can exchange UDP media; inspect WSL routing and client-isolated Wi-Fi. Reaching HTTP is insufficient. |
| Agent preparing / `agent.ready-timeout` | Review backend model startup, pipeline logs, and the compatible RTVI version. Increase the readiness deadline only when startup is healthy but slow. |
| Agent busy | Disconnect another browser/game client, or run a separate backend process on a different configured port. The client backs off and does not steal its session. |
| Microphone permission/device unavailable | Grant OS permission, check the selected device, then reload configuration or restart the application. Permission denial does not cause a prompt loop. Pausing during an outstanding permission prompt keeps that same request pending on resume. |
| Green but no useful response | Confirm the mic icon is active, audio reaches backend transcription, and the agent's STT/LLM/TTS services succeed. Green reports connection readiness, not guaranteed inference success. |
| Agent response not heard | Check output device/volume, the remote audio track, and backend synthesis logs. Muting the mic should not mute playback. |
| Repeated reconnections after long silence | Plain `uv run bot.py` on the matching branch selects `config.seawolf.yaml`; an explicit alternate profile can expire an idle conversation. A recovered connection may start a new conversation. |

## Validation and remaining hardware checks

The earlier local native Unity-to-Pipecat readiness test passed against the real backend. Synthetic audio checks proved actual mute/unmute/remute without an initial leaked audio frame; configuration, protocol, and host-policy checks are retained in `Assets/Editor/PipecatVoiceValidation.cs`. Portable checks and the recorded counts are under `Tools/VoiceValidation/`.

Mode configuration and host-policy checks do not establish a physical Quest-to-laptop connection. Physical Quest controller/microphone/playback, routed LAN/WSL UDP, full scene traversal, and macOS checks need the corresponding devices. No APK was produced on the initial machine because Android build support was absent. Existing unrelated rendering, font, package and editor-version edits remain outside these voice changes.


## Two-mode validation

The retained Unity suite now passes **75 checks** as of the 2026-11-02 audit, including both same-computer and LAN-selected Resources defaults. Runtime and Editor code compile in Unity 6000.6. Both explicit modes were also checked against the actual Pipecat pipeline: SameComputer via localhost and LocalNetwork via a reachable private Windows-to-WSL route, using a silent prepared source. SDP/ICE, remote audio negotiation, bot-ready, and keepalive passed. The laptop-address helper selected the active physical LAN interface in Unity.

These results do not claim a physical Quest connection, headset microphone/playback, or a spoken response. The current editor now includes AndroidPlayer, but a complete Android SDK/NDK build and Quest hardware verification remain outstanding. The private WSL test route is different from a Quest reaching a laptop over the router; WSL LAN routing/firewall requirements above still apply. The temporary backend was stopped after verification.

The audit additionally verifies native exception recovery, renderer replacement handling, invalidated-track readiness, repeated cleanup, and retaining conversations on recoverable RTVI errors. See `Tools/VoiceValidation/RESULTS.md` for the current evidence.
