# 提取厂商同时公开了默认按键与命令标识的条目。不要根据显示名称猜测命令 ID。
param([string]$InputHtml)
$ErrorActionPreference = 'Stop'
$url = 'https://www.wholetomato.com/learn/keyboardshortcuts'
$html = if ($InputHtml) { Get-Content -LiteralPath $InputHtml -Raw } else { (Invoke-WebRequest $url).Content }
# 命令标识出处见下方各功能的官方说明。
$commands = [ordered]@{
    # https://www.wholetomato.com/documentation/configuration/keyboard-shortcuts
    'GoTo Implementation' = 'VAssistX.GotoImplementation'
    # https://www.wholetomato.com/documentation/navigation/open-file-in-solution
    'Open File in Solution' = 'VAssistX.OpenFileInSolutionDialog'
}
$rows = foreach ($name in $commands.Keys) {
    $pattern = '<td>\s*' + [regex]::Escape($name) + '\s*(?:</td>)?\s*<td>\s*([A-Za-z+]+)\s*<'
    $match = [regex]::Match($html, $pattern, 'IgnoreCase')
    if (!$match.Success) { throw "Missing shortcut for $name" }
    "$($commands[$name])`t$($match.Groups[1].Value)`tVisual Assist"
}
@("# $url") + $rows | Set-Content -LiteralPath "$PSScriptRoot/../assets/catalog/visualassist.tsv" -Encoding utf8NoBOM
