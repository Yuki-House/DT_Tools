// 作用：把已打开窗口收到的新公开消息附着于原生面板；窗口和浮文各自管理自己的资源。
using System;
using TMPro;
using UnityEngine;

namespace DT_Tools.Foundation.Features.TypewriterFloat
{
    internal sealed class GameView : MonoBehaviour
    {
        private VoiceManager source;
        private UI_ChatDevicePopup popup;
        private Action<string> warn;
        private bool retired;

        internal static GameView Open(UI_ChatDevicePopup popup, Action<string> warn)
        {
            var panel = popup.GetPanel();
            if (panel == null || !panel.activeInHierarchy) return null;
            var go = new GameObject("DT_TypewriterFloat", typeof(RectTransform));
            try
            {
                var root = (RectTransform)go.transform;
                root.SetParent(panel.transform, false);
                root.anchorMin = Vector2.zero;
                root.anchorMax = Vector2.one;
                root.offsetMin = root.offsetMax = Vector2.zero;
                var view = go.AddComponent<GameView>();
                view.popup = popup;
                view.warn = warn;
                view.source = Managers.Voice;
                view.source.OnDeviceChatReceived += view.OnPublicMessage;
                return view;
            }
            catch { Destroy(go); throw; }
        }

        internal bool Owns(UI_ChatDevicePopup candidate) => ReferenceEquals(candidate, popup);

        private void OnPublicMessage(VoiceManager.DeviceChatPayload row)
        {
            if (retired) return;
            try
            {
                if (!isActiveAndEnabled || popup == null || !popup.isActiveAndEnabled || popup.IsReadOnly ||
                    Managers.UI.FindOpenInteractUI<UI_ChatDevicePopup>() != popup ||
                    string.IsNullOrWhiteSpace(row.Message) || row.DeviceId == popup.DeviceID) return;
                var game = Managers.Game;
                if (game == null || row.Time < game.SurvivalTime - 3) return;
                FloatBubble.Show(transform, row.Message);
            }
            catch (Exception ex)
            {
                Retire();
                try { warn?.Invoke("本次打字机浮文已停用：" + ex.Message); }
                catch (Exception) { }
            }
        }

        // OnDisable 处理原生面板隐藏或销毁；Destroy 延迟到帧末，先解绑并隐藏。
        internal void Retire()
        {
            if (retired) return;
            retired = true;
            if (source != null) source.OnDeviceChatReceived -= OnPublicMessage;
            source = null;
            popup = null;
            if (gameObject.activeInHierarchy) gameObject.SetActive(false);
            Destroy(gameObject);
        }
        private void OnDisable() => Retire();
    }

    internal sealed class FloatBubble : MonoBehaviour
    {
        private RectTransform rect;
        private CanvasGroup group;
        private float start;

        internal static void Show(Transform parent, string message)
        {
            int slot = parent.childCount;
            var go = new GameObject("DT_TypewriterFloatBubble", typeof(RectTransform), typeof(CanvasGroup));
            try
            {
                var rect = (RectTransform)go.transform;
                rect.SetParent(parent, false);
                rect.sizeDelta = new Vector2(760f, 120f);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0f);
                var group = go.GetComponent<CanvasGroup>();
                group.blocksRaycasts = group.interactable = false;
                var label = go.AddComponent<TextMeshProUGUI>();
                label.font = TMP_Settings.defaultFontAsset;
                label.fontSize = 30f;
                label.alignment = TextAlignmentOptions.Center;
                label.color = Color.white;
                label.raycastTarget = false;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.richText = false;
                label.text = message;
                var bubble = go.AddComponent<FloatBubble>();
                bubble.rect = rect;
                bubble.group = group;
                rect.anchoredPosition = new Vector2(0f, 220f + slot * 96f);
                bubble.start = Time.unscaledTime;
            }
            catch { Destroy(go); throw; }
        }

        private void Update()
        {
            float age = Time.unscaledTime - start;
            if (age >= BubbleTiming.Duration) { Destroy(gameObject); return; }
            rect.anchoredPosition = new Vector2(0f, 220f + rect.GetSiblingIndex() * 96f + BubbleTiming.Rise(age));
            group.alpha = BubbleTiming.Alpha(age);
        }
    }
}
