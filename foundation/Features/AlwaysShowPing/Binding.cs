// 作用：绑定延迟常显的本地配置；不读取游戏或创建显示控件。
using System;
using BepInEx.Configuration;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation.Features.AlwaysShowPing
{
    internal static class Binding
    {
        internal static FeatureBinding Create(ConfigFile config, Action<string> warn)
        {
            var enabled = config.Bind("AlwaysShowPing", "Enabled", false, "延迟常显");
            var interval = config.Bind("AlwaysShowPing", "RefreshInterval", 1f,
                new ConfigDescription("刷新间隔（秒）", new AcceptableValueRange<float>(0.2f, 5f)));
            return new FeatureBinding(new Feature(() => interval.Value, warn), enabled);
        }
    }
}
