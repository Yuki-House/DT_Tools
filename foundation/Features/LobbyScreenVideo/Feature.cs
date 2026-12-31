// 作用：管理本机大厅视频功能的启停；不操作原版界面或媒体资源。
using System;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation.Features.LobbyScreenVideo
{
    internal sealed class Feature : IFeature
    {
        private readonly Patch patch;
        private bool disposed;

        internal Feature(Func<string> track, Func<bool> loop, Func<float> volume, Action<string> warn) =>
            patch = new Patch(track, loop, volume, warn);

        public string Id => "LobbyScreenVideo";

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
