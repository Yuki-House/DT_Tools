// 正式 Feature、Patch、GameView 的公开输入到实际浮文组件；替身只覆盖外部 API。
using System;
using System.Linq;
using DT_Tools.Foundation.Core;
using DT_Tools.Foundation.Features.TypewriterFloat;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class Program
{
    private static int asserts;
    private static void Check(bool yes, string reason)
    { if (!yes) throw new Exception(reason); asserts++; }
    private static GameObject[] Owned(string name) => GameObject.All.Where(g => g.name == name && g.activeInHierarchy).ToArray();
    private static GameObject[] Bubbles => Owned("DT_TypewriterFloatBubble");
    private static void Frame(float seconds)
    {
        Time.unscaledTime = seconds;
        foreach (var b in Bubbles) b.Invoke("Update");
        UnityEngine.Object.EndFrame();
    }
    private static void Main()
    {
        using var registry = new FeatureRegistry();
        registry.Register(new Feature(message => throw new Exception(message)));
        var voice = Managers.Voice;
        var p = new GameObject("A").AddComponent<UI_ChatDevicePopup>();
        const string id = "TypewriterFloat";
        p.Open(null); voice.Accepted();
        Check(Bubbles.Length == 0 && voice.Listeners == 0, "默认停用");
        for (int i = 0; i < 100; i++)
        {
            registry.SetEnabled(id, true); registry.SetEnabled(id, true);
            Check(voice.Listeners == 1 && SceneManager.Listeners == 1 && HarmonyLib.Harmony.Count == 2, "重复启用");
            voice.Accepted(); Check(Bubbles.Length == 1, "启用中收到新消息");
            registry.SetEnabled(id, false); UnityEngine.Object.EndFrame();
            Check(voice.Listeners == 0 && SceneManager.Listeners == 0 && HarmonyLib.Harmony.Count == 0 && GameObject.All.Count == 1, "停用完整释放");
        }
        p.CloseUI(); registry.SetEnabled(id, true); voice.Accepted();
        Check(Bubbles.Length == 0 && voice.Listeners == 0, "关闭窗口时不接收");
        p.Open(null, true); voice.Accepted();
        Check(Bubbles.Length == 0 && voice.Listeners == 0, "只读回放不接收");
        p.Open(null); p.Open(null); UnityEngine.Object.EndFrame();
        Check(voice.Listeners == 1 && Bubbles.Length == 0, "反复打开不重放历史");
        voice.Accepted(p.DeviceID); voice.Accepted(message:" "); voice.Accepted(time:96);
        Check(Bubbles.Length == 0, "本终端回声、空消息和过期行");
        voice.Accepted(message:"<b>one</b>"); voice.Accepted(message:"two");
        var pair = Bubbles;
        var label = pair[0].GetComponent<TextMeshProUGUI>();
        Check(pair.Length == 2 && label.text == "<b>one</b>" && !label.richText && !label.raycastTarget, "仅文明文且不中断原生输入");
        Frame(3.5f);
        Check(pair[0].GetComponent<CanvasGroup>().alpha == 1f, "前三点六秒不淡出");
        UnityEngine.Object.Destroy(pair[0]); Frame(3.8f); Frame(3.8f);
        Check(Bubbles.Length == 1 && Math.Abs(pair[1].GetComponent<CanvasGroup>().alpha - .5f) < .001f &&
            ((RectTransform)pair[1].transform).anchoredPosition.y < 300f, "提前销毁与淡出重排");
        Frame(4); Check(Bubbles.Length == 0, "四秒释放");
        voice.Accepted(); p.CloseUI(); voice.Accepted();
        Check(Bubbles.Length == 0 && voice.Listeners == 0, "原生窗口关闭立即清理");
        p.Open(null); voice.Accepted(); SceneManager.Change(); UnityEngine.Object.EndFrame();
        Check(Bubbles.Length == 0 && voice.Listeners == 0, "切场景不继承");
        p.Open(null); voice.Accepted(); p.gameObject.SetActive(false); voice.Accepted(); UnityEngine.Object.EndFrame();
        Check(Bubbles.Length == 0 && voice.Listeners == 0, "面板隐藏立即清理");
        var q = new GameObject("B").AddComponent<UI_ChatDevicePopup>(); q.Open(null);
        voice.Accepted(); Check(Bubbles.Length == 1, "新窗口独立");
        UnityEngine.Object.Destroy(q.gameObject); UnityEngine.Object.EndFrame(); voice.Accepted();
        Check(Bubbles.Length == 0 && voice.Listeners == 0 && GameObject.All.Count == 1, "场景对象直接销毁");
        registry.Dispose(); Check(SceneManager.Listeners == 0 && HarmonyLib.Harmony.Count == 0, "卸载");
        Console.WriteLine($"打字机浮文：{asserts} 个断言通过；100 次启停、过滤后事件、只读/关闭、计时与销毁。");
    }
}
