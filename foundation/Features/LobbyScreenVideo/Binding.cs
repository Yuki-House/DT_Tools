// 作用：声明大厅本机视频的配置默认值和绑定；不执行播放操作。
using System;
using BepInEx.Configuration;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation.Features.LobbyScreenVideo
{
    internal static class Binding
    {
        internal static FeatureBinding Create(ConfigFile config, Action<string> warn)
        {
            const string section = "LobbyScreenVideo";
            var enabled = config.Bind(section, "Enabled", false, "大厅本机视频");
            var track = config.Bind(section, "VideoTrack", "", "视频链接或本机文件绝对路径；留空显示原版屏幕");
            var loop = config.Bind(section, "Loop", true, "循环播放");
            var volume = config.Bind(section, "Volume", 0.8f,
                new ConfigDescription("视频音量", new AcceptableValueRange<float>(0f, 1f)));
            return new FeatureBinding(new Feature(() => track.Value, () => loop.Value, () => volume.Value,
                warn), enabled);
        }
    }
}
