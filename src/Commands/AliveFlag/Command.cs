// 作用：实现 /set_alive 命令的参数解析与执行；不负责命令注册与其他命令。
using System.Collections.Generic;
using System.Linq;
using DT_Tools.Core.Attributes;
using DT_Tools.Game;
using Server.Game;

namespace DT_Tools.Commands.AliveFlag
{
    internal sealed class AliveFlagCommand : ICommand
    {
        public string Name => "set_alive";
        public string[] Aliases => new[] { "setalive", "死活" };
        public string Usage => "set_alive <all|#playerId> <0|1|false|true>";
        public string Description => "直接改写指定玩家的 IsAlive 标记：1 恢复为存活（重建可见性），0 切为死亡（不生成尸体）。需房主·Survive/Detective/Trial 阶段。";
        public string Author => "梦初雪";
        public FeatureTag Tags => FeatureTag.GameKill;
        public bool RequireHost => true;

        public CommandResult Execute(CommandContext ctx)
        {
            if (!AliveFlagArgs.TryParse(ctx.Args, out var args, out string parseError))
            {
                ctx.Reply($"{parseError}。用法: /{Usage}");
                return CommandResult.Fail("invalid args");
            }

            var room = GameRoom.Instance;
            if (room == null)
            {
                ctx.Reply("当前没有活动的游戏房间。");
                return CommandResult.Fail("no room");
            }

            if (!AliveFlagLogic.TryGuard(room, out string guardCode, out string guardText))
            {
                ctx.Reply(guardText);
                return CommandResult.Fail(guardCode);
            }

            var targets = new List<Server.Game.Player>();

            if (args.All)
            {
                targets = room.Players
                    .Where(p => p?.PublicInfo != null && !p.IsSpectator && p.IsAlive != args.Alive)
                    .OrderBy(p => p.PublicInfo.PlayerId)
                    .ToList();

                if (targets.Count == 0)
                {
                    ctx.Reply($"全员已经是{(args.Alive ? "存活" : "死亡")}状态，无需变更。");
                    return CommandResult.Success(AliveFlagFormat.Result(args.Alive, targets));
                }
            }
            else
            {
                var one = PlayerQuery.FindById(room, args.PlayerId);
                if (one == null)
                {
                    ctx.Reply($"找不到 PlayerId={args.PlayerId} 的玩家，可用 /list_alive 查看存活玩家列表。");
                    return CommandResult.Fail("target not found");
                }

                if (one.IsSpectator)
                {
                    ctx.Reply($"#{args.PlayerId} {one.Name} 是观战者，不参与存活标记。");
                    return CommandResult.Fail("target is spectator");
                }

                if (one.IsAlive == args.Alive)
                {
                    ctx.Reply(AliveFlagFormat.Already(args.Alive, one.Name, args.PlayerId));
                    return CommandResult.Success(AliveFlagFormat.Result(args.Alive, targets));
                }

                targets.Add(one);
            }

            AliveFlagLogic.Apply(room, targets, args.Alive);
            ctx.Reply(AliveFlagFormat.Reply(targets, args.Alive));
            return CommandResult.Success(AliveFlagFormat.Result(args.Alive, targets));
        }
    }
}
