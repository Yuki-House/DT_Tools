// 作用：绑定平板优化的本机配置与功能注册表；不读取原生窗口。
using System;
using System.Threading;
using BepInEx.Configuration;
using Defaults = DT_Tools.Features.TabletQol.TabletSettingsDefaults;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation.Features.TabletQol
{
    internal static class Binding
    {
        internal static FeatureBinding Create(ConfigFile config, Action<string> warn)
        {
            const string section = "TabletQol";
            var scrollbar = config.Bind(section, nameof(Defaults.Scrollbar), Defaults.Scrollbar, "显示滚动条");
            var scrollbarChat = config.Bind(section, nameof(Defaults.ScrollbarChat), Defaults.ScrollbarChat, "聊天列表滚动条");
            var scrollbarClue = config.Bind(section, nameof(Defaults.ScrollbarClue), Defaults.ScrollbarClue, "线索列表滚动条");
            var barWidth = config.Bind(section, nameof(Defaults.BarWidth), Defaults.BarWidth, new ConfigDescription("宽度", new AcceptableValueRange<int>(Defaults.BarWidthMin, Defaults.BarWidthMax)));
            var barOffset = config.Bind(section, nameof(Defaults.BarOffset), Defaults.BarOffset, new ConfigDescription("边距", new AcceptableValueRange<int>(Defaults.BarOffsetMin, Defaults.BarOffsetMax)));
            var barAlwaysVisible = config.Bind(section, nameof(Defaults.BarAlwaysVisible), Defaults.BarAlwaysVisible, "常驻显示");
            var barTrackClickPages = config.Bind(section, nameof(Defaults.BarTrackClickPages), Defaults.BarTrackClickPages, "点击轨道翻页");
            var confirmSubmit = config.Bind(section, nameof(Defaults.ConfirmSubmit), Defaults.ConfirmSubmit, "提交线索前确认");
            var confirmShowCard = config.Bind(section, nameof(Defaults.ConfirmShowCard), Defaults.ConfirmShowCard, "确认栏显示所选线索卡");
            var dimAlpha = config.Bind(section, nameof(Defaults.DimAlpha), Defaults.DimAlpha, new ConfigDescription("遮罩不透明度", new AcceptableValueRange<float>(Defaults.AlphaMin, Defaults.AlphaMax)));
            var panelColorHex = config.Bind(section, nameof(Defaults.PanelColorHex), Defaults.PanelColorHex, "确认栏背景色");
            var panelAlpha = config.Bind(section, nameof(Defaults.PanelAlpha), Defaults.PanelAlpha, new ConfigDescription("确认栏不透明度", new AcceptableValueRange<float>(Defaults.AlphaMin, Defaults.AlphaMax)));
            var buttonAlpha = config.Bind(section, nameof(Defaults.ButtonAlpha), Defaults.ButtonAlpha, new ConfigDescription("按钮不透明度", new AcceptableValueRange<float>(Defaults.ButtonAlphaMin, Defaults.AlphaMax)));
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
                config.Bind(section, nameof(Defaults.Enabled), Defaults.Enabled, "平板列表滚动条与线索提交确认"));
        }

        // Unity callbacks run on the main thread; do not touch pooled windows on a config-watcher thread.
        private static Action WatchSettings(ConfigFile config, string section, SynchronizationContext main, int thread, Action refresh, Action<string> warn)
        {
            var dispatch = new SettingsDispatch(main, thread, refresh, warn);
            void Changed(object sender, SettingChangedEventArgs e)
            {
                var key = e.ChangedSetting.Definition;
                if (key.Section == section && key.Key != nameof(Defaults.Enabled)) dispatch.Changed();
            }
            config.SettingChanged += Changed;
            return () => { dispatch.Dispose(); config.SettingChanged -= Changed; };
        }
    }
}
