# 项目结构

记录当前仓库的目录结构、组件职责、依赖边界与版本库状态。

## 目录树

```text
DT_Tools/
├── .github/workflows/     build.yml、release.yml
├── Managed/               游戏原始托管程序集（167 个 dll）
├── libs/                  第三方依赖库（当前仅有 .gitkeep）
├── skills/                adhd-ste、occam-razor、untrusted-input-security
├── src/                   插件项目、核心、功能、命令、自动化与控制台
│   ├── Core/              Engine、配置、特性、日志、路径与协程宿主
│   ├── Features/          103 个功能目录、333 个源文件
│   ├── Commands/          42 个命令目录与 7 个基础设施文件、共 54 条命令
│   ├── Automation/        4 个自动化模块与宿主、驱动，共 22 个源文件
│   ├── WebConsole/        HTTP/WebSocket 控制台与 MCP 桥接，共 44 个源文件
│   ├── Game/              游戏侧封装、Gamepad/ 与 WebTablet/
│   └── WebUI/             WebUI 构建产物（构建生成，已被忽略）
├── tests/tools/           开发辅助工具与独立回归夹具
├── webui/                 WebUI 源码（Vite + Vue 3，100 个文件）
├── AGENTS.md
├── LICENSE
└── .gitignore
```

## 组件职责

