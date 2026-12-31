// 作用：缓存并持久化平板快照；不读取游戏对象。
using System;
using System.Collections.Generic;

namespace DT_Tools.Game.WebTablet
{
    public static class WebTabletStore
    {
        public const int MaxLines = 1000;
        public const int MaxClues = 500;
        public const int MaxPhotos = 30;
        private const int MaxDedupeKeys = 5000;

        private static readonly object _sync = new object();
        private static readonly List<WebTabletLine> _lines = new List<WebTabletLine>();
        private static readonly List<WebTabletClue> _clues = new List<WebTabletClue>();
        private static readonly HashSet<string> _keys = new HashSet<string>();
        private static readonly Dictionary<int, byte[]> _photos = new Dictionary<int, byte[]>();
        private static readonly HashSet<(int Player, bool HostId, int Id)> _publishedPhotos = new HashSet<(int, bool, int)>();
        private static long _seq;
        private static int _photoSeq;
        private static int _epoch = 1;
        private static string _stateCode = "";
        private static string _stateLabel = "";
        private static int _photoReadyTick;
        private static int _round = 1;

        public static void AddLine(WebTabletLine line, string dedupeKey = null)
        {
            lock (_sync)
            {
                if (dedupeKey != null && !TryAddKey($"line:{_round}:{dedupeKey}")) return;
                AddLineLocked(line);
            }
        }

        public static bool AddClue(WebTabletClue clue)
        {
            lock (_sync)
            {
                clue.Round = _round;
                if (!TryAddKey($"clue:{_round}:{clue.Key}")) return false;
                _clues.Add(clue);
                while (_clues.Count > MaxClues) _clues.RemoveAt(0);
                return true;
            }
        }

        internal static void AddPublishedPhoto(int hostId, int shotKey, byte[] jpeg, WebTabletLine line)
        {
            if (jpeg == null || jpeg.Length == 0 || line == null) return;
            lock (_sync)
            {
                bool hasHostId = hostId != 0;
                // 单次对局超过上限时暂停新增照片，不能清空去重集而使旧照片重现。
                if (_publishedPhotos.Count >= MaxDedupeKeys || !_publishedPhotos.Add((line.PlayerId, hasHostId, hasHostId ? hostId : shotKey))) return;
                line.Kind = WebTabletKind.Photo;
                line.PhotoKey = ++_photoSeq;
                _photos.Add(line.PhotoKey, jpeg);
                AddLineLocked(line);

                if (_photos.Count <= MaxPhotos) return;
                int index = _lines.FindIndex(entry => entry.Kind == WebTabletKind.Photo);
                var old = _lines[index];
                _photos.Remove(old.PhotoKey);
                _lines[index] = old.ExpiredPhoto();
                _epoch++;
            }
        }

        internal static void EndPhotoSession()
        {
            lock (_sync) _publishedPhotos.Clear();
        }

        private static void AddLineLocked(WebTabletLine line)
        {
            line.Round = _round;
            line.Seq = ++_seq;
            _lines.Add(line);
            if (_lines.Count <= MaxLines) return;
            if (_lines[0].PhotoKey != 0) _photos.Remove(_lines[0].PhotoKey);
            _lines.RemoveAt(0);
        }

        public static byte[] GetPhoto(int key)
        {
            lock (_sync)
            {
                return _photos.TryGetValue(key, out byte[] data) ? data : null;
            }
        }

        public static void SetState(string code, string label, string time)
        {
            lock (_sync)
            {
                if (code == _stateCode) return;
                _stateCode = code ?? "";
                if (_stateCode == "Lobby") _round++;
                _stateLabel = label ?? "";
                if (_stateLabel.Length == 0) return;
                AddLine(new WebTabletLine
                {
                    Kind = WebTabletKind.State,
                    Time = time,
                    Text = $"进入「{_stateLabel}」",
                });
            }
        }

        public static void ClearChat()
        {
            lock (_sync)
            {
                ClearChatLocked();
                _epoch++;
            }
        }

        public static void ClearClues()
        {
            lock (_sync)
            {
                ClearCluesLocked();
            }
        }

        public static void Clear()
        {
            lock (_sync)
            {
                ClearChatLocked();
                ClearCluesLocked();
                _epoch++;
            }
        }

        public static void SetPhotoReadyTick(int readyTick)
        {
            lock (_sync)
            {
                _photoReadyTick = readyTick;
            }
        }

        public static int PhotoCooldownMs()
        {
            lock (_sync)
            {
                int left = unchecked(_photoReadyTick - Environment.TickCount);
                return left > 0 ? left : 0;
            }
        }

        public static void Reset()
        {
            lock (_sync)
            {
                Clear();
                _stateCode = "";
                _stateLabel = "";
                _photoReadyTick = 0;
                _publishedPhotos.Clear();
                _round = 1;
            }
        }

        public static WebTabletSnapshot Snapshot(long since)
        {
            lock (_sync)
            {
                var lines = new List<WebTabletLine>();
                for (int i = _lines.Count - 1; i >= 0 && _lines[i].Seq > since; i--)
                    lines.Add(_lines[i]);
                lines.Reverse();
                return new WebTabletSnapshot
                {
                    Epoch = _epoch,
                    Seq = _seq,
                    StateCode = _stateCode,
                    StateLabel = _stateLabel,
                    Lines = lines,
                    Clues = new List<WebTabletClue>(_clues),
                };
            }
        }

        private static void ClearChatLocked()
        {
            _lines.Clear();
            _photos.Clear();
            _keys.RemoveWhere(k => k.StartsWith("line:", StringComparison.Ordinal));
        }

        private static void ClearCluesLocked()
        {
            _clues.Clear();
            _keys.RemoveWhere(k => k.StartsWith("clue:", StringComparison.Ordinal));
        }

        private static bool TryAddKey(string key)
        {
            if (_keys.Count >= MaxDedupeKeys) _keys.Clear();
            return _keys.Add(key);
        }
    }
}
