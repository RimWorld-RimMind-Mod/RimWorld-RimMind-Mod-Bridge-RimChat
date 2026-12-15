# RimMind-Bridge-RimChat Tests

Active contract suites live in `Contracts/*.cs` (8 xUnit Facts total):

- `RimChatGateContracts` — dialogue/action classifications (`ToolManifest` + explicit fallbacks), float-menu parity, shared incident cooldown, per-game isolation, and save/load persistence.
- `RimChatContextApiContracts` — coordinator & context-pull registration, explicit scenario relevance weights, bounded diplomacy/RPG projection (`RimChatReflectionContract` field-or-property binding & mismatch circuit-breaking), cross-map active-colonist lookup, and reflection shim behavior.
- `RimChatCompatibilityContracts` — safe defaults, cohesive policy toggles, absent-dependency behavior, and extension ownership.

`RimChatStubs.cs` supplies only external Verse/Core/UI seams needed to compile and exercise production bridge sources directly on `net10.0`.

## Run

```powershell
dotnet test RimMind-Bridge-RimChat/Tests/RimMindBridgeRimChat.Tests.csproj -c Release
```
