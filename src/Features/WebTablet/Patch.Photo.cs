// 作用：订阅当前照片管理器的公开提交事件；不读取收包内容或预载缓存。
using System;
using DT_Tools.Core;
using DT_Tools.Game.WebTablet;
using HarmonyLib;

namespace DT_Tools.Features.WebTablet
{
    [HarmonyPatch(typeof(PhotoManager), nameof(PhotoManager.Receive))]
    internal static class WebTabletPhotoPatch
    {
        private static PhotoManager _source;

        internal static void Prefix(PhotoManager __instance)
        {
            if (!Engine.Enabled<WebTabletFeature>() || ReferenceEquals(_source, __instance)) return;
            Detach();
            _source = __instance;
            _source.OnPhotoSubmitted += OnSubmitted;
        }

        internal static void DetachIfCurrent(PhotoManager manager)
        {
            if (ReferenceEquals(manager, _source)) Detach();
        }

        internal static void Detach()
        {
            if (_source == null) return;
            _source.OnPhotoSubmitted -= OnSubmitted;
            _source = null;
            WebTabletStore.EndPhotoSession();
        }

        private static void OnSubmitted(PhotoManager.PhotoShot shot)
        {
            if (!Engine.Enabled<WebTabletFeature>()) return;
            try
            {
                WebTabletBridge.RecordPhoto(shot);
            }
            catch (Exception ex)
            {
                Log.Warn<WebTabletFeature>(ex, "照片记录失败");
            }
        }
    }

    [HarmonyPatch(typeof(PhotoManager), nameof(PhotoManager.ClearShots))]
    internal static class WebTabletPhotoClearPatch
    {
        internal static void Postfix(PhotoManager __instance) => WebTabletPhotoPatch.DetachIfCurrent(__instance);
    }

    [HarmonyPatch(typeof(Managers), "OnDestroy")]
    internal static class WebTabletPhotoDestroyPatch
    {
        // Harmony 的三个前导下划线后是原字段名 _photo。
        private static void Prefix(PhotoManager ____photo) => WebTabletPhotoPatch.DetachIfCurrent(____photo);
    }
}
