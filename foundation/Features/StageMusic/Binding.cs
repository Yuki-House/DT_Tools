// 作用：绑定原有公开阶段音乐配置；不实现媒体加载和游戏事件处理。
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation.Features.StageMusic
{
    internal static class Binding
    {
        private const string Section = "StageMusic";

        internal static FeatureBinding Create(ConfigFile config, Action<string> warn)
        {
            var enabled = config.Bind(Section, "Enabled", false, "公开阶段本机背景音乐");
            var source = config.Bind(Section, "Source", TrackSource.Http, "曲目来源");
            var tracks = new Dictionary<Stage, Func<Track>>();
            Add(Stage.Lobby, "Lobby");
            Add(Stage.PickCharacter, "PickCharacter");
            Add(Stage.Survive, "Survive");
            Add(Stage.Detective, "Detect");
            Add(Stage.Trial, "Trial");
            Add(Stage.Victory, "Victory");
            Add(Stage.Discuss, "Discuss");
            Add(Stage.VotePhase, "VotePhase");
            Add(Stage.VoteResult, "VoteResult");
            Add(Stage.Replay, "Replay");
            return new FeatureBinding(new Feature(stage => tracks[stage](), warn), enabled);

            void Add(Stage stage, string name)
            {
                var track = config.Bind(Section, name + "Track", "", "曲目文件或链接；留空不播放");
                var volume = config.Bind(Section, name + "Volume", 1f,
                    new ConfigDescription("曲目音量", new AcceptableValueRange<float>(0f, 1f)));
                var seconds = config.Bind(Section, name + "MaxSeconds", -1,
                    new ConfigDescription("播放时长上限（秒）；-1 或 0 不限", new AcceptableValueRange<int>(-1, 600)));
                tracks.Add(stage, () => new Track(source.Value, track.Value, volume.Value, seconds.Value));
            }
        }
    }
}
