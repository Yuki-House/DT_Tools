// 作用：验证实际历史与功能入口源码的容量、草稿恢复、频道隔离和释放重试；不运行游戏。
using System;
using System.Linq;
using DT_Tools.Foundation.Core;
using DT_Tools.Foundation.Features.ChatHistory;
using HarmonyLib;
using TMPro;
using UnityEngine;

internal static class Program
{
    private static int checks;
    private static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception(message);
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { checks++; return; }
        throw new Exception("未出现预期异常：" + typeof(T).Name);
    }

    private static void Capacity()
    {
        int max = 50;
        var a = new HistoryStore(() => max);
        var b = new HistoryStore(() => max);
        a.Record(Channel.Global, null);
        a.Record(Channel.Global, " ");
        a.Record(Channel.Global, "甲");
        a.Record(Channel.Global, "甲");
        a.Record(Channel.Global, "乙");
        a.Record(Channel.Global, "甲");
        a.Record(Channel.InterphoneOpen, "甲");
        Check(a.Snapshot(Channel.Global).SequenceEqual(new[] { "甲", "乙", "甲" }), "相邻去重范围错误。");
        Check(a.Snapshot(Channel.InterphoneOpen).SequenceEqual(new[] { "甲" }), "频道隔离失败。");
        Check(b.Snapshot(Channel.Global).Length == 0, "功能实例不应共享历史。");
        for (int i = 0; i < 100; i++) a.Record(Channel.Global, i.ToString());
        Check(a.Snapshot(Channel.Global).Length == 50 && a.Snapshot(Channel.Global)[0] == "50", "默认容量错误。");
        max = 0;
        a.Record(Channel.Global, "99");
        Check(a.Snapshot(Channel.Global).SequenceEqual(Enumerable.Range(90, 10).Select(i => i.ToString())), "缩小容量时重复记录未正确裁剪。");
        max = 1000;
        for (int i = 0; i < 600; i++) a.Record(Channel.Global, i.ToString());
        Check(a.Snapshot(Channel.Global).Length == 500 && a.Snapshot(Channel.Global)[0] == "100", "最大容量错误。");
        Check(a.Snapshot(Channel.InterphoneOpen).Length == 1, "容量裁剪影响另一频道。");
        a.Clear();
        Check(a.Snapshot(Channel.Global).Length == 0 && a.Snapshot(Channel.InterphoneOpen).Length == 0, "清理后仍保留消息。");
    }

    private static void Navigation()
    {
        var history = new HistoryStore(() => 50);
        var nav = new InputNavigation(history);
        Check(!nav.TryMove(Channel.Global, true, "草稿", out _), "空历史修改输入。");
        history.Record(Channel.Global, "旧");
        history.Record(Channel.Global, "新");
        history.Record(Channel.InterphoneOpen, "无线");
        Check(!nav.TryMove(Channel.Global, false, "草稿", out _), "未浏览时向下键修改输入。");
        Check(nav.TryMove(Channel.Global, true, "草稿", out var text) && text == "新", "首次向上键未到最新。");
        Check(nav.TryMove(Channel.Global, true, text, out text) && text == "旧", "第二次向上键未到较旧。");
        Check(!nav.TryMove(Channel.Global, true, text, out text) && text == "旧", "超出最旧时应保持文本。");
        Check(nav.TryMove(Channel.Global, false, text, out text) && text == "新", "向下键未返回较新。");
        Check(nav.TryMove(Channel.Global, false, text, out text) && text == "草稿", "原草稿未恢复。");
        Check(nav.TryMove(Channel.Global, true, text, out text) && text == "新", "再次浏览失败。");
        Check(!nav.TryMove(Channel.Global, false, "已编辑", out text) && text == "已编辑", "编辑草稿后不应覆盖。");
        Check(nav.TryMove(Channel.Global, true, text, out text) && text == "新", "编辑后再次浏览失败。");
        Check(nav.TryMove(Channel.Global, false, text, out text) && text == "已编辑", "新草稿未恢复。");
        nav.TryMove(Channel.Global, true, "", out text);
        Check(nav.TryMove(Channel.InterphoneOpen, true, text, out text) && text == "无线", "频道变更后游标仍引用旧频道。");
        history.Record(Channel.InterphoneOpen, "后追加");
        Check(nav.TryMove(Channel.InterphoneOpen, false, text, out text) && text == "新", "本轮浏览不应读取新追加的条目。");
        Check(nav.TryMove(Channel.InterphoneOpen, true, text, out text) && text == "后追加", "下一轮浏览未重新取得快照。");
        nav.Reset();
        Check(!nav.TryMove(Channel.InterphoneOpen, false, "新草稿", out _), "停用时未清空浏览状态。");
    }

    private static Feature NewFeature(Func<bool> bar = null, Func<bool> tablet = null, Func<bool> device = null) =>
        new Feature(bar ?? (() => true), tablet ?? (() => true), device ?? (() => true), () => 50, _ => { });

    private static void Key(object window, KeyCode key)
    {
        Input.Key = key;
        try { Harmony.Run(window, "Update"); }
        finally { Input.Key = null; }
    }

    private static void Enter(object window, TMP_InputField input, string text)
    {
        input.text = text;
        Harmony.Run(window, "Send");
    }

    private static void Integration()
    {
        using var registry = new FeatureRegistry();
        bool barEnabled = true, tabletEnabled = true, deviceEnabled = true;
        registry.Register(NewFeature(() => barEnabled, () => tabletEnabled, () => deviceEnabled));
        var bar = new UI_TrialChat(new TMP_InputField());
        var tablet = new UI_TrialChat(new TMP_InputField()) { Tablet = true };
        var device = new UI_ChatDevicePopup(new TMP_InputField());
        Enter(bar, bar.Input, "启用前");
        Check(Harmony.Count == 0, "默认关闭仍安装补丁。");
        registry.SetEnabled("ChatHistory", true);
        Check(Harmony.Count == 9, "未正确挂载九个原生观察点。");
        bar.Input.isFocused = true;
        bar.Input.text = "草稿";
        Key(bar, KeyCode.UpArrow);
        Check(bar.Input.text == "草稿", "启用前提交的文本被记录。");
        Enter(bar, bar.Input, "第一条");
        Enter(bar, bar.Input, "第一条");
        Enter(bar, bar.Input, "  ");
        bar.Input.text = "草稿";
        Input.compositionString = "拼音";
        Key(bar, KeyCode.UpArrow);
        Check(bar.Input.text == "草稿", "IME 组词期间拦截方向键。");
        Input.compositionString = "";
        Key(bar, KeyCode.UpArrow);
        Check(bar.Input.text == "第一条" && bar.Input.Moves == 1, "回填失败。");
        Key(bar, KeyCode.UpArrow);
        Check(bar.Input.text == "第一条" && bar.Input.Moves == 1, "重复消息没有合并。");
        Key(bar, KeyCode.DownArrow);
        Check(bar.Input.text == "草稿", "还原草稿失败。");

        int queries = bar.Queries;
        for (int i = 0; i < 120; i++) Harmony.Run(bar, "Update");
        Check(bar.Queries == queries, "空闲更新重复查询层级。");

        bar.Input.isFocused = false;
        Harmony.Run(bar, "Update");
        tablet.Input.isFocused = true;
        tablet.Input.text = "庭审草稿";
        Key(tablet, KeyCode.UpArrow);
        Check(tablet.Input.text == "第一条", "庭审与普通聊天未共享全局历史。");
        tabletEnabled = false;
        Harmony.Run(tablet, "Update");
        tabletEnabled = true;
        Key(tablet, KeyCode.DownArrow);
        Check(tablet.Input.text == "第一条", "源关闭未清空浏览游标。");
        tablet.Input.isFocused = false;
        Harmony.Run(tablet, "OnDisable");

        device.IsReadOnly = true;
        Enter(device, device.Input, "只读");
        Check(device.Sends == 0 && device.Input.text == "只读", "修改原生只读提交行为。");
        device.IsReadOnly = false;
        Enter(device, device.Input, "电报");
        Enter(device, device.Input, "  ");
        device.Input.isFocused = true;
        device.Input.text = "无线草稿";
        Key(device, KeyCode.UpArrow);
        Check(device.Input.text == "电报", "对讲机与全局历史混淆或记录了空白。");
        Key(device, KeyCode.UpArrow);
        Check(device.Input.text == "电报", "误记录只读发送。");
        Key(device, KeyCode.DownArrow);
        Check(device.Input.text == "无线草稿", "对讲机草稿恢复失败。");
        deviceEnabled = false;
        Key(device, KeyCode.UpArrow);
        Check(device.Input.text == "无线草稿", "关闭对讲机导航后仍回填。");
        deviceEnabled = true;
        device.Input.isFocused = false;
        Harmony.Run(device, "OnDisable");

        bar.Input.isFocused = true;
        bar.Input.text = "新草稿";
        barEnabled = false;
        Key(bar, KeyCode.UpArrow);
        Check(bar.Input.text == "新草稿", "关闭普通聊天导航后仍回填。");
        barEnabled = true;
        bar.Input.readOnly = true;
        Key(bar, KeyCode.UpArrow);
        Check(bar.Input.text == "新草稿", "只读输入框仍回填。");
        bar.Input.readOnly = false;
        bar.IsOpen = false;
        Key(bar, KeyCode.UpArrow);
        Check(bar.Input.text == "新草稿", "未打开的聊天栏仍回填。");
        bar.IsOpen = true;
        Check(bar.Sends == 3 && device.Sends == 2, "导航不应主动提交或增加消息数。");

        bar.Input.isFocused = false;
        Harmony.Run(bar, "Update");
        var field = new UI_FieldChat(new TMP_InputField());
        field.Reopen("实地普通消息");
        Harmony.Run(field, "OnSubmit");
        Check(field.NormalSends == 1 && field.Closing && field.Input.text == "实地普通消息", "普通提交被修改。");
        field.Radio = true;
        field.Reopen("无线电私有草稿");
        Key(field, KeyCode.UpArrow);
        Check(field.Input.text == "无线电私有草稿", "无线电输入被回填。");
        Harmony.Run(field, "OnSubmit");
        Check(field.RadioSends == 1 && field.Input.text == "无线电私有草稿", "无线电原生提交被修改。");
        field.Radio = false;
        field.Reopen("锁定时草稿");
        UI_FieldChat.Locked = true;
        Harmony.Run(field, "OnSubmit");
        UI_FieldChat.Locked = false;
        Check(field.NormalSends == 1, "锁定时执行了普通提交。");
        field.Reopen("新草稿");
        Key(field, KeyCode.UpArrow);
        Check(field.Input.text == "实地普通消息", "未记录普通提交，或记录了无线电、锁定文本。");
        Key(field, KeyCode.DownArrow);
        Check(field.Input.text == "新草稿", "实地普通聊天草稿未恢复。");
        barEnabled = false;
        Key(field, KeyCode.UpArrow);
        Check(field.Input.text == "新草稿", "普通聊天开关关闭后仍回填实地聊天。");
        barEnabled = true;
        Harmony.Run(field, "OnDisable");
        bar.Input.isFocused = true;

        for (int i = 0; i < 64; i++)
        {
            registry.SetEnabled("ChatHistory", false);
            Check(Harmony.Count == 0, "关闭后残留观察点。");
            registry.SetEnabled("ChatHistory", true);
            registry.SetEnabled("ChatHistory", true);
            Check(Harmony.Count == 9, "同帧重启产生重复观察点。");
        }

        bar.Input.text = "新草稿";
        Key(bar, KeyCode.UpArrow);
        Check(bar.Input.text == "实地普通消息", "停启同一功能期间遗失历史。");
        registry.SetEnabled("ChatHistory", false);
        Key(bar, KeyCode.DownArrow);
        Check(bar.Input.text == "实地普通消息", "停用应保留输入文本。");
        Enter(bar, bar.Input, "停用期间");
        registry.SetEnabled("ChatHistory", true);
        bar.Input.text = "结束草稿";
        Key(bar, KeyCode.DownArrow);
        Check(bar.Input.text == "结束草稿", "停用后旧游标仍存在。");
        Key(bar, KeyCode.UpArrow);
        Check(bar.Input.text == "实地普通消息", "停用期间提交的文本被记录。");
        registry.Dispose();
        Check(Harmony.Count == 0, "卸载后补丁仍存在。");

        using var replacement = NewFeature();
        replacement.Enable();
        bar.Input.text = "空历史";
        Key(bar, KeyCode.UpArrow);
        Check(bar.Input.text == "空历史", "旧实例历史泄漏到新实例。");
    }

    private static void HookFailure()
    {
        using var registry = new FeatureRegistry();
        registry.Register(NewFeature());
        Harmony.FailPatchAt = 3;
        Throws<FormatException>(() => registry.SetEnabled("ChatHistory", true));
        Check(Harmony.Count == 0 && !registry.IsEnabled("ChatHistory"), "部分挂载失败未回滚。");
        Harmony.FailPatchAt = 0;
        registry.SetEnabled("ChatHistory", true);

        using var second = NewFeature();
        Throws<InvalidOperationException>(second.Enable);
        second.Disable();
        Check(Harmony.Count == 9, "未获所有权的功能释放了现有所有者。");

        Harmony.FailUnpatch = AccessTools.DeclaredMethod(typeof(UI_TrialChat), "Update", Type.EmptyTypes);
        Throws<AggregateException>(() => registry.SetEnabled("ChatHistory", false));
        Check(Harmony.Count == 1, "一次清理失败阻止了其他观察点释放。");
        Throws<InvalidOperationException>(() => registry.IsEnabled("ChatHistory"));
        Throws<InvalidOperationException>(() => registry.SetEnabled("ChatHistory", true));

        var bar = new UI_TrialChat(new TMP_InputField { isFocused = true, text = "草稿" });
        Key(bar, KeyCode.UpArrow);
        Check(bar.Input.text == "草稿", "停用后残留回调仍在工作。");
        Harmony.FailUnpatch = null;
        registry.SetEnabled("ChatHistory", false);
        Check(Harmony.Count == 0 && !registry.IsEnabled("ChatHistory"), "未完成清理重试失败。");
        registry.SetEnabled("ChatHistory", true);
        Check(Harmony.Count == 9, "清理完成后无法重新挂载。");
    }

    private static void Main()
    {
        Capacity();
        Navigation();
        Integration();
        HookFailure();
        Check(Harmony.Count == 0, "测试结束存在残留观察点。");
        Console.WriteLine($"通过：{checks} 项断言；实际模块容量、草稿、双频道、IME、64 轮启停、部分挂载回滚及卸载重试。");
    }
}
