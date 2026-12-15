using RimMind.Bridge.RimChat.Bridge;
using RimMind.Bridge.RimChat.Settings;
using RimMind.Presentation;
using RimMind.Presentation.Api;
using RimMind.Presentation.Settings;
using Verse;

namespace RimMind.Bridge.RimChat
{
    public class RimMindBridgeRimChatMod : RimMindSubmodBase<BridgeRimChatSettings>
    {
        public RimMindBridgeRimChatMod(ModContentPack content) : base(content)
        {
            RimMindAPI.Ext.Get<ISettingsTab>().Register(new RimChatSettingsTab());
            RimChatBridgeCoordinator.Register();
        }
    }
}
