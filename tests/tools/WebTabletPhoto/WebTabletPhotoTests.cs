// 作用：用模拟游戏事件验证照片订阅及实际缓存；不启动 Unity 或发送网络消息。
using System;
using System.Linq;
using System.Threading.Tasks;
using DT_Tools.Core;
using DT_Tools.Features.WebTablet;
using DT_Tools.Game.WebTablet;

static class WebTabletPhotoTests
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static void Main()
    {
        var a = new PhotoManager();
        var b = new PhotoManager();
        var shot = new PhotoManager.PhotoShot { PlayerId = 7, HostPhotoId = 1, Jpeg = new byte[] { 42 } };
        WebTabletStore.Reset();
        WebTabletStore.AddLine(new WebTabletLine { Kind = WebTabletKind.Chat, Text = "聊天" });
        WebTabletStore.AddClue(new WebTabletClue { Key = "C" });
        a.Receive(shot, preload: true);
        a.Receive(shot, preload: true);
        Check(a.Subscriptions == 1 && WebTabletStore.Snapshot(0).Lines.Count == 1, "预载不增加照片和消息");

        a.Receive(shot, preload: false);
        var original = WebTabletStore.Snapshot(0);
        var first = original.Lines.Last();
        for (int i = 0; i < 100; i++) a.Receive(shot, preload: false);
        Check(WebTabletStore.Snapshot(0).Seq == first.Seq && WebTabletStore.GetPhoto(first.PhotoKey)[0] == 42, "重复提交不分配或驱逐");
        for (int id = 2; id <= 31; id++)
            a.Receive(new PhotoManager.PhotoShot { PlayerId = 7, HostPhotoId = id, Jpeg = new byte[] { (byte)id } }, false);
        var full = WebTabletStore.Snapshot(0);
        Check(full.Epoch != original.Epoch && full.Lines.Count == 32 && full.Clues.Count == 1, "保留消息及线索，驱逐使增量视图重新同步");
        Check(full.Lines[1].Seq == first.Seq && full.Lines[1].PhotoKey == 0 && full.Lines[1].Kind == WebTabletKind.Chat &&
              full.Lines[1].Text.Contains("过期") && full.Lines[1].Color == "#123456" && first.Color == "#123456" && first.Kind == WebTabletKind.Photo && WebTabletStore.GetPhoto(first.PhotoKey) == null, "过期行保留信息，旧快照不被改写");
        var photos = full.Lines.Where(x => x.Kind == WebTabletKind.Photo).ToArray();
        Check(photos.Length == 30 && photos.Last().PhotoKey == first.PhotoKey + 30 &&
              photos.Select(x => (int)WebTabletStore.GetPhoto(x.PhotoKey)[0]).SequenceEqual(Enumerable.Range(2, 30)), "30 张图片和缓存键对应");
        a.Receive(shot, false);
        Check(WebTabletStore.Snapshot(0).Seq == full.Seq, "已驱逐的重复提交不能挤走下一张");

        b.Receive(shot, false);
        Check(a.Subscriptions == 0 && b.Subscriptions == 1 && WebTabletStore.Snapshot(0).Seq == full.Seq + 1, "替换管理器后同号照片可记录");
        a.Publish(shot);
        a.ClearShots();
        Check(WebTabletStore.Snapshot(0).Seq == full.Seq + 1 && b.Subscriptions == 1, "旧管理器失效且不能解除新订阅");
        b.ClearShots();
        Check(b.Subscriptions == 0 && WebTabletStore.Snapshot(0).Lines[0].Text == "聊天", "原生清理不抹除历史聊天");
        b.Receive(shot, false);
        var next = WebTabletStore.Snapshot(0).Lines.Last();
        Check(next.Seq == full.Seq + 2 && WebTabletStore.GetPhoto(next.PhotoKey)[0] == 42, "原生下一场可重用同一身份");
        WebTabletStore.ClearChat();
        b.Receive(shot, false);
        Check(WebTabletStore.Snapshot(0).Lines.Count == 0 && WebTabletStore.GetPhoto(next.PhotoKey) == null &&
              WebTabletStore.Snapshot(0).Clues.Count == 1, "清空聊天使照片失效，同场重复事件不能复活");
        b.ClearShots();

        var byte1 = new byte[] { 1 };
        Parallel.For(0, 100, i => WebTabletStore.AddPublishedPhoto(10, i, byte1, new WebTabletLine { PlayerId = 4 }));
        Check(WebTabletStore.Snapshot(0).Lines.Count == 1, "并发重复事件仅写一回");
        WebTabletStore.AddPublishedPhoto(10, 1, byte1, new WebTabletLine { PlayerId = 5 });
        WebTabletStore.AddPublishedPhoto(0, 10, byte1, new WebTabletLine { PlayerId = 4 });
        Check(WebTabletStore.Snapshot(0).Lines.Count == 3, "玩家身份与本地备用 ID 独立");
        int lastKey = WebTabletStore.Snapshot(0).Lines.Last().PhotoKey;
        for (int i = 0; i < WebTabletStore.MaxLines; i++)
            WebTabletStore.AddLine(new WebTabletLine { Kind = WebTabletKind.Chat });
        Check(WebTabletStore.GetPhoto(lastKey) == null, "超出消息容量释放不再引用的照片");

        b.Receive(shot, false);
        Engine.On = false;
        b.Publish(new PhotoManager.PhotoShot { PlayerId = 7, HostPhotoId = 2, Jpeg = byte1 });
        Check(WebTabletStore.Snapshot(0).Lines.Last().PlayerId == 7 && WebTabletStore.GetPhoto(WebTabletStore.Snapshot(0).Lines.Last().PhotoKey)[0] == 42, "禁用回调队列执行前不记录");
        WebTabletPhotoPatch.Detach();
        WebTabletStore.Reset();
        b.Receive(shot, false);
        Check(b.Subscriptions == 0 && WebTabletStore.Snapshot(0).Lines.Count == 0, "禁用清理后不记录");
        Engine.On = true;
        b.Receive(shot, false);
        Check(WebTabletStore.Snapshot(0).Lines.Count == 1 && b.Subscriptions == 1, "重新启用后首次事件记录一次");

        var lastSeqBeforeCap = WebTabletStore.Snapshot(0).Seq;
        WebTabletStore.Reset();
        for (int i = 1; i <= 5001; i++) WebTabletStore.AddPublishedPhoto(i, i, byte1, new WebTabletLine());
        var cap = WebTabletStore.Snapshot(0);
        WebTabletStore.AddPublishedPhoto(1, 1, byte1, new WebTabletLine());
        WebTabletStore.EndPhotoSession();
        WebTabletStore.AddPublishedPhoto(1, 1, byte1, new WebTabletLine());
        Check(cap.Seq == lastSeqBeforeCap + 5000 && WebTabletStore.Snapshot(0).Seq == cap.Seq + 1, "每场去重内存有界，达到上限后不重放，下一场正常记录");
        Console.WriteLine("照片事件、缓存与生命周期回归通过");
    }
}

