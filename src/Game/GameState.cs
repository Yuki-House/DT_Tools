// 作用：查询对局状态；不负责功能开关、配置与补丁挂载。
using System;
using Protocol;
using Server.Game;

namespace DT_Tools.Game
{
    public static class GameState
    {
        public static bool IsInGame(EGameState state)
            => state != EGameState.Lobby
               && state != EGameState.NoneState
               && state != EGameState.PickCharacter;

        // 0.2.6 的 UIManager.StartLoadingAfter 会在 Lobby→PickCharacter 等切换前
        // 插入电梯出发等 staged transition，期间服务端 _pickReady 仍为 false。
        // 自动化应暂停发包，避免把有限的重试次数浪费在演出期。
        public static bool IsStagedTransition()
            => Managers.UI != null && Managers.UI.IsStagingTransition;

        public static bool TryGetState(out EGameState state)
        {
            state = EGameState.NoneState;
            try
            {
                if (HostGuard.IsHost)
                {
                    var room = GameRoom.Instance;
                    if (room == null)
                        return false;
                    state = room.State;
                    return true;
                }
                if (Managers.Game == null)
                    return false;
                state = Managers.Game.State;
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
