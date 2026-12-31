// 作用：观察原生总结果界面更新前后的公开结算历史；不接收或发送游戏通信。
using System;
using System.Reflection;
using HarmonyLib;
using Protocol;

namespace DT_Tools.Foundation.Features.MatchStats
{
    internal sealed class Patch
    {
        private const string PatchId = "dt.tools.foundation.matchstats";
        private static Patch owner;
        private readonly GameView view;
        private readonly Action<string> warn;
        private Harmony harmony;
        private MethodInfo target;
        private bool attached, warned;

        internal Patch(GameView view, Action<string> warn)
        {
            this.view = view;
            this.warn = warn ?? throw new ArgumentNullException(nameof(warn));
        }

        internal void Attach()
        {
            if (ReferenceEquals(owner, this) && attached) return;
            if (owner != null) throw new InvalidOperationException("对局统计补丁已被占用。");
            target = AccessTools.DeclaredMethod(typeof(UI_GameScene), "StartTotalResult", new[] { typeof(S_SEND_TOTAL_RESULT) });
            if (target == null || target.IsStatic || target.ReturnType != typeof(void))
                throw new MissingMethodException("当前游戏缺少兼容的总结果界面。");
            harmony = new Harmony(PatchId);
            owner = this;
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(Patch), nameof(BeforeResult)),
                postfix: new HarmonyMethod(typeof(Patch), nameof(AfterResult)));
            attached = true;
        }

        internal void Detach()
        {
            attached = false;
            if (harmony != null)
            {
                harmony.Unpatch(target, HarmonyPatchType.All, PatchId);
                harmony = null;
                target = null;
            }
            if (ReferenceEquals(owner, this)) owner = null;
            warned = false;
        }

        private sealed class Observation
        {
            internal readonly Patch Owner;
            internal readonly AwardHistory.Round Before;
            internal Observation(Patch owner, AwardHistory.Round before) { Owner = owner; Before = before; }
        }

        private static void BeforeResult(out Observation __state) =>
            __state = owner != null && owner.attached ? new Observation(owner, AwardHistory.Last) : null;

        private static void AfterResult(Observation __state)
        {
            if (__state == null || !ReferenceEquals(owner, __state.Owner) || !owner.attached) return;
            try
            {
                owner.view.Record(__state.Before);
                owner.warned = false;
            }
            catch (Exception ex)
            {
                if (owner.warned) return;
                owner.warned = true;
                try { owner.warn("本机对局统计保存失败：" + ex.GetType().Name); }
                catch (Exception) { }
            }
        }
    }
}
