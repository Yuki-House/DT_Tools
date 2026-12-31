// 作用：模拟原生聊天输入面与补丁注册、回调参数传递和释放；不替代 Unity/Harmony 实际测试。
using System;
using System.Collections.Generic;
#if !REAL_HARMONY
using System.Linq;
using System.Reflection;
#endif
using TMPro;

namespace TMPro
{
    public class TMP_InputField
    {
        public bool isFocused, readOnly;
        public bool isActiveAndEnabled = true, interactable = true;
        public string text = "";
        public int Moves;
        public void MoveTextEnd(bool _) => Moves++;
    }
}

namespace UnityEngine
{
    public enum KeyCode { UpArrow, DownArrow }

    public static class Input
    {
        public static string compositionString = "";
        public static KeyCode? Key;
        public static bool GetKeyDown(KeyCode key) => Key == key;
    }
}

public class UI_TrialEvent { }

public class UI_TrialChat
{
    private readonly TMP_InputField _input;
    public TMP_InputField Input => _input;
    public bool Tablet;
    public bool IsOpen = true;
    public int Sends, Queries;
    public UI_TrialChat(TMP_InputField input) => _input = input;
    public T GetComponentInParent<T>(bool _) where T : class
    {
        Queries++;
        return Tablet ? new UI_TrialEvent() as T : null;
    }
    private void Update() { }
    private void Send()
    {
        if (!string.IsNullOrWhiteSpace(_input.text)) Sends++;
        _input.text = "";
    }
    private void OnDisable() => _input.isFocused = false;
}

public class UI_ChatDevicePopup
{
    private readonly TMP_InputField _input;
    public TMP_InputField Input => _input;
    public int Sends;
    public bool IsReadOnly;
    public UI_ChatDevicePopup(TMP_InputField input) => _input = input;
    private void Update() { }
    private void Send()
    {
        if (IsReadOnly || string.IsNullOrEmpty(_input.text)) return;
        Sends++;
        _input.text = "";
        _input.isFocused = false;
    }
    private void OnDisable() => _input.isFocused = false;
}

public class UI_FieldChat
{
    private enum EMode { Normal, Radio }
    private EMode _mode;
    private bool _open = true, _closeRequested;
    private readonly TMP_InputField _input;
    public TMP_InputField Input => _input;
    public static bool Locked;
    public int NormalSends, RadioSends;
    public bool Radio { get => _mode == EMode.Radio; set => _mode = value ? EMode.Radio : EMode.Normal; }
    public bool Closing => _closeRequested;
    public UI_FieldChat(TMP_InputField input) => _input = input;
    private static bool IsLocked() => Locked;
    private void Update() { }
    private void OnSubmit(string _)
    {
        if (!_open) return;
        if (!IsLocked() && !string.IsNullOrWhiteSpace(_input.text))
        {
            if (Radio) RadioSends++;
            else NormalSends++;
        }
        _closeRequested = true;
    }
    private void OnDisable()
    {
        _open = false;
        _closeRequested = false;
        _input.isFocused = false;
    }
    public void Reopen(string text)
    {
        _open = true;
        _closeRequested = false;
        _input.isFocused = true;
        _input.text = text;
    }
}

#if !REAL_HARMONY
namespace HarmonyLib
{
    public enum HarmonyPatchType { All }

    public sealed class HarmonyMethod
    {
        public readonly MethodInfo Method;
        public HarmonyMethod(Type type, string name) =>
            Method = type.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
    }

    public static class AccessTools
    {
        public static MethodInfo DeclaredMethod(Type type, string name, Type[] args) =>
            type.GetMethod(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly, null, args, null);
        public static FieldInfo DeclaredField(Type type, string name) =>
            type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
    }

    public sealed class Harmony
    {
        private readonly string id;
        private sealed record Registration(string Id, MethodInfo Target, HarmonyMethod Prefix, HarmonyMethod Postfix);
        private static readonly List<Registration> Active = new();
        public static int Count => Active.Count;
        public static int FailPatchAt;
        public static MethodInfo FailUnpatch;
        public Harmony(string id) => this.id = id;

        public void Patch(MethodInfo target, HarmonyMethod prefix, HarmonyMethod postfix)
        {
            Active.Add(new Registration(id, target, prefix, postfix));
            if (Active.Count == FailPatchAt) throw new FormatException("模拟部分挂载失败。");
        }

        public void Unpatch(MethodInfo target, HarmonyPatchType _, string owner)
        {
            if (target == FailUnpatch) throw new TimeoutException("模拟卸载失败。");
            Active.RemoveAll(item => item.Id == owner && item.Target == target);
        }

        public static void Run(object instance, string method)
        {
            var signature = method == "OnSubmit" ? new[] { typeof(string) } : Type.EmptyTypes;
            var target = AccessTools.DeclaredMethod(instance.GetType(), method, signature);
            var callbacks = Active.Where(item => item.Target == target).ToArray();
            var states = new object[callbacks.Length];
            for (int i = 0; i < callbacks.Length; i++)
            {
                var prefix = callbacks[i].Prefix?.Method;
                if (prefix == null) continue;
                var args = Bind(prefix, instance, null);
                prefix.Invoke(null, args);
                int state = Array.FindIndex(prefix.GetParameters(), parameter => parameter.Name == "__state");
                if (state >= 0) states[i] = args[state];
            }
            target.Invoke(instance, signature.Length == 0 ? null : new object[] { "" });
            for (int i = 0; i < callbacks.Length; i++)
            {
                var postfix = callbacks[i].Postfix?.Method;
                if (postfix != null) postfix.Invoke(null, Bind(postfix, instance, states[i]));
            }
        }

        private static object[] Bind(MethodInfo callback, object instance, object state) =>
            callback.GetParameters().Select(parameter =>
            {
                if (parameter.Name == "__instance") return instance;
                if (parameter.Name == "__state") return state;
                if (parameter.Name.StartsWith("___"))
                    return AccessTools.DeclaredField(instance.GetType(), parameter.Name.Substring(3)).GetValue(instance);
                throw new Exception("不支持的注入参数：" + parameter.Name);
            }).ToArray();

    }
}

#endif
