# AGENTS.md — RimMind-Bridge-RimChat

**Superproject & Ledger Check**: Directory-based rule loaders stop at `.git`. Before cross-repo integration, shared-boundary changes, or release work, run `git rev-parse --show-superproject-working-tree` to locate the umbrella workspace and read its `AGENTS.md` and `docs/README.md` (decision & doc ledger). In a standalone clone (empty output), treat this `AGENTS.md`, `README.md`, and `Tests/README.md` as self-contained (building requires a sibling `../RimMind-Core` checkout).

## Module Role & Architecture

Zero-compile-dependency bridge between RimMind and third-party RimChat: dialogue/action/storyteller gating, shared incident cooldown, and one-way context pull via reflection.

- **Entry**: `Source/RimMindBridgeRimChatMod.cs` (`RimMindSubmodBase<BridgeRimChatSettings>`, `RimChatBridgeCoordinator.OwnerModId = "RimMindBridgeRimChat"`). Zero `[HarmonyPatch]` classes.
- **Coordinator**: `Source/Bridge/RimChatBridgeCoordinator.cs` delegates symmetric Register/Unregister of skip gates, incident listener, and context pull to `RimMindAPI.Bridges.CreateCoordinator`.
- **Gating**:
  - `Source/Bridge/DialogueGate.cs`: Chitchat, Auto, and PlayerInput/FloatMenu gating reading `BridgeRimChatSettings` cohesive policy properties (`ShouldGatePlayerDialogue`, `ShouldGateChitchat`, `ShouldGateAutoDialogue`).
  - `Source/Bridge/ActionGate.cs`: Diplomacy, Social/Romance, Recruitment, and Storyteller incident gating (`ToolManifest` + explicit fallback), reading `ShouldGate*Actions` / `ShouldGateStorytellerIncidents`.
  - `Source/Cooldown/SharedIncidentCooldown.cs` + `GameComponent_BridgeRimChat.cs`: per-game save-persisted cooldown (`RimMind_BridgeRimChat_LastIncidentTick`, default 60,000 ticks); never shared across saves.
- **Context Pull (RimChat -> RimMind)**:
  - `Source/Bridge/ContextPullBridge.cs`: registers `rimchat_diplomacy` (`L2_Environment`, staleness 1500) and `rimchat_rpg_history` (`L4_History`, staleness 3000) via `RimMindAPI.MainThreadSnapshot.GetAsync`, with explicit scenario relevance weights (`rimchat_diplomacy`: `AdvisorDecision=0.75`, `CrisisDialogue/Storyteller=0.70`, `Personality=0.15`, `Memory=0.10`; `rimchat_rpg_history`: `Dialogue=0.85`, `CrisisDialogue=0.80`, `Memory=0.10`, `Storyteller=0.05`) cleaned up on `Unregister()`.
  - `Source/Bridge/RimChatReflectionContract.cs` + `RimChatApiShim.cs`: centralized, field-or-property reflection contract binders cached once per runtime type; logs once and disables only the failing pull path on schema mismatch.
- **Settings**: `Source/Settings/BridgeRimChatSettings.cs` + `.State.cs` preserve all 15 backward-compatible Scribe keys while collapsing redundant UI switches through `ShouldGate*` / `SetPlayerDialogueGated`.

## Invariants

- Never add compile-time references to RimChat or sibling RimMind submodules.
- All extensions and context providers use `RimChatBridgeCoordinator.OwnerModId` (`"RimMindBridgeRimChat"`).
- Per-game cooldown state must live in `GameComponent_BridgeRimChat`, never in `ModSettings` or static fields.
- Pawn lookups use `RimMindPawnLookup.FindPawnByNumber` + `IsActiveSpawnedColonist`; never scan `WorldPawns.AllPawnsAlive`.

## Verification

```bash
dotnet test Tests/RimMindBridgeRimChat.Tests.csproj -c Release -m:2 /p:BuildInParallel=false
dotnet build Source/RimMindBridgeRimChat.csproj -c Release -m:2 /p:BuildInParallel=false
```
