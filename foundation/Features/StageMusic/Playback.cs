// 作用：管理公开阶段的单一音乐会话与切换；不访问 Unity 或游戏数据。
using System;
using System.IO;

namespace DT_Tools.Foundation.Features.StageMusic
{
    internal enum Stage { Lobby, PickCharacter, Survive, Detective, Trial, Victory, Discuss, VotePhase, VoteResult, Replay }
    internal enum TrackSource { Http, Local }

    internal readonly struct Track
    {
        internal readonly TrackSource Source;
        internal readonly string Value;
        internal readonly float Volume;
        internal readonly int MaxSeconds;

        internal Track(TrackSource source, string value, float volume, int seconds)
        {
            Source = source;
            Value = value;
            Volume = float.IsNaN(volume) ? 1f : Math.Max(0f, Math.Min(1f, volume));
            MaxSeconds = Math.Max(-1, Math.Min(600, seconds));
        }

        internal string ResolveUri()
        {
            if (string.IsNullOrWhiteSpace(Value)) return null;
            string raw = Value.Trim();
            if (Source == TrackSource.Http)
            {
                if (Uri.TryCreate(raw, UriKind.Absolute, out var uri) &&
                    (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
                    !string.IsNullOrEmpty(uri.Host)) return uri.AbsoluteUri;
                return null;
            }
            if (Source != TrackSource.Local || raw.Contains("://") || raw.StartsWith("//", StringComparison.Ordinal) ||
                raw.StartsWith(@"\\", StringComparison.Ordinal)) return null;
            try
            {
                var uri = new Uri(Path.GetFullPath(raw));
                return uri.IsFile && !uri.IsUnc ? uri.AbsoluteUri : null;
            }
            catch (ArgumentException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (IOException) { return null; }
            catch (UriFormatException) { return null; }
        }
    }

    internal interface IMusicSession : IDisposable
    {
        bool Alive { get; }
        bool Failed { get; }
        bool Active { get; }
    }

    internal sealed class Playback : IDisposable
    {
        private object owner;
        private Stage? stage;
        private string uri;
        private IMusicSession session;
        private bool hasStage;

        internal void Refresh(object currentOwner, Stage? currentStage, Func<Stage, Track> getTrack,
            Func<string, float, int, IMusicSession> open)
        {
            if (currentOwner == null || currentStage == null)
            {
                Dispose();
                return;
            }

            if (!ReferenceEquals(owner, currentOwner))
            {
                Dispose();
                owner = currentOwner;
            }
            if (session != null && !session.Alive)
            {
                bool retry = !session.Failed;
                Release();
                if (retry) hasStage = false;
            }
            if (hasStage && stage == currentStage) return;

            Track track;
            string nextUri;
            try
            {
                track = getTrack(currentStage.Value);
                nextUri = track.ResolveUri();
            }
            catch
            {
                Release();
                stage = currentStage;
                hasStage = true;
                throw;
            }
            if (session == null || !session.Active || nextUri == null ||
                !string.Equals(uri, nextUri, StringComparison.Ordinal))
            {
                Release();
                stage = currentStage;
                hasStage = true;
                if (nextUri != null)
                {
                    uri = nextUri;
                    session = open(nextUri, track.Volume, track.MaxSeconds);
                }
            }
            else
            {
                stage = currentStage;
                hasStage = true;
            }
        }

        private void Release()
        {
            session?.Dispose();
            session = null;
            uri = null;
        }

        public void Dispose()
        {
            Release();
            owner = null;
            stage = null;
            hasStage = false;
        }
    }
}
