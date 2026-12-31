// 作用：管理本人名牌的功能生命周期；不依赖配置存储或游戏界面。
using System;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation.Features.ShowTrueName
{
    internal sealed class Feature : IFeature
    {
        private readonly Action attach, detach;
        private bool disposed;
        internal Feature(Action attach, Action detach)
        {
            this.attach = attach ?? throw new ArgumentNullException(nameof(attach));
            this.detach = detach ?? throw new ArgumentNullException(nameof(detach));
        }
        public string Id => "ShowTrueName";
        public void Enable()
        {
            if (disposed) throw new ObjectDisposedException(nameof(Feature));
            attach();
        }
        public void Disable() => detach();
        public void Dispose() { Disable(); disposed = true; }
    }
}
