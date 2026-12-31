// 作用：注册独立本机功能、绑定配置、协调启停与卸载；不实现功能业务逻辑。
using System;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using DT_Tools.Foundation.Core;
using DT_Tools.Foundation.Features.AlwaysShowPing;

namespace DT_Tools.Foundation
{
    [BepInPlugin("DT_Tools.Foundation", "DT_Tools Foundation", "0.1.0")]
    [BepInIncompatibility("DT_Tools")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private FeatureRegistry _registry;
        private ConfigEntry<bool> _enabled;
        private ConfigEntry<float> _interval;
        private SynchronizationContext _mainContext;
        private int _mainThread;

        private void Awake()
        {
            _mainThread = Thread.CurrentThread.ManagedThreadId;
            _mainContext = SynchronizationContext.Current;
            _enabled = Config.Bind("AlwaysShowPing", "Enabled", false, "延迟常显");
            _interval = Config.Bind("AlwaysShowPing", "RefreshInterval", 1f,
                new ConfigDescription("刷新间隔（秒）", new AcceptableValueRange<float>(0.2f, 5f)));
            _registry = new FeatureRegistry();
            _registry.Register(new Feature(() => _interval.Value, message => Logger.LogWarning(message)));
            _enabled.SettingChanged += OnEnabledChanged;
            ApplyEnabled();
        }

        private void OnEnabledChanged(object sender, EventArgs args)
        {
            if (Thread.CurrentThread.ManagedThreadId == _mainThread) ApplyEnabled();
            else if (_mainContext != null) _mainContext.Post(_ => ApplyEnabled(), null);
            else Logger.LogWarning("主线程上下文不可用，重新加载插件后生效。");
        }

        private void ApplyEnabled()
        {
            if (_registry == null) return;
            if (Thread.CurrentThread.ManagedThreadId != _mainThread)
            {
                Logger.LogWarning("无法在 Unity 主线程应用配置，请重新加载插件。");
                return;
            }
            try { _registry.SetEnabled("AlwaysShowPing", _enabled.Value); }
            catch (Exception ex) { Logger.LogError($"延迟常显启停失败：{ex}"); }
        }

        private void OnApplicationQuit() => Shutdown();
        private void OnDestroy() => Shutdown();

        private void Shutdown()
        {
            if (_enabled != null) _enabled.SettingChanged -= OnEnabledChanged;
            var registry = _registry;
            _registry = null;
            if (registry == null) return;
            try { registry.Dispose(); }
            catch (Exception ex) { Logger.LogError($"卸载失败：{ex}"); }
        }
    }
}
