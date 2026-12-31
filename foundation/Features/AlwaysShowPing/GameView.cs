// 作用：展示游戏已有的延迟值；仅读取原控件样式，独立创建与回收本地文字。
using System.Globalization;
using Protocol;
using TMPro;
using UnityEngine;

namespace DT_Tools.Foundation.Features.AlwaysShowPing
{
    internal sealed class GameView : IPingView
    {
        private readonly UI_GameScene scene;
        private readonly UI_PingIndicator original;
        private TMP_Text template;
        private GameObject owned;
        private TextMeshProUGUI label;
        private int shown = int.MinValue;

        internal GameView(UI_GameScene scene, UI_PingIndicator original)
        {
            this.scene = scene;
            this.original = original;
        }

        internal bool Matches(UI_GameScene owner, UI_PingIndicator indicator) =>
            ReferenceEquals(scene, owner) && ReferenceEquals(original, indicator);

        public bool IsNeeded => scene != null && original != null &&
            !original.gameObject.activeInHierarchy &&
            Managers.Game != null && Managers.Game.State != EGameState.Lobby;

        public bool TryRead(out int milliseconds)
        {
            milliseconds = -1;
            if (template == null) template = original.GetComponentInChildren<TMP_Text>(true);
            if (template == null || template.font == null) return false;
            var host = Managers.Host;
            if (host != null && host.IsHost)
            {
                var players = Managers.Player;
                if (players == null) return false;
                milliseconds = players.GetAverageGuestPing();
            }
            else
            {
                var network = Managers.Network;
                if (network == null) return false;
                milliseconds = network.GetHostPingMs();
            }
            return true;
        }

        public void Show(int milliseconds)
        {
            if (owned == null)
            {
                owned = new GameObject("DT_Tools.Foundation.AlwaysShowPing", typeof(RectTransform));
                owned.SetActive(false);
                owned.layer = original.gameObject.layer;
                var rect = (RectTransform)owned.transform;
                rect.SetParent(scene.transform, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
                rect.anchoredPosition = new Vector2(-12f, 12f);
                float size = Mathf.Max(1f, template.fontSize);
                rect.sizeDelta = new Vector2(size * 6f, size * 2f);
                label = owned.AddComponent<TextMeshProUGUI>();
                label.raycastTarget = false;
                label.font = template.font;
                label.fontSharedMaterial = template.fontSharedMaterial;
                label.fontSize = size;
                label.color = Color.white;
                label.alignment = TextAlignmentOptions.BottomRight;
                shown = int.MinValue;
            }
            int value = Mathf.Clamp(milliseconds, -1, 999);
            if (value != shown)
            {
                label.text = value < 0 ? "--" :
                    value.ToString(CultureInfo.InvariantCulture) + "<size=70%>ms</size>";
                shown = value;
            }
            if (!owned.activeSelf) owned.SetActive(true);
        }

        public void Hide()
        {
            if (owned != null) owned.SetActive(false);
        }

        public void Dispose()
        {
            if (owned != null)
            {
                // Destroy 在帧末生效，先隐藏以免同帧再次启用时短暂重叠。
                try { Hide(); }
                finally { Object.Destroy(owned); }
            }
            owned = null;
            label = null;
            template = null;
        }
    }
}
