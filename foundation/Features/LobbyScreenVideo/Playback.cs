// 作用：管理单一媒体会话及其配置变化；不访问 Unity、游戏或媒体数据。
using System;

namespace DT_Tools.Foundation.Features.LobbyScreenVideo
{
    internal interface IMediaSession : IDisposable
    {
        bool Alive { get; }
        bool Failed { get; }
        bool Ready { get; }
        void SetOptions(bool loop, float volume);
    }

    internal sealed class Playback : IDisposable
    {
        private readonly Action<string> warn;
        private object owner;
        private string track;
        private bool attempted, faulted, loop;
        private float volume;
        private double prepareDeadline;
        private IMediaSession session;

        internal Playback(Action<string> warn = null) => this.warn = warn;

        internal static string ResolveUri(string source)
        {
            if (string.IsNullOrWhiteSpace(source)) return null;
            if (!Uri.TryCreate(source.Trim(), UriKind.Absolute, out var uri)) return null;
            if (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                return string.IsNullOrEmpty(uri.Host) ? null : uri.AbsoluteUri;
            return uri.IsFile && !uri.IsUnc ? uri.AbsoluteUri : null;
        }

        internal void Refresh(object nextOwner, string nextTrack, bool nextLoop, float nextVolume,
            Func<string, bool, float, IMediaSession> open, double now = 0d)
        {
            if (nextOwner == null)
            {
                Dispose();
                return;
            }

            if (!ReferenceEquals(owner, nextOwner) || !string.Equals(track, nextTrack, StringComparison.Ordinal))
            {
                Dispose();
                owner = nextOwner;
                track = nextTrack;
            }
            if (faulted)
            {
                Release();
                return;
            }
            if (session != null && (!session.Alive || session.Failed))
            {
                bool retry = !session.Failed;
                Release();
                attempted = !retry;
            }

            if (session != null && !session.Ready && now >= prepareDeadline)
            {
                attempted = faulted = true;
                Release();
                warn?.Invoke("大厅视频首帧等待超时。");
                return;
            }

            nextVolume = float.IsNaN(nextVolume) ? 0.8f : Math.Max(0f, Math.Min(1f, nextVolume));
            if (!attempted)
            {
                attempted = true;
                string uri = ResolveUri(nextTrack);
                if (uri == null) return;
                session = open(uri, nextLoop, nextVolume);
                prepareDeadline = now + 30d;
                loop = nextLoop;
                volume = nextVolume;
            }
            if (session != null && (loop != nextLoop || volume != nextVolume))
            {
                session.SetOptions(nextLoop, nextVolume);
                loop = nextLoop;
                volume = nextVolume;
            }
        }

        internal void Abort()
        {
            attempted = faulted = true;
            Release();
        }

        private void Release()
        {
            session?.Dispose();
            session = null;
        }

        public void Dispose()
        {
            Release();
            owner = null;
            track = null;
            attempted = faulted = false;
        }
    }
}
