// 作用：在普通聊天与对讲机发送后记录消息。
using DT_Tools.Core;
using HarmonyLib;

namespace DT_Tools.Features.ChatHistory
{
    [HarmonyPatch(typeof(VoiceManager), nameof(VoiceManager.SendChatMessage))]
    internal static class ChatHistoryRecordPatch
    {
        private static void Postfix(string message)
        {
            if (!Engine.Enabled<ChatHistoryFeature>())
                return;
            ChatHistoryStore.Record(ChatHistoryChannel.GlobalChat, message);
        }
    }

    [HarmonyPatch(typeof(VoiceManager), nameof(VoiceManager.SendDeviceChatMessage))]
    internal static class ChatHistoryRecordInterphoneOpenPatch
    {
        private static void Postfix(string message)
        {
            if (!Engine.Enabled<ChatHistoryFeature>())
                return;
            ChatHistoryStore.Record(ChatHistoryChannel.InterphoneOpen, message);
        }
    }
}
