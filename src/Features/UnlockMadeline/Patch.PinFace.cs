// 作用：为梅德琳解锁挂载补丁拦截；不负责配置声明与状态存储。
using DT_Tools.Core;
using HarmonyLib;
using Protocol;
using UnityEngine;

namespace DT_Tools.Features.UnlockMadeline
{
    // 0.2.6 官方补齐了梅德琳的脸部 Pin 资源（pin_statement/pin_clue/pin_mine_Mastermind），
    // 但 MapArt.PinFace 仍把梅德琳硬拦成 Silhouette（防剧透保护）。
    // 此处放行为 "Mastermind"，让证言/线索/本人 Pin 与其他角色一样显示官方脸 Pin。
    [HarmonyPatch(typeof(MapArt), "PinFace")]
    internal static class UnlockMadelinePinFacePatch
    {
        private static bool Prefix(int playerId, string prefix, ref string __result)
        {
            if (!Engine.Enabled<UnlockMadelineFeature>())
                return true;

            if (playerId == 0 || Define.IsRoleClueId(playerId))
                return true;

            Player cache = Managers.Player.GetPlayerCache(playerId);
            if (cache == null || cache.CharData == null || cache.CharData.Type != ECharacterType.Madeline)
                return true;

            string pinName = prefix + "Mastermind";
            if (Managers.Resource.Load<Sprite>(pinName + ".sprite") == null)
                return true; // 官方资源缺失时保持 Silhouette 回退

            __result = pinName;
            return false;
        }
    }
}
