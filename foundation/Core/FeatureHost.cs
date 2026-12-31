// 作用：连接功能配置与主线程生命周期；只合并已注册功能的启停值。
using System;
using System.Collections.Generic;
using System.Threading;
using BepInEx.Configuration;

namespace DT_Tools.Foundation.Core
{
    internal sealed class FeatureBinding
    {
        internal IFeature Feature { get; }
        internal ConfigEntry<bool> Enabled { get; }

        internal FeatureBinding(IFeature feature, ConfigEntry<bool> enabled)
        {
            Feature = feature ?? throw new ArgumentNullException(nameof(feature));
            Enabled = enabled ?? throw new ArgumentNullException(nameof(enabled));
        }
    }

    internal sealed class FeatureHost : IDisposable
    {
        private sealed class Entry
        {
            internal readonly FeatureBinding Binding;
            internal EventHandler Handler;
            internal Entry(FeatureBinding binding) => Binding = binding;
        }

        private readonly FeatureRegistry registry = new FeatureRegistry();
        private readonly List<Entry> entries = new List<Entry>();
        private readonly Dictionary<Entry, bool> pending = new Dictionary<Entry, bool>();
        private readonly object gate = new object();
        private readonly int mainThread = Thread.CurrentThread.ManagedThreadId;
        private readonly SynchronizationContext context;
        private readonly Action<string> warn;
        private readonly Action<string> error;
        private bool scheduled;
        private bool disposed;
        private bool applying;

        internal FeatureHost(SynchronizationContext context, Action<string> warn, Action<string> error)
        {
            this.context = context;
            this.warn = warn ?? throw new ArgumentNullException(nameof(warn));
            this.error = error ?? throw new ArgumentNullException(nameof(error));
        }

        internal void Add(FeatureBinding binding)
        {
            RequireMainThread();
            if (disposed) throw new ObjectDisposedException(nameof(FeatureHost));
            if (applying) throw new InvalidOperationException("功能启停时不能注册其他功能。");
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            registry.Register(binding.Feature);
            var entry = new Entry(binding);
            entry.Handler = (_, __) => OnChanged(entry);
            entries.Add(entry);
            binding.Enabled.SettingChanged += entry.Handler;
            Apply(entry, binding.Enabled.Value);
        }

        private void OnChanged(Entry entry)
        {
            if (context == null)
            {
                lock (gate) { if (disposed) return; }
                if (Thread.CurrentThread.ManagedThreadId != mainThread || applying)
                {
                    Report(warn, $"主线程配置调度不可用：{entry.Binding.Feature.Id}，重新加载插件后生效。");
                    return;
                }
                Apply(entry, entry.Binding.Enabled.Value);
                return;
            }

            lock (gate)
            {
                if (disposed) return;
                pending[entry] = entry.Binding.Enabled.Value;
                if (scheduled) return;
                scheduled = true;
            }

            try { context.Post(Drain, null); }
            catch (Exception ex)
            {
                lock (gate) scheduled = false;
                Report(error, $"无法调度功能配置：{ex.Message}");
            }
        }

        private void Drain(object unused)
        {
            if (Thread.CurrentThread.ManagedThreadId != mainThread)
            {
                lock (gate)
                {
                    if (disposed) return;
                    pending.Clear();
                    scheduled = false;
                }
                Report(error, "功能配置未在 Unity 主线程执行，重新加载插件后生效。");
                return;
            }

            List<KeyValuePair<Entry, bool>> work;
            lock (gate)
            {
                if (disposed) return;
                work = new List<KeyValuePair<Entry, bool>>(pending.Count);
                foreach (var entry in entries)
                    if (pending.TryGetValue(entry, out bool value))
                        work.Add(new KeyValuePair<Entry, bool>(entry, value));
                pending.Clear();
                scheduled = false;
            }

            foreach (var item in work)
            {
                if (disposed) return;
                Apply(item.Key, item.Value);
            }
        }

        private void Apply(Entry entry, bool enabled)
        {
            applying = true;
            try { registry.SetEnabled(entry.Binding.Feature.Id, enabled); }
            catch (Exception ex) { Report(error, $"功能 {entry.Binding.Feature.Id} 启停失败：{ex}"); }
            finally { applying = false; }
        }

        public void Dispose()
        {
            RequireMainThread();
            if (disposed) return;
            if (applying) throw new InvalidOperationException("功能启停时不能卸载宿主。");
            lock (gate)
            {
                disposed = true;
                pending.Clear();
                scheduled = false;
            }
            foreach (var entry in entries)
                entry.Binding.Enabled.SettingChanged -= entry.Handler;
            entries.Clear();
            registry.Dispose();
        }

        private void RequireMainThread()
        {
            if (Thread.CurrentThread.ManagedThreadId != mainThread)
                throw new InvalidOperationException("功能宿主只允许在 Unity 主线程管理生命周期。");
        }

        private static void Report(Action<string> sink, string message)
        {
            try { sink(message); }
            catch (Exception) { }
        }
    }
}
