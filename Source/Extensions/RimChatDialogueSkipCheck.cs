using RimMind.Application.Common.Interfaces.Extension;

namespace RimMind.Bridge.RimChat
{
    internal sealed class RimChatDialogueSkipCheck : IChannelSkipCheck
    {
        public string Id => "rimchat_bridge_dialogue";
        public string OwnerModId => Bridge.RimChatBridgeCoordinator.OwnerModId;
        public SkipCheckKind Kind => SkipCheckKind.Dialogue;
        public string Channel => SkipCheckChannels.Dialogue;
        public bool ShouldSkip(in SkipCheckArgs args) => Bridge.DialogueGate.ShouldSkipDialogue(args.Pawn as Verse.Pawn, args.Trigger ?? args.Tag);
    }
}
