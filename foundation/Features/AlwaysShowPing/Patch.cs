// 作用：按需挂载原生 HUD 的后置回调并切换场景视图；不接管游戏更新或游戏计时器。
using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DT_Tools.Foundation.Features.AlwaysShowPing
{
    internal sealed class Patch
    {
        private const string PatchId = "dt.tools.foundation.alwaysshowping";
        private static Patch active;
        private readonly PingDisplay display;
        private readonly Action<string> warn;
        private Harmony harmony;
        private MethodInfo target;
        private GameView view;
        private double retryAt;
        private bool warned, cleanupNeeded;

        internal Patch(PingDisplay display, Action<string> warn)
        {
            this.display = display;
            this.warn = warn ?? throw new ArgumentNullException(nameof(warn));
        }

        internal void Attach()
        {
            if (ReferenceEquals(active, this)) return;
            if (active != null || harmony != null) throw new InvalidOperationException("延迟 HUD 补丁已被占用。");
            target = AccessTools.DeclaredMethod(typeof(UI_GameScene), "TickPingIndicator", Type.EmptyTypes);
            var field = AccessTools.DeclaredField(typeof(UI_GameScene), "_pingIndicator");
            if (target == null || target.ReturnType != typeof(void) || target.IsStatic ||
                field == null || field.IsStatic || field.FieldType != typeof(UI_PingIndicator))
                throw new MissingMemberException("当前游戏缺少兼容的延迟 HUD 接口。");
            harmony = new Harmony(PatchId);
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(Patch), nameof(AfterHudTick)));
            active = this;
        }

        private static void AfterHudTick(UI_GameScene __instance, UI_PingIndicator ____pingIndicator) =>
            active?.Tick(__instance, ____pingIndicator);

        private void Tick(UI_GameScene scene, UI_PingIndicator indicator)
        {
            double now = Time.unscaledTimeAsDouble;
            if (now < retryAt) return;
            try
            {
                if (cleanupNeeded)
                {
                    display.Bind(null);
                    view = null;
                    cleanupNeeded = false;
                }
                if (scene == null || indicator == null)
                {
                    display.Bind(null);
                    view = null;
                    return;
                }
                if (view == null || !view.Matches(scene, indicator))
                {
                    var replacement = new GameView(scene, indicator);
                    display.Bind(replacement);
                    view = replacement;
                }
                display.Tick(now);
            }
            catch (Exception ex)
            {
                retryAt = now + 1d;
                cleanupNeeded = true;
                // 清理失败时保留归属并于下次重试，不让展示错误中断原生 Update。
                try { display.Bind(null); view = null; cleanupNeeded = false; }
                catch (Exception) { }
                if (warned) return;
                warned = true;
                try { warn("延迟 HUD 暂不可用：" + ex.Message); }
                catch (Exception) { }
            }
        }

        internal void Detach()
        {
            if (ReferenceEquals(active, this)) active = null;
            try
            {
                if (harmony != null)
                {
                    harmony.Unpatch(target, HarmonyPatchType.Postfix, PatchId);
                    harmony = null;
                }
            }
            finally
            {
                display.Dispose();
                view = null;
                cleanupNeeded = false;
                retryAt = 0d;
                warned = false;
            }
        }
    }
}
