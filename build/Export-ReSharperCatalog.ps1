# 仅提取动作别名和快捷键组合。遇到第三方网页结构变化时保留已验证的目录。
[CmdletBinding()]
param([string]$InputHtml)

$ErrorActionPreference='Stop'
$source='https://www.jetbrains.com/help/resharper/Reference__Keyboard_Shortcuts.html'
$html=if ($InputHtml) { Get-Content -LiteralPath $InputHtml -Raw } else { (Invoke-WebRequest $source -TimeoutSec 30).Content }

function ConvertTo-KeyGesture([string] $raw) {
    $raw=[Net.WebUtility]::HtmlDecode(($raw -replace '<[^>]+>','')).Trim()
    if ($raw -eq 'N/A' -or !$raw -or $raw -match '\[digit\]|,[A-Z],|^Esc$|^Tab$') {return}
    $strokes=foreach ($s in ($raw -split '\s+')) {
        $tokens=$s -split '\+'
        $key=switch ($tokens[-1]) {
            'Insert' {'Ins'}
            'Delete' {'Del'}
            'Back' {'Bkspce'}
            'PageUp' {'PgUp'}
            'PageDown' {'PgDn'}
            {$_ -in 'Left','Right','Up','Down'} {"$_ Arrow"}
            default {$tokens[-1]}
        }
        if(!$key) {return}
        if($key -match '^D([0-9])$') {$key=$Matches[1]}
        $prefix=''
        if($tokens -contains 'Control' -or $tokens -contains 'Ctrl') {$prefix+='Ctrl+'}
        if($tokens -contains 'Shift') {$prefix+='Shift+'}
        if($tokens -contains 'Alt') {$prefix+='Alt+'}
        $prefix+$key
    }
    $strokes -join ', '
}

$rows=foreach($tr in [regex]::Matches($html,'(?s)<tr\b[^>]*>(.*?)</tr>')) {
    $cells=[regex]::Matches($tr.Value,'(?s)<td\b[^>]*>(.*?)</td>')
    if($cells.Count -ne 4 -or $cells[3].Value -notmatch '\b(ReSharper_[A-Za-z0-9_]+)\b') {continue}
    $command="ReSharper."+$Matches[1]
    foreach ($i in 1,2) {
        $scheme=if($i -eq 1) {'ReSharper · Visual Studio'} else {'ReSharper · IntelliJ IDEA'}
        foreach ($kbd in [regex]::Matches($cells[$i].Value,'(?s)<kbd\b[^>]*>(.*?)</kbd>')) {
            $key=ConvertTo-KeyGesture $kbd.Groups[1].Value
            if ($key) {"$command`t$key`t$scheme"}
        }
    }
}
$rows=@($rows|Sort-Object -Unique)
if ($rows.Count -lt 120 -or $rows -notcontains "ReSharper.ReSharper_GotoType`tCtrl+N`tReSharper · IntelliJ IDEA") {
    throw "Unexpected JetBrains format ($($rows.Count) entries)"
}
$file=Join-Path $PSScriptRoot '..\assets\catalog\resharper.tsv'
[IO.File]::WriteAllLines($file, [string[]](@("# $source")+$rows),[Text.UTF8Encoding]::new($false))
$rows.Count
$rows | Where-Object {$_ -match 'GotoType\t|GotoFile\t|, |digit'} |Select-Object -First 10
