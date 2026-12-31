// 作用：管理单个输入面当前的历史游标与草稿；不操作真实输入控件。
using System;
using HistoryCursor = DT_Tools.Features.ChatHistory.HistoryCursor;

namespace DT_Tools.Foundation.Features.ChatHistory
{
    internal sealed class InputNavigation
    {
        private readonly HistoryStore history;
        private string[] entries;
        private HistoryCursor cursor;
        private Channel browseChannel;
        private string shown;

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
                browseChannel = channel;
                entries = snapshot;
            }
            if (!cursor.TryMove(entries, older, text, out replacement)) return false;
            if (cursor.Active) shown = replacement;
            else Reset();
            return true;
        }

        internal void Reset()
        {
            cursor = default;
            entries = null;
            shown = null;
        }
    }
}
