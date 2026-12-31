// 作用：显式登记新版功能；不定义业务逻辑或各模块的配置项。
using System;
using BepInEx.Configuration;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation
{
    internal static class FeatureManifest
    {
        internal static void Register(FeatureHost host, ConfigFile config, Action<string> warn)
        {
            host.Add(Features.AlwaysShowPing.Binding.Create(config, warn));
            host.Add(Features.ChatHistory.Binding.Create(config, warn));
            host.Add(Features.LobbyScreenVideo.Binding.Create(config, warn));
            host.Add(Features.TypewriterFloat.Binding.Create(config, warn));
            host.Add(Features.TabletQol.Binding.Create(config, warn));
            host.Add(Features.StageMusic.Binding.Create(config, warn));
            host.Add(Features.MatchStats.Binding.Create(config, warn));
            host.Add(Features.ShowTrueName.Binding.Create(config, warn));
        }
    }
}
