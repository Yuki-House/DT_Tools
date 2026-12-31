// 作用：在功能实例内按频道保存有界的本机输入历史；不读取他人消息或持久化数据。
using System;
using HistoryBuffer = DT_Tools.Features.ChatHistory.HistoryBuffer;

namespace DT_Tools.Foundation.Features.ChatHistory
{
    internal enum Channel { Global, InterphoneOpen }

    internal sealed class HistoryStore
    {
        private readonly Func<int> capacity;
        private readonly HistoryBuffer global = new HistoryBuffer();
        private readonly HistoryBuffer interphone = new HistoryBuffer();

        internal HistoryStore(Func<int> capacity) => this.capacity = capacity ?? throw new ArgumentNullException(nameof(capacity));

        internal void Record(Channel channel, string message)
        {
            var pool = GetPool(channel);
            if (!string.IsNullOrWhiteSpace(message)) pool.TryAppend(message);
            Trim(pool);
        }

        internal string[] Snapshot(Channel channel)
        {
            var pool = GetPool(channel);
            Trim(pool);
            return pool.Snapshot();
        }

        internal void Clear()
        {
            global.Clear();
            interphone.Clear();
        }

        private void Trim(HistoryBuffer pool)
        {
            int max = Math.Max(10, Math.Min(500, capacity()));
            pool.TrimTo(max);
        }

        private HistoryBuffer GetPool(Channel channel) => channel switch
        {
            Channel.Global => global,
            Channel.InterphoneOpen => interphone,
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
    }
}
