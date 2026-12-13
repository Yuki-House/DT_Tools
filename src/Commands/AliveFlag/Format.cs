// 作用：格式化 /set_alive 命令的回复文本；不负责命令执行与注册。
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace DT_Tools.Commands.AliveFlag
{
    internal static class AliveFlagFormat
    {
        public static string Reply(List<Server.Game.Player> targets, bool alive)
        {
            var sb = new StringBuilder();
            sb.AppendLine(alive ? "━━━ 已标记为存活 ━━━" : "━━━ 已标记为死亡 ━━━");

            foreach (var t in targets)
                sb.AppendLine($"  #{t.PublicInfo.PlayerId,-4} {t.Name}");

            sb.Append($"共 {targets.Count} 名");
            sb.Append(alive
                ? "；已回到存活名单，已重建客户端可见性。"
                : "；已脱离存活名单，已切为幽灵可见性（不生成尸体）。");
            return sb.ToString();
        }

        public static string Already(bool alive, string name, int playerId)
            => $"#{playerId} {name} 已经是{(alive ? "存活" : "死亡")}状态，无需变更。";

        public static object Result(bool alive, List<Server.Game.Player> targets)
            => new
            {
                alive,
                count = targets.Count,
                players = targets.Select(t => new
                {
                    pid = t.PublicInfo.PlayerId,
                    name = t.Name ?? string.Empty,
                }),
            };
    }
}
