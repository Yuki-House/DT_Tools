// 作用：仅模拟滚动条使用的 UI 属性与生命周期；不模拟 Unity 渲染。
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    internal class Object
    {
        internal bool Destroyed;
        public static void Destroy(Object item) => item.Destroyed = true;
    }
    internal class Component : Object
    {
        public GameObject gameObject;
        public Transform transform => gameObject.transform;
    }
    internal class Transform : Component { public void SetParent(Transform parent, bool keep) { } }
    internal class RectTransform : Transform
    {
        public Vector2 anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition, offsetMin, offsetMax;
    }
    internal readonly record struct Vector2(float x, float y)
    {
        public static Vector2 right => new(1,0);
        public static Vector2 zero => new(0,0);
        public static Vector2 one => new(1,1);
        public static Vector2 operator -(Vector2 p) => new(-p.x,-p.y);
    }
    internal struct Color { public Color(float a, float b, float c, float d) { } }
    internal class GameObject : Object
    {
        private readonly Dictionary<Type, Component> items = new();
        public readonly Transform transform;
        public GameObject(string name, params Type[] types)
        {
            foreach (var type in types)
            {
                var item = (Component)Activator.CreateInstance(type);
                item.gameObject = this;
                items.Add(type, item);
                if (item is Transform tr) transform = tr;
            }
        }
        public void SetActive(bool value) { }
        public T GetComponent<T>() where T : Component => (T)items[typeof(T)];
    }
}
namespace UnityEngine.UI
{
    using UnityEngine;
    internal class Image : Component { public Color color; public bool raycastTarget = true; }
    internal struct Navigation { public enum Mode { None } public Mode mode; }
    internal class Scrollbar : Component
    {
        public enum Direction { BottomToTop, LeftToRight }
        public Direction direction;
        public Navigation navigation;
        public Image targetGraphic;
        public RectTransform handleRect;
    }
    internal class ScrollRect : Component
    {
        public enum ScrollbarVisibility { Permanent, AutoHide }
        public RectTransform viewport { get; set; }
        public bool vertical, horizontal;
        public Scrollbar verticalScrollbar, horizontalScrollbar;
        public ScrollbarVisibility verticalScrollbarVisibility, horizontalScrollbarVisibility;
        public float verticalScrollbarSpacing, horizontalScrollbarSpacing;
    }
}
