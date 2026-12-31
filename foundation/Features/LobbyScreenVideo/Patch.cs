// 作用：连接原版大厅记分板生命周期与本地播放器；不改动原版回调行为。
using System;
using System.Reflection;
using HarmonyLib;
using Protocol;
using UnityEngine;

namespace DT_Tools.Foundation.Features.LobbyScreenVideo
{
    internal sealed class Patch
    {
        private const string PatchId = "dt.tools.foundation.lobbyscreenvideo";
        private static Patch active;
        private readonly Func<string> track;
        private readonly Func<bool> loop;
        private readonly Func<float> volume;
        private readonly Action<string> warn;
        private readonly Playback playback;
        private readonly Func<string, bool, float, IMediaSession> open;
        private Harmony harmony;
        private MethodInfo target, getObject;
        private UI_ScoreBoard board;
        private RectTransform content;
        private double retryAt, resolveAt;
        private bool warned;

        internal Patch(Func<string> track, Func<bool> loop, Func<float> volume, Action<string> warn)
        {
            this.track = track ?? throw new ArgumentNullException(nameof(track));
            this.loop = loop ?? throw new ArgumentNullException(nameof(loop));
            this.volume = volume ?? throw new ArgumentNullException(nameof(volume));
            this.warn = warn ?? throw new ArgumentNullException(nameof(warn));
            playback = new Playback(Log);
            open = Open;
        }

        internal void Attach()
        {
            if (ReferenceEquals(active, this)) return;
            if (active != null || harmony != null) throw new InvalidOperationException("大厅视频补丁已被占用。");
            target = AccessTools.DeclaredMethod(typeof(UI_ScoreBoard), "Update", Type.EmptyTypes);
            getObject = AccessTools.DeclaredMethod(typeof(UI_Base), "GetObject", new[] { typeof(int) });
            if (target == null || target.IsStatic || target.ReturnType != typeof(void) ||
                getObject == null || getObject.IsStatic || getObject.ReturnType != typeof(GameObject))
                throw new MissingMemberException("当前游戏缺少兼容的大厅屏幕接口。");
            harmony = new Harmony(PatchId);
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(Patch), nameof(AfterScoreboardUpdate)));
            active = this;
        }

        private static void AfterScoreboardUpdate(UI_ScoreBoard __instance) => active?.Tick(__instance);

        private void Tick(UI_ScoreBoard instance)
        {
            double now = Time.unscaledTimeAsDouble;
            try
            {
                if (Managers.Game == null || Managers.Game.State != EGameState.Lobby)
                {
                    playback.Dispose();
                    board = null;
                    content = null;
                    retryAt = resolveAt = 0d;
                    return;
                }
                var current = Managers.Map?.GetWorldUI<UI_ScoreBoard>();
                if (current == null)
                {
                    playback.Dispose();
                    board = null;
                    content = null;
                    return;
                }
                if (current != instance) return;
                if (now < retryAt) return;
                string source = track();
                if (string.IsNullOrWhiteSpace(source))
                {
                    playback.Dispose();
                    return;
                }
                if (!ReferenceEquals(board, current))
                {
                    playback.Dispose();
                    board = current;
                    content = null;
                    resolveAt = 0d;
                    warned = false;
                }
                if (content == null && now >= resolveAt)
                {
                    resolveAt = now + 1d;
                    // UI_ScoreBoard.GameObjects.Content = 0，由原版 Init 绑定。
                    var root = getObject.Invoke(board, new object[] { 0 }) as GameObject;
                    if (root != null && root.name == "Content") content = root.transform as RectTransform;
                }
                playback.Refresh(content != null && content.gameObject.activeInHierarchy ? content : null,
                    source, loop(), volume(), open, now);
            }
            catch (Exception ex)
            {
                retryAt = now + 1d;
                try { playback.Abort(); }
                catch (Exception) { }
                if (!warned)
                {
                    warned = true;
                    Log("大厅视频暂不可用：" + ex.GetType().Name);
                }
            }
        }

        private IMediaSession Open(string uri, bool repeat, float level) => GameView.Create(content, uri, repeat, level, Log);

        private void Log(string message)
        {
            try { warn(message); }
            catch (Exception) { }
        }

        internal void Detach()
        {
            if (ReferenceEquals(active, this)) active = null;
            try
            {
                if (harmony != null)
                {
                    harmony.Unpatch(target, HarmonyPatchType.Postfix, PatchId);
                    harmony = null;
                }
            }
            finally
            {
                playback.Dispose();
                board = null;
                content = null;
                retryAt = resolveAt = 0d;
                warned = false;
            }
        }
    }
}
