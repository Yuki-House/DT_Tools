// 作用：在功能实例内按频道保存有界的本机输入历史；不读取他人消息或持久化数据。
using System;
using System.Collections.Generic;

namespace DT_Tools.Foundation.Features.ChatHistory
{
    internal enum Channel { Global, InterphoneOpen }

    internal sealed class HistoryStore
    {
        private readonly Func<int> capacity;
        private readonly List<string> global = new List<string>();
        private readonly List<string> interphone = new List<string>();

        internal HistoryStore(Func<int> capacity) => this.capacity = capacity ?? throw new ArgumentNullException(nameof(capacity));

        internal void Record(Channel channel, string message)
        {
            var pool = GetPool(channel);
            if (!string.IsNullOrWhiteSpace(message) && (pool.Count == 0 || pool[pool.Count - 1] != message))
                pool.Add(message);
            Trim(pool);
        }

        internal string[] Snapshot(Channel channel)
        {
            var pool = GetPool(channel);
            Trim(pool);
            return pool.ToArray();
        }

        internal void Clear()
        {
            global.Clear();
            interphone.Clear();
        }

        private void Trim(List<string> pool)
        {
            int max = Math.Max(10, Math.Min(500, capacity()));
            if (pool.Count > max) pool.RemoveRange(0, pool.Count - max);
        }

        private List<string> GetPool(Channel channel) => channel switch
        {
            Channel.Global => global,
            Channel.InterphoneOpen => interphone,
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
    }
}
