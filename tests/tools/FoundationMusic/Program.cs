// 作用：验证阶段切换、去重、失败重试和会话归属；不播放真实音频。
using System;
using System.Collections.Generic;
using System.IO;
using DT_Tools.Foundation.Features.StageMusic;

internal static class Program
{
    private sealed class Session : IMusicSession
    {
        public bool Alive { get; set; } = true;
        public bool Active { get; set; } = true;
        public bool Failed { get; set; }
        internal string uri;
        internal float volume;
        internal int seconds, releases;
        internal bool throwOnDispose;
        public void Dispose()
        {
            if (throwOnDispose) throw new InvalidOperationException();
            True(releases++ == 0);
            Alive = Active = false;
        }
    }

    private static void True(bool yes)
    {
        if (!yes) throw new InvalidOperationException("阶段音乐断言失败。");
    }

    private static void Main()
    {
        const string one = "https://example.invalid/a.wav", two = "https://example.invalid/b.wav";
        int cases = 0, opens = 0, lookups = 0;
        bool throwOnOpen = false, throwOnConfig = false;
        var options = new Dictionary<Stage, Track>();
        Track Get(Stage stage)
        {
            lookups++;
            if (throwOnConfig) throw new InvalidOperationException();
            return options.TryGetValue(stage, out var track) ? track : default;
        }
        Session current = null;
        IMusicSession Open(string uri, float volume, int seconds)
        {
            opens++;
            if (throwOnOpen) throw new InvalidOperationException();
            return current = new Session { uri = uri, volume = volume, seconds = seconds };
        }

        object a = new object(), b = new object();
        using var p = new Playback();
        p.Refresh(null, Stage.Lobby, Get, Open);
        p.Refresh(a, null, Get, Open);
        True(lookups == 0 && opens == 0); cases++;

        options[Stage.Lobby] = new Track(TrackSource.Http, one, 1f, -1);
        p.Refresh(a, Stage.Lobby, Get, Open);
        var first = current;
        for (int i = 0; i < 200; i++) p.Refresh(a, Stage.Lobby, Get, Open);
        True(first.uri == one && first.volume == 1f && first.seconds == -1 && opens == 1 && lookups == 1); cases++;

        options[Stage.PickCharacter] = new Track(TrackSource.Http, one, 0.2f, 30);
        p.Refresh(a, Stage.PickCharacter, Get, Open);
        True(opens == 1 && first.releases == 0 && first.volume == 1f && lookups == 2); cases++;

        options[Stage.Survive] = new Track(TrackSource.Http, two, 0.3f, 30);
        p.Refresh(a, Stage.Survive, Get, Open);
        var second = current;
        True(first.releases == 1 && opens == 2 && second.volume == 0.3f && second.seconds == 30); cases++;

        second.Active = false;
        for (int i = 0; i < 100; i++) p.Refresh(a, Stage.Survive, Get, Open);
        True(opens == 2 && second.releases == 0); cases++;

        options[Stage.Detective] = new Track(TrackSource.Http, two, 0.5f, 40);
        p.Refresh(a, Stage.Detective, Get, Open);
        True(opens == 3 && second.releases == 1 && current.seconds == 40); cases++;

        var third = current;
        p.Refresh(a, Stage.Trial, Get, Open);
        True(opens == 3 && third.releases == 1); cases++;

        foreach (var stage in new[] { Stage.Discuss, Stage.VotePhase, Stage.VoteResult, Stage.Replay, Stage.Victory })
        {
            options[stage] = new Track(TrackSource.Http, "https://example.invalid/" + stage + ".wav", 0.6f, 10);
            p.Refresh(a, stage, Get, Open);
            True(current.uri.EndsWith(stage + ".wav", StringComparison.Ordinal));
        }
        True(opens == 8); cases++;

        var last = current;
        p.Refresh(b, Stage.Victory, Get, Open);
        True(last.releases == 1 && opens == 9); cases++;

        var suspended = current;
        suspended.Active = suspended.Alive = false;
        p.Refresh(b, Stage.Victory, Get, Open);
        True(suspended.releases == 1 && opens == 10); cases++;

        var detached = current;
        p.Refresh(null, Stage.Victory, Get, Open);
        p.Dispose();
        True(detached.releases == 1 && opens == 10); cases++;

        options[Stage.Lobby] = new Track(TrackSource.Http, "file:///unsafe.wav", 0f, 0);
        p.Refresh(b, Stage.Lobby, Get, Open);
        True(opens == 10); cases++;

        throwOnOpen = true;
        try { p.Refresh(b, Stage.Survive, Get, Open); throw new ApplicationException(); }
        catch (InvalidOperationException) { }
        throwOnOpen = false;
        for (int i = 0; i < 100; i++) p.Refresh(b, Stage.Survive, Get, Open);
        True(opens == 11);
        p.Refresh(b, Stage.Detective, Get, Open);
        True(opens == 12); cases++;

        var failingCleanup = current;
        failingCleanup.throwOnDispose = true;
        try { p.Dispose(); throw new ApplicationException(); }
        catch (InvalidOperationException) { }
        True(failingCleanup.releases == 0);
        failingCleanup.throwOnDispose = false;
        p.Dispose(); p.Dispose();
        True(failingCleanup.releases == 1); cases++;

        p.Refresh(a, Stage.Survive, Get, Open);
        var oldPhase = current;
        throwOnConfig = true;
        try { p.Refresh(a, Stage.Replay, Get, Open); throw new ApplicationException(); }
        catch (InvalidOperationException) { }
        True(oldPhase.releases == 1);
        int failedLookups = lookups;
        for (int frame = 0; frame < 100; frame++) p.Refresh(a, Stage.Replay, Get, Open);
        True(lookups == failedLookups);
        throwOnConfig = false;
        p.Refresh(a, Stage.Victory, Get, Open);
        True(current.Alive && current.uri.EndsWith("Victory.wav", StringComparison.Ordinal));
        cases++;

        int failedInitializations = 0;
        using var startup = new Playback();
        IMusicSession OpenFailed(string uri, float volume, int seconds)
        {
            failedInitializations++;
            return new Session { Active = false, Alive = false, Failed = true };
        }
        startup.Refresh(a, Stage.Survive, Get, OpenFailed);
        for (int frame = 0; frame < 100; frame++) startup.Refresh(a, Stage.Survive, Get, OpenFailed);
        True(failedInitializations == 1);
        startup.Refresh(a, Stage.Detective, Get, OpenFailed);
        True(failedInitializations == 2);
        cases++;

        using var phaseCleanup = new Playback();
        int phaseOpens = 0;
        Session owned = null;
        IMusicSession OpenOwned(string uri, float volume, int seconds)
        {
            phaseOpens++;
            return owned = new Session();
        }
        phaseCleanup.Refresh(a, Stage.Survive, Get, OpenOwned);
        var retained = owned;
        retained.throwOnDispose = true;
        try { phaseCleanup.Refresh(b, Stage.Victory, Get, OpenOwned); throw new ApplicationException(); }
        catch (InvalidOperationException) { }
        True(phaseOpens == 1 && retained.releases == 0);
        retained.throwOnDispose = false;
        phaseCleanup.Refresh(b, Stage.Victory, Get, OpenOwned);
        True(retained.releases == 1 && phaseOpens == 2);
        cases++;

        True(new Track(TrackSource.Local, "local track.wav", 0.1f, 20).ResolveUri() ==
            new Uri(Path.GetFullPath("local track.wav")).AbsoluteUri);
        True(new Track(TrackSource.Local, one, 0f, 0).ResolveUri() == null);
        True(new Track(TrackSource.Local, @"\\server\share\test.wav", 0f, 0).ResolveUri() == null);
        True(new Track(TrackSource.Http, "https://example.invalid/", 0f, 0).ResolveUri() != null);
        True(new Track(TrackSource.Http, "relative.wav", -1f, -9).ResolveUri() == null);
        var normalized = new Track(TrackSource.Http, one, float.NaN, 1000);
        True(normalized.Volume == 1f && normalized.MaxSeconds == 600);
        cases++;
        Console.WriteLine($"阶段音乐：{cases} 组纯 CLR 检查通过。");
    }
}
