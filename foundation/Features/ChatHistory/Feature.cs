// 作用：持有聊天历史与原生输入面适配器，协调启停和最终释放；不依赖旧插件。
using System;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation.Features.ChatHistory
{
    internal sealed class Feature : IFeature
    {
        private readonly HistoryStore history;
        private readonly Patch patch;
        private bool disposed;

        internal Feature(Func<bool> chatBar, Func<bool> tablet, Func<bool> typewriter, Func<int> capacity, Action<string> warn)
        {
            history = new HistoryStore(capacity);
            patch = new Patch(new GameView(history, chatBar, tablet, typewriter), warn);
        }

        public string Id => "ChatHistory";

        public void Enable()
        {
            if (disposed) throw new ObjectDisposedException(nameof(Feature));
            patch.Attach();
        }

        public void Disable() => patch.Detach();

        public void Dispose()
        {
            try { Disable(); }
            finally
            {
                history.Clear();
                disposed = true;
            }
        }
    }
}
