using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using RimMind.Application.Common.Interfaces.Context;
using RimMind.Application.Common.Interfaces.Extension;
using RimMind.Application.Common.Models.Context;
using RimMind.Bridge.RimChat.Detection;
using RimMind.Bridge.RimChat.Settings;
using RimMind.Domain.ValueObjects;
using RimMind.Presentation.Api;
using Verse;

namespace RimMind.Bridge.RimChat.Bridge
{
    public sealed class ContextPullBridge : IBridgeModule
    {
        public const string DiplomacyHistoryKey = "rimchat_diplomacy";
        public const string RpgHistoryKey = "rimchat_rpg_history";

        internal static readonly IReadOnlyDictionary<string, float> DiplomacyRelevanceWeights =
            new Dictionary<string, float>(StringComparer.Ordinal)
            {
                [ScenarioIds.AdvisorDecision] = 0.75f,
                [ScenarioIds.CrisisDialogue] = 0.70f,
                [ScenarioIds.Storyteller] = 0.70f,
                [ScenarioIds.Dialogue] = 0.65f,
                [ScenarioIds.Decision] = 0.60f,
                [ScenarioIds.AgentDecision] = 0.60f,
                [ScenarioIds.Personality] = 0.15f,
                [ScenarioIds.Memory] = 0.10f
            };

        internal static readonly IReadOnlyDictionary<string, float> RpgRelevanceWeights =
            new Dictionary<string, float>(StringComparer.Ordinal)
            {
                [ScenarioIds.Dialogue] = 0.85f,
                [ScenarioIds.CrisisDialogue] = 0.80f,
                [ScenarioIds.Personality] = 0.55f,
                [ScenarioIds.AdvisorDecision] = 0.35f,
                [ScenarioIds.Decision] = 0.30f,
                [ScenarioIds.AgentDecision] = 0.30f,
                [ScenarioIds.Memory] = 0.10f,
                [ScenarioIds.Storyteller] = 0.05f
            };

        private volatile bool _diplomacyDisabled;
        private volatile bool _rpgDisabled;

        public string Id => "context_pull";
        public string OwnerModId => RimChatBridgeCoordinator.OwnerModId;
        public bool IsRegistered { get; private set; }

        public void Register()
        {
            if (IsRegistered) return;
            _diplomacyDisabled = false;
            _rpgDisabled = false;

            if (!RimChatDetector.IsRimChatActive) return;

            var settings = BridgeRimChatSettings.Get();
            if (!settings.enableContextPull) return;

            if (settings.ShouldPullDiplomacy)
                RegisterDiplomacyProvider();

            if (settings.ShouldPullRpg)
                RegisterRpgProvider();

            IsRegistered = true;
        }

        private void RegisterDiplomacyProvider()
        {
            RimMindAPI.Context.ContextKeys.Register(new ContextProviderDef(
                DiplomacyHistoryKey, ContextLayer.L2_Environment, 0.4f,
                async (ctx, ct) =>
                {
                    if (_diplomacyDisabled) return null;
                    return await RimMindAPI.MainThreadSnapshot.GetAsync<string?>(
                        () => BuildDiplomacyContext(),
                        null,
                        ct: ct).ConfigureAwait(false);
                }, OwnerModId, stalenessTicks: 1500)); // RimChat state changes are external (no bus event): staleness only

            foreach (var kvp in DiplomacyRelevanceWeights)
                RimMindAPI.Context.RelevanceTable.Register(kvp.Key, DiplomacyHistoryKey, kvp.Value);
        }

