// 作用：只读取原生结算界面已经生成的本机玩家胜负；不读取对局中的状态或身份。
using System;
using Protocol;

namespace DT_Tools.Foundation.Features.MatchStats
{
    internal sealed class GameView
    {
        private readonly ResultStore store;
        private WeakReference<AwardHistory.Round> recorded;

        internal GameView(ResultStore store) => this.store = store;

        internal void Record(AwardHistory.Round before)
        {
            var round = AwardHistory.Last;
            if (round == null || ReferenceEquals(before, round) ||
                recorded != null && recorded.TryGetTarget(out var last) && ReferenceEquals(last, round)) return;
            AwardHistory.Entry mine = null;
            foreach (var entry in round.Entries)
            {
                if (entry == null || !entry.IsMe) continue;
                if (mine != null) return;
                mine = entry;
            }
            if (mine == null) return;
            Team team;
            switch (mine.Color)
            {
                case EPlayerColor.White: team = Team.White; break;
                case EPlayerColor.Black:
                case EPlayerColor.Dark: team = Team.Shadow; break;
                default: return;
            }
            Outcome result;
            switch (round.Result)
            {
                case EResultType.WhiteWin: result = Outcome.WhiteWin; break;
                case EResultType.BlackWin: result = Outcome.BlackWin; break;
                case EResultType.MastermindWin: result = Outcome.MastermindWin; break;
                case EResultType.Eliminate: result = Outcome.Eliminate; break;
                default: return;
            }
            store.Record(team, result, mine.IsWin, DateTimeOffset.UtcNow);
            recorded = new WeakReference<AwardHistory.Round>(round);
        }
    }
}
