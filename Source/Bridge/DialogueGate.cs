using RimMind.Application.Common.Constants;
using RimMind.Bridge.RimChat.Detection;
using RimMind.Bridge.RimChat.Settings;
using Verse;

namespace RimMind.Bridge.RimChat.Bridge
{
    public static class DialogueGate
    {
        public static bool ShouldSkipDialogue(Pawn? pawn, string? triggerType)
        {
            if (!RimChatDetector.IsRimChatActive) return false;

            var settings = BridgeRimChatSettings.Get();

            return triggerType switch
            {
                DialogueTriggerKinds.Chitchat => settings.ShouldGateChitchat,
                DialogueTriggerKinds.Auto => settings.ShouldGateAutoDialogue,
                DialogueTriggerKinds.PlayerInput => settings.ShouldGatePlayerDialogue,
                _ => false
            };
        }

        public static bool ShouldSkipFloatMenuOption()
        {
            if (!RimChatDetector.IsRimChatActive) return false;
            return BridgeRimChatSettings.Get().ShouldGatePlayerDialogue;
        }
    }
}
