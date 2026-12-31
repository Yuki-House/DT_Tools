// 作用：为跳过 0.2.6 大厅电梯出发演出挂载补丁；不负责配置声明与状态存储。
// 0.2.6 在 Lobby→PickCharacter 之间插入了 UIManager.StartLoadingAfter 的 staged transition：
//   演出期间锁 CanControl=false、_stagedState、关闭全部游戏内 UI，且 IsStagingTransition
//   会让 ESC 失效；CompleteWatchdog 只补发 C_COMPLETE_PACKET 解锁服务端，不解锁客户端。
//   一旦演出协程被打断，客户端会停在不可操作状态。这里直接回到 0.2.5 的加载切换路径。
// 注意 1：PlayDeparture() 在 StartLoadingAfter 的参数求值时就已经执行，所以 Prefix 必须先调用
//   cancel（LobbyElevator.AbortDeparture）复位电梯门、HUD 与全员乘梯状态，再 StartLoading。
// 注意 2（实机日志证实）：PlayDeparture 内部的 BuildRiders/FindPath 是 O(N³) 朴素 Dijkstra，
//   每个玩家跑 2 次，人数/房间碰撞盒越多主线程阻塞越久（实测单帧 9.8s、演出 18~21s）。
//   这段耗时发生在 StartLoadingAfter 参数求值阶段，仅拦截 StartLoadingAfter 来不及阻止，
//   因此还要短路 PlayDeparture 本身；复位统一由 StartLoadingAfter 的 cancel 完成（幂等）。
using System;
using DT_Tools.Core;
using HarmonyLib;
using Protocol;

namespace DT_Tools.Features.SkipLobbyElevator
{
    [HarmonyPatch(typeof(LobbyElevator), nameof(LobbyElevator.PlayDeparture))]
    internal static class SkipLobbyElevatorPlayDeparturePatch
    {
        private static bool Prefix(ref float __result)
        {
            if (!Engine.Enabled<SkipLobbyElevatorFeature>())
                return true;

            // 不执行 BuildLights / BuildRiders / FindPath / HideHud；
            // 状态复位由 StartLoadingAfter Prefix 的 cancel（AbortDeparture）统一完成。
            __result = 0f;
            return false;
        }
    }

    [HarmonyPatch(typeof(UIManager), nameof(UIManager.StartLoadingAfter))]
    internal static class SkipLobbyElevatorPatch
    {
        private static bool Prefix(UIManager __instance, EGameState state, Action cancel)
        {
            if (!Engine.Enabled<SkipLobbyElevatorFeature>())
                return true;

            Log.Info("SkipLobbyElevator", $"跳过电梯出发演出，直接进入加载切换 → {state}");
            cancel?.Invoke();
            __instance.StartLoading(state);
            return false;
        }
    }
}
