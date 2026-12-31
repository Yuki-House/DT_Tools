// 作用：创建并释放大厅视频媒体资源和独立无交互覆盖层；不写原版界面属性。
using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace DT_Tools.Foundation.Features.LobbyScreenVideo
{
    internal sealed class GameView : MonoBehaviour, IMediaSession
    {
        private RawImage image;
        private AudioSource audio;
        private VideoPlayer video;
        private RenderTexture texture;
        private Action<string> warn;
        private bool released, failed, ended, destroyQueued;

        public bool Alive => this != null && !released && isActiveAndEnabled;
        public bool Failed => failed;
        public bool Ready { get; private set; }

        internal static GameView Create(RectTransform content, string uri, bool loop, float volume, Action<string> warn)
        {
            var go = new GameObject("DT_Tools.Foundation.LobbyScreenVideo", typeof(RectTransform));
            go.SetActive(false);
            GameView view = null;
            try
            {
                go.layer = content.gameObject.layer;
                var rect = (RectTransform)go.transform;
                rect.SetParent(content, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                rect.SetAsLastSibling();
                go.AddComponent<LayoutElement>().ignoreLayout = true;
                view = go.AddComponent<GameView>();
                view.warn = warn;
                view.Initialize(uri, loop, volume, warn);
                go.SetActive(true);
                view.video.Prepare();
                return view;
            }
            catch
            {
                if (view == null)
                {
                    Object.Destroy(go);
                    throw;
                }
                view.failed = true;
                warn("大厅视频初始化失败。");
                try { view.Dispose(); }
                catch (Exception) { }
                return view;
            }
        }

        private void Initialize(string uri, bool loop, float volume, Action<string> log)
        {
            warn = log;
            image = gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.enabled = false;
            audio = gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            audio.volume = volume;
            texture = new RenderTexture(1280, 720, 0);
            if (!texture.Create()) throw new InvalidOperationException("无法创建大厅视频纹理。");
            image.texture = texture;
            video = gameObject.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            video.source = VideoSource.Url;
            video.url = uri;
            video.renderMode = VideoRenderMode.RenderTexture;
            video.targetTexture = texture;
            video.audioOutputMode = VideoAudioOutputMode.AudioSource;
            video.controlledAudioTrackCount = 1;
            video.SetTargetAudioSource(0, audio);
            video.isLooping = loop;
            video.skipOnDrop = true;
            video.sendFrameReadyEvents = true;
            video.prepareCompleted += Prepared;
            video.frameReady += FirstFrame;
            video.errorReceived += Error;
            video.loopPointReached += LoopPoint;
        }

        private void Prepared(VideoPlayer sender)
        {
            if (!Current(sender)) return;
            try { sender.Play(); }
            catch (Exception) { Error(sender, null); }
        }

        private void FirstFrame(VideoPlayer sender, long frame)
        {
            if (!Current(sender)) return;
            try
            {
                image.enabled = true;
                sender.sendFrameReadyEvents = false;
                Ready = true;
            }
            catch (Exception) { Error(sender, null); }
        }

        private void LoopPoint(VideoPlayer sender)
        {
            if (!Current(sender)) return;
            ended = !sender.isLooping;
        }

        private bool Current(VideoPlayer sender) => !released && !failed && sender == video && isActiveAndEnabled;

        private void Error(VideoPlayer sender, string message)
        {
            if (!Current(sender)) return;
            failed = true;
            TryCleanup(() => image.enabled = false);
            TryCleanup(sender.Stop);
            warn("大厅视频播放失败，请检查本机配置的媒体地址和格式。");
        }

        public void SetOptions(bool loop, float volume)
        {
            if (!Alive || failed) return;
            video.isLooping = loop;
            audio.volume = volume;
            if (ended && loop)
            {
                ended = false;
                video.time = 0d;
                video.Play();
            }
        }

        private bool TryCleanup(Action action)
        {
            try { action(); return true; }
            catch (Exception)
            {
                try { warn?.Invoke("大厅视频资源清理失败。"); }
                catch (Exception) { }
                return false;
            }
        }

        private void Release()
        {
            if (released)
            {
                ReleaseTexture();
                return;
            }
            released = true;
            if (image != null)
            {
                TryCleanup(() => image.enabled = false);
                TryCleanup(() => image.texture = null);
            }
            if (video != null)
            {
                TryCleanup(() =>
                {
                    video.prepareCompleted -= Prepared;
                    video.frameReady -= FirstFrame;
                    video.errorReceived -= Error;
                    video.loopPointReached -= LoopPoint;
                });
                TryCleanup(video.Stop);
                TryCleanup(() => video.targetTexture = null);
                TryCleanup(() => video.enabled = false);
            }
            if (audio != null) TryCleanup(audio.Stop);
            ReleaseTexture();
        }

        private void ReleaseTexture()
        {
            if (texture == null) return;
            TryCleanup(texture.Release);
            if (TryCleanup(() => Object.Destroy(texture))) texture = null;
        }

        private bool QueueDestroy()
        {
            if (!destroyQueued && this != null)
                destroyQueued = TryCleanup(() => Object.Destroy(gameObject));
            return destroyQueued || this == null;
        }

        private void OnDisable()
        {
            Release();
            if (texture == null) QueueDestroy();
        }
        private void OnDestroy() => Release();

        public void Dispose()
        {
            Release();
            if (this != null)
            {
                TryCleanup(() => gameObject.SetActive(false));
                Release();
            }
            if (texture != null || !QueueDestroy())
                throw new InvalidOperationException("本机媒体资源尚未释放。");
        }
    }
}
