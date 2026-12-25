param([switch]$Test)
$ErrorActionPreference='Stop'
$out=Join-Path $PSScriptRoot 'out'
[IO.Directory]::CreateDirectory($out) | Out-Null
Push-Location (Join-Path $PSScriptRoot 'src')
try {
Add-Type -AssemblyName System.Drawing
$ico=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $out 'GrabResize.ico')))
$sizes=@(16,20,24,32,40,48,64,128,256)
$ico.Write([uint16]0)
$ico.Write([uint16]1)
$ico.Write([uint16]$sizes.Count)
$offset=6+16*$sizes.Count
$images=@()
foreach($size in $sizes){
 $bmp=[Drawing.Bitmap]::new($size,$size)
 $g=[Drawing.Graphics]::FromImage($bmp)
 $g.SmoothingMode='AntiAlias'
 $g.ScaleTransform(($size/64.0),($size/64.0))
 $p=[Drawing.Drawing2D.GraphicsPath]::new()
 $p.AddArc(1,1,26,26,180,90)
 $p.AddArc(37,1,26,26,270,90)
 $p.AddArc(37,37,26,26,0,90)
 $p.AddArc(1,37,26,26,90,90)
 $p.CloseFigure()
 $brush=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(0,123,99))
 $g.FillPath($brush,$p)
 $brush.Dispose()
 $pen=[Drawing.Pen]::new([Drawing.Color]::White,5.4)
 $pen.LineJoin='Round'
 $pen.StartCap='Round'
 $pen.EndCap='Round'
 $g.DrawLines($pen,[Drawing.Point[]]@([Drawing.Point]::new(14,32),[Drawing.Point]::new(14,15),[Drawing.Point]::new(46,15),[Drawing.Point]::new(46,23)))
 $pen.Color=[Drawing.Color]::FromArgb(180,255,219)
 $g.DrawLine($pen,25,26,48,49)
 $g.DrawLine($pen,33,49,48,49)
 $g.DrawLine($pen,48,34,48,49)
 $ms=[IO.MemoryStream]::new()
 $bmp.Save($ms,[Drawing.Imaging.ImageFormat]::Png)
 $images+=,($ms.ToArray())
 $ico.Write([byte]($size%256));$ico.Write([byte]($size%256));$ico.Write([uint16]0);$ico.Write([uint16]1);$ico.Write([uint16]32)
 $ico.Write([int]$ms.Length);$ico.Write([int]$offset)
 $offset+=$ms.Length
 $pen.Dispose();$p.Dispose();$g.Dispose();$ms.Dispose();$bmp.Dispose()
}
foreach($i in $images){$ico.Write([byte[]]$i)}
$ico.Close()
$cc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$opts=@('/nologo','/optimize+','/platform:x64','/codepage:65001','/win32icon:..\out\GrabResize.ico','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','Windows.cs','Settings.cs','Input.cs','Resize.cs','Interface.cs','App.cs')
if($Test){
 & $cc /target:exe /main:Palm.Tests /out:..\out\Tests.exe @opts ..\tests\Tests.cs
 if($LASTEXITCODE){throw 'Test build failed'}
 & '..\out\Tests.exe'
 if($LASTEXITCODE){throw 'Tests failed'}
}
 & $cc /target:winexe /out:..\out\GrabResize.exe @opts
 if($LASTEXITCODE){throw 'Build failed'}
} finally { Pop-Location }
