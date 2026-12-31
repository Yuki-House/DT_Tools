// 作用：管理延迟常显功能的生命周期；不接触游戏控件或网络。
using System;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation.Features.AlwaysShowPing
{
    internal sealed class Feature : IFeature
    {
        private readonly Patch patch;
        private bool disposed;

        internal Feature(Func<float> interval, Action<string> warn) =>
            patch = new Patch(new PingDisplay(interval), warn);

        public string Id => "AlwaysShowPing";

        public void Enable()
        {
            if (disposed) throw new ObjectDisposedException(nameof(Feature));
            patch.Attach();
        }

        public void Disable() => patch.Detach();

        public void Dispose()
        {
            Disable();
            disposed = true;
        }
    }
}
