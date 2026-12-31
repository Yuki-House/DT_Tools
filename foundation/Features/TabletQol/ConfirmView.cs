// 作用：绘制可取消的本机确认栏；只预览当前窗口已显示的所选线索，不负责提交。
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DT_Tools.Foundation.Features.TabletQol
{
    internal sealed class ConfirmView : IDisposable
    {
        private GameObject root;
        internal ConfirmView(RectTransform parent, UI_ClueSubItem cell, Settings options, Action confirm, Action cancel)
        {
            try
            {
                var rt = Box("DT_ClueConfirm", parent);
                root = rt.gameObject;
                Full(rt);
                var dim = rt.gameObject.AddComponent<Image>();
                dim.color = new Color(0, 0, 0, options.DimAlpha);
                Click(rt, cancel);
                var panel = Box("确认", rt);
                float width = Mathf.Min((parent.rect.width > 1 ? parent.rect.width : 875) * .8f, 700), height = 155;
                var panelImage = panel.gameObject.AddComponent<Image>();
                if (!ColorUtility.TryParseHtmlString(options.PanelColorHex, out var color)) color = new Color(.133f, .188f, .247f);
                color.a = options.PanelAlpha;
                panelImage.color = color;
                // 面板自身截住空白点击，不冒泡到遮罩的取消按钮。
                Click(panel, () => { });
                var font = cell == null ? null : cell.GetComponentInChildren<TMP_Text>(true)?.font;
                if (options.ConfirmShowCard && cell != null)
                {
                    UI_ClueSubItem preview = null;
                    try
                    {
                        preview = Managers.UI.MakeSubItem<UI_ClueSubItem>(panel);
                        preview.SetInfo(cell.Clue);
                        foreach (var g in preview.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
                        var card = (RectTransform)preview.transform;
                        LayoutRebuilder.ForceRebuildLayoutImmediate(card);
                        var scale = Mathf.Min(1, Mathf.Max(1, width - 32) / Mathf.Max(1, card.rect.width), Mathf.Max(1, parent.rect.height * .45f) / Mathf.Max(1, card.rect.height));
                        card.localScale = Vector3.one * scale;
                        card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, 1);
                        card.anchoredPosition = new Vector2(0, -74);
                        height += card.rect.height * scale;
                    }
                    catch (Exception)
                    {
                        // 预览资源不可用时保留确认、取消入口。
                        if (preview != null) { preview.gameObject.SetActive(false); Object.Destroy(preview.gameObject); }
                    }
                }
                panel.sizeDelta = new Vector2(width, height);
                var title = Box("提示", panel);
                title.anchorMin = new Vector2(0, 1); title.anchorMax = Vector2.one; title.pivot = new Vector2(.5f, 1);
                title.sizeDelta = new Vector2(-16, 70); title.anchoredPosition = Vector2.zero;
                Text(title, "确认提交该线索？\n提交后不可撤回", font, 23);
                Button(panel, "确认提交", .26f, options.ButtonAlpha, font, confirm);
                Button(panel, "取消", .74f, options.ButtonAlpha, font, cancel);
                rt.SetAsLastSibling();
            }
            catch { Dispose(); throw; }
        }
        private static RectTransform Box(string name, Transform parent)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            return rt;
        }
        private static void Full(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        }
        private static void Text(RectTransform rect, string text, TMP_FontAsset font, float size)
        {
            var t = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text; t.fontSize = size; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
        }
        private static void Click(RectTransform rect, Action action)
        {
            var b = rect.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None }; b.onClick.AddListener(() => action());
        }
        private static void Button(RectTransform panel, string text, float x, float alpha, TMP_FontAsset font, Action action)
        {
            var b = Box(text, panel); b.anchorMin = new Vector2(x - .205f, 0); b.anchorMax = new Vector2(x + .205f, 0);
            b.pivot = new Vector2(.5f, 0); b.sizeDelta = new Vector2(0, 49); b.anchoredPosition = new Vector2(0, 13);
            var image = b.gameObject.AddComponent<Image>(); image.color = new Color(.29f, .38f, .48f, alpha);
            Click(b, action); var label = Box("文字", b); Full(label); Text(label, text, font, 20);
        }
        public void Dispose()
        {
            if (root != null) { root.SetActive(false); Object.Destroy(root); root = null; }
        }
    }
}
