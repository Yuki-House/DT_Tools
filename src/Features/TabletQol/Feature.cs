// 作用：声明会议/调查阶段平板两项优化功能、配置项与启用状态；不实现补丁与运行时逻辑。
using DT_Tools.Core.Attributes;
using Defaults = DT_Tools.Features.TabletQol.TabletSettingsDefaults;

namespace DT_Tools.Features.TabletQol
{
    [PatchFeature(
        "会议/调查阶段平板两项优化：① 聊天/线索列表加可拖拽滚动条（贴边、可点轨道翻页）；② 点「提交线索」先弹二次确认栏（内嵌一张原版线索卡片，确认后才提交）。两项可分别开关（客户端，自己装生效）。",
        defaultEnabled: Defaults.Enabled,
        side: FeatureSide.Client,
        Tags = FeatureTag.UiTablet | FeatureTag.UiPopup | FeatureTag.UiChat,
        Author = "crimsonote")]
    public sealed class TabletQolFeature
    {
        [Config("① 滚动条：给平板列表加可拖拽滚动条。")]
        public static bool Scrollbar = Defaults.Scrollbar;

        [Config("① 滚动条：给「聊天」列表挂。")]
        public static bool ScrollbarChat = Defaults.ScrollbarChat;

        [Config("① 滚动条：给「线索」列表挂。")]
        public static bool ScrollbarClue = Defaults.ScrollbarClue;

        [Config("① 滚动条：宽度（像素）。", Min = Defaults.BarWidthMin, Max = Defaults.BarWidthMax)]
        public static int BarWidth = Defaults.BarWidth;

        [Config("① 滚动条：与列表边缘的距离（像素，0 = 贴边）。", Min = Defaults.BarOffsetMin, Max = Defaults.BarOffsetMax)]
        public static int BarOffset = Defaults.BarOffset;

        [Config("① 滚动条：常驻显示。关闭 = 只在列表内容超出可视范围时出现。")]
        public static bool BarAlwaysVisible = Defaults.BarAlwaysVisible;

        [Config("① 滚动条：点轨道空白处翻一页（更省事）。关闭 = 只能拖手柄，且轨道不抢点击。")]
        public static bool BarTrackClickPages = Defaults.BarTrackClickPages;

        [Config("② 二次确认：点「提交线索」先弹确认栏（提交不可撤回）。")]
        public static bool ConfirmSubmit = Defaults.ConfirmSubmit;

        [Config("② 二次确认：确认栏里内嵌一张原版线索卡片（显示该线索的谁/在哪/何时与正文）。")]
        public static bool ConfirmShowCard = Defaults.ConfirmShowCard;

        [Config("② 二次确认：遮罩不透明度（0–1）。", Min = Defaults.AlphaMin, Max = Defaults.AlphaMax)]
        public static float DimAlpha = Defaults.DimAlpha;

        [Config("② 二次确认：确认栏面板底色（HTML 颜色）。默认 " + Defaults.PanelColorHex + " = 从游戏内平板线索卡片上取到的同一支蓝。")]
        public static string PanelColorHex = Defaults.PanelColorHex;

        [Config("② 二次确认：确认栏面板的不透明度（0–1，1 = 完全不透明）。", Min = Defaults.AlphaMin, Max = Defaults.AlphaMax)]
        public static float PanelAlpha = Defaults.PanelAlpha;

        [Config("② 二次确认：两个按钮的不透明度（0–1，1 = 纯白实心）。", Min = Defaults.ButtonAlphaMin, Max = Defaults.AlphaMax)]
        public static float ButtonAlpha = Defaults.ButtonAlpha;
    }
}
