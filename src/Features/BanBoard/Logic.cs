// 作用：从 Steam 排行榜 BanList 下载并缓存官方封禁名单；不负责配置声明、补丁挂载与 HTTP 接口。
// 口径与官方 SteamBanGuard 一致：FindLeaderboard("BanList") → 分页 DownloadLeaderboardEntries，
// 条目 score > Steam 服务器当前时间视为生效封禁，score 过期即代表名单到头（排行榜按分数降序）。
using System;
using System.Collections.Generic;
using System.Linq;
using DT_Tools.Core;
using Steamworks;
using UnityEngine;

namespace DT_Tools.Features.BanBoard
{
    internal static class BanBoardLogic
    {
        private const string ListName = "BanList";
        private const int PageSize = 1000;
        private const float RetrySeconds = 60f;
        private const float TimeoutSeconds = 60f;

        public sealed class Entry
        {
            public ulong SteamId;
            public long ExpiresAt;
            public bool Expired;
        }

        private static readonly object Gate = new object();
        private static Dictionary<ulong, long> _entries = new Dictionary<ulong, long>();
        private static Lazy<KeyValuePair<ulong, long>[]> _displayOrder = OrderOnRead(_entries);
        private static Dictionary<ulong, long> _incoming = new Dictionary<ulong, long>();

        private static CallResult<LeaderboardFindResult_t> _found;
        private static CallResult<LeaderboardScoresDownloaded_t> _downloaded;
        private static SteamLeaderboard_t _list;
        private static int _received;
        private static bool _busy;
        private static float _nextAt = -1f;
        private static float _nextIn;
        private static float _startedAt;
        private static long _lastUpdated;
        private static string _lastError;

        public static bool SteamReady
        {
            get
            {
                try
                {
                    return Managers.Steam != null && Managers.Steam.IsInitialized;
                }
                catch
                {
                    return false;
                }
            }
        }

        public static void ResetSchedule()
        {
            _nextAt = -1f;
        }

        /// <summary>
        /// HTTP 线程调用：只改调度标记（无 Steam 调用），让主线程下一帧 Tick 立即开始拉取。
        /// </summary>
        public static bool ForceRefresh()
        {
            if (!Engine.Enabled<BanBoardFeature>() || !SteamReady)
                return false;
            _nextAt = -1f;
            return true;
        }

        public static void Tick()
        {
            if (!Engine.Enabled<BanBoardFeature>() || !SteamReady)
            {
                _nextIn = -1f; // -1 = 暂缓（未开启或 Steam 未就绪）
                return;
            }
            try
            {
                float now = Time.unscaledTime;
                if (_busy)
                {
                    _nextIn = 0f;
                    if (now - _startedAt > TimeoutSeconds)
                        Fail("名单刷新超时（保留旧名单）");
                    return;
                }
                if (_nextAt < 0f || now >= _nextAt)
                {
                    _nextIn = 0f;
                    StartList(now);
                }
                else
                {
                    _nextIn = _nextAt - now;
                }
            }
            catch (Exception ex)
            {
                Fail("名单刷新异常：" + ex.Message);
            }
        }

        private static void StartList(float now)
        {
            _busy = true;
            _startedAt = now;
            _received = 0;
            _incoming = new Dictionary<ulong, long>();
            if (_found == null)
            {
                _found = CallResult<LeaderboardFindResult_t>.Create(OnFound);
                _downloaded = CallResult<LeaderboardScoresDownloaded_t>.Create(OnDownloaded);
            }
            if (_list.m_SteamLeaderboard == 0L)
            {
                _found.Set(SteamUserStats.FindLeaderboard(ListName));
            }
            else
            {
                RequestPage();
            }
        }

        private static void OnFound(LeaderboardFindResult_t cb, bool ioFailure)
        {
            if (ioFailure || cb.m_bLeaderboardFound == 0)
            {
                Fail(ioFailure ? "排行榜查找网络错误（稍后重试）" : "未找到排行榜 BanList（官方可能已调整）");
                return;
            }
            _list = cb.m_hSteamLeaderboard;
            RequestPage();
        }

        private static void RequestPage()
        {
            _downloaded.Set(SteamUserStats.DownloadLeaderboardEntries(
                _list,
                ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobal,
                _received + 1,
                _received + PageSize));
        }

        private static void OnDownloaded(LeaderboardScoresDownloaded_t cb, bool ioFailure)
        {
            if (ioFailure)
            {
                Fail("名单分页下载失败（保留旧名单）");
                return;
            }

            uint serverNow = SteamUtils.GetServerRealTime();
            bool continuePaging = cb.m_cEntryCount > 0;
            for (int i = 0; i < cb.m_cEntryCount; i++)
            {
                if (!SteamUserStats.GetDownloadedLeaderboardEntry(
                        cb.m_hSteamLeaderboardEntries, i,
                        out LeaderboardEntry_t entry, null, 0))
                    continue;
                if (entry.m_nScore > serverNow)
                    _incoming[entry.m_steamIDUser.m_SteamID] = entry.m_nScore;
                else
                    continuePaging = false;
            }
            _received += (int)cb.m_cEntryCount;

            if (continuePaging)
            {
                RequestPage();
                return;
            }

            lock (Gate)
            {
                if (_incoming.Count != _entries.Count)
                    Log.Info("BanBoard", $"封神榜更新：{_entries.Count} 人 → {_incoming.Count} 人");
                _entries = _incoming;
                _displayOrder = OrderOnRead(_entries);
            }
            _incoming = new Dictionary<ulong, long>();
            _busy = false;
            _lastUpdated = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            _lastError = null;
            _nextAt = Time.unscaledTime + Mathf.Clamp(BanBoardFeature.RefreshInterval, 60, 3600);
        }

        private static void Fail(string message)
        {
            _busy = false;
            _lastError = message;
            _nextAt = Time.unscaledTime + RetrySeconds;
            Log.Warn("BanBoard", message);
        }

        // 已发布的字典不再写入；排序在首次读取该批名单时执行，不占用发布锁。
        private static Lazy<KeyValuePair<ulong, long>[]> OrderOnRead(Dictionary<ulong, long> published) =>
            new Lazy<KeyValuePair<ulong, long>[]>(() => published.OrderBy(kv => kv.Value).ThenBy(kv => kv.Key).ToArray());

        public static List<Entry> Snapshot(int limit)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            Lazy<KeyValuePair<ulong, long>[]> displayOrder;
            lock (Gate) displayOrder = _displayOrder;
            var rows = displayOrder.Value;
            int count = Math.Min(rows.Length, Math.Max(1, limit));
            var result = new List<Entry>(count);
            for (int i = 0; i < count; i++)
            {
                var row = rows[i];
                result.Add(new Entry { SteamId = row.Key, ExpiresAt = row.Value, Expired = row.Value <= now });
            }
            return result;
        }

        public static bool TryGetExpiry(ulong steamId, out long expiresAt)
        {
            lock (Gate)
            {
                return _entries.TryGetValue(steamId, out expiresAt);
            }
        }

        public static int TotalCount
        {
            get { lock (Gate) return _entries.Count; }
        }

        public static bool Busy => _busy;

        /// <summary>距下次自动拉取的秒数；0=拉取中/即将开始；-1=暂缓（未开启或 Steam 未就绪）。主线程 Tick 维护。</summary>
        public static float NextIn => _nextIn;

        public static long LastUpdated => _lastUpdated;

        public static string LastError => _lastError;
    }
}
