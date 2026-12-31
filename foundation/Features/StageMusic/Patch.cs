// 作用：从当前原生场景识别已经展示的公开阶段；不修改阶段、输入或原生音频。
using System;
using System.Reflection;
using HarmonyLib;
using Protocol;
using UnityEngine;

namespace DT_Tools.Foundation.Features.StageMusic
{
    internal sealed class Patch
    {
        private const string PatchId = "dt.tools.foundation.stagemusic";
        private static Patch active;
        private readonly Playback playback = new Playback();
        private readonly Func<Stage, Track> tracks;
        private readonly Action<string> warn;
        private readonly Func<string, float, int, IMusicSession> open;
        private Harmony harmony;
        private MethodInfo lobbyUpdate, gameUpdate;
        private UI_Scene owner;
        private bool warned;

        internal Patch(Func<Stage, Track> tracks, Action<string> warn)
        {
            this.tracks = tracks ?? throw new ArgumentNullException(nameof(tracks));
            this.warn = warn ?? throw new ArgumentNullException(nameof(warn));
            open = Open;
        }

        internal void Attach()
        {
            if (ReferenceEquals(active, this)) return;
            if (active != null || harmony != null) throw new InvalidOperationException("阶段音乐补丁已被占用。");
            lobbyUpdate = FindUpdate(typeof(UI_LobbyScene));
            gameUpdate = FindUpdate(typeof(UI_GameScene));
            harmony = new Harmony(PatchId);
            harmony.Patch(lobbyUpdate, postfix: new HarmonyMethod(typeof(Patch), nameof(AfterSceneUpdate)));
            harmony.Patch(gameUpdate, postfix: new HarmonyMethod(typeof(Patch), nameof(AfterSceneUpdate)));
            active = this;
        }

        private static MethodInfo FindUpdate(Type type)
        {
            var method = AccessTools.DeclaredMethod(type, "Update", Type.EmptyTypes);
            if (method == null || method.IsStatic || method.ReturnType != typeof(void))
                throw new MissingMemberException("当前游戏缺少兼容的阶段界面：" + type.Name);
            return method;
        }

        private static void AfterSceneUpdate(UI_Scene __instance) => active?.Refresh(__instance);

        private void Refresh(UI_Scene scene)
        {
            try
            {
                if (scene == null || !scene.isActiveAndEnabled || Managers.UI?.SceneUI != scene) return;
                owner = scene;
                playback.Refresh(scene, VisibleStage(scene), tracks, open);
                warned = false;
            }
            catch (Exception ex)
            {
                if (!warned)
                {
                    warned = true;
                    Log("阶段音乐暂不可用：" + ex.GetType().Name);
                }
            }
        }

        private static Stage? VisibleStage(UI_Scene scene)
        {
            if (scene is UI_LobbyScene) return Stage.Lobby;
            if (!(scene is UI_GameScene game) || Managers.Game == null) return null;
            switch (Managers.Game.State)
            {
                case EGameState.Lobby: return Stage.Lobby;
                case EGameState.PickCharacter: return Stage.PickCharacter;
                case EGameState.Survive: return Stage.Survive;
                case EGameState.Detective: return Stage.Detective;
                case EGameState.TotalResult: return Stage.Victory;
                case EGameState.Trial:
                    var trial = game.TrialUI;
                    if (trial != null && trial.isActiveAndEnabled)
                    {
                        switch (trial.State)
                        {
                            case ETrialState.Discuss: return Stage.Discuss;
                            case ETrialState.VotePhase: return Stage.VotePhase;
                            case ETrialState.VoteResult: return Stage.VoteResult;
                            case ETrialState.Replay: return Stage.Replay;
                        }
                    }
                    return Stage.Trial;
                default: return null;
            }
        }

        private IMusicSession Open(string uri, float volume, int seconds) =>
            GameView.Create(owner.transform, uri, volume, seconds, Log);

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
                    harmony.Unpatch(lobbyUpdate, HarmonyPatchType.Postfix, PatchId);
                    harmony.Unpatch(gameUpdate, HarmonyPatchType.Postfix, PatchId);
                    harmony = null;
                }
            }
            finally
            {
                playback.Dispose();
                owner = null;
                warned = false;
            }
        }
    }
}
