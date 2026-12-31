// 作用：管理平板原生窗口、滚动条和确认栏的界面生命周期；不发送游戏操作。
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DT_Tools.Foundation.Features.TabletQol
{
    internal sealed class GameView
    {
        private readonly Func<Settings> readSettings;
        private readonly Patch patch;
        private readonly Action<string> warn;
        private readonly List<ScrollbarLease.Target> bars = new List<ScrollbarLease.Target>();
        private readonly Confirmation gate = new Confirmation();
        private ConfirmView modal;
        private bool warned;

        internal GameView(Func<Settings> readSettings, Action<string> warn)
        {
            this.readSettings = readSettings; this.warn = warn ?? throw new ArgumentNullException(nameof(warn));
            patch = new Patch(this);
        }
        internal void Enable()
        {
            patch.Attach();
            foreach (var t in UnityEngine.Object.FindObjectsByType<UI_GameTablet>(FindObjectsInactive.Include, FindObjectsSortMode.None)) AttachBar(t.ClueSrollRect, false);
            foreach (var chat in UnityEngine.Object.FindObjectsByType<UI_TrialChat>(FindObjectsInactive.Include, FindObjectsSortMode.None)) AttachBar(patch.ChatScroll(chat), true);
        }
        internal void Disable()
        {
            try { patch.Detach(); }
            finally
            {
                Cancel();
                for (int i = bars.Count - 1; i >= 0; --i) { bars[i].Dispose(); bars.RemoveAt(i); }
                warned = false;
            }
        }
        internal void AttachBar(ScrollRect s, bool chat)
        {
            try
            {
                Prune();
                if (s == null) return;
                var target = bars.Find(t => ReferenceEquals(t.Scroll, s));
                if (target == null) { target = new ScrollbarLease.Target(s, chat); bars.Add(target); }
                target.Refresh(readSettings());
            }
            catch (Exception ex) { Report(ex); }
        }
        internal void RefreshSettings()
        {
            var options = readSettings();
            if (!options.ConfirmSubmit) Cancel();
            Prune();
            foreach (var target in bars)
                try { target.Refresh(options); }
                catch (Exception ex) { Report(ex); }
        }
        private void Prune()
        {
            for (int i = bars.Count - 1; i >= 0; --i)
                if (bars[i].Scroll == null) { bars[i].Dispose(); bars.RemoveAt(i); }
        }
        internal void PopupClosed(UI_TrialScreenPopup popup) { if (gate.IsOwnedBy(popup)) Cancel(); }
        internal bool BeforeClue(UI_TrialScreenPopup popup, object selected, List<UI_ClueSubItem> cells)
        {
            try
            {
                var options = readSettings();
                if (!options.ConfirmSubmit) { Cancel(); return true; }
                if (gate.TakeNativePass(popup, selected)) return true;
                Cancel();
                if (popup == null || selected == null) return false;
                long ticket = gate.Open(popup, selected);
                var cell = cells?.Find(c => c != null && c.isActiveAndEnabled && ReferenceEquals(c.Clue?.Info, selected));
                modal = new ConfirmView((RectTransform)popup.transform, cell, options,
                    () => Confirm(ticket, popup), () => { if (gate.IsOpen(ticket)) Cancel(); });
            }
            catch (Exception ex) { Cancel(); Report(ex); }
            return false;
        }
        private void Confirm(long ticket, UI_TrialScreenPopup popup)
        {
            if (!gate.IsOpen(ticket)) return;
            try
            {
                modal?.Dispose(); modal = null;
                var eligible = popup != null && popup.isActiveAndEnabled && readSettings().ConfirmSubmit && patch.CanReplayClueClick(popup);
                gate.Confirm(ticket, popup, eligible ? patch.Focus(popup) : null, eligible, () => patch.ReplayNativeClick(popup));
            }
            catch (Exception ex) { Cancel(); Report(ex); }
        }
        private void Cancel() { gate.Cancel(); modal?.Dispose(); modal = null; }
        private void Report(Exception ex) { if (warned) return; warned = true; try { warn("平板本机界面未完成操作：" + ex.Message); } catch (Exception) { } }
    }
}
