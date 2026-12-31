// 作用：在给定历史序列中移动游标和恢复草稿；不选择频道、快照或输入控件。
using System.Collections.Generic;

namespace DT_Tools.Features.ChatHistory
{
    internal struct HistoryCursor
    {
        internal bool Active { get; private set; }
        private int index;
        private string draft;

        internal bool TryMove(IReadOnlyList<string> entries, bool older, string text, out string replacement)
        {
            replacement = text;
            int count = entries.Count;
            if (count == 0) return false;
            if (!Active)
            {
                if (!older) return false;
                draft = text;
                index = count;
                Active = true;
            }
            int next = index + (older ? -1 : 1);
            if (next < 0) return false;
            if (next >= count)
            {
                replacement = draft;
                this = default;
                return true;
            }
            index = next;
            replacement = entries[next];
            return true;
        }
    }
}
