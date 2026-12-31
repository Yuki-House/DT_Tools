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
        private static readonly HistoryBuffer Global = new HistoryBuffer();
        private static readonly HistoryBuffer InterphoneOpen = new HistoryBuffer();

        public static IReadOnlyList<string> Entries(ChatHistoryChannel channel) => Pool(channel).Entries;

        public static void Record(ChatHistoryChannel channel, string message)
        {
            if (string.IsNullOrEmpty(message))
                return;
            var pool = Pool(channel);
            if (pool.TryAppend(message))
                pool.TrimTo(ChatHistoryFeature.MaxHistory);
        }

        private static HistoryBuffer Pool(ChatHistoryChannel channel)
        {
            switch (channel)
            {
                case ChatHistoryChannel.InterphoneOpen: return InterphoneOpen;
                default: return Global;
            }
        }
    }
}
