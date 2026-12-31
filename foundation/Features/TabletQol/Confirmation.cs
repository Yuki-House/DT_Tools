// 作用：将一次点击确认绑定到原窗口及所选项；不发送消息、不持有游戏服务。
using System;

namespace DT_Tools.Foundation.Features.TabletQol
{
    internal sealed class Confirmation
    {
        private object popup, selection;
        private long generation;
        private bool confirming;

        internal long Open(object owner, object selected)
        {
            Cancel();
            popup = owner ?? throw new ArgumentNullException(nameof(owner));
            selection = selected ?? throw new ArgumentNullException(nameof(selected));
            return generation;
        }

        internal bool IsOpen(long ticket) => popup != null && ticket == generation;
        internal bool IsOwnedBy(object candidate) => popup != null && ReferenceEquals(candidate, popup);

        internal bool Confirm(long ticket, object owner, object selected, bool stillEligible, Action replayNativeClick)
        {
            if (!IsOpen(ticket) || confirming) return false;
            if (!IsOwnedBy(owner) || !ReferenceEquals(selected, selection) || !stillEligible) { Cancel(); return false; }
            confirming = true;
            try { replayNativeClick(); return true; }
            finally { if (IsOpen(ticket)) Cancel(); }
        }

        internal bool TakeNativePass(object owner, object selected)
        {
            if (!confirming || !IsOwnedBy(owner) || !ReferenceEquals(selected, selection)) return false;
            Cancel();
            return true;
        }

        internal void Cancel()
        {
            generation++;
            popup = selection = null;
            confirming = false;
        }
    }
}
