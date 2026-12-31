// 作用：绑定平板优化的本机配置与功能注册表；不读取原生窗口。
using System;
using System.Threading;
using BepInEx.Configuration;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation.Features.TabletQol
{
    internal static class Binding
    {
        internal static FeatureBinding Create(ConfigFile config, Action<string> warn)
        {
            const string section = "TabletQol";
            var scrollbar = config.Bind(section, "Scrollbar", true, "显示滚动条");
            var scrollbarChat = config.Bind(section, "ScrollbarChat", true, "聊天列表滚动条");
            var scrollbarClue = config.Bind(section, "ScrollbarClue", true, "线索列表滚动条");
            var barWidth = config.Bind(section, "BarWidth", 10, new ConfigDescription("宽度", new AcceptableValueRange<int>(4, 40)));
            var barOffset = config.Bind(section, "BarOffset", 0, new ConfigDescription("边距", new AcceptableValueRange<int>(0, 60)));
            var barAlwaysVisible = config.Bind(section, "BarAlwaysVisible", true, "常驻显示");
            var barTrackClickPages = config.Bind(section, "BarTrackClickPages", true, "点击轨道翻页");
            var confirmSubmit = config.Bind(section, "ConfirmSubmit", true, "提交线索前确认");
            var confirmShowCard = config.Bind(section, "ConfirmShowCard", true, "确认栏显示所选线索卡");
            var dimAlpha = config.Bind(section, "DimAlpha", .45f, new ConfigDescription("遮罩不透明度", new AcceptableValueRange<float>(0, 1)));
            var panelColorHex = config.Bind(section, "PanelColorHex", "#22303F", "确认栏背景色");
            var panelAlpha = config.Bind(section, "PanelAlpha", .86f, new ConfigDescription("确认栏不透明度", new AcceptableValueRange<float>(0, 1)));
            var buttonAlpha = config.Bind(section, "ButtonAlpha", .85f, new ConfigDescription("按钮不透明度", new AcceptableValueRange<float>(.2f, 1)));
            Settings Read() => new Settings(
                scrollbar: scrollbar.Value,
                scrollbarChat: scrollbarChat.Value,
                scrollbarClue: scrollbarClue.Value,
                barWidth: barWidth.Value,
                barOffset: barOffset.Value,
                barAlwaysVisible: barAlwaysVisible.Value,
                barTrackClickPages: barTrackClickPages.Value,
                confirmSubmit: confirmSubmit.Value,
                confirmShowCard: confirmShowCard.Value,
                dimAlpha: dimAlpha.Value,
                panelColorHex: panelColorHex.Value,
                panelAlpha: panelAlpha.Value,
                buttonAlpha: buttonAlpha.Value);
            var view = new GameView(Read, warn);
            var main = SynchronizationContext.Current;
            int thread = Thread.CurrentThread.ManagedThreadId;
            Action unsubscribe = null;
            void Enable()
            {
                view.Enable();
                unsubscribe ??= WatchSettings(config, section, main, thread, view.RefreshSettings, warn);
            }
            void Disable() { unsubscribe?.Invoke(); unsubscribe = null; view.Disable(); }
            return new FeatureBinding(new Feature(Enable, Disable),
                config.Bind(section, "Enabled", false, "平板列表滚动条与线索提交确认"));
        }

        // Unity callbacks run on the main thread; do not touch pooled windows on a config-watcher thread.
        private static Action WatchSettings(ConfigFile config, string section, SynchronizationContext main, int thread, Action refresh, Action<string> warn)
        {
            var dispatch = new SettingsDispatch(main, thread, refresh, warn);
            void Changed(object sender, SettingChangedEventArgs e)
            {
                var key = e.ChangedSetting.Definition;
                if (key.Section == section && key.Key != "Enabled") dispatch.Changed();
            }
            config.SettingChanged += Changed;
            return () => { dispatch.Dispose(); config.SettingChanged -= Changed; };
        }
    }
}
