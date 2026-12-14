# 从公开的 VSCT 提取默认快捷键。按命令组 GUID 和 ID 匹配，避免依赖本地化名称。
param([string]$InputVsct)
$ErrorActionPreference = 'Stop'
$url = 'https://raw.githubusercontent.com/codecadwallader/codemaid/dev/CodeMaid/CodeMaid.vsct'
$content = if ($InputVsct) { Get-Content -LiteralPath $InputVsct -Raw } else { (Invoke-WebRequest $url).Content }
[xml]$x = $content.TrimStart([char]0xfeff)
$b = $x.CommandTable.KeyBindings.KeyBinding
$group = $x.CommandTable.Symbols.GuidSymbol | Where-Object name -eq GuidCodeMaidMenuSet
$ids = @{}
foreach ($symbol in $group.IDSymbol) { $ids[$symbol.name] = [int]$symbol.value }
$keys = @{ '0xBA'=';'; '0xBC'=','; '0xBD'='-'; '0xBE'='.'; '0xBF'='/'; VK_F9='F9'; VK_SPACE='Space'; VK_OEM_7="'" }
$mods = @{ Control='Ctrl+'; Shift='Shift+'; ''='' }
$rows = foreach ($binding in $b) {
    if ($binding.guid -ne $group.name -or $binding.editor -ne 'guidVSStd97' -or
        $binding.key1 -ne 'M' -or $binding.mod1 -ne 'Control' -or !$ids.ContainsKey($binding.id) -or
        !$mods.ContainsKey([string]$binding.mod2)) { throw "Unexpected binding $($binding.OuterXml)" }
    $key = $binding.key2
    if ($keys.ContainsKey($key)) { $key = $keys[$key] }
    elseif ($key -notmatch '^[A-Z]$') { throw "Unknown key $key" }
    "$($group.value)`t$($ids[$binding.id])`tCtrl+M, $($mods[[string]$binding.mod2])$key"
}
if (!$rows) { throw 'No bindings found' }
@("# $url") + $rows | Set-Content -LiteralPath "$PSScriptRoot/../assets/catalog/codemaid.tsv" -Encoding utf8NoBOM
