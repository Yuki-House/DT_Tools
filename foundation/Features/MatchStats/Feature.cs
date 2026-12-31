// 作用：持有独立本机对局统计与观察器的生命周期；不接入旧统计服务。
using System;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation.Features.MatchStats
{
    internal sealed class Feature : IFeature
    {
        private readonly Patch patch;
        private bool disposed;

        internal Feature(string path, Func<int> limit, Action<string> warn) =>
            patch = new Patch(new GameView(new ResultStore(path, limit)), warn);

        public string Id => "MatchStats";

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
