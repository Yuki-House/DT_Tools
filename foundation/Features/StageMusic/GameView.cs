// 作用：创建本机场景音源、按需加载和回收一首曲目；不连接原生混音、语音或玩家。
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using Object = UnityEngine.Object;

namespace DT_Tools.Foundation.Features.StageMusic
{
    internal sealed class GameView : MonoBehaviour, IMusicSession
    {
        private AudioSource audio;
        private UnityWebRequest request;
        private AudioClip clip;
        private Coroutine loading;
        private Action<string> warn;
        private bool busy, released, destroyQueued, failed;

        public bool Failed => failed;
        public bool Alive => this != null && isActiveAndEnabled && !released;
        public bool Active => Alive && (busy || audio != null && audio.isPlaying);

        internal static GameView Create(Transform owner, string uri, float volume, int seconds, Action<string> warn)
        {
            var go = new GameObject("DT_Tools.Foundation.StageMusic");
            go.SetActive(false);
            GameView view = null;
            try
            {
                go.transform.SetParent(owner, false);
                view = go.AddComponent<GameView>();
                view.warn = warn;
                view.audio = go.AddComponent<AudioSource>();
                view.audio.playOnAwake = false;
                view.audio.spatialBlend = 0f;
                view.audio.volume = volume;
                view.audio.loop = false;
                go.SetActive(true);
                view.loading = view.StartCoroutine(view.Play(uri, seconds));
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
                view.Log("阶段音乐初始化失败。");
                try { view.Dispose(); }
                catch (Exception) { }
                return view;
            }
        }

        private IEnumerator Play(string uri, int seconds)
        {
            busy = true;
            UnityWebRequestAsyncOperation pending = null;
            try
            {
                request = UnityWebRequestMultimedia.GetAudioClip(uri, AudioType.UNKNOWN);
                request.timeout = 30;
                pending = request.SendWebRequest();
            }
            catch (Exception) { }
            if (pending == null)
            {
                EndFailed();
                yield break;
            }

            yield return pending;
            if (released) yield break;
            bool ready = false;
            try
            {
                if (request.result == UnityWebRequest.Result.Success)
                {
                    clip = DownloadHandlerAudioClip.GetContent(request);
                    if (clip != null)
                    {
                        audio.clip = clip;
                        ready = true;
                    }
                }
            }
            catch (Exception) { }
            finally { ReleaseRequest(false); }

            if (!ready)
            {
                EndFailed();
                yield break;
            }

            try { audio.Play(); }
            catch (Exception) { ready = false; }
            busy = false;
            if (!ready)
            {
                EndFailed();
                yield break;
            }

            if (seconds > 0)
            {
                yield return new WaitForSecondsRealtime(Math.Min(seconds, clip.length));
            }
            else
            {
                yield return new WaitForSecondsRealtime(clip.length);
                while (!released && audio != null && audio.isPlaying)
                    yield return new WaitForSecondsRealtime(0.2f);
            }
            loading = null;
            ReleaseClip();
        }

        private void EndFailed()
        {
            failed = true;
            busy = false;
            loading = null;
            ReleaseRequest(true);
            ReleaseClip();
            Log("阶段音乐播放失败，请检查本机曲目地址和格式。");
        }

        private void ReleaseRequest(bool abort)
        {
            if (request == null) return;
            if (abort) TryCleanup(request.Abort);
            if (TryCleanup(request.Dispose)) request = null;
        }

        private void ReleaseClip()
        {
            if (audio != null)
            {
                TryCleanup(audio.Stop);
                TryCleanup(() => audio.clip = null);
            }
            if (clip != null && TryCleanup(() => Object.Destroy(clip))) clip = null;
        }

        private bool TryCleanup(Action action)
        {
            try { action(); return true; }
            catch (Exception)
            {
                Log("阶段音乐资源清理失败。");
                return false;
            }
        }

        private void Log(string message)
        {
            try { warn?.Invoke(message); }
            catch (Exception) { }
        }

        private void Release()
        {
            released = true;
            busy = false;
            if (this == null) loading = null;
            else if (loading != null && TryCleanup(() => StopCoroutine(loading))) loading = null;
            ReleaseRequest(true);
            ReleaseClip();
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
            if (request == null && clip == null) QueueDestroy();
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
            if (request != null || clip != null || !QueueDestroy())
                throw new InvalidOperationException("本机媒体资源尚未释放。");
        }
    }
}