| 路径 | 职责 |
| --- | --- |
| `src/DT_Tools.csproj` | 插件项目文件，`TargetFramework` 为 `netstandard2.1`，`AssemblyName` 为 `DT_Tools`，`Version` 为 `0.2.6.3`。引用 `Managed/` 下的 `Assembly-CSharp.dll`、`Google.Protobuf.dll`、`Unity.TextMeshPro.dll`、`UnityEngine.dll`、`UnityEngine.CoreModule.dll`、`DissonanceVoip.dll`、`UnityEngine.ImageConversionModule.dll`、`UnityEngine.Physics2DModule.dll`、`UnityEngine.UI.dll`、`UnityEngine.AudioModule.dll`、`UnityEngine.VideoModule.dll`、`UnityEngine.UIModule.dll`、`UnityEngine.IMGUIModule.dll`、`UnityEngine.InputLegacyModule.dll`、`UnityEngine.TextRenderingModule.dll`、`UnityEngine.UnityWebRequestModule.dll`、`UnityEngine.UnityWebRequestAudioModule.dll`、`com.rlabrecque.steamworks.net.dll`、`Newtonsoft.Json.dll`、`spine-csharp.dll`、`spine-unity.dll`；`System.Drawing.dll` 以 `GameDrawing` 别名引用。内嵌 `Features/SitOnChairs/data/` 的 7 个数据文件并在构建前校验存在性。`BuildWebUI` 目标在构建前用 `npm ci` 与 `npm run build` 把 `webui/` 输出到 `src/WebUI/`，`DT_CopyWebUI` 在构建后复制到输出目录 `WebUI/`。`PackageReference` 为 `BepInEx.Analyzers`、`BepInEx.Core`、`BepInEx.PluginInfoProps`、`HarmonyX`。 |
| `src/Plugin.cs` | BepInEx 入口，初始化配置目录与协程宿主，调用 `Engine.Load` 加载核心链并调用 `CommandRegistry.Load()` 注册命令；随后启动 `AutomationRunner`、`WebConsole` 与 MCP 桥接，三者各自按配置开关决定是否启动；订阅 `Application.quitting` 在退出时调用 `GamepadService.Stop`。 |
| `src/Log.cs` | 标签化日志写入，维护全局与按标签的环形缓冲。 |
| `src/Core/Engine/` | `Engine` 负责声明发现、配置绑定与补丁挂载；`FeatureLoader` 负责反射发现、Harmony 挂载与 Enabled 回调。 |
| `src/Core/Config/` | 配置特性绑定、配置项元数据、配置段读写与可选值来源。 |
| `src/Core/Attributes/` | 功能、模块、配置段与标签的声明特性及标签目录。 |
| `src/Core/Log/` | 日志条目、命令会话标识与环形缓冲实现。 |
| `src/Core/DtPaths.cs`、`src/Core/CoroutineHost.cs` | 配置目录路径与主线程协程宿主。 |
| `src/Core/Reflect.cs`、`src/Core/Json/Json.cs` | 反射成员访问辅助与轻量 JSON 序列化。 |
| `src/Features/` | 103 个功能目录、333 个源文件；每个目录按功能声明、补丁、运行时逻辑、状态与界面拆分。 |
| `src/Features/MatchStats/` | 对局统计（`FeatureSide.Both`，默认关闭）。房主侧：`GameRoom.StartTotalResult` 后置补丁在每局结束时按 `Managers.Player.GetRosterSteamId` 汇总每名参与者的最终阵营（`EPlayerColor`：White / Black / Dark）、`Define.EPlayerResultType.Winner` 胜负与用过的 `Player.Name`；`Armory.AcquireWeapon` 前置/后置补丁在「原本空手 + `WeaponFromArmory` 为真」时记为自拔刀（黑幕递刀走 `InsertWeapon`，不计数）；`GameRoom.GameStart` 清空本局标记。客户端侧（`ClientInfer`）：`AwardHistory.Record` 后置补丁从 `S_SEND_TOTAL_RESULT` 还原阵营（`Type` + 是否在 `WinPlayers`，黑幕看 `MastermindId`，超时判负用 `KnownBlackIds` 兜底）；自拔刀以 `S_AWARD_RECORD` 广播写入的 `AwardMirror.WeaponPickupCount` 为主信号（`Armory.AcquireWeapon` 自拔即 `OnWeaponPickup`，黑幕取刀也计数但被 `color == Black` 过滤），并以结算包 `AwardIds` 含 `Define.EBonusAward.Initiative`、`UI_GameScene.SetBlackIntroInfo(byHand=false)` 本机标记兜底。胜率口径：白方 = 结算时仍为白方，黑方 = 黑刀 + 黑幕；自拔刀率 = 自拔刀局数 / 非黑幕局数。累计数据存 `matchstats/stats.json`（玩家累计 + 最近对局明细），`WebConsole/Api/MatchStatsApi` 提供 `state` / `clear` / `remove`，WebUI「对局统计」按主用 ID 简化呈现、其余 ID 展开，支持曾用 ID 关键字与 SteamId 搜索。 |
| `src/Features/FakeHandItem/` | 伪造手持外观：纯客户端发送 `C_MODIFY_PLAYER`（`ChangeHandItem`）；优先级为真实 `Inventory.Hand` → 真实 `Inventory.Weapon`（发武器对象 ID 让它常驻显示）→ 配置 TargetDataId（用同 DataId 的真实物品对象 ID 伪造，来源依次为地面 `ItemHolder`、房主 `Server.Game.ItemManager.Items`、非房主 `Server.Game.ItemMirror`）；大厅/选角/生存均生效、任意阵营，保留存活/观战/附身/平板/状态门闩，大厅奖杯由原生 `PublicInfo.HandItemId` 直接展示时不覆盖；三态状态机避免重复发包；下拉数据源复用 `ItemPools.Full`（排除平板 4001、问号花 5001）；1015 与 1032/1033/1034 等风险项仅在下拉标签与日志提示，不阻止使用。 |
| `src/Features/DoorLockServer/` | 锁门服务端功能：配置声明、放行身份枚举、门交互拦截与迁移恢复；0.2.6 官方移除擦除（Erase）系统后，锁门消费改为 MOD 自管冷却（按玩家记录 unscaledTime，换局清空，Interval=0 无冷却）。 |
| `src/Features/SabotageButtonUnlock/` | 破坏按钮解锁功能：身份判定、按钮与冷却显示、按键输入、门锁客户端文案；通过反射调用 `DeviceBase.IsInteractSabotageState()`。 |
| `src/Features/SteamQuitFix/` | 退出票据修复：本体 `SteamManager.OnApplicationQuit` 先调用 `SteamAPI.Shutdown`，`Managers.OnDestroy` 之后才取消 WebAPI 票据，触发 `Steamworks is not initialized` 并跳过 `_voice.OnDestroy`；补丁在关停前取消票据，并对关停后的 `InvalidOperationException` 兜底。 |
| `src/Features/WebTablet/` | 平板增强功能：聊天、线索、已公开提交的照片、拍照预算与对局状态的页面注入；照片仅通过正式发布事件入库。 |
| `src/Features/ChatHistory/` | 聊天历史导航；启用时补挂既有窗口，后续由窗口初始化与打开事件驱动，保留全局聊天与公开对讲机历史。 |
| `src/Features/BlackKillNotify/` | 黑方击杀通报；0.2.0 密语改为无线电，客户端与房主均通过无线电通道发送战报。 |
| `src/Features/GhostInteract/` | 幽灵交互；设备对话仅保留公开频道，私聊参数与密语记录已移除。 |
| `src/Features/TypewriterFloat/` | 打字机消息浮文化；0.2.0 移除了密语气泡 UI，改为插件自建画布浮文。 |
| `src/Features/UnlockMadeline/` | 梅德琳解锁；`UI_PickPopup.SetStanding` 已改为私有枚举参数，补丁不再声明 `animate`。 |
| `src/Features/UnlockCostumes/` | 皮肤全解锁：拦截 `SteamInventorySource.HasItem`，对 `PlayerCostume.ShopItemDefs`（31021/31031）恒真，贯通商店皮肤页的拥有判定、锁定遮罩与切换按钮；不写入获得时间戳。 |
| `src/Features/BanBoard/` | 封神榜（官方封禁名单查看，`FeatureSide.Both`，**默认开启**）：`SteamBanGuard.Tick` 后置补丁驱动 `BanBoardLogic`，与官方同口径分页下载 Steam 排行榜「BanList」（条目 score=封禁到期 Unix 时间戳，score ≤ Steam 服务器时间即名单到头），缓存于内存字典并按配置间隔（默认 300 秒）刷新；失败放行设计（超时/网络错误保留旧名单、60 秒重试）。`WebConsole/Api/BanBoardApi` 提供 `/api/banboard/state`（总数、最后更新、拉取状态、自己是否在榜及到期时间、按到期时间升序的条目列表），WebUI「封神榜」（`apps/banboard/BanBoardApp.vue`，Dock 图标 gavel）展示生效中/已过期状态、到期时间与剩余倒计时、SteamId 搜索与自己在榜高亮。只读展示，不影响官方封禁行为。每批展示快照首次读取时惰性排序，重复读取复用排序；WebUI 隐藏时暂停自动状态读取。 |
| `src/Features/BanBypass/` | 封禁防护（`FeatureSide.Both`，**默认开启**，两个子开关均默认 true——封禁弹窗的关闭按钮就是直接退出游戏，必须进游戏前就生效）：官方 0.2.6 的 `SteamBanGuard` 完全在客户端本地执行（名单来自 Steam 排行榜，票据校验向 Steam 验证 PublisherIssuedBan，官方无服务器端拦截），本功能两项独立开关。「无视自己的封禁」：`IsBanned` getter 后置补丁恒置 false（官方 Tick 弹窗/强制踢回大厅、UIManager Esc 占用、UI_LobbyScene 弹窗守卫全链路解除）+ `Check` 前置补丁跳过票据校验（名单型与票据型封禁均免疫，官方名单仍后台正常刷新）。「公开自己的房间」：`IsListed` 前置补丁恒返回 false——名单判定唯一入口一盖三：原版 `GameRoom.HandleEnterPlayer`（ErrorSteamBanned 放行）、`SteamLobbyManager.IsBlockedLobby`/`OnLobbyEnter`（列表不再隐藏被封房主的房间）、`IsBanned` 内部（名单型自踢解除）；MOD 的 SpectatorJoin / LobbyMaxPlayers 复刻链调用同一入口自动一并放行。对未装 MOD 的客户端无效（其仍会自行过滤）。注意：BepInEx 配置文件已存在旧值时默认值不生效，需在配置中手动改一次或删除对应条目。 |
| `src/Features/NightVision/` | 夜视仪（客户端，默认关闭）：给 `WorldLighting.Active` getter 挂前缀补丁恒置 false，一举关闭 0.2.6 世界光照氛围——全屏暗色遮罩（`_WorldLightOn=0` 不再准备光照贴图）、黑暗区域的人物/尸体剪影（`PresenceSilhouette.RuleOn` 首条件即 `!Active`，`PlayerManager` 每帧重新 `SetPresenceSilhouette(false)` 自动恢复实体渲染）、侦探阶段与回放时段调暗（`DetectiveDim` 经由 `AllBright`）全部失效，地图以原始亮度渲染。仅本地画面，可运行时切换。 |
| `src/Features/SkipLobbyElevator/` | 跳过大厅电梯出发演出（客户端，**默认开启**）：0.2.6 在 `Lobby→PickCharacter` 之间插入 `UIManager.StartLoadingAfter` 的 staged transition（电梯登梯演出），期间锁 `CanControl=false`、`_stagedState`、关闭全部游戏内 UI 且 `IsStagingTransition` 令 ESC 失效，把 `C_COMPLETE_PACKET` 推迟 18~21s，导致服务端 `_pickReady` 未就绪、`AutoPickCharacter` 的 20 次重试（1.2+20×0.8=17.2s）在演出结束前耗尽而卡死选角；同时 `PlayDeparture.BuildRiders/FindPath` 是 O(N³) 寻路，人数与碰撞盒越多主线程阻塞越久（实测 9.8s 单帧卡顿、WebConsole 主线程动作 5s 超时）。两个前缀补丁分别短路 `LobbyElevator.PlayDeparture`（跳过寻路/灯光/HUD 准备）与 `UIManager.StartLoadingAfter`（先 `cancel` 即 `LobbyElevator.AbortDeparture` 复位电梯门与全员乘梯状态，再直接 `StartLoading(state)` 回到 0.2.5 路径）。仅本地表现；WebUI 配置页在关闭 `[SkipLobbyElevator] Enabled` 时弹出 `WarningModal`（样式见 `webui/src/styles/WarningModal.css`），明确警示「关闭此选项会导致游戏在电梯演出时不稳定（可能卡死或崩溃）」，需确认后才真正关闭。 |
| `src/Commands/` | 命令层：`CommandRegistry`、`CommandContext`、`CommandResult`、`CommandTokenizer`、`DeferredCompletion`、`ICommand`、`AudioSourceArgs` 七个基础设施文件，以及 42 个命令目录、共 54 条命令。 |
| `src/Automation/` | 自动化子系统：`AutomationHost` 总开关与 `AutomationRunner` 每帧驱动，`AutoAcquireWeapon`、`AutoPickCharacter`、`AutoReady`、`AutoSpawnPoint` 四个模块，共 22 个源文件。其中 `AutoPickCharacter` 在发包前检查 `GameState.IsStagedTransition()`（`UIManager.IsStagingTransition`）：0.2.6 电梯出发演出期间暂停发包、不消耗 `MaxAttempts` 且把阶段计时归零，演出结束后重新按 `DelaySeconds` 计时，因此关闭 `SkipLobbyElevator` 恢复官方演出时也不会再因 17.2s 预算被 18~21s 演出吃光而卡死选角。 |
| `src/WebConsole/` | WebConsole 子系统：HTTP/WebSocket 服务器、鉴权、静态文件、更新服务，`Api/` 下 19 个源文件，`Mcp/` 下 MCP 桥接与 5 个工具，共 44 个源文件。`MainTaskQueue` + `Api/TaskApi` 实现主线程写操作异步任务化：`SubmitMain` 立即返回顶层 `{ok:true,pending:true,taskId}`，`WebConsole.Update` 调用 `MainTaskQueue.Pump` 在 Unity 主线程按 FIFO 安全执行（兼容 `DeferredCompletion`），前端 `api.js` 自动轮询 `/api/task?id=...` 直至完成；`/api/run` 与 Dummy/Gamepad/Mp3/WebTablet 写接口通过请求头 `X-DT-Async-Tasks: 1` 协商走此链路，消除主线程长帧时 5s 超时回包与写操作延迟落地的错位；未带协商头的旧版前端自动回退同步 `RunOnMain`，避免把 `pending` 包装误当业务数据（如假人角色下拉为空）。同步 `RunOnMain` 亦保留给 MCP 桥接。 |
| `src/WebUI/` | WebUI 构建产物目录，由 `npm run build` 生成，部署到插件目录的 `WebUI/`；不纳入版本库。 |
| `src/Game/` | 游戏侧访问封装：26 个通用辅助类、`Gamepad/` 手柄输入子系统 19 个文件与 `WebTablet/` 平板数据层 5 个文件。 |
| `src/Game/WebTablet/` | 平板数据层：快照模型、缓存存储、对象读取、头像映射与文案格式化。 |
| `src/NuGet.Config` | NuGet 源指向 YumeHatsuyuki 镜像。 |
| `Managed/` | 存放游戏原始托管程序集，共 167 个 dll，约 48.85 MB。 |
| `libs/` | 预留第三方依赖库目录，当前只有 `.gitkeep`。 |
| `webui/` | WebUI 源码：Vite + Vue 3，包含 86 个 `src/` 文件、8 个 `public/` 文件、1 个回归测试与 5 个根目录文件，构建输出到 `src/WebUI/`。`api.js` 统一带 `X-DT-Async-Tasks: 1` 并兼容顶层与 `data` 内两种 `pending` 包装，自动轮询 `/api/task`（400 次 × 120ms 超时保护）；`apps/common/WarningModal.vue` + `styles/WarningModal.css` 提供高危配置关闭确认弹窗。 |
| `skills/` | 指令文件目录，包含 `adhd-ste`、`occam-razor`、`untrusted-input-security` 三个 `SKILL.md`。 |
| `tests/tools/mcp-verify.ps1` | 验证游戏内 MCP 桥接的 PowerShell 脚本，覆盖 initialize、tools/list、工具调用、错误路径与鉴权。 |
| `tests/tools/nextmusic-dl.mjs` | Node.js 脚本，从 nextmusic 接口按音质参数下载音频文件。 |
| `tests/tools/suggest-tags/` | `net7.0` 控制台工具，`PackageReference` 为 `Microsoft.CodeAnalysis.CSharp` 5.9.0，`NuGet.Config` 指向 YumeHatsuyuki 镜像。程序按旧布局读取 `DT_Tools/DT_Tools.csproj` 与 `tools/suggest-tags/game-map.json`，该路径与新布局不一致。 |
| `tests/tools/ChatHistoryHarness/` | 链接实际聊天历史源码，在内存生命周期夹具中验证启停、键盘导航与空闲查询。 |
| `tests/tools/WebTabletPhoto/` | 链接实际照片事件与缓存源码，在模拟发布事件中验证去重、缓存上限与会话切换。 |
| `tests/tools/BanBoardDisplay/` | 链接实际名单展示逻辑，验证惰性排序、并发换代与分配。 |
| `webui/tests/banboard-poll.test.mjs` | 受控时钟与窗口可见性下的封神榜读取回归。 |
| `.github/workflows/build.yml` | 在 `main` 与版本分支上配置 .NET 与 Node，构建 `src/DT_Tools.csproj`（含 `webui/` 前端构建），上传 `DT_Tools.dll` 与 `WebUI/`。 |
| `.github/workflows/release.yml` | 响应 `v*` tag，按 `src/DT_Tools.csproj` 的 `Version` 校验 tag 与 `main` 历史，构建后将 `DT_Tools.dll` 与 `WebUI/` 打包为 `DT_Tools-<tag>.zip` 并创建 Release。 |

