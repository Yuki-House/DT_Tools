// 作用：只声明本功能的开关，不向其他功能公开实现。
using System;
using BepInEx.Configuration;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation.Features.TypewriterFloat
{
    internal static class Binding
    {
        internal static FeatureBinding Create(ConfigFile config, Action<string> warn) =>
            new FeatureBinding(new Feature(warn),
                config.Bind("TypewriterFloat", "Enabled", false, "在已打开的打字机中匿名浮显实时公开消息"));
    }
}
