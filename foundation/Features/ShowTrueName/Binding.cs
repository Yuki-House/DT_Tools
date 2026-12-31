// 作用：注册本人名牌；不绑定原生隐藏或死亡例外。
using System;
using BepInEx.Configuration;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation.Features.ShowTrueName
{
    internal static class Binding
    {
        internal static FeatureBinding Create(ConfigFile config, Action<string> warn)
        {
            var patch = new Patch(warn);
            return new FeatureBinding(new Feature(patch.Attach, patch.Detach),
                config.Bind("ShowTrueName", "Enabled", false, "在普通对局中显示本人当前公开名字"));
        }
    }
}
