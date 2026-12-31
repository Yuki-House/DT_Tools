// 作用：测试真实功能宿主的配置合并、隔离、线程与卸载；不调用 Unity。
using System;
using System.Collections.Generic;
using System.Threading;
using BepInEx.Configuration;
using DT_Tools.Foundation.Core;

namespace BepInEx.Configuration
{
    internal sealed class ConfigEntry<T>
    {
        private T value;
        private EventHandler changed;
        internal int Handlers => changed?.GetInvocationList().Length ?? 0;
        internal ConfigEntry(T initial) => value = initial;
        public event EventHandler SettingChanged { add => changed += value; remove => changed -= value; }
        public T Value
        {
            get => value;
            set
            {
                if (EqualityComparer<T>.Default.Equals(this.value, value)) return;
                this.value = value;
                changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}

internal sealed class QueuedContext : SynchronizationContext
{
    private readonly Queue<(SendOrPostCallback callback, object state)> jobs = new();
    internal int Count { get { lock (jobs) return jobs.Count; } }
    internal bool FailNext;
    public override void Post(SendOrPostCallback d, object state)
    {
        lock (jobs)
        {
            if (FailNext) { FailNext = false; throw new InvalidOperationException("post failed"); }
            jobs.Enqueue((d, state));
        }
    }
    internal void PumpOne()
    {
        (SendOrPostCallback callback, object state) job;
        lock (jobs) job = jobs.Dequeue();
        job.callback(job.state);
    }
}

internal sealed class Demo : IFeature
{
    private readonly int thread = Thread.CurrentThread.ManagedThreadId;
    private readonly List<string> log;
    internal Demo(string id, List<string> log) { Id = id; this.log = log; }
    public string Id { get; }
    internal int Enables, Disables, Disposals;
    internal bool FailEnable;
    internal Action OnEnable;
    public void Enable() { CheckThread(); Enables++; log.Add("on:" + Id); OnEnable?.Invoke(); if (FailEnable) throw new InvalidOperationException("enable failed"); }
    public void Disable() { CheckThread(); Disables++; log.Add("off:" + Id); }
    public void Dispose() { CheckThread(); Disposals++; log.Add("dispose:" + Id); }
    private void CheckThread() { Program.Check(Thread.CurrentThread.ManagedThreadId == thread, "工作线程调用了功能生命周期"); }
}

internal static class Program
{
    private static int checks;
    internal static void Check(bool value, string message) { if (!value) throw new Exception(message); checks++; }
    private static void Worker(Action body)
    {
        Exception error = null;
        var t = new Thread(() => { try { body(); } catch (Exception ex) { error = ex; } });
        t.Start(); t.Join();
        if (error != null) throw error;
    }

    private static void Main()
    {
        var calls = new List<string>();
        var reports = new List<string>();
        var context = new QueuedContext();
        var host = new FeatureHost(context, reports.Add, reports.Add);
        var a = new Demo("A", calls);
        var b = new Demo("B", calls);
        var ca = new ConfigEntry<bool>(false);
        var cb = new ConfigEntry<bool>(true);
        host.Add(new FeatureBinding(a, ca));
        host.Add(new FeatureBinding(b, cb));
        Check(a.Enables == 0 && b.Enables == 1 && ca.Handlers == 1 && cb.Handlers == 1, "启动状态或订阅错误");

        Worker(() => {
            for (int i = 0; i < 1000; i++) { ca.Value = true; ca.Value = false; }
            ca.Value = true; cb.Value = false;
        });
        Check(context.Count == 1 && a.Enables == 0 && b.Disables == 0, "后台变更未合并");
        context.PumpOne();
        Check(a.Enables == 1 && b.Disables == 1 && context.Count == 0, "未应用结果的最新值");
        Check(calls[1] == "on:A" && calls[2] == "off:B", "应用顺序不稳定");

        var bad = new Demo("bad", calls) { FailEnable = true };
        var cc = new ConfigEntry<bool>(false);
        host.Add(new FeatureBinding(bad, cc));
        cc.Value = true; cb.Value = true;
        context.PumpOne();
        Check(bad.Enables == 1 && bad.Disables == 1 && b.Enables == 2 && reports.Count == 1, "单个失败中断其他功能或未回收");

        a.OnEnable = () => { cb.Value = false; };
        ca.Value = false; context.PumpOne();
        context.FailNext = true;
        ca.Value = true;
        Check(context.Count == 0 && reports.Count == 2, "调度异常未报告");
        cb.Value = false; cb.Value = true;
        Check(context.Count == 1, "调度失败后不能重试");
        context.PumpOne();
        Check(a.Enables == 2, "丢失排队后的最新状态");
        Check(context.Count == 1, "回调内新配置未安排独立有限回合");
        context.PumpOne();
        Check(b.Disables == 2 && context.Count == 0, "回调内新状态未应用");

        ca.Value = false;
        Check(context.Count == 1, "卸载用例没有待处理回调");
        host.Dispose();
        Check(ca.Handlers == 0 && cb.Handlers == 0 && cc.Handlers == 0, "卸载残留订阅");
        Check(a.Disposals == 1 && b.Disposals == 1 && bad.Disposals == 1, "卸载遗漏功能");
        Check(calls[^1] == "dispose:A", "卸载不按相反注册顺序");
        int before = calls.Count;
        context.PumpOne();
        ca.Value = true;
        Check(context.Count == 0 && calls.Count == before, "卸载后处理了旧回调");
        host.Dispose();

        var fallback = new Demo("fallback", calls);
        var cf = new ConfigEntry<bool>(false);
        using (var direct = new FeatureHost(null, reports.Add, reports.Add))
        {
            direct.Add(new FeatureBinding(fallback, cf));
            cf.Value = true;
            Check(fallback.Enables == 1, "无上下文时主线程配置变更未生效");
            Worker(() => cf.Value = false);
            Check(fallback.Disables == 0, "无上下文时执行了后台功能操作");
            cf.Value = true; cf.Value = false;
            Check(fallback.Disables == 1, "无上下文后续主线程关闭失败");
        }
        Check(cf.Handlers == 0, "无上下文遗留订阅");
        Console.WriteLine($"通过 {checks} 项宿主断言；后台2000+变更只有一个待执行回调。");
    }
}
