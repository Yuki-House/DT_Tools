// 作用：挂载原生聊天输入面的更新、提交与停用观察回调；仅释放此功能的补丁。
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;

namespace DT_Tools.Foundation.Features.ChatHistory
{
    internal sealed class Patch
    {
        private const string PatchId = "dt.tools.foundation.chathistory";
        private static Patch owner;
        private readonly GameView view;
        private readonly Action<string> warn;
        private readonly List<MethodInfo> owned = new List<MethodInfo>();
        private Harmony harmony;
        private FieldInfo fieldMode;
        private object normalMode;
        private Func<bool> fieldLocked;
        private bool attached, warned;

        internal Patch(GameView view, Action<string> warn)
        {
            this.view = view;
            this.warn = warn ?? throw new ArgumentNullException(nameof(warn));
        }

        internal void Attach()
        {
            if (ReferenceEquals(owner, this) && attached) return;
            if (owner != null) throw new InvalidOperationException("聊天历史补丁已被占用。");
            var types = new[] { typeof(UI_TrialChat), typeof(UI_ChatDevicePopup) };
            var targets = new List<(MethodInfo method, string prefix, string postfix)>();
            foreach (var type in types)
            {
                RequireField(type, "_input", typeof(TMP_InputField));
                targets.Add((Target(type, "Update"), null, nameof(AfterUpdate)));
                targets.Add((Target(type, "Send"), nameof(BeforeSend), nameof(AfterSend)));
                targets.Add((Target(type, "OnDisable"), null, nameof(AfterDisable)));
            }

            var fieldChat = typeof(UI_FieldChat);
            RequireField(fieldChat, "_input", typeof(TMP_InputField));
            RequireField(fieldChat, "_open", typeof(bool));
            RequireField(fieldChat, "_closeRequested", typeof(bool));
            fieldMode = AccessTools.DeclaredField(fieldChat, "_mode");
            if (fieldMode == null || fieldMode.IsStatic || !fieldMode.FieldType.IsEnum ||
                !Enum.IsDefined(fieldMode.FieldType, "Normal") || !Enum.IsDefined(fieldMode.FieldType, "Radio"))
                throw new MissingMemberException("当前游戏缺少兼容的普通聊天模式。");
            normalMode = Enum.Parse(fieldMode.FieldType, "Normal");
            var locked = AccessTools.DeclaredMethod(fieldChat, "IsLocked", Type.EmptyTypes);
            if (locked == null || !locked.IsStatic || locked.ReturnType != typeof(bool))
                throw new MissingMethodException(fieldChat.Name, "IsLocked");
            fieldLocked = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), locked);
            targets.Add((Target(fieldChat, "Update"), null, nameof(AfterFieldUpdate)));
            targets.Add((Target(fieldChat, "OnSubmit", typeof(string)), nameof(BeforeFieldSend), nameof(AfterFieldSend)));
            targets.Add((Target(fieldChat, "OnDisable"), null, nameof(AfterDisable)));

            harmony = new Harmony(PatchId);
            owner = this;
            foreach (var item in targets)
            {
                owned.Add(item.method);
                harmony.Patch(item.method, prefix: Method(item.prefix), postfix: Method(item.postfix));
            }
            attached = true;
        }

        internal void Detach()
        {
            attached = false;
            view.Reset();
            warned = false;
            var errors = new List<Exception>();
            for (int i = owned.Count - 1; i >= 0; --i)
            {
                try
                {
                    harmony.Unpatch(owned[i], HarmonyPatchType.All, PatchId);
                    owned.RemoveAt(i);
                }
                catch (Exception ex) { errors.Add(ex); }
            }
            if (errors.Count != 0) throw new AggregateException("聊天历史补丁清理失败。", errors);
            harmony = null;
            fieldMode = null;
            normalMode = null;
            fieldLocked = null;
            if (ReferenceEquals(owner, this)) owner = null;
        }

        private static void RequireField(Type type, string name, Type fieldType)
        {
            var field = AccessTools.DeclaredField(type, name);
            if (field == null || field.IsStatic || field.FieldType != fieldType)
                throw new MissingMemberException(type.Name, name);
        }

        private static MethodInfo Target(Type type, string method, params Type[] parameters)
        {
            var target = AccessTools.DeclaredMethod(type, method, parameters);
            if (target == null || target.IsStatic || target.ReturnType != typeof(void))
                throw new MissingMethodException(type.Name, method);
            return target;
        }

        private static HarmonyMethod Method(string name) => name == null ? null : new HarmonyMethod(typeof(Patch), name);

        private static void BeforeSend(TMP_InputField ____input, out string __state)
        {
            __state = null;
            if (owner == null || !owner.attached) return;
            try
            {
                if (____input != null) __state = ____input.text;
            }
            catch (Exception ex) { owner.Report(ex); }
        }

        private static void AfterSend(object __instance, TMP_InputField ____input, string __state)
        {
            if (owner == null || !owner.attached) return;
            try { owner.view.AfterSend(__instance, ____input, __state); }
            catch (Exception ex) { owner.Report(ex); }
        }

        private static void AfterUpdate(object __instance, TMP_InputField ____input)
        {
            if (owner == null || !owner.attached) return;
            try { owner.view.AfterUpdate(__instance, ____input); }
            catch (Exception ex) { owner.Report(ex); }
        }

        private bool IsNormal(UI_FieldChat window) => Equals(normalMode, fieldMode.GetValue(window));

        private static void AfterFieldUpdate(UI_FieldChat __instance, TMP_InputField ____input, bool ____open, bool ____closeRequested)
        {
            if (owner == null || !owner.attached) return;
            try
            {
                if (!____open || ____closeRequested || ____input == null || !____input.isFocused || !owner.IsNormal(__instance))
                {
                    owner.view.ResetFor(____input);
                    return;
                }
                owner.view.AfterUpdate(__instance, ____input);
            }
            catch (Exception ex) { owner.Report(ex); }
        }

        private static void BeforeFieldSend(UI_FieldChat __instance, TMP_InputField ____input, bool ____open, out string __state)
        {
            __state = null;
            if (owner == null || !owner.attached) return;
            try
            {
                // 先判定原生普通聊天模式，避免读取无线电输入。
                if (____open && owner.IsNormal(__instance) && !owner.fieldLocked() && ____input != null)
                    __state = ____input.text;
            }
            catch (Exception ex) { owner.Report(ex); }
        }

        private static void AfterFieldSend(TMP_InputField ____input, bool ____closeRequested, string __state)
        {
            if (owner == null || !owner.attached || !____closeRequested) return;
            try { owner.view.RecordSubmitted(Channel.Global, ____input, __state); }
            catch (Exception ex) { owner.Report(ex); }
        }

        private static void AfterDisable(TMP_InputField ____input)
        {
            if (owner == null || !owner.attached) return;
            try { owner.view.ResetFor(____input); }
            catch (Exception ex) { owner.Report(ex); }
        }

        private void Report(Exception ex)
        {
            view.Reset();
            if (warned) return;
            warned = true;
            try { warn("聊天历史暂不可用：" + ex.GetType().Name); }
            catch (Exception) { }
        }
    }
}
