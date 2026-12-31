// 作用：绑定已验证的原生列表和线索提交入口；不替换游戏校验、照片处理与网络逻辑。
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine.UI;

namespace DT_Tools.Foundation.Features.TabletQol
{
    internal sealed class Patch
    {
        private const string Id = "dt.tools.foundation.tabletqol";
        private static Patch active;
        private readonly GameView owner;
        private Harmony harmony;
        private FieldInfo chatScroll, focus, section;
        private object clueSection;
        private MethodInfo click, canSubmit;

        internal Patch(GameView owner) => this.owner = owner;
        internal void Attach()
        {
            if (ReferenceEquals(active, this)) return;
            if (active != null || harmony != null) throw new InvalidOperationException("平板界面已被占用。");
            var window = typeof(UI_TrialScreenPopup);
            chatScroll = Field(typeof(UI_TrialChat), "_scroll", typeof(ScrollRect));
            focus = Field(window, "_focusClue", typeof(Protocol.PropositionInfo));
            Field(window, "_clueCells", typeof(List<UI_ClueSubItem>));
            section = AccessTools.DeclaredField(window, "_section");
            if (section == null || !section.FieldType.IsEnum || !Enum.IsDefined(section.FieldType, "Clue")) throw new MissingFieldException(window.Name, "_section.Clue");
            clueSection = Enum.Parse(section.FieldType, "Clue");
            click = NoArgs(window, "OnClickSubmit", typeof(void)); canSubmit = NoArgs(window, "CanSubmitFocused", typeof(bool));
            harmony = new Harmony(Id);
            Post(NoArgs(typeof(UI_GameTablet), "Init", typeof(bool)), nameof(TabletReady));
            Post(NoArgs(typeof(UI_TrialChat), "Init", typeof(bool)), nameof(ChatReady));
            var sectionSetter = AccessTools.PropertySetter(typeof(UI_GameTablet), "Section") ?? throw new MissingMemberException("UI_GameTablet.Section");
            Post(sectionSetter, nameof(TabletReady));
            Prefix(NoArgs(window, "OnDisable", typeof(void)), nameof(WindowChanged));
            Prefix(NoArgs(window, "ToggleClueSubTab", typeof(void)), nameof(WindowChanged));
            Prefix(AccessTools.DeclaredMethod(window, "SetSection", new[] { section.FieldType }) ?? throw new MissingMethodException(window.Name, "SetSection"), nameof(WindowChanged));
            Prefix(NoArgs(window, "SubmitFocusedClue", typeof(void)), nameof(BeforeClue));
            active = this;
        }
        internal void Detach()
        {
            if (ReferenceEquals(active, this)) active = null;
            if (harmony != null) { harmony.UnpatchSelf(); harmony = null; }
        }
        internal ScrollRect ChatScroll(UI_TrialChat c) => (ScrollRect)chatScroll.GetValue(c);
        internal object Focus(UI_TrialScreenPopup p) => focus.GetValue(p);
        internal bool CanReplayClueClick(UI_TrialScreenPopup p) => clueSection.Equals(section.GetValue(p)) && (bool)canSubmit.Invoke(p, null);
        internal void ReplayNativeClick(UI_TrialScreenPopup p) => click.Invoke(p, null);
        private static void TabletReady(UI_GameTablet __instance) => active?.owner.AttachBar(__instance.ClueSrollRect, false);
        private static void ChatReady(ScrollRect ____scroll) => active?.owner.AttachBar(____scroll, true);
        private static void WindowChanged(UI_TrialScreenPopup __instance) => active?.owner.PopupClosed(__instance);
        private static bool BeforeClue(UI_TrialScreenPopup __instance, Protocol.PropositionInfo ____focusClue, List<UI_ClueSubItem> ____clueCells) =>
            active == null || active.owner.BeforeClue(__instance, ____focusClue, ____clueCells);
        private void Prefix(MethodInfo m, string hook) => harmony.Patch(m, prefix: new HarmonyMethod(typeof(Patch), hook));
        private void Post(MethodInfo m, string hook) => harmony.Patch(m, postfix: new HarmonyMethod(typeof(Patch), hook));
        private static MethodInfo NoArgs(Type t, string name, Type result)
        {
            var m = AccessTools.DeclaredMethod(t, name, Type.EmptyTypes);
            return m != null && !m.IsStatic && m.ReturnType == result ? m : throw new MissingMethodException(t.Name, name);
        }
        private static FieldInfo Field(Type t, string name, Type type)
        {
            var f = AccessTools.DeclaredField(t, name);
            return f != null && !f.IsStatic && f.FieldType == type ? f : throw new MissingFieldException(t.Name, name);
        }
    }
}
