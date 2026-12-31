// 作用：验证公开结算观察、文件边界、容量与保存失败；不使用真实游戏数据。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DT_Tools.Foundation.Core;
using DT_Tools.Foundation.Features.MatchStats;
using HarmonyLib;
using Protocol;

internal static class Program
{
    private static int checks;
    private static readonly DateTimeOffset Timestamp = new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);
    private static readonly MethodInfo NativeResult = typeof(UI_GameScene).GetMethod(nameof(UI_GameScene.StartTotalResult));

    private static void Check(bool ok, string message)
    {
        checks++;
        if (!ok) throw new Exception(message);
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { checks++; return; }
        throw new Exception("未收到预期异常：" + typeof(T).Name);
    }

    private static void Record(ResultStore store, Team team, bool won) => store.Record(team, Outcome.WhiteWin, won, Timestamp);

    private static void Files(string root)
    {
        var path = Path.Combine(root, "basic", "results.tsv");
        int recent = 3;
        var store = new ResultStore(path, () => recent);
        Record(store, Team.White, true);
        Record(store, Team.White, false);
        Record(store, Team.Shadow, true);
        Record(store, Team.Shadow, false);
        string[] rows = File.ReadAllLines(path);
        Check(rows.Length == 6 && rows[1] == "White\t2\t1" && rows[2] == "Shadow\t2\t1", "累计与近期容量错误。");
        recent = 0;
        Record(new ResultStore(path, () => recent), Team.White, true);
        rows = File.ReadAllLines(path);
        Check(rows.Length == 3 && rows[1] == "White\t3\t2", "重新打开或仅累计模式错误。");
        recent = 2;
        Record(store, Team.Shadow, true);
        Check(File.ReadAllLines(path).Length == 4, "重新调整条数后近期记录错误。");
        string good = File.ReadAllText(path);
        var damaged = new[]
        {
            "损坏格式",
            good.Replace("White\t3\t2", "White\t1\t2"),
            good.Replace("WhiteWin\t1", "99\t1"),
            good.Replace("Shadow\t3\t2", "Shadow\t0\t0"),
            good.Replace("White\t3\t2", "White\t9223372036854775808\t2")
        };
        foreach (string invalid in damaged)
        {
            File.WriteAllText(path, invalid);
            Throws<InvalidDataException>(() => Record(store, Team.White, true));
            Check(File.ReadAllText(path) == invalid, "损坏文件被覆盖。");
        }
        File.WriteAllText(path, good);
        Throws<ArgumentOutOfRangeException>(() => Record(store, (Team)42, true));
        Check(File.ReadAllText(path) == good, "未知阵营改变统计。");

        string renamed = path + ".preserved";
        var failStore = new ResultStore(path, () =>
        {
            File.Move(path, renamed);
            Directory.CreateDirectory(path);
            return 100;
        });
        Throws<IOException>(() => Record(failStore, Team.White, true));
        Check(File.ReadAllText(renamed) == good, "替换失败破坏现有内容。");
        Check(!Directory.GetFiles(Path.GetDirectoryName(path), "*.tmp").Any(), "替换失败后残留临时文件。");
        Directory.Delete(path);
        File.Move(renamed, path);
        Record(store, Team.White, true);
        Check(File.ReadAllLines(path)[1] == "White\t4\t3", "失败写入污染后续累计值。");

        string capped = Path.Combine(root, "capped.tsv");
        string sample = Timestamp.UtcDateTime.Ticks + "\tWhite\tWhiteWin\t1";
        string[] initial = new[] { "DT_Tools.Foundation.MatchStats\t1", "White\t2000\t2000", "Shadow\t0\t0" }
            .Concat(Enumerable.Repeat(sample, 2000)).ToArray();
        File.WriteAllLines(capped, initial);
        Record(new ResultStore(capped, () => 9999), Team.Shadow, true);
        Check(File.ReadAllLines(capped).Length == 2003 && File.ReadAllLines(capped)[1] == "White\t2000\t2000" &&
            File.ReadAllLines(capped)[2] == "Shadow\t1\t1", "最大近期容量裁剪改变累计结果。");

        string large = Path.Combine(root, "large.tsv");
        File.WriteAllText(large, new string('a', 513 * 1024));
        Throws<InvalidDataException>(() => Record(new ResultStore(large, () => 10), Team.White, true));
        Check(new FileInfo(large).Length == 513 * 1024, "过大文件被改写。");
    }

    private static AwardHistory.Round Round(EPlayerColor role, bool win, bool own = true)
    {
        var round = new AwardHistory.Round { Result = EResultType.WhiteWin };
        round.Entries.Add(new AwardHistory.Entry
            { PlayerId = 3345, Name = "不应保存的名称", IsMe = own, IsWin = win, Color = role });
        round.Entries.Add(new AwardHistory.Entry
            { PlayerId = 5512, Name = "不应保存的第二人", IsMe = false, IsWin = !win, Color = EPlayerColor.White });
        return round;
    }

    private static void Native(UI_GameScene scene) => NativeResult.Invoke(scene, new object[] { new S_SEND_TOTAL_RESULT() });

    private static void Integration(string root)
    {
        var path = Path.Combine(root, "public", "results.tsv");
        var warnings = new List<string>();
        using var registry = new FeatureRegistry();
        registry.Register(new Feature(path, () => 10, warnings.Add));
        var existing = new UI_GameScene { Current = Round(EPlayerColor.White, true) };
        Native(existing);
        Check(!File.Exists(path), "禁用状态写入了文件。");
        registry.SetEnabled("MatchStats", true);
        Check(Harmony.HasAnyPatches("dt.tools.foundation.matchstats"), "未挂载结算观察点。");
        Native(existing);
        Check(!File.Exists(path), "启用时回放既有原生结果造成补记。");

        Native(new UI_GameScene { Current = Round(EPlayerColor.White, true), SoloLab = true });
        Native(new UI_GameScene { Current = Round(EPlayerColor.White, true, false) });
        Native(new UI_GameScene { Current = Round((EPlayerColor)42, true) });
        Check(!File.Exists(path), "非本机、练习或未知阵营被记录。");

        var scene = new UI_GameScene { Current = Round(EPlayerColor.White, true) };
        Native(scene);
        string first = File.ReadAllText(path);
        Native(scene);
        Check(File.ReadAllText(path) == first && scene.Builds == 2, "重绘重复计数或修改原生调用。");
        Native(new UI_GameScene { Current = Round(EPlayerColor.Black, false) });
        Native(new UI_GameScene { Current = Round(EPlayerColor.Dark, true) });
        string[] rows = File.ReadAllLines(path);
        Check(rows.Length == 6 && rows[1] == "White\t1\t1" && rows[2] == "Shadow\t2\t1", "公开阵营与胜负累计错误。");
        string data = File.ReadAllText(path);
        Check(!rows.SelectMany(row => row.Split('\t')).Any(value => value == "3345" || value == "5512") && !data.Contains("不应保存"), "写入了玩家标识。");

        for (int i = 0; i < 5; i++)
        {
            registry.SetEnabled("MatchStats", false);
            Check(!Harmony.HasAnyPatches("dt.tools.foundation.matchstats"), "关闭后仍存在补丁。");
            Native(new UI_GameScene { Current = Round(EPlayerColor.White, true) });
            Check(File.ReadAllText(path) == data, "停用后仍记录。");
            registry.SetEnabled("MatchStats", true);
            registry.SetEnabled("MatchStats", true);
        }
        Native(new UI_GameScene { Current = Round(EPlayerColor.White, false) });
        Check(File.ReadAllLines(path)[1] == "White\t2\t1", "重复启停造成多次计数。");

        File.WriteAllText(path, "原文件损坏");
        var invalid = new UI_GameScene { Current = Round(EPlayerColor.White, false) };
        Native(invalid);
        Check(invalid.Builds == 1 && warnings.Count == 1 && File.ReadAllText(path) == "原文件损坏", "保存失败阻止结算或覆盖文件。");
        registry.Dispose();
        Check(!Harmony.HasAnyPatches("dt.tools.foundation.matchstats"), "卸载后残留补丁。");
    }

    private static void Main()
    {
        string root = Path.Combine(Path.GetTempPath(), "dt-foundation-match-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Files(root);
            Integration(root);
            Console.WriteLine($"通过：{checks} 项断言；真实 HarmonyX 公开结算观察、去重、累计、损坏文件与替换失败。");
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
