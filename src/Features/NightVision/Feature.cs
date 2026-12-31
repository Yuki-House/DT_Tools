// 作用：声明夜视仪功能、配置项与启用状态；不实现补丁与运行时逻辑。
using DT_Tools.Core.Attributes;

namespace DT_Tools.Features.NightVision
{
    [PatchFeature(
        "夜视仪：关闭 0.2.6 世界光照氛围（WorldLighting.Active）——雨夜暗色遮罩、黑暗区域的人物/尸体剪影（PresenceSilhouette）、侦探阶段调暗全部失效，整张地图以原始亮度渲染。仅影响本地画面，服务器与其他玩家不受影响。",
        defaultEnabled: false,
        side: FeatureSide.Client,
        Tags = FeatureTag.GameDarkness,
        Author = "梦初雪")]
    public sealed class NightVisionFeature
    {
    }
}
