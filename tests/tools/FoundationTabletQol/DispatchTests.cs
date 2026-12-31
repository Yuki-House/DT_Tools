// 作用：强制调度被拒、错误线程及卸载竞态；检查后续设置仍可主线程应用。
using System;
using System.Threading;
using DT_Tools.Foundation.Features.TabletQol;

internal static class DispatchTests
{
    private sealed class Context : SynchronizationContext
    {
        public bool Fail;
        public int Posts;
        public Action Deliver;
        public override void Post(SendOrPostCallback cb, object state)
        {
            Posts++; if (Fail) throw new InvalidOperationException("rejected");
            Deliver = () => cb(state);
        }
    }
    private static void Worker(Action run) { var t = new Thread(() => run()); t.Start(); t.Join(); }
    internal static void Run()
    {
        int main = Thread.CurrentThread.ManagedThreadId, updates = 0, warnings = 0;
        void Must(bool ok) { if (!ok) throw new Exception("平板设置调度"); }
        var c = new Context { Fail = true };
        var dispatch = new SettingsDispatch(c, main, () => { Must(Thread.CurrentThread.ManagedThreadId == main); updates++; }, _ => warnings++);
        Worker(dispatch.Changed); Must(c.Posts==1 && warnings==1 && updates==0);
        c.Fail=false; Worker(dispatch.Changed); Must(c.Posts==2);
        Worker(c.Deliver); Must(updates==0);
        Worker(dispatch.Changed); Worker(dispatch.Changed); Must(c.Posts==3);
        c.Deliver(); Must(updates==1);
        dispatch.Changed(); Must(updates==2);
        Worker(dispatch.Changed); dispatch.Dispose(); c.Deliver(); Worker(dispatch.Changed);
        Must(updates==2 && c.Posts==4);
        var absent = new SettingsDispatch(null,main,()=>updates++,_=>warnings++);
        Worker(absent.Changed); Must(warnings==2 && updates==2);
        Console.WriteLine("平板配置调度通过：投递拒绝后重试、错误线程不触碰视图、重复合并、卸载与无上下文。");
    }
}