class Managers { }
class PhotoManager
{
    internal class PhotoShot { internal int PlayerId, HostPhotoId; internal byte[] Jpeg; }
    internal event Action<PhotoShot> OnPhotoSubmitted;
    internal int Subscriptions => OnPhotoSubmitted?.GetInvocationList().Length ?? 0;
    internal void Receive(PhotoShot shot, bool preload)
    {
        WebTabletPhotoPatch.Prefix(this);
        if (!preload) Publish(shot);
    }
    internal void Publish(PhotoShot shot) => OnPhotoSubmitted?.Invoke(shot);
    internal void ClearShots() => WebTabletPhotoClearPatch.Postfix(this);
}
namespace DT_Tools.Game.WebTablet
{
    static class WebTabletBridge
    {
        internal static void RecordPhoto(PhotoManager.PhotoShot shot) =>
            WebTabletStore.AddPublishedPhoto(shot.HostPhotoId, 0, shot.Jpeg, new WebTabletLine { PlayerId = shot.PlayerId, Color = "#123456" });
    }
}
namespace DT_Tools.Core { static class Engine { internal static bool On = true; internal static bool Enabled<T>() => On; } }
namespace DT_Tools.Features.WebTablet { class WebTabletFeature { } }
namespace DT_Tools { static class Log { internal static void Warn<T>(Exception ex, string text) => throw new Exception(text, ex); } }
namespace HarmonyLib { class HarmonyPatch : Attribute { public HarmonyPatch(Type type, string method) { } } }
