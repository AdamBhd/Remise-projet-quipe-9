# Player context improvement: Unity implementation handoff

**Status:** implemented; licensed-editor/headset acceptance remains outstanding. **Updated:** 2026-11-13.
**Matching branch in both repositories:** `feat/player-context-improvement`.

The canonical design and implementation report are in PixelPilot:

[Read the implementation and validation report](https://gitlab.com/polytechnique-montr-al/log89xx/26-3/equipe-9/PixelPilot/-/blob/feat/player-context-improvement/docs/PLAYER_CONTEXT_IMPROVEMENT/IMPLEMENTATION_REPORT.md).

[Read the player context improvement implementation plan](https://gitlab.com/polytechnique-montr-al/log89xx/26-3/equipe-9/PixelPilot/-/blob/feat/player-context-improvement/docs/PLAYER_CONTEXT_IMPROVEMENT/README.md).

For adjacent local checkouts, open `PixelPilot/docs/PLAYER_CONTEXT_IMPROVEMENT/README.md`.
This file is a pointer rather than a second specification; update the canonical plan so the two projects do not drift.

## Intended behavior

- An explicit spoken request for French or English changes the existing `ArcadeSettings` preference and follows the existing `PipecatLanguageSync` / agent runtime-language flow.
- The setting-accepted command result is separate from completed agent-language application. A tool must return before the runtime controller can drain the turn; success speech follows verified application.
- Unity publishes confirmed launcher, transitioning, in-game or unknown state. A launch command's immediate success and a saved menu selection do not establish that a game has loaded.
- The agent receives versioned snapshots over the existing ordered WebRTC chat channel and uses the newest state for its next model request, with approved game facts and no unsolicited narration.

## Unity implementation entrypoints

The inspected baseline is `545c094eb0c99af86a066b5d2d21ec8e4ab22966`, formerly on `feat/eng-fr-speech`. The matching PixelPilot baseline is `a5a81f8eb0a2d239f41bf9cc5c1b1dae01729432`. Compare with current target branches before implementation and preserve unrelated working-tree changes.

| Concern | Existing integration points |
| --- | --- |
| Canonical setting, persistence, localization | `Assets/Scripts/ArcadeSettings.cs`, `ArcadeSettingsPanel.cs`, `Loc.cs` |
| Current offer, thread dispatch and connection generation | `Assets/Scripts/Voice/PipecatVoiceClient.cs` |
| Existing runtime language synchronization and input gate | `Assets/Scripts/Voice/PipecatLanguageSync.cs` |
| New set_language command and structured results | `Assets/Scripts/Voice/PipecatVoiceCommands.cs`, `PipecatProtocol.cs` |
| Persistent context publisher ownership | `Assets/Scripts/Voice/PipecatVoiceBootstrap.cs` |
| Authoritative content lifecycle | `Assets/Scripts/ScreenFader.cs`, `PeriscopeView.cs`, `ReturnToArcade.cs` |
| Stable game IDs and scene registry | `Assets/Scripts/GameEntry.cs`, `GameCatalog.cs`, `Assets/Arcade/GameCatalog.asset`, game assets |
| Existing tests and limits | `Assets/Editor/PipecatVoiceValidation.cs`, `Tools/VoiceValidation/README.md` |

Periscope content is additive; its temporary active host and Escape helper scenes must not generate false launcher/game changes. Direct Editor Play and reconnect inside a game must work without depending on `ArcadeGameManager.SelectedGame`.

## Execution checklist

Follow the detailed contracts and gates in the canonical README:

- [x] Phase 0: revalidate current sources, branches and test prerequisites.
- [x] Phase 1: implement matching typed protocol fixtures and session-state contracts in both projects.
- [x] Phase 2: add the Unity language action, no-op reconciliation, intent ordering and deferred completion reporting.
- [x] Phase 3: pair with the agent language tool; prove the tool/runtime deadlock regression and exactly one confirmation.
- [x] Phase 4: add stable catalog IDs, persistent lifecycle observation and reliable snapshot publication.
- [x] Phase 5: pair with agent context validation and prompt composition.
- [ ] Phase 6: complete production-command, scene, transport, real-model and physical-headset acceptance; update docs and prepare linked merge requests.

The isolated VoiceValidation transport harness uses a command stub. Its passing result cannot prove production setting persistence or actual game lifecycle. Record those checks separately.

This branch implements the setting action, negotiated synchronization, stable game IDs,
content lifecycle observation and per-peer context publisher. The device-free suite passes
52 production protocol/state checks; runtime and editor code compile. Unity batch startup
was blocked by an inactive editor licence (exit 198), so actual scene transitions, production
PlayerPrefs acceptance/restart and physical headset checks are not reported as passed.

From the Unity root, run `Tools/VoiceValidation/Run-PlayerContextChecks.ps1` and
`Tools/VoiceValidation/Compile-PlayerContext.ps1`. In a licensed editor, use
**SeaWolf / Voice / Validate Player Context and Language Actions**. The canonical
report explains fixture scope, full test results, commit history and remaining gates.
