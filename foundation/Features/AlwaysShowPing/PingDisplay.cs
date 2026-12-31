// 作用：管理延迟显示的刷新节奏与单一视图的归属；不访问游戏和 Unity。
using System;

namespace DT_Tools.Foundation.Features.AlwaysShowPing
{
    internal interface IPingView : IDisposable
    {
        bool IsNeeded { get; }
        bool TryRead(out int milliseconds);
        void Show(int milliseconds);
        void Hide();
    }

    internal sealed class PingDisplay : IDisposable
    {
        private readonly Func<float> interval;
        private IPingView view;
        private double next = double.NegativeInfinity, last = double.NegativeInfinity;
        private bool visible;

        internal PingDisplay(Func<float> interval) =>
            this.interval = interval ?? throw new ArgumentNullException(nameof(interval));

        internal void Bind(IPingView value)
        {
            if (ReferenceEquals(value, view)) return;
            view?.Dispose();
            view = value;
            visible = false;
            last = next = double.NegativeInfinity;
        }

        internal void Tick(double now)
        {
            if (view == null) return;
            if (!view.IsNeeded)
            {
                Hide();
                last = next = double.NegativeInfinity;
                return;
            }
            if (now >= last && now < next) return;
            last = now;
            float seconds = interval();
            if (float.IsNaN(seconds) || float.IsInfinity(seconds)) seconds = 1f;
            next = now + Math.Max(0.2f, Math.Min(5f, seconds));
            if (view.TryRead(out int ms))
            {
                view.Show(ms);
                visible = true;
            }
            else Hide();
        }

        private void Hide()
        {
            if (!visible) return;
            view.Hide();
            visible = false;
        }

        public void Dispose() => Bind(null);
    }
}
