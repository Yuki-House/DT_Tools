// 作用：把平板样式刷新送至已知主线程；失败后可重试，卸载后的排队刷新作废。
using System;
using System.Threading;

namespace DT_Tools.Foundation.Features.TabletQol
{
    internal sealed class SettingsDispatch : IDisposable
    {
        private readonly SynchronizationContext context;
        private readonly int thread;
        private readonly Action refresh;
        private readonly Action<string> warn;
        private int live = 1, pending, reported;

        internal SettingsDispatch(SynchronizationContext context, int thread, Action refresh, Action<string> warn)
        {
            this.context = context; this.thread = thread; this.refresh = refresh; this.warn = warn;
        }

        internal void Changed()
        {
            if (Volatile.Read(ref live) == 0) return;
            if (Thread.CurrentThread.ManagedThreadId == thread) { refresh(); return; }
            if (context == null) { Report("缺少主线程调度，设置将在下次打开列表时应用。"); return; }
            if (Interlocked.Exchange(ref pending, 1) != 0) return;
            try { context.Post(Drain, null); }
            catch (Exception ex) { Interlocked.Exchange(ref pending, 0); Report("平板设置调度失败：" + ex.Message); }
        }

        private void Drain(object unused)
        {
            Interlocked.Exchange(ref pending, 0);
            if (Volatile.Read(ref live) == 0) return;
            if (Thread.CurrentThread.ManagedThreadId != thread) { Report("平板设置回调未在主线程运行。"); return; }
            refresh();
        }

        private void Report(string reason)
        {
            if (Interlocked.Exchange(ref reported, 1) == 0)
                try { warn?.Invoke(reason); } catch (Exception) { }
        }

        public void Dispose() => Interlocked.Exchange(ref live, 0);
    }
}
