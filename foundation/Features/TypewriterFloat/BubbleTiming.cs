// 作用：定义单条浮文的显示时间与位置变化；不存储消息或持有游戏对象。
using System;

namespace DT_Tools.Foundation.Features.TypewriterFloat
{
    internal static class BubbleTiming
    {
        internal const float Duration = 4f;
        internal static float Rise(float age) => Math.Max(0f, age) * 14f;
        internal static float Alpha(float age) => Math.Min(1f, Math.Max(0f, (Duration - age) / 0.4f));
    }
}
