// 作用：验证成功发布、排序复用、并发快照及到期边界；不测真实帧率或网络性能。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using DT_Tools.Features.BanBoard;
using Steamworks;
using Clock = DT_Tools.Features.BanBoard.DateTimeOffset;
using Order = System.Lazy<System.Collections.Generic.KeyValuePair<ulong, long>[]>;

internal static class Program
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
    }

    private static LeaderboardEntry_t Row(ulong id, int expiry) =>
        new LeaderboardEntry_t { m_steamIDUser = new SteamID { m_SteamID = id }, m_nScore = expiry };

    private static void Page(LeaderboardEntry_t[] entries, bool fail = false)
    {
        SteamUserStats.Page = entries;
        CallResult<LeaderboardScoresDownloaded_t>.Receive(new LeaderboardScoresDownloaded_t { m_cEntryCount = entries.Length, m_hSteamLeaderboardEntries = 1 }, fail);
    }

    private static void Start()
    {
        Check(BanBoardLogic.ForceRefresh(), "强制刷新");
        BanBoardLogic.Tick();
        Check(BanBoardLogic.Busy, "开始拉取");
    }

    private static FieldInfo OrderField => typeof(BanBoardLogic)
        .GetField("_displayOrder", BindingFlags.NonPublic | BindingFlags.Static);
    private static Order CachedOrder() => (Order)OrderField.GetValue(null);

    private static void CheckPausedRead()
    {
        var initial = CachedOrder();
        using var started = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        OrderField.SetValue(null, new Order(() =>
        {
            started.Set();
            resume.Wait();
            return initial.Value;
        }));
        var reader = Task.Run(() => BanBoardLogic.Snapshot(1));
        try
        {
            Check(started.Wait(TimeSpan.FromSeconds(10)), "旧批次读者已进入排序");
            Start();
            Page(new[] { Row(92001, 3500) });
            var publish = Task.Run(() => Page(Array.Empty<LeaderboardEntry_t>()));
            Check(publish.Wait(TimeSpan.FromSeconds(10)), "读者暂停时仍可发布");
            Check(BanBoardLogic.Snapshot(1).Single().SteamId == 92001, "新读者不等待旧批次");
        }
        finally { resume.Set(); }
        Check(reader.GetAwaiter().GetResult().Single().SteamId == 91001, "旧读者只得到旧批次");
    }

    private static void Main(string[] args)
    {
        bool behaviorOnly = args.Contains("--behavior-only");
        Check(BanBoardLogic.Snapshot(0).Count == 0, "空名单");
        Start();
        CallResult<LeaderboardFindResult_t>.Receive(new LeaderboardFindResult_t
            { m_bLeaderboardFound = 1, m_hSteamLeaderboard = new SteamLeaderboard_t { m_SteamLeaderboard = 1 } }, false);
        var first = Enumerable.Range(1, 5200).Reverse().Select(i => Row((ulong)i, 2000 + i % 7)).ToArray();
        foreach (var batch in first.Chunk(1000)) Page(batch);
        Check(BanBoardLogic.TotalCount == 0, "未结束的分页不覆盖快照");
        Page(Array.Empty<LeaderboardEntry_t>());
        Check(BanBoardLogic.TotalCount == 5200 && !BanBoardLogic.Busy, "完整分页已发布");
        Order order = behaviorOnly ? null : CachedOrder();
        Check(order == null || !order.IsValueCreated, "没有读者时不排序");
        var expected = first.OrderBy(r => r.m_nScore).ThenBy(r => r.m_steamIDUser.m_SteamID)
            .Select(r => r.m_steamIDUser.m_SteamID).ToArray();
        Parallel.For(0, 100, i =>
        {
            var list = BanBoardLogic.Snapshot(500);
            Check(list.Count == 500 && list.Select(e => e.SteamId).SequenceEqual(expected.Take(500)), "并发首读相同");
            Check(list.All(e => !e.Expired), "到期前");
        });
        Check(order == null || order.IsValueCreated && ReferenceEquals(order, CachedOrder()), "共用同一惰性排序结果");
        Check(BanBoardLogic.Snapshot(5000).Select(e => e.SteamId).SequenceEqual(expected.Take(5000)), "配置上限 5000");
        Check(BanBoardLogic.Snapshot(-1).Count == 1 && BanBoardLogic.Snapshot(1).Count == 1, "非空时最少一条");
        var previous = BanBoardLogic.Snapshot(1);
        long at = previous[0].ExpiresAt;
        Clock.UnixTime = at;
        Check(BanBoardLogic.Snapshot(1)[0].Expired && !previous[0].Expired, "到期瞬间重新计算");
        previous[0].SteamId = 0;
        Check(BanBoardLogic.Snapshot(1)[0].SteamId == expected[0], "调用方修改不影响缓存");
        Start();
        Page(new[] { Row(81001, 5000) });
        Page(Array.Empty<LeaderboardEntry_t>(), true);
        Check(BanBoardLogic.LastError != null && BanBoardLogic.TotalCount == 5200
            && BanBoardLogic.Snapshot(1)[0].SteamId == expected[0]
            && (order == null || ReferenceEquals(order, CachedOrder())), "分页失败保留上次完整名单");

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) BanBoardLogic.Snapshot(500);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Start();
        Page(new[] { Row(91001, 3500) });
        using var gate = new ManualResetEventSlim();
        var reader = Task.Run(() =>
        {
            gate.Set();
            for (int i = 0; i < 100; i++)
            {
                var list = BanBoardLogic.Snapshot(10);
                Check(list.Count == 1 && list[0].SteamId == 91001 ||
                    list.Select(e => e.SteamId).SequenceEqual(expected.Take(10)), "跨发布读取不混合");
            }
        });
        gate.Wait();
        Page(Array.Empty<LeaderboardEntry_t>());
        reader.GetAwaiter().GetResult();
        Check(BanBoardLogic.Snapshot(5000).Single().SteamId == 91001 && BanBoardLogic.LastError == null, "新批次完全替换");
        Check(!BanBoardLogic.TryGetExpiry(expected[0], out _) && BanBoardLogic.TryGetExpiry(91001, out long expiry)
            && expiry == 3500, "字典同步替换");
        if (!behaviorOnly) CheckPausedRead();
        Console.WriteLine($"通过：名单与并发测试；5200 条、limit=500、100 次重复读取，本线程分配 {allocated} B。");
    }
}