## 依赖边界

- `src/DT_Tools.csproj` 引用 `Managed/` 中的游戏与第三方程序集，清单见组件职责表；`System.Drawing.dll` 仅以 `GameDrawing` 别名提供 `PhotoSend` 使用。
- `src/` 的 NuGet 依赖为 `BepInEx.Core`、`BepInEx.PluginInfoProps`、`HarmonyX`，并启用 `BepInEx.Analyzers`。
- `webui/` 由 `src/DT_Tools.csproj` 的 `BuildWebUI` 目标调用 `npm ci` 与 `npm run build`，输出到 `src/WebUI/`；`files` 路径与 `vite.config.js` 的 `outDir` 必须保持一致。
- `src/WebUI/` 是构建产物，`.gitignore` 已忽略；插件运行时从程序集所在目录的 `WebUI/` 读取静态文件。
- `libs/` 当前为空，`src/` 未引用该目录。
- `Managed/` 与 `libs/` 不被任何工作流直接使用。
- `.github/workflows/` 依赖 `src/DT_Tools.csproj`、`webui/package-lock.json` 及其构建产物路径。
- `tests/tools/` 独立于插件构建，工作流不构建该目录。
- `skills/` 与 `AGENTS.md` 是指令文件，不参与构建。

## 版本库状态

