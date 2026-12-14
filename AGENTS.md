# KeyAtlas 开发指引

## 项目边界

KeyAtlas 是 Windows x64 上的进程内 VSIX。支持 Visual Studio 2022 17.14 与 Visual Studio 2026。入口为 `KeyAtlas.slnx`。使用 .NET Framework 4.8 和完整 VS MSBuild。

- `src/KeyAtlas` 负责 VS SDK、DTE、窗口与浏览器入口。不要在业务项目引用 VS 或 WPF。
- `src/KeyAtlas.Core` 负责方案合并、排序、改绑、校验、回滚与本地化。命令 ID、按键、作用范围使用稳定标识，翻译仅用于显示。
- `tests/KeyAtlas.Tests` 使用 MSTest，不依赖运行中的 VS。每次改动候选、方案解析、保存或撤销逻辑时补充对应回归测试。
- `assets/catalog` 保存可复现的离线索引。生成方式见 README。不要在界面代码中手工维护按键推荐表。
- `build` 放置构建与数据采集脚本。不要提交 `bin`、`obj`、`artifacts`、用户设置或包含本机路径的日志。

## 约定

- 使用显式构造函数。为非显然的行为补充中文注释，先说明职责，再解释约束。
- `Localizations/en.toml` 与 `zh-hans.toml` 保持键一致，使用 dotnetCampus.SourceLocalizations 强类型资源。检查两种语言的截断、快捷键、帮助和悬停提示。
- VSIX ID、包 GUID 与菜单 GUID 保持兼容。品牌更名不重置现有用户的扩展标识。
- DTE 只在 VS 主线程使用，长枚举分批让出消息循环。只有用户明确保存或撤销时才写入绑定。保留不相关按键，写后回读，失败尝试恢复。禁止直接修改用户注册表或 CurrentSettings.vssettings。
- 新增 VS 方案只在干净的 `/RootSuffix KeyAtlasSeed` 实例采集。验证安装、切换方案和写入请使用独立实验实例。禁止在日常 VS 配置中跑自动化改绑。
- 涉及外部链接时，只有点击相应入口才调用默认浏览器。不要在工作台运行时下载键表、上传设置或静默打开网页。

## 构建验证

在根目录运行 `pwsh -File .\build\Build.ps1`。发行包优先由 VS 2022 17.14 构建，输出 `artifacts/Release/KeyAtlas-<版本号>.vsix`。需要单独验证新版工具链时使用 `-VisualStudio 2026`。解决方案依赖 VS SDK，不使用 dotnet build 替代 VS 发行打包。

交付前检查 VSIX 内容，分别在两个版本的隔离实例中测试 Ctrl+N、Ctrl+K / Ctrl+C、作用范围、撤销、语言和帮助。说明哪些已经实测，哪些仅做单元验证。人工打开 GitHub 和赞赏页前先确认占位链接是否已更新。
