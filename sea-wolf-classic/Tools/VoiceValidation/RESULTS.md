# Voice validation record

Validated on 2026-10-30 using Unity 6000.6.0f1 on Windows, Unity WebRTC 3.0.0, Newtonsoft 3.2.2, and the existing Pipecat 1.12.0 environment in WSL. The official WebRTC package archive matched registry SHA1 `9605a106619b5225ac063ee4deaa0ee698b659a1`.

| Check | Result |
| --- | --- |
| Full SeaWolf runtime and feature Editor compilation | PASS; runtime warnings only in pre-existing GameTimer/PeriscopeController code |
| Configuration, protocol, connection modes, and Android host-policy checks | PASS: 67 cases, zero failures; also passed with LAN selected in the isolated Resources asset |
| Pipecat regression suite | PASS: 67 tests |
| Native peer, audio sender, ordered channel, Opus SDP, and complete host ICE gathering | PASS in Unity Play Mode |
| SameComputer against the real Pipecat backend | PASS: SDP/ICE, remote audio track, RTVI bot-ready, keepalive |
| LocalNetwork against the real Pipecat backend | PASS using the reachable Windows-to-WSL private route; not a physical Quest route |
| Laptop-address helper | Selected the active physical Ethernet LAN interface in Unity |
| Synthetic audio startup/unmute/remute | PASS: 295 decoded frames, including 151 loud and 144 quiet; no loud frames before unmute; final RMS0 |
| Synthetic track status and keepalive | false / true / false; nine pings; connection remained ready across toggles |

The synthetic peer used aiortc1.15.0, aiohttp3.14.5, av17.0.1, and numpy2.5.4. It deliberately ignored server-side audio mute notifications, so its assertions measured actual decoded PCM. An initial test exposed a leaked first frame with the native track flag alone. Keeping the capture AudioSource paused while muted fixed the regression.

The real-backend checks used plain `uv run bot.py` with offline-download guards and a prepared silent source. They exercised the selected mode despite stale derived endpoint/auto-connect JSON. Cached models initialized successfully. Controlled test servers were stopped; the existing model service was preserved.

Physical Quest networking, headset input/microphone/audible playback, spoken model responses, full scene traversal, macOS, and long-duration recovery remain deployment checks. Android build support was unavailable, so no APK validation is claimed. WSL-private connectivity from Windows does not establish reachability from Quest over the router. No system network or firewall settings were changed.

No binaries, caches, full logs, private configuration, or recorded user audio are stored here. See README.md for isolated checks and the project setup guide for normal use.


## Audit regression run — 2026-11-02

The current project is now Unity 6000.6.7f1. The audit reran configuration/protocol/build-policy checks: **75 passed, zero failed**. The full current runtime compiled against this editor's assemblies; only the existing obsolete-search warnings in GameTimer and PeriscopeController remained. Android and macOS permission conditional code also compiled against the current reference assemblies; this is not a native player build.

The updated native harness passed on 6000.6.7f1 against a fresh aiortc fixture. Its measured mute window contained **296 decoded frames: 152 loud, 144 quiet**, zero loud frames before deliberate unmute, final RMS0, nine pings and track states false/true/false. Added checks passed for nested iterator failure/finally disposal, recoverable RTVI error retention, replacement-track failure/mute without rebinding the old renderer, callback hard mute, invalidated remote-track readiness and repeated cleanup. The fixture returns silent remote audio and uses synthetic input; actual audible playback and microphone acquisition were not tested.

The backend audit reran **67 tests** and targeted Ruff successfully. It additionally reproduced missed disconnect handling during model loading and busy-message loss before data-channel opening. No real agent/model pipeline was started in this audit. All controlled synthetic fixtures and temporary peers were stopped.

AndroidPlayer is now installed, and an external SDK exists, but no bundled SDK/NDK or external NDK was found in the standard locations inspected. No APK or physical Quest test is claimed. WSL SDP candidates still require a verified physical LAN route. Full findings, changes and migration instructions are in [the audit report](../../Docs/Pipecat-Voice-Audit.md).


## Voice badge visual revision — 2026-11-02

The badge now uses yellow for active connection attempts/agent preparation, red for unavailable states, and green for ready connections. A microphone slash shows muted transmission independently of connection color. The compact context text and desktop M / XR B hints remain non-interactive.

The full current runtime compiled against Unity 6000.6.7f1 with only the existing GameTimer/PeriscopeController obsolete-search warnings. Native Unity renders in an isolated project were inspected for connecting, unavailable, connected/muted, connected/live, microphone-permission and busy states, plus desktop corner and world-space layouts at the production offset/scale. The preview used the production UI code with a state-only client stub; it did not instantiate a microphone, peer, backend or model. Explicit CanvasRenderer requirements corrected missing custom graphics in the installed uGUI package. All active custom meshes and context labels rendered, and all graphics retained raycastTarget=false.

This is visual/layout validation, not a physical Quest legibility/input or live conversation test. No transport, microphone toggle, or agent behavior changed in this revision. Preview assets and raw logs remain outside the repository.


## Runtime address selection and upstream integration — 2026-11-03

The retained native runner was adapted to the upstream push-to-talk client and its arcade-command dependency. It now copies an explicit failure-returning command-handler stub into the isolated project, so transport validation cannot launch games, change scenes, or alter arcade volume. Those real commands and physical controller bindings are outside this check.