| 路径 | 状态 |
| --- | --- |
| `.github/workflows/build.yml`、`.github/workflows/release.yml` | 已跟踪 |
| `.gitignore`、`LICENSE` | 已跟踪 |
| `src/DT_Tools.csproj`、`src/Plugin.cs`、`src/Log.cs`、`src/Core/` 下 20 个源文件、`src/NuGet.Config` | 已跟踪 |
| `src/Features/` 下 103 个目录、333 个源文件 | 已跟踪 |
| `src/Commands/` 下 42 个目录与 7 个基础设施文件、共 149 个源文件 | 已跟踪 |
| `src/Automation/` 下 22 个源文件 | 已跟踪 |
| `src/WebConsole/` 下 44 个源文件 | 已跟踪 |
| `src/Game/` 下 50 个源文件（含 `Gamepad/` 与 `WebTablet/`） | 已跟踪 |
| `src/Features/SitOnChairs/data/` 下 7 个数据文件 | 已跟踪 |
| `webui/` 下 100 个文件（含 `node_modules/` 被忽略） | 已跟踪 |
| `src/WebUI/` | 构建产物，已忽略 |
| `libs/.gitkeep` | 已跟踪 |
| `tests/tools/` 下 13 个文件（含三套独立回归夹具） | 已跟踪 |
| `Managed/` 下 167 个 dll | 已跟踪 |
| `AGENTS.md` | 未跟踪 |
| `skills/` 下 3 个 `SKILL.md` | 未跟踪 |

`.gitignore` 规则为 `src/bin/`、`src/obj/`、`src/WebUI/`。这些目录是本地构建产物，已被忽略；`webui/node_modules/` 与 `tests/**/bin/`、`tests/**/obj/` 为本地生成目录，已忽略。
