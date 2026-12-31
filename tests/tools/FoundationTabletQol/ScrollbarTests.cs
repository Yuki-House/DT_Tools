// 作用：用实际生产 Target 和租约代码验证已打开、复用和外部接管的列表。
using System;
using DT_Tools.Foundation.Features.TabletQol;
using UnityEngine;
using UnityEngine.UI;

internal static class ScrollbarTests
{
    private static void Must(bool value, string message) { if (!value) throw new Exception(message); }
    private static Settings Opt(bool master = true, bool chat = true, bool clue = true, int width = 10, int offset = 0, bool show = true, bool paging = true)
        => new(master, chat, clue, width, offset, show, paging, true, true, .45f, "#22303F", .86f, .85f);

    internal static void Run()
    {
        foreach (bool vertical in new[] { false, true })
        foreach (bool chat in new[] { false, true })
        {
            var scroll = new ScrollRect
            {
                vertical = vertical, horizontal = !vertical, gameObject = new GameObject("list", typeof(RectTransform)),
                horizontalScrollbarSpacing = 17, verticalScrollbarSpacing = 21
            };
            var bound = new ScrollbarLease.Target(scroll, chat);
            Scrollbar Current() => vertical ? scroll.verticalScrollbar : scroll.horizontalScrollbar;
            void Assign(Scrollbar bar) { if (vertical) scroll.verticalScrollbar = bar; else scroll.horizontalScrollbar = bar; }
            bound.Refresh(Opt(master:false)); Must(Current() == null, "关闭时初次打开");
            bound.Refresh(Opt()); var original = Current(); Must(original != null, "已打开的列表启用");
            bound.Refresh(Opt()); Must(Current() == original, "复用不重复创建");
            bound.Refresh(Opt(width:30,offset:4,show:false,paging:false));
            var rect = (RectTransform)original.transform;
            Must(Current() == original && !original.gameObject.Destroyed, "样式就地生效");
            Must((vertical ? rect.sizeDelta.x : rect.sizeDelta.y) == 30, "宽度");
            Must((vertical ? rect.anchoredPosition.x : rect.anchoredPosition.y) == (vertical ? -4 : 4), "偏移");
            Must((vertical ? scroll.verticalScrollbarVisibility : scroll.horizontalScrollbarVisibility) == ScrollRect.ScrollbarVisibility.AutoHide, "自动隐藏");
            Must(!original.gameObject.GetComponent<Image>().raycastTarget, "关闭轨道点击");
            bound.Refresh(Opt()); Must(Current() == original && original.gameObject.GetComponent<Image>().raycastTarget, "恢复默认样式");
            bound.Refresh(Opt(chat:!chat,clue:chat)); Must(original.gameObject.Destroyed && Current() == null, "分列表关闭");
            Must(scroll.horizontalScrollbarSpacing == 17 && scroll.verticalScrollbarSpacing == 21, "恢复原有间距");
            Must((vertical ? scroll.verticalScrollbarVisibility : scroll.horizontalScrollbarVisibility) == ScrollRect.ScrollbarVisibility.Permanent, "恢复原有可见性");
            bound.Refresh(Opt(chat:!chat,clue:chat)); Must(Current() == null, "关闭时复用");
            bound.Refresh(Opt()); var second = Current();
            bound.Refresh(Opt(master:false)); Must(second.gameObject.Destroyed && Current() == null, "总开关关闭");
            bound.Refresh(Opt()); var third = Current(); var foreign = new Scrollbar(); Assign(foreign);
            bound.Refresh(Opt(width:25)); Must(third.gameObject.Destroyed && Current() == foreign, "原生或第三方接管");
            bound.Dispose(); bound.Dispose(); Must(Current() == foreign, "重复关闭不影响外部滚动条");
        }
        Console.WriteLine("平板滚动条：通过（生产 Target/租约 × 模拟 UI；横纵轴及两类列表各验证即时样式、关闭、复用与接管）");
    }
}
