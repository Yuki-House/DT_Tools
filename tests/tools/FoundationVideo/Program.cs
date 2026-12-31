// 作用：验证正式媒体会话的归属、选项更新、失败和释放；不模拟解码器。
using System;
using DT_Tools.Foundation.Features.LobbyScreenVideo;

internal static class Program
{
    private sealed class Media : IMediaSession
    {
        public bool Alive { get; set; } = true;
        public bool Failed { get; set; }
        public bool Ready { get; set; } = true;
        internal string uri;
        internal bool loop, throwOnDispose;
        internal float volume;
        internal int options, releases;
        public void SetOptions(bool repeat, float level)
        {
            True(releases == 0);
            loop = repeat;
            volume = level;
            options++;
        }
        public void Dispose()
        {
            if (throwOnDispose) throw new InvalidOperationException();
            True(releases++ == 0);
            Alive = false;
        }
    }

    private static void True(bool yes)
    {
        if (!yes) throw new InvalidOperationException("大厅视频会话断言失败。");
    }

    private static void Main()
    {
        const string one = "https://example.invalid/one.mp4", two = "https://example.invalid/two.mp4";
        int cases = 0, opens = 0;
        Media current = null;
        bool throwOnOpen = false;
        IMediaSession Open(string uri, bool repeat, float level)
        {
            opens++;
            if (throwOnOpen) throw new InvalidOperationException();
            return current = new Media { uri = uri, loop = repeat, volume = level };
        }

        object board1 = new object(), board2 = new object();
        using var p = new Playback();
        p.Refresh(null, one, true, 0.8f, Open);
        p.Refresh(board1, "", true, 0.8f, Open);
        p.Refresh(board1, "relative.mp4", true, 0.8f, Open);
        p.Refresh(board1, "ftp://example.invalid/video", true, 0.8f, Open);
        True(opens == 0); cases++;

        p.Refresh(board1, one, true, 0.8f, Open);
        var a = current;
        for (int frame = 0; frame < 100; frame++) p.Refresh(board1, one, true, 0.8f, Open);
        True(opens == 1 && a.uri == one && a.loop && a.volume == 0.8f && a.options == 0); cases++;

        p.Refresh(board1, one, false, 2f, Open);
        p.Refresh(board1, one, false, 3f, Open);
        True(opens == 1 && !a.loop && a.volume == 1f && a.options == 1); cases++;
        p.Refresh(board1, one, false, float.NaN, Open);
        True(a.volume == 0.8f && a.options == 2); cases++;

        p.Refresh(board1, two, false, -1f, Open);
        var b = current;
        True(a.releases == 1 && opens == 2 && b.uri == two && b.volume == 0f); cases++;

        p.Refresh(board2, two, false, 0.3f, Open);
        var c = current;
        True(b.releases == 1 && opens == 3 && c.volume == 0.3f); cases++;

        c.Failed = true;
        for (int frame = 0; frame < 100; frame++) p.Refresh(board2, two, false, 0.3f, Open);
        True(c.releases == 1 && opens == 3); cases++;

        p.Refresh(board2, one, true, 0.8f, Open);
        var d = current;
        True(opens == 4);
        d.Alive = false;
        p.Refresh(board2, one, true, 0.8f, Open);
        True(opens == 5 && d.releases == 1 && current.Alive); cases++;

        var e = current;
        p.Refresh(null, one, true, 0.8f, Open);
        p.Refresh(null, one, true, 0.8f, Open);
        True(e.releases == 1 && opens == 5); cases++;
        p.Refresh(board2, one, true, 0.8f, Open);
        True(opens == 6); cases++;

        var f = current;
        f.throwOnDispose = true;
        try { p.Dispose(); throw new ApplicationException(); }
        catch (InvalidOperationException) { }
        True(f.releases == 0); f.throwOnDispose = false; p.Dispose(); p.Dispose();
        True(f.releases == 1); cases++;

        throwOnOpen = true;
        try { p.Refresh(board2, one, true, 0.8f, Open); throw new ApplicationException(); }
        catch (InvalidOperationException) { p.Abort(); }
        throwOnOpen = false;
        for (int frame = 0; frame < 100; frame++) p.Refresh(board2, one, true, 0.8f, Open);
        True(opens == 7);
        p.Refresh(board2, two, true, 0.8f, Open);
        True(opens == 8); cases++;

        var g = current;
        g.throwOnDispose = true;
        try { p.Abort(); throw new ApplicationException(); }
        catch (InvalidOperationException) { }
        g.throwOnDispose = false;
        p.Refresh(board2, two, true, 0.8f, Open);
        True(g.releases == 1 && opens == 8); cases++;

        int timeoutWarnings = 0, slowOpens = 0;
        using var timeout = new Playback(_ => timeoutWarnings++);
        Media slow = null;
        IMediaSession OpenSlow(string uri, bool repeat, float volume)
        {
            slowOpens++;
            return slow = new Media { Ready = false };
        }
        timeout.Refresh(board1, one, true, .8f, OpenSlow, 100);
        timeout.Refresh(board1, one, true, .8f, OpenSlow, 129.9);
        True(slow.releases == 0 && slowOpens == 1);
        timeout.Refresh(board1, one, true, .8f, OpenSlow, 130);
        for (int i = 131; i < 231; i++) timeout.Refresh(board1, one, true, .8f, OpenSlow, i);
        True(slow.releases == 1 && slowOpens == 1 && timeoutWarnings == 1);
        timeout.Refresh(board1, two, true, .8f, OpenSlow, 231);
        slow.Ready = true;
        timeout.Refresh(board1, two, true, .8f, OpenSlow, 300);
        True(slow.releases == 0 && slowOpens == 2 && timeoutWarnings == 1);
        cases++;

        using var exchange = new Playback();
        int newOpens = 0;
        Media owned = null;
        IMediaSession Own(string uri, bool repeat, float volume)
        {
            newOpens++;
            return owned = new Media();
        }
        exchange.Refresh(board1, one, true, .8f, Own);
        var held = owned;
        held.throwOnDispose = true;
        try { exchange.Refresh(board2, two, true, .8f, Own); throw new ApplicationException(); }
        catch (InvalidOperationException) { }
        True(newOpens == 1 && held.releases == 0);
        held.throwOnDispose = false;
        exchange.Refresh(board2, two, true, .8f, Own);
        True(newOpens == 2 && held.releases == 1);
        cases++;

        True(Playback.ResolveUri("/home/user/video test.mp4") == "file:///home/user/video%20test.mp4");
        True(Playback.ResolveUri(@"C:\Videos\test.mp4") == "file:///C:/Videos/test.mp4");
        True(Playback.ResolveUri(@"\\server\share\test.mp4") == null);
        True(Playback.ResolveUri("  " + one + "  ") == one); cases++;

        Console.WriteLine($"大厅视频：{cases} 组纯 CLR 检查通过。");
    }
}
