// 作用：在本人名牌的原生位置绘制公开姓名白字；不修改名牌、角色、颜色或可见性。
using System;
using Protocol;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DT_Tools.Foundation.Features.ShowTrueName
{
    internal sealed class GameView : MonoBehaviour
    {
        private MyPlayer owner;
        private RectTransform anchor, frame;
        private TMP_Text template;
        private TextMeshProUGUI label;
        private Canvas canvas;
        private Camera camera;
        private FollowCamera follow;
        private ulong account;

        internal static GameView Create(PlayerManager players, int id)
        {
            var me = players?.MyPlayer;
            var steam = Managers.Steam;
            if (me == null || me.PublicInfo == null || steam == null || !steam.IsInitialized ||
                !NamePolicy.Owns(steam.IsLoggedIn(), steam.GetSteamID64(), steam.GetUserID(), me.AccountID,
                    ReferenceEquals(me, players.TargetPlayer), id, me.PublicInfo.PlayerId) ||
                !Session(me)) return null;
            var tag = me.NameTag;
            var text = tag != null ? tag.NameText : null;
            if (text == null || text.font == null || !(tag.transform is RectTransform native) || native.parent == null) return null;
            var nativeCanvas = tag.GetComponent<Canvas>();
            if (nativeCanvas == null) return null;
            var go = new GameObject("DT_OwnName", typeof(RectTransform), typeof(Canvas));
            try
            {
                go.layer = tag.gameObject.layer;
                var view = go.AddComponent<GameView>();
                view.owner = me; view.account = steam.GetSteamID64(); view.anchor = native; view.template = text;
                view.frame = (RectTransform)go.transform;
                view.frame.SetParent(native.parent, false);
                view.canvas = go.GetComponent<Canvas>();
                view.canvas.enabled = false;
                view.canvas.renderMode = RenderMode.WorldSpace;
                view.canvas.worldCamera = nativeCanvas.worldCamera;
                view.canvas.sortingLayerID = nativeCanvas.sortingLayerID;
                view.canvas.sortingOrder = nativeCanvas.sortingOrder;
                var line = new GameObject("Name", typeof(RectTransform));
                line.layer = go.layer;
                line.transform.SetParent(view.frame, false);
                var rt = (RectTransform)line.transform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                view.label = line.AddComponent<TextMeshProUGUI>();
                view.label.font = text.font;
                view.label.fontSharedMaterial = text.fontSharedMaterial;
                view.label.fontSize = text.fontSize;
                view.label.alignment = TextAlignmentOptions.Center;
                view.label.color = Color.white;
                view.label.richText = false; view.label.raycastTarget = false;
                return view;
            }
            catch { go.SetActive(false); Object.Destroy(go); throw; }
        }

        private static bool Session(MyPlayer me)
        {
            var game = Managers.Game; var network = Managers.Network; var record = Managers.Record;
            if (game == null || network == null || record == null) return false;
            var state = game.State;
            bool match = state == EGameState.Survive || state == EGameState.Detective || state == EGameState.Trial;
            return NamePolicy.Eligible(match, game.IsAlive, game.IsSpectator || me.IsSpectator, record.IsPlaying, network.IsSoloLab);
        }

        private bool Ordinary(MyPlayer me, bool nativeVisible)
        {
            if (!Session(me)) return false;
            var game = Managers.Game; var ui = Managers.UI;
            if (ui == null || game == null) return false;
            var current = Camera.main;
            if (camera != current || follow == null)
            {
                camera = current;
                follow = current != null ? current.GetComponent<FollowCamera>() : null;
            }
            bool ownCamera = ReferenceEquals(game.CameraTarget, me) && follow != null &&
                ReferenceEquals(follow.Target, me.transform) && !follow.IsFixed;
            bool hidden = me.IsNameTagForceHidden || me.IsExecutedHidden || me.IsPresenceSilhouette || me.IsDummy ||
                (me.State != EPlayerState.Idle && me.State != EPlayerState.Run) || StreamerMode.HideIdentity;
            bool effectsVisible = me.Emotion != null && me.Emotion.gameObject.activeInHierarchy;
            bool bodyVisible = me.Collider != null && !me.Collider.isTrigger;
            bool cutscene = ui.IsCutscene || ui.IsPlayingBlockingCutscene || !game.CanControl;
            return NamePolicy.Visible(true, hidden, nativeVisible, effectsVisible, cutscene, bodyVisible, ownCamera);
        }

        private void LateUpdate()
        {
            if (canvas == null) return;
            var players = Managers.Player; var steam = Managers.Steam;
            if (owner == null || anchor == null || template == null || players == null || steam == null ||
                !ReferenceEquals(players.MyPlayer, owner) || !ReferenceEquals(players.TargetPlayer, owner) ||
                !steam.IsInitialized || !steam.IsLoggedIn() || account != steam.GetSteamID64()) { Release(); return; }
            if (!Ordinary(owner, anchor.gameObject.activeSelf))
            { if (canvas.enabled) canvas.enabled = false; return; }
            if (frame.localPosition != anchor.localPosition) frame.localPosition = anchor.localPosition;
            if (frame.localRotation != anchor.localRotation) frame.localRotation = anchor.localRotation;
            if (frame.sizeDelta != anchor.rect.size) frame.sizeDelta = anchor.rect.size;
            var scale = anchor.localScale;
            scale.x = Mathf.Abs(scale.x) * (frame.parent.lossyScale.x < 0 ? -1f : 1f);
            if (frame.localScale != scale) frame.localScale = scale;
            if (label.text != template.text) label.text = template.text;
            if (!canvas.enabled) canvas.enabled = true;
        }

        internal void Release() { enabled = false; gameObject.SetActive(false); Object.Destroy(gameObject); }
    }
}
