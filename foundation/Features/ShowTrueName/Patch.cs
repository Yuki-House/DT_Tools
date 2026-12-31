// 作用：监听原生本机控制目标变更与死亡；不拦截输入，不替换游戏代码。
using System;
using HarmonyLib;

namespace DT_Tools.Foundation.Features.ShowTrueName
{
    internal sealed class Patch
    {
        private static Patch active;
        private readonly Action<string> warn;
        private Harmony harmony;
        private GameView view;
        private bool warned;

        internal Patch(Action<string> warn) => this.warn = warn;
        internal void Attach()
        {
            if (ReferenceEquals(this, active)) return;
            if (active != null || harmony != null) throw new InvalidOperationException("本人名牌监听已占用。");
            harmony = new Harmony("dt.tools.foundation.showtruename");
            var change = AccessTools.DeclaredMethod(typeof(PlayerManager), nameof(PlayerManager.ChangeMyPlayer), new[] { typeof(int) }) ??
                throw new MissingMethodException(nameof(PlayerManager.ChangeMyPlayer));
            var dead = AccessTools.DeclaredMethod(typeof(GameManagerEX), nameof(GameManagerEX.Dead), Type.EmptyTypes) ??
                throw new MissingMethodException(nameof(GameManagerEX.Dead));
            harmony.Patch(change, postfix: new HarmonyMethod(typeof(Patch), nameof(Changed)));
            harmony.Patch(dead, postfix: new HarmonyMethod(typeof(Patch), nameof(Died)));
            active = this;
            var players = Managers.Player;
            if (players?.MyPlayer?.PublicInfo != null) Refresh(players, players.MyPlayer.PublicInfo.PlayerId);
        }

        private static void Changed(PlayerManager __instance, int playerId) => active?.Refresh(__instance, playerId);
        private static void Died() => active?.Clear();
        private void Refresh(PlayerManager players, int id)
        {
            Clear();
            try { view = GameView.Create(players, id); }
            catch (Exception ex) { if (!warned) { warned = true; warn?.Invoke("本人名牌未显示：" + ex.Message); } }
        }
        private void Clear() { if (view != null) view.Release(); view = null; }
        internal void Detach()
        {
            if (ReferenceEquals(this, active)) active = null;
            try { harmony?.UnpatchSelf(); harmony = null; }
            finally { Clear(); warned = false; }
        }
    }
}
