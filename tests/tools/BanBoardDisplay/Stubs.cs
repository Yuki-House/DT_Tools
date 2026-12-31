// 作用：为名单展示测试提供确定的时间及模拟的只读分页响应；不加载 Unity 或 Steam。
using System;

namespace DT_Tools.Features.BanBoard
{
    internal static class DateTimeOffset
    {
        public static long UnixTime = 1500;
        public static System.DateTimeOffset UtcNow => System.DateTimeOffset.FromUnixTimeSeconds(UnixTime);
    }
    internal sealed class BanBoardFeature { public const int RefreshInterval = 300; }
}

namespace DT_Tools.Core
{
    internal static class Engine { public static bool Enabled<T>() => true; }
    internal static class Log
    {
        public static void Info(string source, string text) { }
        public static void Warn(string source, string text) { }
    }
}

namespace UnityEngine
{
    internal static class Time { public static float unscaledTime => 0; }
    internal static class Mathf { public static int Clamp(int value, int min, int max) => Math.Clamp(value, min, max); }
}

internal sealed class SteamManager { public bool IsInitialized => true; }
internal static class Managers { public static readonly SteamManager Steam = new SteamManager(); }

namespace Steamworks
{
    internal struct SteamLeaderboard_t { public ulong m_SteamLeaderboard; }
    internal struct LeaderboardFindResult_t { public byte m_bLeaderboardFound; public SteamLeaderboard_t m_hSteamLeaderboard; }
    internal struct LeaderboardScoresDownloaded_t { public int m_cEntryCount; public int m_hSteamLeaderboardEntries; }
    internal struct SteamID { public ulong m_SteamID; }
    internal struct LeaderboardEntry_t { public SteamID m_steamIDUser; public int m_nScore; }
    internal enum ELeaderboardDataRequest { k_ELeaderboardDataRequestGlobal }
    internal sealed class CallResult<T>
    {
        public static Action<T, bool> Receive;
        public static CallResult<T> Create(Action<T, bool> callback) { Receive = callback; return new CallResult<T>(); }
        public void Set(int handle) { }
    }
    internal static class SteamUtils { public static uint GetServerRealTime() => 1000; }
    internal static class SteamUserStats
    {
        public static LeaderboardEntry_t[] Page;
        public static int FindLeaderboard(string name) => 0;
        public static int DownloadLeaderboardEntries(SteamLeaderboard_t list, ELeaderboardDataRequest mode, int start, int end) => 0;
        public static bool GetDownloadedLeaderboardEntry(int handle, int i, out LeaderboardEntry_t row, int[] details, int count)
        { row = Page[i]; return true; }
    }
}
