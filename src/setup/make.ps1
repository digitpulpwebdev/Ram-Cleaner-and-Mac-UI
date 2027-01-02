# Packs the two programs, and the wallpapers that ship with them, into one installer.
param([string]$Src,[string]$Out)
$fw='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'; $t=Join-Path $PSScriptRoot 'pack'; New-Item -ItemType Directory -Force $t | Out-Null; Remove-Item "$t\*" -Force
& "$Src\build.ps1" -To $t
$names = @('Glassvo UI.exe','Files.exe')
if (Test-Path "$Src\wallpapers") { Get-ChildItem "$Src\wallpapers\*.jpg" | ForEach-Object { Copy-Item $_.FullName "$t\wall-$($_.Name)"; $names += "wall-$($_.Name)" } }
$res = @()
foreach($f in $names){ $i=[IO.File]::ReadAllBytes("$t\$f"); $o=[IO.File]::Create("$t\$f.z"); $d=New-Object IO.Compression.DeflateStream $o,([IO.Compression.CompressionLevel]::Optimal); $d.Write($i,0,$i.Length); $d.Dispose(); $o.Dispose(); $res += "/resource:$t\$f.z,$f" }
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /highentropyva+ /optimize+ /codepage:65001 "/win32icon:$Src\glass.ico" "/win32manifest:$PSScriptRoot\setup.manifest" "/out:$Out" $res /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "$PSScriptRoot\Setup.cs" "$Src\Version.cs"
"setup compiler exit code: $LASTEXITCODE, $([math]::Round((Get-Item $Out).Length/1KB)) KB"
