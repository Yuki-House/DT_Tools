// 作用：把角色类型与玩家（含皮肤）映射为平板头像标识与个人色；不处理资源加载。
// 头像名与 WebUI avatars/ 目录的文件名一一对应；WebUI 端查不到时自动回退基础款。
// 个人色直接取游戏 PersonalColor.Get（查无专属色时游戏自身回退白色），WebUI 无需维护色表。
using Protocol;
using UnityEngine;

namespace DT_Tools.Game.WebTablet
{
    public static class WebTabletAvatar
    {
        public static string OfCharacter(ECharacterType type)
            => type == ECharacterType.Madeline ? "Mastermind" : type.ToString();

        /// <summary>玩家角色个人色（#RRGGBB）；数据不可用时回退白色。</summary>
        public static string ColorOf(Player player)
        {
            try
            {
                if (player?.CharData != null)
                    return "#" + ColorUtility.ToHtmlStringRGB(PersonalColor.Get(player.CharData.Type));
            }
            catch (global::System.Exception)
            {
                // 取色失败不阻断聊天/线索流。
            }
            return "#ffffff";
        }

        public static string OfPlayer(Player player)
        {
            if (player == null || player.CharData == null)
                return "Someone";

            string name = OfCharacter(player.CharData.Type);
            try
            {
                // 与游戏内平板同一套皮肤探测（PlayerCostume.Wears 支持远端玩家）：
                // 穿了皮肤且官方有 _Costume1 资源时返回带皮肤后缀的名字。
                int playerId = player.PublicInfo?.PlayerId ?? -1;
                if (PlayerCostume.WornItemDef(playerId, player.CharData.DataId) > 0)
                    return name + "_Costume1";
            }
            catch (global::System.Exception)
            {
                // 皮肤探测失败不阻断聊天/线索流，按基础款处理。
            }
            return name;
        }
    }
}
