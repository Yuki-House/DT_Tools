# 项目结构

```text
src/
├── Plugin.cs              插件入口
├── Core/                 注册、配置、生命周期、日志与公共基础设施
├── Game/                 原生游戏对象及平台适配
├── Commands/             参数化命令入口
├── Automation/           自动化入口及生命周期
├── Features/             布尔开关控制的功能与补丁
├── WebConsole/           HTTP、WebSocket、MCP、鉴权、路由与序列化
└── WebUI/                前端构建产物（忽略）
webui/
├── src/apps/              按应用划分的 Vue 页面
├── src/desktop/           窗口与桌面
├── src/composables/       公共前端组合逻辑
├── src/api.js            统一 HTTP 客户端
└── tests/                 前端回归
tests/tools/               独立工具与回归夹具
Managed/                   游戏与平台引用程序集
libs/                      额外依赖（当前无运行时引用）
.github/workflows/         构建与发行
```

## 模块边界

- 三类入口保持独立。一个模块拥有自己的业务状态、启停与资源释放；共同规则只有一个实现。跨入口共享业务到确有需要时再建立独立模块；跨模块共享数据使用明确的不可变数据契约，一个发布者；区分快照、事件、请求。JSON 用于接口、存档和调试，不在每帧序列化；实际存在第二个使用者才提取公共数据契约，不预建总线。
- Core 为公共基础设施，不反向依赖具体功能；Game 负责原生适配；WebConsole 不重复实现模块业务；前端不复制后端状态规则。
- 既有 FeatureLoader 按命名空间发现补丁，配置段及键与类型/字段名相关。移动文件时保留现有命名空间、类型名、配置键、命令名及 API 响应契约。

## 功能目录样板

```text
Features/ChatHistory/
├── Feature.cs           声明、配置、启停
├── HistoryBuffer.cs     历史去重与裁剪
├── HistoryCursor.cs     历史步进与草稿
├── HistoryStore.cs      频道与容量策略
├── InputNavigation.cs   输入框挂载与导航
├── Patch.Mount.cs       原生窗口事件入口
└── Patch.Record.cs      原生消息记录入口
```

简单模块只保留需要的文件。文件名直接表明职责，不创建空层或重复通用服务。已迁移的模块由独立结构检查与行为回归验收；结构筛查不替代代码审查。

## 构建与验收

- `global.json` 固定 .NET SDK 基线；插件目标 `netstandard2.1`，版本号在 `src/DT_Tools.csproj`。
- `GameManaged` 指向匹配游戏版本的引用程序集目录，默认 `Managed/`；不随发行包复制整套游戏程序集。NuGet 来源见 `src/NuGet.Config`；`System.Drawing.dll` 以 `GameDrawing` 别名引用。
- WebUI 由 Vite 生成到 `src/WebUI/`，构建后复制至插件输出目录；`vite.config.js` 输出目录与 `BuildWebUI`/复制目标保持一致。`SkipWebUIBuild=true` 仅跳过前端构建。版本分支 push/PR 触发 Build；正式发行由版本 tag 或配置的发布入口触发，校验版本及 main 历史。

```sh
dotnet build src/DT_Tools.csproj -c Release
dotnet run --project tests/tools/ChatHistoryHarness
dotnet run --project tests/tools/ChatHistoryHarness -- idle
dotnet run --project tests/tools/WebTabletPhoto
dotnet run --project tests/tools/BanBoardDisplay -c Release
node --test webui/tests/banboard-poll.test.mjs
node tests/tools/Architecture/verify.mjs
node --test tests/tools/Architecture/verify.test.mjs
```

测试夹具独立于生产程序集；不提交 bin、obj、node_modules、WebUI 等生成文件。游戏内验收及真实帧时间单独记录。

## 独立地基原型

```text
foundation/
├── DT_Tools.Foundation.csproj  显式编译白名单
├── Plugin.cs                   生命周期入口
├── FeatureManifest.cs          显式注册清单
├── Core/                       注册、主线程启停与资源归属
├── Features/<Name>/            独立功能及配置绑定、原生适配、纯逻辑
└── migration.json              旧入口逐项迁移和验收状态
```

各功能独立拥有状态，跨模块共享数据须通过明确的不可变契约；不引用其他功能实现。正式发行始终只有 `src/Plugin.cs`、原 GUID、原配置文件及原 UI；Foundation 是互斥的验证宿主，不一起打包。两个宿主需要相同的纯算法或常量时，链接同一份明确列出的源文件，不引用对方程序集。

`migration.json` 的 `status` 描述验证宿主，不等于上线。生产注册默认归每行的 `source`；只有实际接替原入口时才在 `production.overrides` 按原 ID 指定新的 `source` 和 `symbol`，在同一提交移除旧注册。若原地替换实现，稳定入口的路径和符号可以不变；在新实现成为唯一执行者且通过核对后，显式登记同一归属即可，不必为了计数搬文件。迁移前后核对配置键/默认值、输入输出、启停/卸载；无法离线确认的游戏行为单列。共享叶子不算整项迁移。

迁移顺序：先固定旧入口、配置和调用方契约；将等价纯逻辑归入原模块；按模块替换原生适配、启停和状态所有权；最后移除重复的验证实现。没有语义对等及真实运行证据的模块仍由原入口负责。

```sh
dotnet build foundation/DT_Tools.Foundation.csproj -c Release
node --test tests/tools/Architecture/foundation.test.mjs tests/tools/Architecture/migration.test.mjs
node tests/tools/Architecture/migration.test.mjs --report
node tests/tools/Architecture/migration.test.mjs --release-owners
```

每个 `tests/tools/Foundation*` 工程对应独立功能或生命周期契约；真实游戏验证单独记录。`--report` 分别显示试验宿主覆盖、实际接替生产注册数、原行为完整验证数。严格门 `MIGRATION_READY=1` 要求旧清单逐项完成生产切换、全量语义及实机验收；主动排除、局部实现、未测与共享叶子都不算通过。
