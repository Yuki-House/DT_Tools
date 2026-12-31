// 作用：为原生列表持有一条可释放的滚动条；不替换已有滚动条或调整滚动轴。
using System;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DT_Tools.Foundation.Features.TabletQol
{
    internal sealed class ScrollbarLease : IDisposable
    {
        private readonly ScrollRect scroll;
        private readonly bool vertical;
        private readonly ScrollRect.ScrollbarVisibility oldVisibility;
        private readonly float oldSpacing;
        private GameObject root;
        private Scrollbar bar;

        private Image track;
        private int width = -1, offset = -1;
        private bool paging, permanent;

        internal sealed class Target : IDisposable
        {
            internal ScrollRect Scroll { get; }
            private readonly bool chat;
            private ScrollbarLease lease;

            internal Target(ScrollRect scroll, bool chat) { Scroll = scroll; this.chat = chat; }
            internal void Refresh(Settings options)
            {
                bool enabled = Scroll != null && (Scroll.vertical || Scroll.horizontal) && options.Scrollbar &&
                    (chat ? options.ScrollbarChat : options.ScrollbarClue);
                if (lease != null && (!enabled || !lease.OwnsActiveAxis()))
                    Dispose();
                if (!enabled) return;
                if (lease != null) { lease.SetStyle(options); return; }
                if (Scroll.horizontalScrollbar == null && Scroll.verticalScrollbar == null)
                    lease = new ScrollbarLease(Scroll, options);
            }
            public void Dispose() { lease?.Dispose(); lease = null; }
        }

        private bool OwnsActiveAxis() => root != null && vertical == scroll.vertical &&
            ReferenceEquals(vertical ? scroll.verticalScrollbar : scroll.horizontalScrollbar, bar);


        private ScrollbarLease(ScrollRect scroll, Settings options)
        {
            this.scroll = scroll;
            vertical = scroll.vertical;
            oldVisibility = vertical ? scroll.verticalScrollbarVisibility : scroll.horizontalScrollbarVisibility;
            oldSpacing = vertical ? scroll.verticalScrollbarSpacing : scroll.horizontalScrollbarSpacing;
            try
            {
                root = new GameObject("DT_TabletScrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
                var rt = (RectTransform)root.transform;
                rt.SetParent(scroll.viewport != null ? scroll.viewport : scroll.transform, false);
                rt.anchorMin = vertical ? Vector2.right : Vector2.zero;
                rt.anchorMax = vertical ? Vector2.one : Vector2.right;
                rt.pivot = vertical ? new Vector2(1, .5f) : new Vector2(.5f, 0);
                track = root.GetComponent<Image>();
                track.color = new Color(1, 1, 1, .1f);
                var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
                var hrt = (RectTransform)handle.transform;
                hrt.SetParent(rt, false);
                hrt.anchorMin = Vector2.zero; hrt.anchorMax = Vector2.one;
                hrt.offsetMin = Vector2.one; hrt.offsetMax = -Vector2.one;
                var image = handle.GetComponent<Image>();
                image.color = new Color(1, 1, 1, .45f);
                bar = root.GetComponent<Scrollbar>();
                bar.handleRect = hrt; bar.targetGraphic = image;
                bar.direction = vertical ? Scrollbar.Direction.BottomToTop : Scrollbar.Direction.LeftToRight;
                bar.navigation = new Navigation { mode = Navigation.Mode.None };
                if (vertical) { scroll.verticalScrollbar = bar; scroll.verticalScrollbarSpacing = 2; }
                else { scroll.horizontalScrollbar = bar; scroll.horizontalScrollbarSpacing = 2; }
                SetStyle(options);
            }
            catch { Dispose(); throw; }
        }

        private void SetStyle(Settings options)
        {
            if (width == options.BarWidth && offset == options.BarOffset &&
                paging == options.BarTrackClickPages && permanent == options.BarAlwaysVisible) return;
            var rt = (RectTransform)root.transform;
            rt.sizeDelta = vertical ? new Vector2(options.BarWidth, 0) : new Vector2(0, options.BarWidth);
            rt.anchoredPosition = vertical ? new Vector2(-options.BarOffset, 0) : new Vector2(0, options.BarOffset);
            track.raycastTarget = options.BarTrackClickPages;
            var visibility = options.BarAlwaysVisible ? ScrollRect.ScrollbarVisibility.Permanent : ScrollRect.ScrollbarVisibility.AutoHide;
            if (vertical) scroll.verticalScrollbarVisibility = visibility; else scroll.horizontalScrollbarVisibility = visibility;
            width = options.BarWidth; offset = options.BarOffset;
            paging = options.BarTrackClickPages; permanent = options.BarAlwaysVisible;
        }

        public void Dispose()
        {
            if (scroll != null && !ReferenceEquals(bar, null))
            {
                if (vertical && ReferenceEquals(scroll.verticalScrollbar, bar)) { scroll.verticalScrollbar = null; scroll.verticalScrollbarVisibility = oldVisibility; scroll.verticalScrollbarSpacing = oldSpacing; }
                if (!vertical && ReferenceEquals(scroll.horizontalScrollbar, bar)) { scroll.horizontalScrollbar = null; scroll.horizontalScrollbarVisibility = oldVisibility; scroll.horizontalScrollbarSpacing = oldSpacing; }
            }
            if (root != null) { root.SetActive(false); Object.Destroy(root); }
            root = null; bar = null;
        }
    }
}