A fresh isolated Unity 6000.6.7f1 project passed the native synthetic fixture run on port17860. The four copied production source files matched the current config, protocol, microphone, and client sources by SHA256 after the run. The measured mute window contained **300 decoded frames: 154 loud, 146 quiet**, zero loud frames before deliberate unmute, final RMS0, nine pings, and track states false/true/false. The public push-to-talk release muted the actual native track; press uses a private unmute fallback only when the batch editor lacks focus.

Added runtime destination regressions passed:

- An invalid LAN destination and an actual filesystem write failure both retained the ready connection, live microphone state, original peer/config references, and saved preferences.
- A valid LAN selection preserved audio preferences and reloaded the selected address. The old peer, channel, and microphone track relinquished their native handles, and capture stopped.
- With automatic startup temporarily suppressed, reinjecting the fixture source and endpoint produced a fresh connection that remained muted. No connection was made to the real port7860 bot by this switch test.

Nested coroutine unwinding/disposal, nonfatal RTVI error retention, replacement-track recovery, callback hard mute, invalidated-track readiness, and repeated cleanup also passed. A unique validation company/product isolated persistent preferences; its test JSON was removed at completion. The controlled fixture and isolated editor were stopped afterward.

The integration additionally passed the full runtime compilation (119 sources), feature Editor compilation, and Android conditional compilation on Unity 6000.6.7f1. Configuration, protocol, persistence, and Android policy checks passed **86 cases with zero failures**. The exact production launcher connection panel passed 16 functional preview checks, with fitted French and English layouts. These are code/isolated-editor checks; physical Quest keyboard/controller interaction and a complete Quest WebRTC conversation remain unverified.

Separately, the Windows host was configured for WSL mirrored networking with scoped Private-network firewall rules. A user confirmed the Pipecat HTTP status page from a physical Quest, and the server recorded that request successfully. This establishes HTTP reachability, not completed SDP/ICE, real microphone input, model inference, or audible playback. Reproduction and rollback instructions are in [the WSL/Quest setup guide](../../Docs/WSL-Quest-LAN-Setup.md). No APK or full physical-headset voice test is claimed.

The updated PixelPilot backend also passed its locked-environment suite: **106 collected, 94 executed successfully, 12 optional local-audio/isolation checks skipped**; targeted Ruff and Pyright passed. A separate model-backed silent WebRTC client connected through the laptop LAN address, received RTVI bot-ready and 63 remote audio frames without protocol errors, and exercised CUDA Whisper/Ollama/Kokoro readiness. This was a software client, not the physical Quest microphone or speakers. The bot and model service were restored after verification.


## Persistent foreground voice HUD

The exact production `PipecatVoiceStatusUI` and its foreground shader/material resources passed isolated native Unity 6000.6.7f1 previews under both the built-in pipeline and the project's URP 17.6 package. Actual GameView captures at 1920x1080 were inspected. A state-only client supplied connection/microphone states, and a preview driver explicitly selected the production XR-style layout without an attached XR runtime; no voice transport, microphone, model or live service was started.

Checks passed for persistent ownership across a real single-scene load; camera replacement; ignoring a high-depth RenderTexture camera as the display target; head translation/rotation; FOV, aspect and near-clip changes; no duplicate canvases; and a rotated XR-to-desktop transition restoring the lower-left margin and hiding the controller-only grip hint. All badge graphics remained non-interactive, with no GraphicRaycaster added.

Foreground mesh and text remained visible over a closer opaque surface and a ScreenFader-like opaque world-space canvas with maximum sorting order. The retained Resources materials use queue 5000 and explicit depth-always shaders; the TMP overlay shader preserves the font atlas. Yellow, red and green state renders were inspected.

The actual periscope mask split (head sees layer 9, film camera excludes layer 9) was exercised over multiple frames with the film camera before and after the head, including state changes. Its LCD texture excluded the HUD while the display retained it. Changing the available exclusive layer moved every badge graphic without mutating camera masks. This verifies the project's existing mask arrangement; general isolation when head and RenderTexture cameras render all the same layers is not claimed.

Production and tested UI source SHA256 matched `217046b68524980c9a297e475aacb94ccfa92c2bfa1e3c7b39b7829b64cdc5e7`. Temporary previews/logs remain outside the repository and both preview editors exited. Physical Quest stereo placement, comfort and readability still need the updated APK; these previews do not claim a hardware overlay test.

## Older-agent language compatibility, 2026-11-10

The production protocol and synchronization classes passed all **13 language
checks** in an isolated offline .NET harness. Existing switching/retry cases,
silent and rejecting older agents, fresh-grip gating, reconnects, late support
detection, and failures requiring the supported-agent input gate passed.

Two isolated native Unity **6000.6.7f1** runs passed using the production client
and microphone against real aiortc peers:

- A silent older-agent fixture received exactly three initial queries. Native
  synthetic microphone audio transmitted and muted correctly, including after
  changing Unity's language setting. No `set-language` was sent, no language
  was treated as confirmed, and the peer remained connected. The fixture
  decoded 257 loud and 167 quiet frames.
- The supported fixture passed the complete existing transport check, including
  same-peer English → French → English switching, input gating, saved language
  on reconnect, microphone mute/unmute, configuration recovery and cleanup.

Local reports are in temporary workspaces
`seawolf-voice-interop-26f02e381eba4d6eb310f98e14ca633a` (older agent) and
`seawolf-voice-interop-c82c9f30137c434fa44e353fcc852ec4` (supported agent).
Both editors exited. These use synthetic audio and protocol fixtures, and do
not claim an older LLM conversation or physical Quest microphone/playback.
