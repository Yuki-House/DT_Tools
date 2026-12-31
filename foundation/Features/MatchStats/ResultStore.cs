// 作用：累计本机公开结算的胜负与有限近期记录，原子保存到独立本地文件；不保存他人标识。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace DT_Tools.Foundation.Features.MatchStats
{
    internal enum Team { White, Shadow }
    internal enum Outcome { WhiteWin, BlackWin, MastermindWin, Eliminate }

    internal sealed class ResultStore
    {
        private const string Header = "DT_Tools.Foundation.MatchStats\t1";
        private const int MaxRecent = 2000;
        private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
        private readonly string path;
        private readonly Func<int> limit;

        internal ResultStore(string path, Func<int> limit)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("统计路径不能为空。", nameof(path));
            this.path = path;
            this.limit = limit ?? throw new ArgumentNullException(nameof(limit));
        }

        internal void Record(Team team, Outcome outcome, bool won, DateTimeOffset timestamp)
        {
            if (!Enum.IsDefined(typeof(Team), team) || !Enum.IsDefined(typeof(Outcome), outcome))
                throw new ArgumentOutOfRangeException(nameof(outcome));
            var data = Read();
            int slot = (int)team;
            data.Played[slot] = checked(data.Played[slot] + 1);
            if (won) data.Won[slot] = checked(data.Won[slot] + 1);
            data.Recent.Add(string.Join("\t", timestamp.UtcDateTime.Ticks.ToString(Culture), team, outcome, won ? "1" : "0"));
            int count = Math.Max(0, Math.Min(MaxRecent, limit()));
            if (data.Recent.Count > count) data.Recent.RemoveRange(0, data.Recent.Count - count);
            Save(data);
        }

        private sealed class Data
        {
            internal readonly long[] Played = new long[2], Won = new long[2];
            internal readonly List<string> Recent = new List<string>();
        }

        private Data Read()
        {
            var data = new Data();
            if (Directory.Exists(path)) throw new IOException("统计路径是目录。");
            if (!File.Exists(path)) return data;
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (file.Length > 512 * 1024) throw Invalid();
            using var reader = new StreamReader(file, new UTF8Encoding(false, true));
            if (reader.ReadLine() != Header) throw Invalid();
            for (int i = 0; i < 2; i++)
            {
                var row = reader.ReadLine()?.Split('\t');
                if (row == null || row.Length != 3 || row[0] != ((Team)i).ToString() ||
                    !Number(row[1], out data.Played[i]) || !Number(row[2], out data.Won[i]) ||
                    data.Won[i] > data.Played[i]) throw Invalid();
            }
            var recentCount = new long[2];
            var recentWon = new long[2];
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (data.Recent.Count == MaxRecent) throw Invalid();
                var row = line.Split('\t');
                if (row.Length != 4 || !Number(row[0], out var ticks) || ticks > DateTime.MaxValue.Ticks ||
                    !NamedEnum(row[1], out Team team) || !NamedEnum(row[2], out Outcome _) ||
                    (row[3] != "0" && row[3] != "1")) throw Invalid();
                recentCount[(int)team]++;
                if (row[3] == "1") recentWon[(int)team]++;
                data.Recent.Add(line);
            }
            for (int i = 0; i < 2; i++)
                if (recentWon[i] > data.Won[i] || recentCount[i] - recentWon[i] > data.Played[i] - data.Won[i]) throw Invalid();
            return data;
        }

        private static bool Number(string value, out long number) =>
            long.TryParse(value, NumberStyles.None, Culture, out number) && number >= 0;

        private static bool NamedEnum<T>(string value, out T result) where T : struct, Enum =>
            Enum.TryParse(value, out result) && Enum.IsDefined(typeof(T), result) && result.ToString() == value;

        private static InvalidDataException Invalid() => new InvalidDataException("对局统计文件格式无效，保留原文件。");

        private void Save(Data data)
        {
            string directory = Path.GetDirectoryName(Path.GetFullPath(path));
            Directory.CreateDirectory(directory);
            string temp = Path.Combine(directory, Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(file, new UTF8Encoding(false), 1024, leaveOpen: true))
                {
                    writer.WriteLine(Header);
                    for (int i = 0; i < 2; i++)
                        writer.WriteLine(string.Join("\t", (Team)i, data.Played[i].ToString(Culture), data.Won[i].ToString(Culture)));
                    foreach (string entry in data.Recent) writer.WriteLine(entry);
                    writer.Flush();
                    file.Flush(true);
                }

                // 同目录替换，失败不降级为删除旧文件或原地覆盖。
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
