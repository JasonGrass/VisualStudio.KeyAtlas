<p align="center"><img src="assets/KeyAtlas.png" width="76" alt="KeyAtlas"></p>

[English](README.en.md) [简体中文](README.md)

# KeyAtlas · Shortcut Explorer

[![Visual Studio Marketplace](https://img.shields.io/badge/Visual%20Studio%20Marketplace-KeyAtlas-5C2D91?logo=visualstudio)](https://marketplace.visualstudio.com/items?itemName=KeyAtlas.KeyAtlas)

KeyAtlas is a Visual Studio extension that lets you press a shortcut to see its current bindings, compare commands across keyboard schemes, and reassign it.

**Press a shortcut, choose a command, and save.** No need to guess the command name or switch your entire keyboard scheme.

**Open Visual Studio → Tools → KeyAtlas…** after installation, or run `Tools.KeyAtlas` in the Visual Studio Command Window.


![Previewing a change to Ctrl+N](assets/screenshots/shortcut-en.png)

## Get started

1. To install a local build, close the target Visual Studio instances, double-click `artifacts/Release/KeyAtlas.vsix`, and select the instances to install into.
2. Open **Tools → KeyAtlas…**. Press **Ctrl+N** or choose an example. Enable **Two-stroke shortcut** to record a chord like Ctrl+K, Ctrl+C. Esc cancels recording. Clear only resets the recorder.
3. Choose **New File** or another command. Select a result to see its sources. Search by name, command ID or existing shortcut, or use **Browse all commands**.
4. Choose a scope, review the changes and click **Save**. KeyAtlas reads the result back for verification. **Undo last change** restores the most recent successful edit while this window is open.

| Scope                                       | Effect                                                                |
|---------------------------------------------|-----------------------------------------------------------------------|
| All scopes (default)                        | Assign globally and remove readable local overrides of this shortcut. |
| Global                                      | Change the global assignment and retain local overrides.              |
| Text Editor, XAML Designer or another scope | Change the binding only in that scope.                                |

KeyAtlas blocks conflicting chord prefixes. Use the VS Import and Export Settings wizard to back up your keyboard settings before extensive changes. **VS keyboard settings ↗** closes KeyAtlas and opens the native VS keyboard page. Save your changes first. Closing ends the undo history and discards imported suggestions.

**Settings & help → Language** follows the VS display language by default. KeyAtlas supports English and Simplified Chinese, falling back to English for other languages. An explicit preference is remembered per instance.

![Illustrated guide](assets/screenshots/guide-en.png)

## Where suggestions come from

Current bindings appear first, followed by matches across schemes and recent commands used in this window. Each command appears once. Only readable commands registered in the current VS instance are offered. **Settings & help → Sources** shows available and total mappings, local paths and embedded resources. Filter by name, file path or live command ID.

![Local scheme paths](assets/screenshots/sources-en.png)

| Source                                                                                   | Coverage                                                                                                                                                                                              |
|------------------------------------------------------------------------------------------|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Current instance                                                                         | [EnvDTE.Command.Bindings](https://learn.microsoft.com/en-us/dotnet/api/envdte.command.bindings?view=visualstudiosdk-2022) includes bindings exposed by extensions. Refresh after an extension loads.  |
| VS schemes                                                                               | The default and eight additional schemes per VS major version. KeyAtlas checks VSK hashes and reads supported changes. VS compatibility schemes and similarly named extension snapshots are separate. |
| [ReSharper](https://www.jetbrains.com/help/resharper/Reference__Keyboard_Shortcuts.html) | 202 mappings across the Visual Studio and IntelliJ IDEA snapshots.                                                                                                                                    |
| [CodeMaid](https://github.com/codecadwallader/codemaid/blob/dev/CodeMaid/CodeMaid.vsct)  | 27 default bindings from the VSCT, matched by command group GUID and ID.                                                                                                                              |
| [Visual Assist](https://www.wholetomato.com/learn/keyboardshortcuts)                     | Two navigation bindings with verified command names, Alt+G and Shift+Alt+O.                                                                                                                           |
| Imported settings                                                                        | Import reads inherited bindings, removals and additions from .vssettings for suggestions in this session only. No VS settings are applied on import.                                                  |

Extensions can handle keys privately. KeyAtlas only sees bindings exposed to VS, including for tools such as [CodeRush](https://docs.devexpress.com/CodeRushForRoslyn/117588/configuration-options/shortcut-settings) and [VsVim](https://github.com/VsVim/VsVim/wiki/Troubleshooting-the-Keyboard). Unsupported VSK files are reported and existing snapshots retained. Editor context, extensions and OS-reserved keys can change actual behavior. Tab navigates, Esc cancels, and the Windows key is unsupported. If a command uses an unrecognized localized key name, KeyAtlas stops before writing. Use VS keyboard settings for that binding.

### Privacy and recovery

KeyAtlas works offline. VS stores bindings. KeyAtlas reads scope IDs from the instance’s settings snapshot and stores language preferences under `%LOCALAPPDATA%\KeyAtlas\<instance>\language.txt`. Multi-command edits are not atomic. KeyAtlas attempts to restore prior bindings on error. Refresh and inspect the results if a partial change is reported. GitHub and Support currently open the GitHub home page only when clicked.

## Build and test

Install the Visual Studio extension development workload, .NET Framework 4.8 targeting pack and .NET SDK. Open [KeyAtlas.slnx](KeyAtlas.slnx) or run the following commands from the repository root. The script uses full MSBuild, runs MSTest and verifies the package in `artifacts/Release/KeyAtlas.vsix`. The release build prefers VS 2022 17.14.

```powershell
pwsh -File .\build\Build.ps1
pwsh -File .\build\Build.ps1 -VisualStudio 2026
```

[KeyAtlas](src/KeyAtlas) hosts the VSIX, DTE integration and WPF views. [KeyAtlas.Core](src/KeyAtlas.Core) owns the index, binding edits, recovery and translations. [Tests](tests/KeyAtlas.Tests) run without VS. See [AGENTS.md](AGENTS.md) for development guidelines.

### Refresh snapshots and add providers

Normal builds use checked-in snapshots. Run VS collection only in a clean, dedicated instance from the appropriate developer PowerShell. The exporter switches schemes in that instance and attempts to restore the previous scheme. Vendor exporters fetch public tables by default and also accept local input files.

```powershell
$instance = Start-Process devenv.exe -ArgumentList '/RootSuffix KeyAtlasSeed /NoSplash' -PassThru
# Complete first-run setup before exporting
.\build\Export-VsCatalog.ps1 -LabId $instance.Id
.\build\Export-ReSharperCatalog.ps1
.\build\Export-CodeMaidCatalog.ps1
.\build\Export-VisualAssistCatalog.ps1
.\build\Build.ps1
```

Implement [ISchemeProvider](src/KeyAtlas.Core/Catalog/SchemeProviders.cs) and register it in [SchemeCatalog.Load](src/KeyAtlas.Core/Catalog/SchemeCatalog.cs). Reuse `ExtensionTableProvider` for tab-separated command ID, shortcut and scheme name columns. Record the source location and cover absent extensions, duplicate commands and representative shortcuts with tests.

## License

KeyAtlas is licensed under the [GNU General Public License version 3](LICENSE.txt) (GPL-3.0-only).
