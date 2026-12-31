// 作用：管理本机阶段音乐启停；不实现阶段判断和音频播放。
using System;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation.Features.StageMusic
{
    internal sealed class Feature : IFeature
    {
        private readonly Patch patch;
        private bool disposed;

        internal Feature(Func<Stage, Track> tracks, Action<string> warn) => patch = new Patch(tracks, warn);

        public string Id => "StageMusic";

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
