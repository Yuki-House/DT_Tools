// 作用：声明跳过 0.2.6 大厅电梯出发演出的功能、配置项与启用状态；不实现补丁与运行时逻辑。
using DT_Tools.Core.Attributes;

namespace DT_Tools.Features.SkipLobbyElevator
{
    [PatchFeature(
        "跳过 0.2.6 大厅→选角色之间的电梯出发演出：直接按 0.2.5 路径进入加载切换，避免 staged transition 锁住 CanControl / HUD 而与 MOD 补丁互相卡死。仅影响本地表现，服务器与其他玩家不受影响。",
        defaultEnabled: true,
        side: FeatureSide.Client,
        Tags = FeatureTag.GameRound,
        Author = "梦初雪")]
    public sealed class SkipLobbyElevatorFeature
    {
    }
}
