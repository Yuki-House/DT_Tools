// 作用：验证正式刷新器的节流、就绪与生命周期；不模拟 Unity 接口及网络。
using System;
using DT_Tools.Foundation.Features.AlwaysShowPing;

internal static class Program
{
    private sealed class View : IPingView
    {
        public bool IsNeeded { get; set; } = true;
        internal bool ready = true, visible;
        internal int reads, shows, hides, releases, value = 37, shown = -2;
        public bool TryRead(out int ms) { reads++; ms = value; return ready; }
        public void Show(int ms) { True(releases == 0); shown = ms; shows++; visible = true; }
        public void Hide() { True(releases == 0 && visible); hides++; visible = false; }
        public void Dispose() { True(releases++ == 0); visible = false; }
    }

    private static void True(bool yes)
    {
        if (!yes) throw new InvalidOperationException("延迟刷新断言失败。");
    }

    private static void Main()
    {
        int cases = 0, intervalReads = 0;
        var display = new PingDisplay(() => { intervalReads++; return 1f; });
        display.Tick(0);
        True(intervalReads == 0); cases++;

        var a = new View();
        display.Bind(a); display.Tick(10);
        for (int i = 1; i < 100; i++) display.Tick(10 + i / 100d);
        True(a.reads == 1 && a.shows == 1 && a.shown == 37 && intervalReads == 1);
        display.Tick(11); True(a.reads == 2); cases++;

        display.Bind(a); display.Tick(11.5);
        True(a.releases == 0 && a.reads == 2); cases++;

        a.IsNeeded = false; display.Tick(11.6); display.Tick(11.7);
        True(!a.visible && a.hides == 1 && a.reads == 2); cases++;

        a.IsNeeded = true; a.ready = false; display.Tick(11.8); display.Tick(11.9);
        True(!a.visible && a.reads == 3); a.ready = true; a.value = -1; display.Tick(13);
        True(a.visible && a.shown == -1); cases++;

        a.ready = false; display.Tick(14); display.Tick(15);
        True(!a.visible && a.hides == 2); cases++;

        var b = new View();
        display.Bind(b); display.Tick(0); display.Bind(b);
        True(a.releases == 1 && !a.visible && b.visible && b.shows == 1); cases++;

        display.Tick(-1); True(b.reads == 2); cases++;
        display.Dispose(); display.Dispose(); display.Tick(5);
        True(!b.visible && b.releases == 1 && b.reads == 2); cases++;

        var c = new View();
        display.Bind(c); display.Tick(0); True(c.visible && c.shown == 37);
        display.Bind(null); display.Tick(10); True(c.releases == 1 && c.reads == 1); cases++;

        foreach (var item in new[] { (0f, .201), (99f, 5.0), (float.NaN, 1d), (float.PositiveInfinity, 1d) })
        {
            using var timed = new PingDisplay(() => item.Item1);
            var sample = new View();
            timed.Bind(sample); timed.Tick(0); timed.Tick(item.Item2 - .01);
            True(sample.reads == 1); timed.Tick(item.Item2);
            True(sample.reads == 2); cases++;
        }
        Console.WriteLine($"延迟 HUD：{cases} 组纯 CLR 检查通过。");
    }
}
