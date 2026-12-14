# 从界面图标的几何定义导出 VSIX 图标，二者使用同一套路径和颜色。
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore
Add-Type -AssemblyName PresentationFramework
$base=Split-Path $PSScriptRoot -Parent
[xml]$theme=Get-Content "$base\src\KeyAtlas\Views\Theme.xaml" -Raw -Encoding UTF8
$drawings=$theme.SelectNodes("//*[local-name()='GeometryDrawing']")
if ($drawings.Count -ne 3) { throw 'Unexpected icon path count' }
$visual=[Windows.Media.DrawingVisual]::new()
$context=$visual.RenderOpen()
$context.PushTransform([Windows.Media.ScaleTransform]::new(4,4))
foreach($path in $drawings){
    $brush=[Windows.Media.SolidColorBrush]::new([Windows.Media.ColorConverter]::ConvertFromString($path.Brush))
    $context.DrawGeometry($brush,$null,[Windows.Media.Geometry]::Parse($path.Geometry))
}
$context.Pop()
$context.Close()
$image=[Windows.Media.Imaging.RenderTargetBitmap]::new(128,128,96,96,[Windows.Media.PixelFormats]::Pbgra32)
$image.Render($visual)
$encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($image))
$stream=[IO.File]::Create("$base\assets\KeyAtlas.png")
try {$encoder.Save($stream)} finally {$stream.Dispose()}