        private string? BuildDiplomacyContext()
        {
            if (!RimChatDetector.IsRimChatActive || _diplomacyDisabled) return null;

            try
            {
                var manager = RimChatApiShim.TryGetManagerInstance(RimChatApiShim.DiplomacyManagerType);
                if (manager == null) return null;

                var sessions = RimChatReflectionContract.ReadDiplomacySessions(manager, out bool managerMismatch);
                if (managerMismatch)
                {
                    _diplomacyDisabled = true;
                    return null;
                }
                if (sessions == null || sessions.Count == 0) return null;

                var sb = new StringBuilder();
                sb.AppendLine("[RimChat Diplomacy]");
                int sessionCount = 0;
                int startSessionIdx = Math.Max(0, sessions.Count - 3);
                for (int si = startSessionIdx; si < sessions.Count; si++)
                {
                    if (sessionCount >= 3) break;
                    var session = sessions[si];
                    if (session == null) continue;

                    var sessionBinding = RimChatReflectionContract.GetDiplomacySessionBinding(session.GetType());
                    if (!sessionBinding.IsValid)
                    {
                        RimChatReflectionContract.WarnContractMismatch(
                            "contract:diplomacy_session",
                            session.GetType(),
                            "'faction' and 'messages'");
                        _diplomacyDisabled = true;
                        return null;
                    }

                    var faction = sessionBinding.ReadFaction(session);
                    var messages = sessionBinding.ReadMessages(session);
                    if (faction == null || messages == null) continue;

                    string factionName = faction.ToString() ?? "?";
                    sb.AppendLine($"## {factionName}");

                    int msgCount = 0;
                    int startIdx = Math.Max(0, messages.Count - 4);
                    for (int i = startIdx; i < messages.Count; i++)
                    {
                        if (msgCount >= 4) break;
                        var msg = messages[i];
                        if (msg == null) continue;

                        var msgBinding = RimChatReflectionContract.GetDiplomacyMessageBinding(msg.GetType());
                        if (!msgBinding.IsValid)
                        {
                            RimChatReflectionContract.WarnContractMismatch(
                                "contract:diplomacy_message",
                                msg.GetType(),
                                "'sender' and 'message'");
                            _diplomacyDisabled = true;
                            return null;
                        }

                        string content = msgBinding.ReadMessage(msg);
                        if (string.IsNullOrEmpty(content)) continue;
                        string label = msgBinding.ReadIsPlayer(msg) ? "Player" : msgBinding.ReadSender(msg);
                        sb.AppendLine($"- [{label}] {Truncate(content, 120)}");
                        msgCount++;
                    }
                    sessionCount++;
                }
                return sessionCount > 0 ? sb.ToString().TrimEnd() : null;
            }
            catch (Exception ex)
            {
                RimMindErrors.Warn($"[RimMind-Bridge-RimChat] Diplomacy context pull failed: {ex.Message}");
                return null;
            }
        }

        private void RegisterRpgProvider()
        {
            RimMindAPI.Context.ContextKeys.Register(new ContextProviderDef(
                RpgHistoryKey, ContextLayer.L4_History, 0.5f,
                async (ctx, ct) =>
                {
                    if (ctx.PawnId <= 0 || _rpgDisabled) return null;
                    return await RimMindAPI.MainThreadSnapshot.GetAsync<string?>(() =>
                    {
                        var pawn = TryFindPawnById(ctx.PawnId);
                        if (pawn == null) return null;
                        return BuildRpgContext(pawn);
                    }, null, ct: ct).ConfigureAwait(false);
                }, OwnerModId, stalenessTicks: 3000)); // RimChat state changes are external (no bus event): staleness only

            foreach (var kvp in RpgRelevanceWeights)
                RimMindAPI.Context.RelevanceTable.Register(kvp.Key, RpgHistoryKey, kvp.Value);
        }

        internal static Pawn? TryFindPawnById(int pawnId)
        {
            var pawn = RimMindPawnLookup.FindPawnByNumber(pawnId);
            return RimMindPawnLookup.IsActiveSpawnedColonist(pawn) ? pawn : null;
        }

