// 作用：声明聊天历史的本地配置并构造独立功能实例；不处理聊天输入。
using System;
using BepInEx.Configuration;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation.Features.ChatHistory
{
    internal static class Binding
    {
        internal static FeatureBinding Create(ConfigFile config, Action<string> warn)
        {
            var enabled = config.Bind("ChatHistory", "Enabled", false, "聊天历史导航");
            var chatBar = config.Bind("ChatHistory", "ChatBar", true, "普通聊天栏支持方向键回填历史");
            var tablet = config.Bind("ChatHistory", "Tablet", true, "庭审聊天栏支持方向键回填历史");
            var typewriter = config.Bind("ChatHistory", "Typewriter", true, "对讲机支持方向键回填历史");
            var capacity = config.Bind("ChatHistory", "MaxHistory", 50,
                new ConfigDescription("各频道历史条数", new AcceptableValueRange<int>(10, 500)));
            return new FeatureBinding(new Feature(() => chatBar.Value, () => tablet.Value,
                () => typewriter.Value, () => capacity.Value, warn), enabled);
        }
    }
}
