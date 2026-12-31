// 作用：启动明确登记的新版本地功能宿主，并负责卸载；不定义功能配置或业务逻辑。
using System;
using System.Threading;
using BepInEx;
using DT_Tools.Foundation.Core;

namespace DT_Tools.Foundation
{
    [BepInPlugin("DT_Tools.Foundation", "DT_Tools Foundation", "0.1.0")]
    [BepInIncompatibility("DT_Tools")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private FeatureHost _host;

        private void Awake()
        {
            _host = new FeatureHost(SynchronizationContext.Current,
                message => Logger.LogWarning(message), message => Logger.LogError(message));
            try { FeatureManifest.Register(_host, Config, message => Logger.LogWarning(message)); }
            catch (Exception ex)
            {
                Logger.LogError($"功能注册失败：{ex}");
                Shutdown();
            }
        }

        private void OnApplicationQuit() => Shutdown();
        private void OnDestroy() => Shutdown();

        private void Shutdown()
        {
            var host = _host;
            _host = null;
            if (host == null) return;
            try { host.Dispose(); }
            catch (Exception ex) { Logger.LogError($"卸载失败：{ex}"); }
        }
    }
}
