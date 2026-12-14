<p align="center"><img src="assets/KeyAtlas.png" width="76" alt="KeyAtlas"></p>

[English](README.en.md) [简体中文](README.md)

# KeyAtlas · Shortcut Explorer

[![Visual Studio Marketplace](https://img.shields.io/badge/Visual%20Studio%20Marketplace-KeyAtlas-5C2D91?logo=visualstudio)](https://marketplace.visualstudio.com/items?itemName=KeyAtlas.KeyAtlas)

KeyAtlas 是一款 Visual Studio 快捷键管理扩展，让你通过按键反查当前绑定、对比不同方案中的候选命令，并直接重新分配快捷键。

**按下你想用的快捷键，选一个功能，保存。** 无需先猜命令名，也不用切换整套键盘方案。

**安装后从这里打开 → Visual Studio 菜单「工具 → KeyAtlas…」**（英文界面 **Tools → KeyAtlas…**）。也可以在 VS 命令窗口执行 `Tools.KeyAtlas`。


![从 Ctrl+N 反查命令，预览切换到新建项目](assets/screenshots/shortcut-zh.png)

## 哪个命令占用了我的快捷键？

在编辑器里按 **Ctrl+N** 打开了搜索，你却想新建文件。用 KeyAtlas 录入一次，就能看到这个键在全局、文本编辑器等范围分别执行什么。选择 **新建文件**，检查预览，点击 **保存**。其他快捷键仍保留。

- **从按键找功能**。对照多套方案，直接选一个当前 VS 已注册的命令。找不到时可按名称、命令 ID 或已有按键搜索全部命令。
- **只更改指定范围**。预览即将移除、添加的绑定与仍然生效的局部覆盖。有两段按键前缀冲突时阻止保存。
- **查证每条推荐**。选中候选可展开来源。右上角 **设置与帮助 → 方案来源** 展示可用映射数、快照和本机路径，支持按命令 ID 搜索实时绑定。
- **保存后可撤销**。写入后回读校验，工作台关闭前可以撤销最后一次成功修改。

## 快速开始

1. 若从本地构建安装，关闭目标 VS 实例，双击构建生成的 `artifacts/Release/KeyAtlas-<版本号>.vsix`，选择目标实例并完成安装。
2. 打开 **工具 → KeyAtlas…**，或在 VS 命令窗口执行 `Tools.KeyAtlas`。
3. 按快捷键或点击示例。录入两段按键时勾选“两段快捷键”，依次按 Ctrl+K、Ctrl+C。按 Esc 取消录入。
4. 选择功能。找不到时按命令名称、命令 ID 或已有快捷键搜索，也可以点击“选择其他命令”展开完整列表。
5. 选择范围，检查预览，点击 **保存**。在关闭窗口之前，可以点击 **撤销上次修改**。

| 范围                     | 选用场景                                                            |
|--------------------------|---------------------------------------------------------------------|
| 统一使用（默认）           | 在全局绑定目标功能，移除可读取的同键局部覆盖。预览会列出受影响的范围。 |
| 全局                     | 只修改全局绑定，仍允许局部覆盖。                                      |
| 文本编辑器、XAML 设计器等 | 仅修改所选范围，其他范围维持原样。                                    |

“清除”仅清空录入框。单键与两段按键的前缀冲突时会阻止保存，避免覆盖整组命令。批量调整前建议通过 VS 的“导入和导出设置”备份键盘设置。

右上角 **VS 键盘设置 ↗** 会关闭工作台并直接打开 VS 自带的键盘选项。请先保存需要的更改。关闭后，导入的方案与撤销记录会一起清空。

**设置与帮助 → 界面语言** 默认跟随 VS。支持简体中文和英文，其他语言回退到英文。手动选择会按实例记住，选择“跟随 Visual Studio”可恢复默认行为。

<details>
<summary>查看首次使用引导和帮助页</summary>

![首次打开的三个快捷键示例](assets/screenshots/welcome.png)

![工作台帮助](assets/screenshots/guide-zh.png)

</details>

## 候选从哪里来

当前绑定排在前面，其次是方案推荐和本次窗口内用过的命令。同一命令只显示一次。没有安装对应扩展时，仍可查看快照信息，未注册的命令不会进入候选列表。

![搜索 .vsk 查看本机方案的文件路径](assets/screenshots/sources-zh.png)

| 来源                                                                                     | 可读取的内容                                                                                                                                                                 |
|------------------------------------------------------------------------------------------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| 当前实例                                                                                 | [EnvDTE.Command.Bindings](https://learn.microsoft.com/en-us/dotnet/api/envdte.command.bindings?view=visualstudiosdk-2022) 提供 VS 和其他扩展公开的绑定。加载扩展后点击“刷新”。 |
| VS 键盘方案                                                                              | 按 VS 主版本读取默认方案和 8 套附加方案。核对 IDE 目录中 .vsk 文件的哈希，对新文件或变更的已知格式解析差异。VS 附带的 Visual Assist、ReSharper 同名方案与厂商扩展的方案分开列出。 |
| [ReSharper](https://www.jetbrains.com/help/resharper/Reference__Keyboard_Shortcuts.html) | 从官方对照表提取 Visual Studio、IntelliJ IDEA 两套快照，共 202 条映射。                                                                                                         |
| [CodeMaid](https://github.com/codecadwallader/codemaid/blob/dev/CodeMaid/CodeMaid.vsct)  | 从 VSCT 提取 27 条默认映射，通过命令组 GUID 和编号匹配本机命令。                                                                                                               |
| [Visual Assist](https://www.wholetomato.com/learn/keyboardshortcuts)                     | 目前提取两项已核对命令 ID 的导航键，Alt+G 和 Shift+Alt+O。                                                                                                                     |
| 自定义方案                                                                               | “导入方案”读取 .vssettings 的继承、移除与新增条目。只补充候选，不执行 VS 设置导入。                                                                                              |

**使用边界**　扩展可能有自己的快捷键系统，例如 [CodeRush 的上下文快捷键](https://docs.devexpress.com/CodeRushForRoslyn/117588/configuration-options/shortcut-settings) 和 [VsVim 的按键处理](https://github.com/VsVim/VsVim/wiki/Troubleshooting-the-Keyboard)。KeyAtlas 可读取暴露给 VS 的部分，暂未解析这两者的内部配置。VSK 二进制格式可能随 VS 版本变化，无法识别时会提示并保留已有快照。扩展自行拦截按键、当前编辑器上下文及操作系统保留按键，都可能影响实际执行。录入框支持常见组合键、功能键和两段快捷键，保留 Tab 导航、Esc 取消，不支持 Windows 键。若受影响命令含无法安全回写的本地化键名，工作台会在写入前停止，请改用右上角的 VS 键盘设置。

**设置与隐私**　运行时不需要网络。绑定由 VS 保存，KeyAtlas 只读当前实例的设置快照以补充作用范围 GUID。语言偏好保存在 `%LOCALAPPDATA%\KeyAtlas\<实例>\language.txt`。VS 多命令写入没有原子事务，失败时尝试恢复。如果提示部分更改可能生效，请刷新并检查。GitHub 和赞赏按钮仅在点击后打开 GitHub 首页，正式链接待补充。

## 构建与测试

安装 Visual Studio 的“Visual Studio 扩展开发”工作负载、.NET Framework 4.8 目标包和 .NET SDK。使用完整 MSBuild，首次还原需要 NuGet 或本地缓存。

```powershell
# 从仓库根目录构建，自动执行 MSTest 并检查 VSIX 内容
pwsh -File .\build\Build.ps1

# 使用选定的工具链
pwsh -File .\build\Build.ps1 -VisualStudio 2026
```

发行包优先使用 VS 2022 17.14 工具链。输出为 `artifacts/Release/KeyAtlas-<版本号>.vsix`，文件名中的版本号取自包内清单。在 VS 中打开 [KeyAtlas.slnx](KeyAtlas.slnx)，使用 Debug 配置调试独立 Exp 实例。

| 目录                                         | 职责                                                                   |
|----------------------------------------------|------------------------------------------------------------------------|
| [src/KeyAtlas](src/KeyAtlas)                 | VSIX 入口、工具菜单、DTE 适配及 WPF 工作台                               |
| [src/KeyAtlas.Core](src/KeyAtlas.Core)       | 候选索引、绑定计划、恢复逻辑和 dotnetCampus.SourceLocalizations 双语资源 |
| [tests/KeyAtlas.Tests](tests/KeyAtlas.Tests) | 独立 MSTest 测试，不写入 VS 快捷键                                      |
| [assets](assets)                             | 方案快照、应用图标、界面截图                                             |
| [build](build)                               | 构建、校验、图标导出和索引更新脚本                                       |

### 更新方案数据

普通构建直接使用仓库内快照。更新 VS 快照时，请在对应版本的开发者 PowerShell 中启动干净的专用实例，完成首次启动向导。脚本会验证进程和注册表后缀，切换该实例的方案，采集结束后尝试切回原方案。不要用已有个人设置的实例采集。

```powershell
$instance = Start-Process devenv.exe -ArgumentList '/RootSuffix KeyAtlasSeed /NoSplash' -PassThru
# 等专用实例初始化完成
.\build\Export-VsCatalog.ps1 -LabId $instance.Id

# 以下三个导出脚本默认访问对应厂商网站，也可提供本地输入文件
.\build\Export-ReSharperCatalog.ps1
.\build\Export-CodeMaidCatalog.ps1
.\build\Export-VisualAssistCatalog.ps1
.\build\Build.ps1
```

快照生成器只记录命令、按键、作用范围以及方案来源。提交前检查生成差异。图标由 `build/Export-Icon.ps1` 从工作台的矢量图形导出。工程约定见 [AGENTS.md](AGENTS.md)。

### 接入更多扩展

在 [SchemeProviders.cs](src/KeyAtlas.Core/Catalog/SchemeProviders.cs) 中实现 `ISchemeProvider`，在 [SchemeCatalog.Load](src/KeyAtlas.Core/Catalog/SchemeCatalog.cs) 注册。已有命令名的快照可以复用 `ExtensionTableProvider`，每行依次写命令 ID、按键、来源名，以制表符分隔。其他格式应记录来源路径并添加映射，同时补充未安装、重复命令和典型按键测试。

## 许可证

KeyAtlas 采用 [GNU 通用公共许可证第 3 版](LICENSE.txt)（GPL-3.0-only）。
