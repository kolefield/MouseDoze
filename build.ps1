param([string]$Wix = $env:WIX)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (!$Wix) { $Wix = '.tools\wix' }
if (Test-Path "$Wix\bin\candle.exe") { $Wix = Join-Path $Wix bin }
New-Item -ItemType Directory -Force out | Out-Null
& .\installer\Icon.ps1
$csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$shared = @('/nologo','/win32icon:out\MouseDoze.ico','/optimize+','/platform:x64','/warnaserror+','/codepage:65001',
    '/r:System.ServiceProcess.dll','src\Devices.cs','src\Engine.cs','src\Settings.cs')
& $csc /target:winexe /out:out\MouseDoze.Service.exe @shared src\Display.cs src\Service.cs
if ($LASTEXITCODE) { throw 'Service build failed' }
& $csc /target:winexe /out:out\MouseDoze.exe @shared /win32manifest:installer\app.manifest src\Window.cs src\KeyboardCheck.cs
if ($LASTEXITCODE) { throw 'Settings build failed' }
& $csc /target:winexe /out:out\MouseDoze.Wake.exe @shared src\Display.cs src\Wake.cs src\KeyboardCheck.cs src\Tray.cs
if ($LASTEXITCODE) { throw 'Wake helper build failed' }
& $csc /target:exe /main:Checks /out:out\Checks.exe @shared src\Display.cs src\Window.cs src\Wake.cs src\KeyboardCheck.cs src\Tray.cs tests\Checks.cs
if ($LASTEXITCODE) { throw 'Checks build failed' }
& "$Wix\candle.exe" -nologo -ext WixUtilExtension -out out\Setup.wixobj installer\Setup.wxs
if ($LASTEXITCODE) { throw 'MSI compile failed' }
& "$Wix\light.exe" -nologo -ext WixUtilExtension -ext WixUIExtension -out out\MouseDoze-x64.msi out\Setup.wixobj
if ($LASTEXITCODE) { throw 'MSI link failed' }
