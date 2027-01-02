# Compiles the dock with the C# compiler that ships with Windows.
param([string]$Src = $PSScriptRoot, [string]$Out, [string]$Icon, [string]$Define = 'RELEASE')
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$refs = 'System.dll','System.Core.dll','System.Drawing.dll','System.Runtime.dll','System.Runtime.InteropServices.WindowsRuntime.dll','System.Runtime.WindowsRuntime.dll','System.Numerics.dll','System.Numerics.Vectors.dll','WPF\WindowsBase.dll','WPF\UIAutomationClient.dll','WPF\UIAutomationTypes.dll' | ForEach-Object { "/r:$fw\$_" }
$refs += 'Windows.UI','Windows.Foundation','Windows.System','Windows.Graphics' | ForEach-Object { "/r:C:\Windows\System32\WinMetadata\$_.winmd" }
& "$fw\csc.exe" /nologo /noconfig /target:winexe /platform:x64 /highentropyva+ /optimize+ /define:$Define /codepage:65001 "/win32icon:$Icon" "/win32manifest:$PSScriptRoot\dock.manifest" "/out:$Out" $refs "$Src\Dock.cs" "$Src\Menu.cs" "$Src\Status.cs" "$Src\Glass.cs" "$Src\Fly.cs" "$Src\Toasts.cs" "$Src\Lights.cs" "$Src\Launch.cs" "$Src\Desk.cs" "$Src\Gfx.cs" "$Src\Art.cs" "$Src\Shell.cs" "$Src\Cleaner.cs" "$Src\Folders.cs" "$Src\Update.cs" "$Src\Version.cs"
"compiler exit code: $LASTEXITCODE"
