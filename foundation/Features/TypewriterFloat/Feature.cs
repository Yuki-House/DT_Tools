// 作用：绑定打字机浮文配置，负责独立启停；消息仅来自原生展示事件。
using System;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation.Features.TypewriterFloat
{
    internal sealed class Feature : IFeature
    {
        private readonly Patch patch;
        private bool disposed;
        internal Feature(Action<string> warn) => patch = new Patch(warn);
        public string Id => "TypewriterFloat";
        public void Enable()
        {
            if (disposed) throw new ObjectDisposedException(nameof(Feature));
            patch.Attach();
        }
        public void Disable() => patch.Detach();
        public void Dispose() { Disable(); disposed = true; }
    }
}
