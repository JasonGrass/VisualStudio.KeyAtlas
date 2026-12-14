# 使用 VS 的完整 MSBuild。双版本发行包优先使用 VS 2022 的公开程序集。
[CmdletBinding()]
param(
    [ValidateSet("Release","Debug")][string] $Configuration="Release",
    [ValidateSet("Auto","2022","2026")][string] $VisualStudio="Auto",
    [switch] $SkipTests
)

$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$versions= switch($VisualStudio){
    '2022' { '[17.14,18.0)' }
    '2026' { '[18.0,19.0)' }
    default {'[17.14,18.0)'; '[18.0,19.0)'}
}
foreach($range in $versions) {
    $vs=& $vswhere -latest -products '*' -version $range -requires Microsoft.VisualStudio.Component.VSSDK -property installationPath
    if($vs){break}
}
if (!$vs) {throw '未找到 VS 2022 17.14 或 VS 2026 的 Visual Studio 扩展开发工作负载'}
$msbuild=Join-Path $vs 'MSBuild\Current\Bin\MSBuild.exe'
Write-Host "MSBuild $msbuild"
& $msbuild "$root\KeyAtlas.slnx" /restore /t:Rebuild "/p:Configuration=$Configuration" /p:DeployExtension=false /v:minimal /nologo /nr:false
if ($LASTEXITCODE) {throw 'KeyAtlas build failed'}
if (!$SkipTests) {
    $runner=Join-Path $vs 'Common7\IDE\CommonExtensions\Microsoft\TestWindow\vstest.console.exe'
    & $runner "$root\tests\KeyAtlas.Tests\bin\$Configuration\net48\KeyAtlas.Tests.dll" /Platform:x64 /Logger:console
    if ($LASTEXITCODE) {throw 'KeyAtlas tests failed'}
}
$package=Join-Path $root "src\KeyAtlas\bin\$Configuration\KeyAtlas.vsix"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::OpenRead($package)
try {
    foreach($asset in 'KeyAtlas.dll','KeyAtlas.png','KeyAtlas.Core.dll','KeyAtlas.pkgdef','dotnetCampus.Localizations.dll','extension.vsixmanifest','LICENSE.txt'){
        if(!$archive.GetEntry($asset)){ throw "Missing $asset" }
    }
    # 用包内清单的版本命名发布文件，确保文件名与安装器显示的版本一致。
    $manifestStream=$archive.GetEntry('extension.vsixmanifest').Open()
    try {
        $manifest=[xml]::new()
        $manifest.Load($manifestStream)
        $packageVersion=$manifest.PackageManifest.Metadata.Identity.Version
        if ($packageVersion -notmatch '\A[0-9]+(?:\.[0-9]+){1,3}\z') {
            throw 'VSIX manifest has a missing or invalid Identity Version'
        }
    } finally { $manifestStream.Dispose() }
} finally { $archive.Dispose() }
$out=Join-Path $root "artifacts\$Configuration"
[void][IO.Directory]::CreateDirectory($out)
$artifact=Join-Path $out "KeyAtlas-$packageVersion.vsix"
Copy-Item -LiteralPath $package -Destination $artifact -Force
Write-Host "VSIX $artifact"
