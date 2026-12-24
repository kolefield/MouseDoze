# For a disposable, elevated Windows runner with no previous MouseDoze installation.
$ErrorActionPreference = 'Stop'
$package = (Resolve-Path 'out\MouseDoze-x64.msi').Path
$directory = Join-Path $env:ProgramFiles 'MouseDoze'
$settings = 'HKLM:\SOFTWARE\MouseDoze'
if ((Get-Service -Name MouseDoze -ErrorAction SilentlyContinue) -or (Test-Path $directory) -or (Test-Path $settings)) {
    throw 'Requires a clean test machine'
}
function Invoke-TestInstaller([string]$operation) {
    $proc = Start-Process -FilePath "$env:SystemRoot\System32\msiexec.exe" -ArgumentList @(
        $operation, ('"' + $package + '"'), '/qn', '/norestart'
    ) -WindowStyle Hidden -PassThru
    if (!$proc.WaitForExit(60000)) { throw 'Installer took longer than one minute' }
    if ($proc.ExitCode -ne 0) { throw "Installer failed with $($proc.ExitCode)" }
}
Invoke-TestInstaller '/i'
try {
    $watcher = Get-CimInstance Win32_Service -Filter "Name='MouseDoze'"
    if ($watcher.StartMode -ne 'Auto' -or $watcher.State -ne 'Running') { throw 'Service did not start' }
    if (!(Test-Path "$directory\MouseDoze.exe")) { throw 'Settings missing' }
    if (!(Test-Path "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\MouseDoze.lnk")) { throw 'Missing shortcut' }
    $item = Get-ItemProperty $settings
    if ($item.Selected -or $item.Owned) { throw 'Initial install should be inactive' }
    Write-Output 'Installed with automatic startup and no targets'
    $initial = $watcher.ProcessId
    Stop-Process -Id $initial -Force
    for ($i = 0; $i -lt 20; $i++) {
        Start-Sleep -Seconds 1
        $watcher = Get-CimInstance Win32_Service -Filter "Name='MouseDoze'"
        if ($watcher.State -eq 'Running' -and $watcher.ProcessId -ne $initial) { break }
    }
    if ($watcher.ProcessId -eq $initial -or $watcher.State -ne 'Running') { throw 'Recovery failed' }
    Write-Output 'Service recovered after unexpected process termination'
    Restart-Service -Name MouseDoze
    (Get-Service MouseDoze).ExecuteCommand(128)
    Start-Sleep -Seconds 2
    if ((Get-Service MouseDoze).Status -ne 'Running') { throw 'Restart failed' }
    Write-Output "Service state: $((Get-ItemProperty $settings).State)"
} finally {
    Invoke-TestInstaller '/x'
}
if ((Get-Service -Name MouseDoze -ErrorAction SilentlyContinue) -or (Test-Path $settings) -or
    (Test-Path "$directory\MouseDoze.Service.exe") -or
    (Test-Path "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\MouseDoze.lnk")) {
    throw 'Uninstall left components behind'
}
Write-Output 'Uninstall removed the service, settings and shortcut'
