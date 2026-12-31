// 作用：模拟原生结算界面的单次公开历史写入与重绘；不运行游戏或交互通信。
using System.Collections.Generic;
using Protocol;

namespace Protocol
{
    public enum EPlayerColor { White, Black, Dark }
    public enum EResultType { WhiteWin, BlackWin, MastermindWin, Eliminate }
    public sealed class S_SEND_TOTAL_RESULT { }
}

public static class AwardHistory
{
    public sealed class Round
    {
        public EResultType Result;
        public readonly List<Entry> Entries = new();
    }

    public sealed class Entry
    {
        public string Name;
        public int PlayerId;
        public bool IsMe, IsWin;
        public EPlayerColor Color;
    }

    public static Round Last;
}

public sealed class UI_GameScene
{
    public bool SoloLab;
    private bool recorded;
    public AwardHistory.Round Current;
    public int Builds;

    public void StartTotalResult(S_SEND_TOTAL_RESULT packet)
    {
        if (!recorded)
        {
            recorded = true;
            if (!SoloLab) AwardHistory.Last = Current;
        }
        Builds++;
    }
}
