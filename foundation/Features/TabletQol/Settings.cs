// 作用：记录平板本地显示设置的一次只读快照；不引用配置存储或游戏对象。
namespace DT_Tools.Foundation.Features.TabletQol
{
    internal readonly struct Settings
    {
        internal readonly bool Scrollbar;
        internal readonly bool ScrollbarChat;
        internal readonly bool ScrollbarClue;
        internal readonly int BarWidth;
        internal readonly int BarOffset;
        internal readonly bool BarAlwaysVisible;
        internal readonly bool BarTrackClickPages;
        internal readonly bool ConfirmSubmit;
        internal readonly bool ConfirmShowCard;
        internal readonly float DimAlpha;
        internal readonly string PanelColorHex;
        internal readonly float PanelAlpha;
        internal readonly float ButtonAlpha;

        internal Settings(
            bool scrollbar,
            bool scrollbarChat,
            bool scrollbarClue,
            int barWidth,
            int barOffset,
            bool barAlwaysVisible,
            bool barTrackClickPages,
            bool confirmSubmit,
            bool confirmShowCard,
            float dimAlpha,
            string panelColorHex,
            float panelAlpha,
            float buttonAlpha)
        {
            Scrollbar = scrollbar;
            ScrollbarChat = scrollbarChat;
            ScrollbarClue = scrollbarClue;
            BarWidth = barWidth;
            BarOffset = barOffset;
            BarAlwaysVisible = barAlwaysVisible;
            BarTrackClickPages = barTrackClickPages;
            ConfirmSubmit = confirmSubmit;
            ConfirmShowCard = confirmShowCard;
            DimAlpha = dimAlpha;
            PanelColorHex = panelColorHex;
            PanelAlpha = panelAlpha;
            ButtonAlpha = buttonAlpha;
        }
    }
}
