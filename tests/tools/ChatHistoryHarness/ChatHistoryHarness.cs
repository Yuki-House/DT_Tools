// 作用：在内存组件夹具中执行聊天历史的实际源码；不替代 Unity 与 Harmony 集成测试。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DT_Tools.Features.ChatHistory;
using UnityEngine;
using TMPro;
using DT_Tools.Core;

internal static class Game
{
    public static readonly List<Component> All = new();
    public static readonly List<Component> PendingDestruction = new();
    public static readonly List<Type> Queries = new();
    public static object Call(object obj, string method, params object[] args)
    {
        var type = obj is Type t ? t : obj.GetType();
        return type.GetMethod(method, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)?.Invoke(obj is Type ? null : obj, args);
    }
    public static void Tick()
    {
        Time.unscaledTime += 1;
        foreach (var item in All.OfType<MonoBehaviour>().ToArray())
            if (item.enabled && item.gameObject.Active) Call(item,"Update");
        foreach (var x in PendingDestruction.ToArray()) All.Remove(x);
        PendingDestruction.Clear();
        Input.key = null;
    }
    public static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static void Toggle(bool value)
    {
        Engine.On = value;
        Call(typeof(ChatHistoryFeature),value ? "OnEnabled" : "OnDisabled");
    }
    static void Init(object window, bool result=true)
        => Call(window is UI_TrialChat ? typeof(ChatHistoryMountTrialChatPatch) : typeof(ChatHistoryMountInterphonePatch), "Postfix", window, result);
    static T Window<T>(bool active = true) where T: WindowBase
    {
        var g = new GameObject("window") {Active=active};
        var w=g.AddComponent<T>();
        w._input=g.AddComponent<TMP_InputField>();
        return w;
    }
    static void Key(KeyCode k) { Input.key=k; Tick(); }
    static void Record(bool interphone, string text) => Call(interphone ? typeof(ChatHistoryRecordInterphoneOpenPatch) : typeof(ChatHistoryRecordPatch),"Postfix",text);
    static void Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "idle")
        {
            Window<UI_TrialChat>(); Window<UI_ChatDevicePopup>();
            Engine.On = true;
            Call(typeof(ChatHistoryFeature),"OnPatched");
            Tick();
            int before = Queries.Count;
            for(int i=0;i<60;i++) Tick();
            Console.WriteLine($"启动和首轮查询 {before}; 额外 60 次间隔 1s 的模拟更新：{Queries.Count-before} 次场景查询");
            Check(Queries.Count==before, "空闲更新执行了场景查询");
            return;
        }
        var trial=Window<UI_TrialChat>();
        var hidden=Window<UI_ChatDevicePopup>(false);
        Init(trial); Init(hidden);
        Call(typeof(ChatHistoryFeature),"OnPatched");
        Check(!All.OfType<ChatHistoryNavigator>().Any() && !Queries.Any(),"启动禁用时发生挂载或扫描");
        Toggle(true);
        var nav=trial.gameObject.GetComponent<ChatHistoryNavigator>(); var hiddenNav=hidden.gameObject.GetComponent<ChatHistoryNavigator>();
        Check(nav != null && nav.enabled && hiddenNav != null && hiddenNav.enabled,"运行中开启没有同时绑定已有、未激活窗口");
        int searches=Queries.Count;
        for(int i=0;i<60;i++) Tick();
        Check(Queries.Count==searches,"空闲帧发生场景查询");
        var popup=Window<UI_ChatDevicePopup>(); Init(popup,false);
        Check(popup.gameObject.GetComponent<ChatHistoryNavigator>()==null,"Init 失败仍创建组件");
        Init(popup); Call(typeof(ChatHistoryInterphoneChannelPatch),"Postfix",popup);
        Check(All.OfType<ChatHistoryNavigator>().Count()==3 && Queries.Count==searches,"Init/Open 扫描或重复添加组件");
        Record(false,"街道"); Record(false,"街道"); Record(true,"无线电");
        Check(ChatHistoryStore.Entries(ChatHistoryChannel.GlobalChat).Count==1 && ChatHistoryStore.Entries(ChatHistoryChannel.InterphoneOpen).Count==1,"相邻去重或分频道失效");
        var input=trial._input; input.isFocused=true; input.text="草稿";
        Input.compositionString="拼"; Key(KeyCode.UpArrow); Check(input.text=="草稿","打断输入法");
        Input.compositionString=""; Key(KeyCode.UpArrow); Check(input.text=="街道","全局频道回填错误");
        Key(KeyCode.DownArrow); Check(input.text=="草稿","未恢复草稿"); input.isFocused=false;
        popup._input.isFocused=true; popup._input.text="电报"; Key(KeyCode.UpArrow);
        Check(popup._input.text=="无线电","对讲机串入全局频道");
        Toggle(false); Check(!nav.enabled && !hiddenNav.enabled,"关闭后留有活跃导航组件"); Toggle(true);
        Check(ReferenceEquals(nav,trial.gameObject.GetComponent<ChatHistoryNavigator>()) && nav.enabled,"同帧重新启用丢失组件");
        Tick(); Check(ReferenceEquals(nav,trial.gameObject.GetComponent<ChatHistoryNavigator>()),"帧末被延迟销毁");
        popup._input.isFocused=false; trial._input.isFocused=true; input.text="新草稿"; Key(KeyCode.UpArrow); Key(KeyCode.DownArrow);
        Check(input.text=="新草稿","再次启用后输入框草稿被重置错误");
        Record(false, "  "); input.text = "原草稿";
        Key(KeyCode.UpArrow); Check(input.text == "  ", "旧版纯空白输入不应被过滤");
        Record(false, "新追加"); input.text = "编辑中";
        Key(KeyCode.DownArrow); Check(input.text == "新追加", "旧版应浏览实时历史，不因编辑重置");
        Key(KeyCode.DownArrow); Check(input.text == "原草稿", "浏览实时列表后未恢复最初草稿");
        ChatHistoryFeature.MaxHistory = 1;
        Record(false, "新追加"); Check(ChatHistoryStore.Entries(ChatHistoryChannel.GlobalChat).Count == 3, "旧版去重时不应触发裁剪");
        Record(false, "末条"); Check(ChatHistoryStore.Entries(ChatHistoryChannel.GlobalChat).SequenceEqual(new[] { "末条" }), "成功追加后未应用新容量");
        Console.WriteLine("通过：禁用启动、现存/隐藏窗口、60 次空闲更新、Init/Open、去重与双频道、IME、草稿、同帧停启。");
    }
}

