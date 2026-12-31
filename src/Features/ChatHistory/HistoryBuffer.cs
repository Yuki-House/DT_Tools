// 作用：保存单个频道的本机输入；负责相邻去重与按容量裁剪，不决定消息过滤或裁剪时机。
using System.Collections.Generic;

namespace DT_Tools.Features.ChatHistory
{
    internal sealed class HistoryBuffer
    {
        private readonly List<string> entries = new List<string>();

        internal IReadOnlyList<string> Entries => entries;

        internal bool TryAppend(string text)
        {
            if (entries.Count > 0 && entries[entries.Count - 1] == text) return false;
            entries.Add(text);
            return true;
        }

        internal void TrimTo(int capacity)
        {
            if (entries.Count > capacity) entries.RemoveRange(0, entries.Count - capacity);
        }

        internal string[] Snapshot() => entries.ToArray();
        internal void Clear() => entries.Clear();
    }
}
