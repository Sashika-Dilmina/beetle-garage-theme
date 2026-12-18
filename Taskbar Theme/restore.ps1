# Puts the taskbar back the way it was before apply.ps1: original pinned shortcuts and colour settings.
$ErrorActionPreference = 'Stop'
$backup = Join-Path $PSScriptRoot 'backup'
$pinned = "$env:APPDATA\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"
if (-not (Test-Path (Join-Path $backup 'done.txt'))) { Write-Host 'No backup found, nothing to restore.'; return }

Copy-Item (Join-Path $backup 'lnk\*.lnk') $pinned -Force
reg import (Join-Path $backup 'personalize.reg') 2>$null
reg import (Join-Path $backup 'dwm.reg') 2>$null
if (Test-Path (Join-Path $backup 'accent.reg')) { reg import (Join-Path $backup 'accent.reg') 2>$null }
else { Remove-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent' -Recurse -ErrorAction SilentlyContinue }

$one = Join-Path $PSScriptRoot 'restore-windhawk.ps1'
foreach ($mod in 'windows-11-taskbar-styler', 'windows-11-start-menu-styler') {
    if (-not (Test-Path (Join-Path $backup "windhawk-$($mod -replace '^windows-11-','').reg"))) { continue }
    # the Windhawk mod settings live in HKLM, so this part asks for admin
    Start-Process powershell -Verb RunAs -Wait -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$one`"", '-Mod', $mod
}

& "$env:WINDIR\System32\ie4uinit.exe" -show
Stop-Process -Name explorer -Force
Start-Sleep 3
if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer.exe }
Write-Host 'Taskbar restored.'
