# Draws the Glassvo UI icon and compiles both programs with the C# compiler that ships with Windows.
param([string]$To = (Split-Path $PSScriptRoot))
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
$out = $To
# A pane of glass, blue to violet, with light falling across it.
function New-IconPng([int]$n) {
    $k = if ($n -lt 100) { 4 } else { 2 }; $z = $n * $k
    $b = New-Object Drawing.Bitmap $z, $z, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
    $m = $z * 0.045; $s = $z - 2 * $m; $d = $s * 0.52
    $p = New-Object Drawing.Drawing2D.GraphicsPath
    $p.AddArc($m, $m, $d, $d, 180, 90); $p.AddArc($m + $s - $d, $m, $d, $d, 270, 90); $p.AddArc($m + $s - $d, $m + $s - $d, $d, $d, 0, 90); $p.AddArc($m, $m + $s - $d, $d, $d, 90, 90); $p.CloseFigure()
    $r = New-Object Drawing.RectangleF 0, 0, $z, $z
    $f = New-Object Drawing.Drawing2D.LinearGradientBrush $r, ([Drawing.Color]::FromArgb(255, 60, 190, 255)), ([Drawing.Color]::FromArgb(255, 126, 62, 246)), 55
    $g.FillPath($f, $p); $g.SetClip($p)
    foreach ($q in @(0.74, 0.15, 215), @(1.03, 0.07, 150)) {
        $pen = New-Object Drawing.Pen ([Drawing.Color]::FromArgb($q[2], 255, 255, 255)), ($z * $q[1])
        $g.DrawLine($pen, [single](-0.1 * $z), [single](($q[0] + 0.1) * $z), [single](($q[0] + 0.1) * $z), [single](-0.1 * $z))
    }
    $top = New-Object Drawing.Drawing2D.LinearGradientBrush $r, ([Drawing.Color]::FromArgb(75, 255, 255, 255)), ([Drawing.Color]::FromArgb(0, 255, 255, 255)), 90
    $g.FillRectangle($top, 0, 0, $z, $z); $g.ResetClip()
    $rim = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(120, 255, 255, 255)), ($z * 0.018); $g.DrawPath($rim, $p); $g.Dispose()
    $o = New-Object Drawing.Bitmap $n, $n, ([Drawing.Imaging.PixelFormat]::Format32bppArgb); $h = [Drawing.Graphics]::FromImage($o); $h.InterpolationMode = 'HighQualityBicubic'; $h.PixelOffsetMode = 'HighQuality'; $h.DrawImage($b, 0, 0, $n, $n); $h.Dispose(); $b.Dispose()
    $s = New-Object IO.MemoryStream; $o.Save($s, [Drawing.Imaging.ImageFormat]::Png); $o.Dispose()
    , $s.ToArray()
}
$sizes = 16, 24, 32, 48, 256
$png = @{}; foreach ($n in $sizes) { $png[$n] = New-IconPng $n }
$ico = Join-Path $PSScriptRoot 'glass.ico'
$fs = [IO.File]::Create($ico); $bw = New-Object IO.BinaryWriter $fs
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
foreach ($n in $sizes) {
    $bw.Write([byte]($n % 256)); $bw.Write([byte]($n % 256)); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$png[$n].Length); $bw.Write([uint32]$offset)
    $offset += $png[$n].Length
}
foreach ($n in $sizes) { $bw.Write([byte[]]$png[$n]) }
$bw.Close()
& "$PSScriptRoot\compile.ps1" -Out "$out\Glassvo UI.exe" -Icon $ico

# The Files window
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /highentropyva+ /optimize+ /codepage:65001 "/win32icon:$PSScriptRoot\folder.ico" "/win32manifest:$PSScriptRoot\files.manifest" "/out:$out\Files.exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "$PSScriptRoot\Files.cs"
"Files compiler exit code: $LASTEXITCODE"
