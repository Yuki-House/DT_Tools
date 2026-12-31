// 作用：跟随当前打字机窗口的原生打开、关闭及场景切换，仅在启用期间接入。
using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DT_Tools.Foundation.Features.TypewriterFloat
{
    internal sealed class Patch
    {
        private const string Owner = "dt.tools.foundation.typewriterfloat";
        private static Patch active;
        private readonly Action<string> warn;
        private Harmony harmony;
        private GameView view;

        internal Patch(Action<string> warn) => this.warn = warn ?? throw new ArgumentNullException(nameof(warn));

        internal void Attach()
        {
            if (ReferenceEquals(this, active)) return;
            if (active != null || harmony != null) throw new InvalidOperationException("打字机浮文已被占用。");
            var open = AccessTools.DeclaredMethod(typeof(UI_ChatDevicePopup), "Open", new[] { typeof(ChatDevice), typeof(bool) });
            var close = AccessTools.DeclaredMethod(typeof(UI_ChatDevicePopup), "CloseUI", Type.EmptyTypes);
            if (open == null || close == null) throw new MissingMethodException("当前游戏缺少打字机窗口生命周期接口。");
            harmony = new Harmony(Owner);
            harmony.Patch(open, postfix: new HarmonyMethod(typeof(Patch), nameof(AfterOpen)));
            harmony.Patch(close, postfix: new HarmonyMethod(typeof(Patch), nameof(AfterClose)));
            SceneManager.activeSceneChanged += ChangedScene;
            active = this;
            // 若启用时窗口已开，直接加入后续事件；不读取/重放日志，也不提前初始化 Managers。
            if (UnityEngine.Object.FindFirstObjectByType<UI_ChatDevicePopup>() != null)
                Open(Managers.UI.FindOpenInteractUI<UI_ChatDevicePopup>());
        }

        private static void AfterOpen(UI_ChatDevicePopup __instance) => active?.Open(__instance);
        private static void AfterClose(UI_ChatDevicePopup __instance)
        {
            var self = active;
            if (self?.view != null && self.view.Owns(__instance)) self.Close();
        }
        private void ChangedScene(Scene previous, Scene next) => Close();

        private void Open(UI_ChatDevicePopup popup)
        {
            try
            {
                Close();
                if (popup != null && popup.isActiveAndEnabled && !popup.IsReadOnly &&
                    Managers.UI.FindOpenInteractUI<UI_ChatDevicePopup>() == popup)
                    view = GameView.Open(popup, warn);
            }
            catch (Exception ex) { warn("未能启用本次打字机浮文：" + ex.Message); }
        }

        private void Close()
        {
            if (view != null) view.Retire();
            view = null;
        }

        internal void Detach()
        {
            if (ReferenceEquals(active, this)) active = null;
            SceneManager.activeSceneChanged -= ChangedScene;
            try { Close(); }
            finally
            {
                if (harmony != null) { harmony.UnpatchSelf(); harmony = null; }
            }
        }
    }
}
