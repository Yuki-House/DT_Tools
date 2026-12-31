// 作用：声明本机结算统计开关、保留条数和独立保存路径；不解析游戏数据。
using System;
using System.IO;
using BepInEx.Configuration;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation.Features.MatchStats
{
    internal static class Binding
    {
        internal static FeatureBinding Create(ConfigFile config, Action<string> warn)
        {
            var enabled = config.Bind("MatchStats", "Enabled", false, "仅记录本机玩家的公开结算");
            var recent = config.Bind("MatchStats", "RecentLimit", 100,
                new ConfigDescription("近期对局条数（0 仅累计）", new AcceptableValueRange<int>(0, 2000)));
            string directory = Path.GetDirectoryName(Path.GetFullPath(config.ConfigFilePath));
            string path = Path.Combine(directory, "DT_Tools.Foundation", "matchstats", "results.tsv");
            return new FeatureBinding(new Feature(path, () => recent.Value, warn), enabled);
        }
    }
}
