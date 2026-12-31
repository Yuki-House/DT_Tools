// 作用：管理显式注册的本地功能及其生命周期；不发现功能，不驱动逐帧任务。
using System;
using System.Collections.Generic;

namespace DT_Tools.Foundation.Core
{
    // Id 固定。Disable 必须能清理未完成的 Enable，并允许在清理失败后重试。
    internal interface IFeature : IDisposable
    {
        string Id { get; }
        void Enable();
        void Disable();
    }

    // 由同一线程串行调用；注册成功后，调用方将生命周期的控制权交给注册表。
    internal sealed class FeatureRegistry : IDisposable
    {
        private enum State { Disabled, Enabled, NeedsCleanup }

        private sealed class Entry
        {
            internal readonly IFeature Feature;
            internal State State;
            internal Entry(IFeature feature) => Feature = feature;
        }

        private readonly Dictionary<string, Entry> byId = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private readonly List<Entry> order = new List<Entry>();
        private bool changing;
        private bool disposed;

        internal void Register(IFeature feature)
        {
            EnsureAvailable();
            if (feature == null) throw new ArgumentNullException(nameof(feature));
            string id = feature.Id;
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("功能 ID 不能为空。", nameof(feature));
            if (byId.ContainsKey(id)) throw new ArgumentException("功能 ID 重复：" + id, nameof(feature));
            var entry = new Entry(feature);
            byId.Add(id, entry);
            order.Add(entry);
        }

        internal bool IsEnabled(string id)
        {
            EnsureAvailable();
            var entry = byId[id];
            if (entry.State == State.NeedsCleanup) throw PendingCleanup(id);
            return entry.State == State.Enabled;
        }

        internal void SetEnabled(string id, bool enabled)
        {
            EnsureAvailable();
            var entry = byId[id];
            if (entry.State == (enabled ? State.Enabled : State.Disabled)) return;
            if (enabled && entry.State == State.NeedsCleanup) throw PendingCleanup(id);

            changing = true;
            try
            {
                entry.State = State.NeedsCleanup;
                if (!enabled)
                {
                    entry.Feature.Disable();
                    entry.State = State.Disabled;
                    return;
                }

                try
                {
                    entry.Feature.Enable();
                    entry.State = State.Enabled;
                }
                catch (Exception enableError)
                {
                    try
                    {
                        entry.Feature.Disable();
                        entry.State = State.Disabled;
                    }
                    catch (Exception cleanupError)
                    {
                        throw new AggregateException("启用及回滚均失败：" + id, enableError, cleanupError);
                    }
                    throw;
                }
            }
            finally { changing = false; }
        }

        public void Dispose()
        {
            if (disposed) return;
            EnsureAvailable();
            disposed = true;
            var errors = new List<Exception>();
            for (int i = order.Count - 1; i >= 0; --i)
            {
                var entry = order[i];
                if (entry.State != State.Disabled)
                {
                    try { entry.Feature.Disable(); }
                    catch (Exception error) { errors.Add(error); }
                }
                try { entry.Feature.Dispose(); }
                catch (Exception error) { errors.Add(error); }
            }
            order.Clear();
            byId.Clear();
            if (errors.Count != 0) throw new AggregateException("部分功能清理失败。", errors);
        }

        private void EnsureAvailable()
        {
            if (disposed) throw new ObjectDisposedException(nameof(FeatureRegistry));
            if (changing) throw new InvalidOperationException("功能回调不可重入注册表。");
        }

        private static InvalidOperationException PendingCleanup(string id) =>
            new InvalidOperationException("功能需要完成停用清理：" + id);
    }
}
