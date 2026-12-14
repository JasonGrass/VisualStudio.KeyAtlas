# 在无自定义设置的 KeyAtlasSeed 实例中，委托 Visual Studio 解析每套已安装的键盘方案。
# 接受已完成首次启动流程的进程号，绝不切换日常配置。
param([Parameter(Mandatory)][int]$LabId)
$ErrorActionPreference='Stop'
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
public static class ShortcutLabRot {
 [DllImport("ole32.dll")] static extern int GetRunningObjectTable(int reserved, out IRunningObjectTable table);
 [DllImport("ole32.dll")] static extern int CreateBindCtx(int reserved, out IBindCtx ctx);
 public static object ForPid(int processId) {
  IRunningObjectTable table; GetRunningObjectTable(0,out table);
  IBindCtx ctx; CreateBindCtx(0,out ctx);
  IEnumMoniker it; table.EnumRunning(out it); var m=new IMoniker[1];
  while (it.Next(1,m,IntPtr.Zero)==0) {
   string name;
   try {m[0].GetDisplayName(ctx,null,out name);}catch {continue;}
   if (name.Contains("VisualStudio.DTE") && name.EndsWith(":"+processId)) {
     object result; table.GetObject(m[0],out result); return result;
   }
  }
  throw new Exception("No experimental instance in ROT");
 }
}
"@
$processInfo=Get-CimInstance Win32_Process -Filter "ProcessId=$labId"
if($processInfo.CommandLine -notmatch '/RootSuffix\s+KeyAtlasSeed(\s|$)') {throw 'Expected KeyAtlasSeed'}
$dte=[ShortcutLabRot]::ForPid($labId)
$dte.RegistryRoot

if ($dte.RegistryRoot -notmatch '\\(17|18)\.0_[\da-f]+KeyAtlasSeed$') { throw 'Unexpected profile' }
$major=$Matches[1]
$directory=Split-Path $processInfo.ExecutablePath
$scheme=$dte.Properties('Environment','Keyboard').Item('SchemeName')
$original=$scheme.Value
$commands=$dte.Commands
$names=@('')+@(Get-ChildItem $directory -File -Filter '*.vsk' | Sort-Object Name | ForEach-Object BaseName)
$catalog=@{}
$lines=[Collections.Generic.List[string]]::new()
$lines.Add("# VS $major / $((Get-Item $processInfo.ExecutablePath).VersionInfo.FileVersion)")
$lines.Add("!Default")
foreach($name in $names[1..($names.Length-1)]) {
    $hash=(Get-FileHash -LiteralPath (Join-Path $directory "$name.vsk")).Hash
    $lines.Add("!$name`t$hash")
}
try {
    for ($s=0;$s -lt $names.Length;$s++) {
        $scheme.Value=$names[$s]
        Start-Sleep -Milliseconds 180
        if ($s -and $scheme.Value -ne $names[$s]) {throw "Scheme unavailable: $($names[$s])"}
        $count=$commands.Count
        $total=0
        for ($i=1; $i -le $count; $i++) {
            try {
                $c=$commands.Item($i)
                $keys=$c.Bindings
                if (!$keys) {continue}
                $name=$c.Name
                if (!$name -or $name -match '[\t\r\n]') {continue}
                foreach ($key in $keys) {
                    if ($key -notmatch '^(.+?)::(.+)$') {continue}
                    $scope=$Matches[1]
                    $gesture=$Matches[2]
                    $scope=switch ($scope) {
                        '全局' {'Global'}
                        '文本编辑器' {'Text Editor'}
                        'XAML 设计器' {'XAML Designer'}
                        '解决方案资源管理器' {'Solution Explorer'}
                        default {$scope}
                    }
                    $row="$name`t$gesture`t$scope"
                    if(!$catalog.ContainsKey($row)) {$catalog[$row]=[Collections.Generic.HashSet[int]]::new()}
                    [void]$catalog[$row].Add($s)
                    $total++
                }
            } catch [System.Runtime.InteropServices.COMException], [ArgumentException], [NotImplementedException] { continue }
        }
        "$($scheme.Value) $total"
        if($total -lt 250){throw 'Incomplete catalog'}
    }
} finally { $scheme.Value=$original }
foreach ($row in ($catalog.Keys | Sort-Object)) {
    $lines.Add("$row`t"+($catalog[$row] -join ','))
}
$path=Join-Path $PSScriptRoot "..\assets\catalog\vs$major.tsv"
[IO.File]::WriteAllLines($path,$lines,[Text.UTF8Encoding]::new($false))
"$path $($catalog.Count)"
