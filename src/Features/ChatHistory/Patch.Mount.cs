// 作用：为聊天历史导航挂载补丁拦截；不负责配置声明与状态存储。
using DT_Tools.Core;
using HarmonyLib;

namespace DT_Tools.Features.ChatHistory
{
    [HarmonyPatch(typeof(UI_TrialChat), nameof(UI_TrialChat.Init))]
    internal static class ChatHistoryMountTrialChatPatch
    {
        private static void Postfix(UI_TrialChat __instance, bool __result)
        {
            if (!__result || !Engine.Enabled<ChatHistoryFeature>())
                return;
            ChatHistoryMounter.Bind(__instance);
        }
    }

    [HarmonyPatch(typeof(UI_ChatDevicePopup), nameof(UI_ChatDevicePopup.Init))]
    internal static class ChatHistoryMountInterphonePatch
    {
        private static void Postfix(UI_ChatDevicePopup __instance, bool __result)
        {
            if (!__result || !Engine.Enabled<ChatHistoryFeature>())
                return;
            ChatHistoryMounter.Bind(__instance);
        }
    }

    [HarmonyPatch(typeof(UI_ChatDevicePopup), nameof(UI_ChatDevicePopup.Open))]
    internal static class ChatHistoryInterphoneChannelPatch
    {
        private static void Postfix(UI_ChatDevicePopup __instance)
        {
            if (!Engine.Enabled<ChatHistoryFeature>())
                return;
            ChatHistoryMounter.Bind(__instance);
        }
    }
}