        private string? BuildRpgContext(Pawn pawn)
        {
            if (!RimChatDetector.IsRimChatActive || _rpgDisabled) return null;

            try
            {
                var manager = RimChatApiShim.TryGetManagerInstance(RimChatApiShim.RpgArchiveManagerType);
                if (manager == null) return null;

                var cache = RimChatReflectionContract.ReadRpgArchiveCache(manager, out bool cacheMismatch);
                if (cacheMismatch)
                {
                    _rpgDisabled = true;
                    return null;
                }
                if (cache == null) return null;

                object? archive = null;
                RimChatReflectionContract.RpgArchiveBinding? matchedArchiveBinding = null;
                foreach (DictionaryEntry entry in cache)
                {
                    var archiveCandidate = entry.Value;
                    if (archiveCandidate == null) continue;

                    var archiveBinding = RimChatReflectionContract.GetRpgArchiveBinding(archiveCandidate.GetType());
                    if (!archiveBinding.HasPawnLoadId)
                    {
                        RimChatReflectionContract.WarnContractMismatch(
                            "contract:rpg_archive_pawn_id",
                            archiveCandidate.GetType(),
                            "'PawnLoadId'");
                        _rpgDisabled = true;
                        return null;
                    }

                    var archivePawnIdValue = archiveBinding.ReadPawnLoadId(archiveCandidate);
                    if (archivePawnIdValue == null) continue;

                    int archivePawnId = Convert.ToInt32(archivePawnIdValue);
                    if (archivePawnId == pawn.thingIDNumber)
                    {
                        archive = archiveCandidate;
                        matchedArchiveBinding = archiveBinding;
                        break;
                    }
                }

                if (archive == null || matchedArchiveBinding == null) return null;

                if (!matchedArchiveBinding.HasSessions)
                {
                    RimChatReflectionContract.WarnContractMismatch(
                        "contract:rpg_archive_sessions",
                        archive.GetType(),
                        "'Sessions'");
                    _rpgDisabled = true;
                    return null;
                }

                var sessions = matchedArchiveBinding.ReadSessions(archive);
                if (sessions == null || sessions.Count == 0) return null;

                var sb = new StringBuilder();
                sb.AppendLine("[RimChat RPG History]");
                int sessionCount = 0;
                for (int si = sessions.Count - 1; si >= 0; si--)
                {
                    if (sessionCount >= 2) break;

                    var session = sessions[si];
                    if (session == null) continue;
                    var sessionBinding = RimChatReflectionContract.GetRpgSessionBinding(session.GetType());
                    if (!sessionBinding.IsValid)
                    {
                        RimChatReflectionContract.WarnContractMismatch(
                            "contract:rpg_session_turns",
                            session.GetType(),
                            "'Turns'");
                        _rpgDisabled = true;
                        return null;
                    }

                    var turns = sessionBinding.ReadTurns(session);
                    if (turns == null || turns.Count == 0) continue;

                    int turnCount = 0;
                    int startIdx = Math.Max(0, turns.Count - 4);
                    for (int ti = startIdx; ti < turns.Count; ti++)
                    {
                        if (turnCount >= 4) break;
                        var turn = turns[ti];
                        if (turn == null) continue;

                        var turnBinding = RimChatReflectionContract.GetRpgTurnBinding(turn.GetType());
                        if (!turnBinding.IsValid)
                        {
                            RimChatReflectionContract.WarnContractMismatch(
                                "contract:rpg_turn_text",
                                turn.GetType(),
                                "'Text'");
                            _rpgDisabled = true;
                            return null;
                        }

                        string text = turnBinding.ReadText(turn);
                        if (string.IsNullOrEmpty(text)) continue;
                        string label = turnBinding.ReadIsPlayer(turn) ? "Player" : turnBinding.ReadSpeaker(turn);
                        sb.AppendLine($"- [{label}] {Truncate(text, 120)}");
                        turnCount++;
                    }
                    sessionCount++;
                }
                return sessionCount > 0 ? sb.ToString().TrimEnd() : null;
            }
            catch (Exception ex)
            {
                RimMindErrors.Warn($"[RimMind-Bridge-RimChat] RPG context pull failed: {ex.Message}");
                return null;
            }
        }

        private static string Truncate(string s, int maxLen)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return s.Length <= maxLen ? s : s.Substring(0, maxLen) + "...";
        }

        public void Unregister()
        {
            if (!IsRegistered) return;
            _diplomacyDisabled = false;
            _rpgDisabled = false;
            RimMindAPI.Context.ContextKeys.Unregister(DiplomacyHistoryKey);
            RimMindAPI.Context.ContextKeys.Unregister(RpgHistoryKey);
            foreach (var scenarioId in DiplomacyRelevanceWeights.Keys)
                RimMindAPI.Context.RelevanceTable.Unregister(scenarioId, DiplomacyHistoryKey);
            foreach (var scenarioId in RpgRelevanceWeights.Keys)
                RimMindAPI.Context.RelevanceTable.Unregister(scenarioId, RpgHistoryKey);
            IsRegistered = false;
        }

        public void Refresh()
        {
            Unregister();
            Register();
        }
    }
}
