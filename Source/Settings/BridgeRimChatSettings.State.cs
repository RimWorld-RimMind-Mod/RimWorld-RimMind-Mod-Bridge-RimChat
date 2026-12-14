namespace RimMind.Bridge.RimChat.Settings
{
    public partial class BridgeRimChatSettings
    {
        public bool enablePlayerInputGate = true;
        public bool enableChitchatGate = true;
        public bool enableAutoGate = true;
        public bool skipPlayerDialogue = true;
        public bool forceRimMindPlayerDialogue;

        public bool enableActionGate = true;
        public bool skipDiplomacyActions = true;
        public bool skipTriggerIncident = true;
        public bool skipSocialActions;
        public bool skipRecruitAgree;
        public int incidentCooldownTicks = 60000;
        public bool forceRimMindActions;

        public bool enableContextPull = true;
        public bool pullDiplomacyHistory = true;
        public bool pullRpgHistory;

        /// <summary>Effective player-dialogue gating decision (collapses the 3-flag legacy stack).</summary>
        public bool ShouldGatePlayerDialogue =>
            enablePlayerInputGate && skipPlayerDialogue && !forceRimMindPlayerDialogue;

        public bool ShouldGateChitchat => enableChitchatGate;
        public bool ShouldGateAutoDialogue => enableAutoGate;

        public bool ShouldGateDiplomacyActions => enableActionGate && !forceRimMindActions && skipDiplomacyActions;
        public bool ShouldGateSocialActions => enableActionGate && !forceRimMindActions && skipSocialActions;
        public bool ShouldGateRecruitActions => enableActionGate && !forceRimMindActions && skipRecruitAgree;
        public bool ShouldGateStorytellerIncidents => enableActionGate && skipTriggerIncident;

        public bool ShouldPullDiplomacy => enableContextPull && pullDiplomacyHistory;
        public bool ShouldPullRpg => enableContextPull && pullRpgHistory;

        /// <summary>
        /// Updates the 3 legacy player-dialogue fields cohesively from a single effective toggle
        /// without breaking Scribe save compatibility.
        /// </summary>
        public void SetPlayerDialogueGated(bool gated)
        {
            enablePlayerInputGate = gated;
            skipPlayerDialogue = gated;
            forceRimMindPlayerDialogue = !gated;
        }

        private static BridgeRimChatSettings? _instance;

        public BridgeRimChatSettings()
        {
            _instance = this;
        }

        public static BridgeRimChatSettings Get() =>
            _instance ?? new BridgeRimChatSettings();

        internal static void ResetForTesting() => _instance = null;

        public void ApplyDefaults()
        {
            enablePlayerInputGate = true;
            enableChitchatGate = true;
            enableAutoGate = true;
            skipPlayerDialogue = true;
            forceRimMindPlayerDialogue = false;

            enableActionGate = true;
            skipDiplomacyActions = true;
            skipTriggerIncident = true;
            skipSocialActions = false;
            skipRecruitAgree = false;
            incidentCooldownTicks = 60000;
            forceRimMindActions = false;

            enableContextPull = true;
            pullDiplomacyHistory = true;
            pullRpgHistory = false;
        }
    }
}
