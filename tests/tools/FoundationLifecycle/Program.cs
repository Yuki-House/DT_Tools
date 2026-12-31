// 作用：验证功能所有权、启停回滚与逆序释放；使用计数资源，不连接游戏。
using System;
using System.Collections.Generic;
using System.Linq;
using DT_Tools.Foundation.Core;

internal static class Program
{
    private sealed class Probe : IFeature
    {
        public string Id { get; }
        internal bool Live;
        internal int Enables, Disables, Disposals;
        internal Exception EnableError, DisableError, DisposeError;
        internal Action OnEnable;
        private readonly List<string> log;

        internal Probe(string id, List<string> log = null) { Id = id; this.log = log; }
        public void Enable()
        {
            Require(!Live);
            Live = true;
            ++Enables;
            log?.Add(Id + "+");
            OnEnable?.Invoke();
            if (EnableError != null) throw EnableError;
        }
        public void Disable()
        {
            ++Disables;
            log?.Add(Id + "-");
            if (DisableError != null) throw DisableError;
            Live = false;
        }
        public void Dispose()
        {
            ++Disposals;
            log?.Add(Id + "!");
            Live = false;
            if (DisposeError != null) throw DisposeError;
        }
    }

    private static void Require(bool condition)
    {
        if (!condition) throw new Exception("断言失败。");
    }

    private static T Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T ex) { return ex; }
        throw new Exception("未收到预期异常：" + typeof(T).Name);
    }

    private static void Ownership()
    {
        var r = new FeatureRegistry();
        var first = new Probe("panel");
        var duplicate = new Probe("panel");
        var caseVariant = new Probe("Panel");
        Throws<ArgumentNullException>(() => r.Register(null));
        Throws<ArgumentException>(() => r.Register(new Probe(" ")));
        r.Register(first);
        Throws<ArgumentException>(() => r.Register(duplicate));
        r.Register(caseVariant);
        Throws<KeyNotFoundException>(() => r.SetEnabled("absent", true));
        Throws<KeyNotFoundException>(() => r.IsEnabled("absent"));
        Require(!r.IsEnabled("panel") && !r.IsEnabled("Panel"));
        r.SetEnabled("panel", true);
        Require(!r.IsEnabled("Panel"));
        r.Dispose();
        Require(first.Disposals == 1 && caseVariant.Disposals == 1 && duplicate.Disposals == 0);
        Throws<ObjectDisposedException>(() => r.IsEnabled("panel"));
        Throws<ObjectDisposedException>(() => r.SetEnabled("panel", true));
        Throws<ObjectDisposedException>(() => r.Register(duplicate));
        r.Dispose();
        Require(first.Disposals == 1 && caseVariant.Disposals == 1);
    }

    private static void RepeatedToggle()
    {
        using var r = new FeatureRegistry();
        var p = new Probe("history");
        r.Register(p);
        r.SetEnabled(p.Id, false);
        Require(p.Disables == 0);
        for (int n = 1; n <= 64; ++n)
        {
            r.SetEnabled(p.Id, true);
            r.SetEnabled(p.Id, true);
            Require(r.IsEnabled(p.Id) && p.Live && p.Enables == n);
            r.SetEnabled(p.Id, false);
            r.SetEnabled(p.Id, false);
            Require(!r.IsEnabled(p.Id) && !p.Live && p.Disables == n);
        }
    }

    private static void EnableRollback()
    {
        using var r = new FeatureRegistry();
        var p = new Probe("partial") { EnableError = new FormatException() };
        r.Register(p);
        Require(Throws<FormatException>(() => r.SetEnabled(p.Id, true)) == p.EnableError);
        Require(!p.Live && !r.IsEnabled(p.Id) && p.Disables == 1);
        p.EnableError = null;
        r.SetEnabled(p.Id, true);
        Require(p.Live && p.Enables == 2);
    }

    private static void CleanupRetry()
    {
        using var r = new FeatureRegistry();
        var p = new Probe("partial") { EnableError = new FormatException(), DisableError = new TimeoutException() };
        r.Register(p);
        var err = Throws<AggregateException>(() => r.SetEnabled(p.Id, true));
        Require(err.InnerExceptions.SequenceEqual(new[] { p.EnableError, p.DisableError }));
        Throws<InvalidOperationException>(() => r.IsEnabled(p.Id));
        Throws<InvalidOperationException>(() => r.SetEnabled(p.Id, true));
        Require(p.Live && p.Enables == 1 && p.Disables == 1);
        Require(Throws<TimeoutException>(() => r.SetEnabled(p.Id, false)) == p.DisableError);
        p.DisableError = p.EnableError = null;
        r.SetEnabled(p.Id, false);
        r.SetEnabled(p.Id, false);
        Require(!p.Live && p.Disables == 3 && !r.IsEnabled(p.Id));
        r.SetEnabled(p.Id, true);
        Require(r.IsEnabled(p.Id));
    }

    private static void Teardown()
    {
        var r = new FeatureRegistry();
        var log = new List<string>();
        var a = new Probe("a", log) { DisableError = new TimeoutException() };
        var b = new Probe("b", log);
        var c = new Probe("c", log) { DisableError = new FormatException(), DisposeError = new ArithmeticException() };
        r.Register(a);
        r.Register(b);
        r.Register(c);
        r.SetEnabled(c.Id, true);
        r.SetEnabled(a.Id, true);
        Require(Throws<TimeoutException>(() => r.SetEnabled(a.Id, false)) == a.DisableError);
        log.Clear();
        var err = Throws<AggregateException>(r.Dispose);
        Require(err.InnerExceptions.SequenceEqual(new[] { c.DisableError, c.DisposeError, a.DisableError }));
        Require(string.Join(" ", log) == "c- c! b! a- a!");
        Require(!a.Live && !b.Live && !c.Live);
        r.Dispose();
        Require(a.Disposals == 1 && b.Disposals == 1 && c.Disposals == 1);
        Throws<ObjectDisposedException>(() => r.IsEnabled(a.Id));
    }

    private static void RejectReentry()
    {
        using var r = new FeatureRegistry();
        var p = new Probe("recursive") { OnEnable = r.Dispose };
        r.Register(p);
        Throws<InvalidOperationException>(() => r.SetEnabled(p.Id, true));
        Require(!p.Live && !r.IsEnabled(p.Id) && p.Disposals == 0);
    }

    private static void Main()
    {
        Ownership();
        RepeatedToggle();
        EnableRollback();
        CleanupRetry();
        Teardown();
        RejectReentry();
        Console.WriteLine("通过：所有权、64 轮重复启停、启用回滚、清理重试、逆序释放及回调重入。");
    }
}
