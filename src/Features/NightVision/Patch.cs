// 作用：为夜视仪挂载补丁；不负责配置声明与状态存储。
// 关闭 WorldLighting.Active 即可一举关掉三件事：
//   1. OnBeginCameraRendering 不再准备光照贴图，_WorldLightOn=0 → 全屏暗色遮罩消失；
//   2. PresenceSilhouette.RuleOn 首条件即 !Active → 黑区人物/尸体剪影自动消失（每帧
//      PlayerManager 会重新 SetPresenceSilhouette(false) 恢复实体渲染，运行时切换可逆）；
//   3. DetectiveDim / 回放时段调暗同样经由 Active → 一并失效。
using DT_Tools.Core;
using HarmonyLib;

namespace DT_Tools.Features.NightVision
{
    [HarmonyPatch(typeof(WorldLighting), "Active", MethodType.Getter)]
    internal static class NightVisionActivePatch
    {
        private static bool Prefix(ref bool __result)
        {
            if (!Engine.Enabled<NightVisionFeature>())
                return true;

            __result = false;
            return false;
        }
    }
}
