// 作用：定义平板本地设置的默认值和数值范围；不绑定配置或访问界面。
namespace DT_Tools.Features.TabletQol
{
    internal static class TabletSettingsDefaults
    {
        internal const bool Enabled = false;
        internal const bool Scrollbar = true;
        internal const bool ScrollbarChat = true;
        internal const bool ScrollbarClue = true;
        internal const int BarWidth = 10;
        internal const int BarWidthMin = 4;
        internal const int BarWidthMax = 40;
        internal const int BarOffset = 0;
        internal const int BarOffsetMin = 0;
        internal const int BarOffsetMax = 60;
        internal const bool BarAlwaysVisible = true;
        internal const bool BarTrackClickPages = true;
        internal const bool ConfirmSubmit = true;
        internal const bool ConfirmShowCard = true;
        internal const float DimAlpha = 0.45f;
        internal const string PanelColorHex = "#22303F";
        internal const float PanelAlpha = 0.86f;
        internal const float ButtonAlpha = 0.85f;
        internal const float AlphaMin = 0f;
        internal const float AlphaMax = 1f;
        internal const float ButtonAlphaMin = 0.2f;
    }
}
