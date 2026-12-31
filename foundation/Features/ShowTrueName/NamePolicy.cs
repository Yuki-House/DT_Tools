// 作用：仅接纳已登录账号本人的普通选中角色；回放、观战、隐藏和死亡均不显示。
using System;

namespace DT_Tools.Foundation.Features.ShowTrueName
{
    internal static class NamePolicy
    {
        internal static bool Owns(bool online, ulong steamId, string login, string actor, bool same, int selected, int local)
            => online && steamId != 0 && same && selected >= 0 && selected == local &&
               !string.IsNullOrWhiteSpace(login) && string.Equals(login, actor, StringComparison.Ordinal);

        internal static bool Eligible(bool match, bool alive, bool observer, bool replay, bool solo)
            => match && alive && !observer && !replay && !solo;

        internal static bool Visible(bool eligible, bool hidden, bool nativeVisible, bool effectsVisible,
            bool cutscene, bool bodyVisible, bool ownCamera)
            => eligible && !hidden && !nativeVisible && effectsVisible && !cutscene && bodyVisible && ownCamera;
    }
}
