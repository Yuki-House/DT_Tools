// 作用：实现 /set_alive 命令的存活标记翻转与可见性同步；不负责命令入口与注册。
using System.Collections.Generic;
using DT_Tools.Game;
using Protocol;
using Server.Game;

namespace DT_Tools.Commands.AliveFlag
{
    internal static class AliveFlagLogic
    {
        public static bool TryGuard(GameRoom room, out string code, out string text)
        {
            if (!RoomFlow.TryGuardBusy(room, "切换存活状态", out code, out text))
                return false;
            if (!IsAllowedState(room.State))
            {
                code = "invalid state";
                text = $"存活标记仅能在生存/调查/裁判阶段使用，当前状态: {room.State}。";
                return false;
            }
            return true;
        }

        public static bool IsAllowedState(EGameState state)
            => state == EGameState.Survive
               || state == EGameState.Detective
               || state == EGameState.Trial;

        public static void Apply(GameRoom room, List<Server.Game.Player> targets, bool alive)
        {
            foreach (var target in targets)
            {
                if (alive)
                    Revive(room, target);
                else
                    MarkDead(room, target);
            }
        }

        private static void Revive(GameRoom room, Server.Game.Player target)
        {
            target.RestoreIsAlive(true);
            target.PublicInfo.IsGhost = false;
            if (target.State == EPlayerState.Hide)
                target.State = EPlayerState.Idle;

            room.DeadPlayers.Remove(target);
            if (!room.AlivePlayers.Contains(target))
                room.AlivePlayers.Add(target);

            foreach (var other in room.Players)
            {
                if (other == null || other == target || other.PublicInfo == null)
                    continue;
                other.Session?.Send(new S_DESPAWN { PlayerId = target.PublicInfo.PlayerId });
            }

            foreach (var other in room.Players)
            {
                if (other == null || other == target || other.PublicInfo == null)
                    continue;
                other.Session?.Send(new S_SPAWN { Player = target.PublicInfo.Clone() });
                target.Session?.Send(new S_SPAWN { Player = other.PublicInfo.Clone() });
                target.SharedPlayers.Add(other);
                other.SharedPlayers.Add(target);
            }

            room.MarkRosterDirty();
            SyncLocalPlayer(target, alive: true);
        }

        private static void MarkDead(GameRoom room, Server.Game.Player target)
        {
            target.RestoreIsAlive(false);
            if (!room.DeadPlayers.Contains(target))
                room.DeadPlayers.Insert(0, target);
            target.ExitPlayer();
            room.MarkRosterDirty();
            SyncLocalPlayer(target, alive: false);
        }

        private static void SyncLocalPlayer(Server.Game.Player target, bool alive)
        {
            var me = Managers.Player?.MyPlayer;
            if (me?.PublicInfo == null || target.PublicInfo == null)
                return;
            if (me.PublicInfo.PlayerId != target.PublicInfo.PlayerId)
                return;
            if (Managers.Game != null)
                Managers.Game.IsAlive = alive;
            me.RefreshGhostVisual();
        }
    }
}
