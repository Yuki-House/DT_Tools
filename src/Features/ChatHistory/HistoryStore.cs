// 作用：按聊天频道保存历史消息。
using System.Collections.Generic;

namespace DT_Tools.Features.ChatHistory
{
    internal enum ChatHistoryChannel
    {
        GlobalChat,
        InterphoneOpen
    }

    internal static class ChatHistoryStore
    {
        private static readonly List<string> Global = new List<string>();
        private static readonly List<string> InterphoneOpen = new List<string>();

        public static int Count(ChatHistoryChannel channel) => Pool(channel).Count;

        public static string At(ChatHistoryChannel channel, int index) => Pool(channel)[index];

        public static void Record(ChatHistoryChannel channel, string message)
        {
            if (string.IsNullOrEmpty(message))
                return;
            List<string> pool = Pool(channel);
            if (pool.Count > 0 && pool[pool.Count - 1] == message)
                return;
            pool.Add(message);
            int max = ChatHistoryFeature.MaxHistory;
            if (pool.Count > max)
                pool.RemoveRange(0, pool.Count - max);
        }

        private static List<string> Pool(ChatHistoryChannel channel)
        {
            switch (channel)
            {
                case ChatHistoryChannel.InterphoneOpen: return InterphoneOpen;
                default: return Global;
            }
        }
    }
}
