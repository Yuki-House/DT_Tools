// 用例边界：公开事件是原生分发之后的观察点。夹具不仿造游戏的权限判定或聊天过滤器。
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

public class ChatDevice { }
public class VoiceManager
{
    public struct DeviceChatPayload { public int Time, DeviceId; public string Message; }
    public event Action<DeviceChatPayload> OnDeviceChatReceived;
    public int Listeners => OnDeviceChatReceived?.GetInvocationList().Length ?? 0;
    public void Accepted(int device = 7, string message = "hello", int time = 99) =>
        OnDeviceChatReceived?.Invoke(new DeviceChatPayload { DeviceId = device, Message = message, Time = time });
}
public static class Managers
{
    public static readonly UIManager UI = new UIManager();
    public static readonly VoiceManager Voice = new VoiceManager();
    public static readonly Game Game = new Game();
}
public sealed class Game { public int SurvivalTime = 100; }
public sealed class UIManager
{
    public UI_ChatDevicePopup Current;
    public T FindOpenInteractUI<T>() where T : UI_ChatDevicePopup => Current as T;
}
public class UI_ChatDevicePopup : MonoBehaviour
{
    public bool IsReadOnly; public int DeviceID = 3;
    public GameObject GetPanel() => gameObject;
    public void Open(ChatDevice device, bool readOnly = false)
    { IsReadOnly = readOnly; Managers.UI.Current = this; HarmonyLib.Harmony.Call(nameof(Open), this); }
    public void CloseUI()
    { Managers.UI.Current = null; HarmonyLib.Harmony.Call(nameof(CloseUI), this); }
}
namespace HarmonyLib
{
    public static class AccessTools
    {
        public static MethodInfo DeclaredMethod(Type t, string name, Type[] args) => t.GetMethod(name, args);
    }
    public sealed class HarmonyMethod
    {
        internal readonly MethodInfo Method;
        public HarmonyMethod(Type t, string name) => Method = t.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static);
    }
    public sealed class Harmony
    {
        private static readonly Dictionary<string, MethodInfo> Hooks = new();
        public static int Count => Hooks.Count;
        public Harmony(string id) { }
        public void Patch(MethodInfo method, HarmonyMethod postfix) => Hooks.Add(method.Name, postfix.Method);
        public void UnpatchSelf() => Hooks.Clear();
        public static void Call(string method, UI_ChatDevicePopup popup)
        { if (Hooks.TryGetValue(method, out var callback)) callback.Invoke(null, new object[] { popup }); }
    }
}
