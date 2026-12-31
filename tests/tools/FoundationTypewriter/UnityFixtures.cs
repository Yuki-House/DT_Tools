// 仅建模视图树、时钟和延迟销毁，不能替代真实 Unity/TMP 布局及鼠标交互验收。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnityEngine
{
    public class Object
    {
        public static T FindFirstObjectByType<T>() where T : Component =>
            GameObject.All.Where(g => g.activeInHierarchy).Select(g => g.GetComponent<T>()).FirstOrDefault(c => c != null);
        private static readonly HashSet<GameObject> Pending = new();
        public static void Destroy(GameObject g) => Pending.Add(g);
        internal static void EndFrame()
        {
            while (Pending.Count > 0)
            {
                var g = Pending.First(); Pending.Remove(g);
                if (!GameObject.All.Contains(g)) continue;
                g.SetActive(false);
                foreach (var child in g.Children.ToArray()) Destroy(child);
                g.transform.SetParent(null, false); GameObject.All.Remove(g);
            }
        }
    }
    public class Component : Object
    {
        public GameObject gameObject; public Transform transform => gameObject.transform;
    }
    public class MonoBehaviour : Component { public bool isActiveAndEnabled => gameObject.activeInHierarchy; }
    public class GameObject : Object
    {
        public static readonly List<GameObject> All = new();
        private readonly List<Component> components = new();
        public readonly Transform transform; public readonly string name;
        public readonly List<GameObject> Children = new(); private bool enabled = true;
        public bool activeInHierarchy => enabled && (transform.parent?.gameObject.activeInHierarchy ?? true);
        public GameObject(string name, params Type[] types)
        {
            this.name = name; transform = new RectTransform { gameObject = this }; components.Add(transform);
            foreach (var type in types.Where(t => t != typeof(RectTransform))) Add(type);
            All.Add(this);
        }
        private Component Add(Type t)
        {
            var c = (Component)Activator.CreateInstance(t, true); c.gameObject = this; components.Add(c); return c;
        }
        public T AddComponent<T>() where T : Component => (T)Add(typeof(T));
        public T GetComponent<T>() where T : Component => components.OfType<T>().FirstOrDefault();
        public void SetActive(bool value)
        {
            bool was = activeInHierarchy; enabled = value;
            if (was && !activeInHierarchy) DisabledTree();
        }
        private void DisabledTree()
        {
            Invoke("OnDisable"); foreach (var c in Children.ToArray()) if (c.enabled) c.DisabledTree();
        }
        internal void Invoke(string name)
        {
            foreach (var c in components.OfType<MonoBehaviour>())
                c.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(c, null);
        }
    }
    public class Transform : Component
    {
        public Transform parent; public int childCount => gameObject.Children.Count;
        public int GetSiblingIndex() => parent?.gameObject.Children.IndexOf(gameObject) ?? 0;
        public void SetParent(Transform p, bool preserve)
        { parent?.gameObject.Children.Remove(gameObject); parent = p; p?.gameObject.Children.Add(gameObject); }
    }
    public class RectTransform : Transform { public Vector2 anchorMin, anchorMax, offsetMin, offsetMax, sizeDelta, pivot, anchoredPosition; }
    public struct Vector2
    {
        public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new(0,0); public static Vector2 one => new(1,1);
    }
    public class CanvasGroup : Component { public float alpha = 1f; public bool blocksRaycasts = true, interactable = true; }
    public class Color { public static readonly Color white = new(); }
    public static class Time { public static float unscaledTime; }
}
namespace UnityEngine.SceneManagement
{
    public struct Scene { }
    public static class SceneManager
    {
        public static event Action<Scene, Scene> activeSceneChanged;
        public static void Change() => activeSceneChanged?.Invoke(default, default);
        public static int Listeners => activeSceneChanged?.GetInvocationList().Length ?? 0;
    }
}
namespace TMPro
{
    public class TextMeshProUGUI : UnityEngine.Component
    {
        public object font; public float fontSize; public TextAlignmentOptions alignment; public UnityEngine.Color color;
        public bool raycastTarget = true, richText = true; public TextWrappingModes textWrappingMode; public string text;
    }
    public static class TMP_Settings { public static readonly object defaultFontAsset = new(); }
    public enum TextAlignmentOptions { Center }
    public enum TextWrappingModes { Normal }
}