namespace UnityEngine
{
    public enum FindObjectsInactive { Exclude, Include }
    public enum FindObjectsSortMode { None }
    public enum KeyCode { UpArrow, DownArrow }
    public static class Input { public static string compositionString=""; public static KeyCode? key; public static bool GetKeyDown(KeyCode k)=>k==key; }
    public static class Time { public static float unscaledTime; }
    public class Object
    {
        public static T[] FindObjectsByType<T>(FindObjectsSortMode sort) where T: Component => FindObjectsByType<T>(FindObjectsInactive.Exclude, sort);
        public static T[] FindObjectsByType<T>(FindObjectsInactive inactive, FindObjectsSortMode sort) where T: Component
        {
            Game.Queries.Add(typeof(T));
            return Game.All.OfType<T>().Where(x=>inactive==FindObjectsInactive.Include || x.gameObject.Active).ToArray();
        }
        public static void DontDestroyOnLoad(Object o){}
        public static void Destroy(Object o)
        {
            if(o is Component c) Game.PendingDestruction.Add(c);
            if(o is GameObject g) Game.PendingDestruction.AddRange(Game.All.Where(x=>x.gameObject==g));
        }
    }
    public class GameObject : Object
    {
        public bool Active=true;
        public GameObject(string name) {}
        public T GetComponent<T>() where T:Component => Game.All.OfType<T>().FirstOrDefault(x=>x.gameObject==this);
        public T AddComponent<T>() where T:Component
        {
            var c=(T)Activator.CreateInstance(typeof(T), true); c.gameObject=this; Game.All.Add(c);
            if(Active) Game.Call(c,"OnEnable"); return c;
        }
    }
    public class Component:Object
    {
        public GameObject gameObject;
        public T GetComponent<T>() where T:Component=>gameObject.GetComponent<T>();
        public T GetComponentInParent<T>(bool includeInactive=false) where T:Component=>GetComponent<T>();
    }
    public class MonoBehaviour:Component
    {
        private bool on=true;
        public bool enabled { get=>on; set { if(on==value) return; on=value; if(gameObject.Active) Game.Call(this,on?"OnEnable":"OnDisable"); } }
    }
}
namespace TMPro { public class TMP_InputField: MonoBehaviour { public string text=""; public bool isFocused; public void MoveTextEnd(bool _){} } }
public class WindowBase:MonoBehaviour { public TMP_InputField _input; public bool Init()=>true; }
public class UI_TrialChat:WindowBase {} public class UI_TrialEvent:MonoBehaviour {}
public class UI_ChatDevicePopup:WindowBase { public void Open(){} }
public class VoiceManager { public void SendChatMessage(){} public void SendDeviceChatMessage(){} }
public static class Util { public static T GetOrAddComponent<T>(GameObject go) where T:Component=>go.GetComponent<T>()??go.AddComponent<T>(); }
namespace DT_Tools.Core
{
    public static class Engine { public static bool On; public static bool Enabled<T>()=>On; }
    public enum FeatureSide {Client}
    [Flags] public enum FeatureTag {UiChat=1,UiInput=2}
}
namespace DT_Tools.Core.Attributes
{
    public class PatchFeatureAttribute:Attribute {public PatchFeatureAttribute(string s,bool defaultEnabled,FeatureSide side){} public FeatureTag Tags{get;set;} public string Author{get;set;} }
    public class ConfigAttribute:Attribute {public ConfigAttribute(string s){} public float Min{get;set;} public float Max{get;set;} }
}
namespace HarmonyLib
{
    public class HarmonyPatch:Attribute { public HarmonyPatch(Type t,string name){} }
    public class Traverse
    {
        object obj; public static Traverse Create(object obj)=>new Traverse{obj=obj};
        public FieldRef<T> Field<T>(string name)=>new(){Value=(T)obj.GetType().GetField(name).GetValue(obj)};
        public class FieldRef<T> {public T Value;}
    }
}
