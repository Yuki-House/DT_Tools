// 作用：管理单个输入面当前的历史游标与草稿；不操作真实输入控件。
using System;

namespace DT_Tools.Foundation.Features.ChatHistory
{
    internal sealed class InputNavigation
    {
        private readonly HistoryStore history;
        private string[] entries;
        private int index;
        private Channel browseChannel;
        private string draft, shown;

        internal InputNavigation(HistoryStore history) => this.history = history;

        internal bool TryMove(Channel channel, bool older, string text, out string replacement)
        {
            replacement = text;
            if (entries != null && (browseChannel != channel || !string.Equals(shown, text, StringComparison.Ordinal)))
                Reset();
            if (entries == null)
            {
                if (!older) return false;
                var snapshot = history.Snapshot(channel);
                if (snapshot.Length == 0) return false;
                draft = text;
                browseChannel = channel;
                entries = snapshot;
                index = entries.Length;
            }
            int next = index + (older ? -1 : 1);
            if (next < 0) return false;
            if (next == entries.Length)
            {
                replacement = draft;
                Reset();
                return true;
            }
            index = next;
            shown = replacement = entries[index];
            return true;
        }

        internal void Reset()
        {
            entries = null;
            draft = shown = null;
            index = 0;
        }
    }
}
