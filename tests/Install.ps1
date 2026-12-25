# For a disposable, elevated Windows runner with no previous MouseDoze installation.
$ErrorActionPreference = 'Stop'
$package = (Resolve-Path 'out\MouseDoze-x64.msi').Path
$directory = Join-Path $env:ProgramFiles 'MouseDoze'
$settings = 'HKLM:\SOFTWARE\MouseDoze'
if ((Get-Service -Name MouseDoze -ErrorAction SilentlyContinue) -or (Test-Path $directory) -or (Test-Path $settings)) {
    throw 'Requires a clean test machine'
}
function Invoke-TestInstaller([string]$operation, [string]$path = $package) {
    $proc = Start-Process -FilePath "$env:SystemRoot\System32\msiexec.exe" -ArgumentList @(
        $operation, ('"' + $path + '"'), '/qn', '/norestart'
    ) -WindowStyle Hidden -PassThru
    if (!$proc.WaitForExit(60000)) { throw 'Installer took longer than one minute' }
    if ($proc.ExitCode -ne 0) { throw "Installer failed with $($proc.ExitCode)" }
}
Invoke-TestInstaller '/i'
try {
    $watcher = Get-CimInstance Win32_Service -Filter "Name='MouseDoze'"
    if ($watcher.StartMode -ne 'Auto' -or $watcher.State -ne 'Running') { throw 'Service did not start' }
    if (!(Test-Path "$directory\MouseDoze.exe")) { throw 'Settings missing' }
    $runKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run'
    if ((Get-ItemProperty $runKey).MouseDoze -ne ('"' + $directory + '\MouseDoze.Wake.exe"')) { throw 'Missing logon helper' }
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
    (Test-Path "$directory\MouseDoze.Service.exe") -or (Test-Path "$directory\MouseDoze.Wake.exe") -or
    (Get-ItemProperty $runKey).MouseDoze -or
    (Test-Path "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\MouseDoze.lnk")) {
    throw 'Uninstall left components behind'
}
Write-Output 'Uninstall removed the service, settings and shortcut'

$previous = Join-Path $env:TEMP 'MouseDoze-1.0.1.msi'
Invoke-WebRequest -Uri 'https://github.com/kolefield/MouseDoze/releases/download/v1.0.1/MouseDoze-x64.msi' -OutFile $previous -TimeoutSec 30
if ((Get-FileHash $previous).Hash -ne '9A896FEABF55BFA6F384E7C711443556CADB46BCFD6B2B3BFE212C4827A82BB2') { throw 'Unexpected previous package' }
Invoke-TestInstaller '/i' $previous
$marker = @('test-keyboard','test-mouse')
New-ItemProperty $settings -Name Selected -Value $marker -PropertyType MultiString | Out-Null
Invoke-TestInstaller '/i'
try {
    if (((Get-ItemProperty $settings).Selected -join ',') -ne ($marker -join ',')) { throw 'Upgrade lost selection' }
    if ((Get-Service MouseDoze).Status -ne 'Running') { throw 'Upgrade did not start service' }
    foreach ($file in 'MouseDoze.Service.exe','MouseDoze.exe','MouseDoze.Wake.exe') {
        if ((Get-FileHash "$directory\$file").Hash -ne (Get-FileHash "out\$file").Hash) { throw "Stale $file" }
    }
    Write-Output 'Upgrade preserved device selection and verified all executables'
} finally {
    Invoke-TestInstaller '/x'
}
