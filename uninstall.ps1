# Removes ITACHI from this PC. Safe to run again. Needs no administrator rights.
#   .\uninstall.ps1           stop ITACHI and remove its shortcuts (your data stays)
#   .\uninstall.ps1 -All      also remove the built files (dist), the models and your data
#   .\uninstall.ps1 -DryRun   show what it would remove, and change nothing
param([switch]$All, [switch]$DryRun)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path $PSScriptRoot).Path.TrimEnd('\')
function Say($text) { Write-Host "  $text" }
function Act($text, [scriptblock]$do) { Say "$text"; if (-not $DryRun) { & $do } }

$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\ITACHI'
$installed = $null
if (Test-Path $key) { $installed = (Get-ItemProperty $key -ErrorAction SilentlyContinue).InstallLocation }
$fromInstaller = $installed -and (Test-Path (Join-Path $installed 'Uninstall.exe')) -and ($installed.TrimEnd('\') -ne $root)

if ($fromInstaller) {
    # An installed copy has its own Uninstall.exe. Let it stop ITACHI and remove its files.
    $un = Join-Path $installed 'Uninstall.exe'
    $args2 = @('/S'); if ($All) { $args2 += '/ALL' }
    Say "ITACHI is installed in $installed. Running its uninstaller."
    if ($DryRun) { Say "Would run: `"$un`" $($args2 -join ' ')"; return }
    Start-Process -FilePath $un -ArgumentList $args2 -Wait
    for ($i = 0; $i -lt 60 -and (Test-Path $installed); $i++) { Start-Sleep -Milliseconds 250 }
    if (Test-Path $installed) { Say "The uninstaller is still working in the background. Wait a moment." } else { Say "ITACHI is removed." }
    return
}

# A copy built from this folder: stop it, then remove the shortcuts that lead into it.
$cli = Join-Path $root 'dist\app\itachi-cli.exe'
$mine = { Get-Process -ErrorAction SilentlyContinue | Where-Object { try { $_.Path -and $_.Path.StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase) } catch { $false } } }
if ((& $mine).Count -gt 0) {
    Act "Stopping ITACHI" {
        if (Test-Path $cli) { try { $p = Start-Process -FilePath $cli -ArgumentList 'quit' -PassThru -WindowStyle Hidden; [void]$p.WaitForExit(6000) } catch { } }
        for ($i = 0; $i -lt 25 -and (& $mine).Count -gt 0; $i++) { Start-Sleep -Milliseconds 200 }
        foreach ($p in & $mine) { try { $p.Kill() } catch { } }
    }
} else { Say "ITACHI is not running." }

$shell = New-Object -ComObject WScript.Shell
$folders = @([Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('DesktopDirectory'), [Environment]::GetFolderPath('Startup'))
foreach ($f in $folders) {
    $lnk = Join-Path $f 'ITACHI.lnk'
    if (-not (Test-Path $lnk)) { continue }
    $target = ''
    try { $target = $shell.CreateShortcut($lnk).TargetPath } catch { }
    if ($target.StartsWith($root + '\', [StringComparison]::OrdinalIgnoreCase)) { Act "Remove shortcut $lnk" { Remove-Item -LiteralPath $lnk -Force } }
}
if ((Test-Path $key) -and $installed -and ($installed.TrimEnd('\') -ieq $root)) { Act "Remove ITACHI from the list of installed apps" { Remove-Item $key -Recurse -Force } }

if ($All) {
    foreach ($d in 'dist', 'data', 'models') {
        $p = Join-Path $root $d
        if (Test-Path $p) { Act "Delete $p" { Remove-Item -LiteralPath $p -Recurse -Force } }
    }
    Say "ITACHI is removed. The source files in $root stay."
} else {
    Say "ITACHI is removed. Your data is still in $root\data, and the built files are in $root\dist."
    Say "Run .\uninstall.ps1 -All to delete them too."
}
