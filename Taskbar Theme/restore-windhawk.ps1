# Puts a Windhawk styler mod back to its original settings from backup\. Needs admin.
# Default: the Taskbar Styler. For the Start menu: restore-windhawk.ps1 -Mod windows-11-start-menu-styler
param([string]$Mod = 'windows-11-taskbar-styler')
$key = "HKLM:\SOFTWARE\Windhawk\Engine\Mods\$Mod"
$reg = Join-Path $PSScriptRoot "backup\windhawk-$($Mod -replace '^windows-11-','').reg"
if (-not (Test-Path $reg)) { Write-Host "No backup for $Mod"; return }
Remove-Item "$key\Settings" -Recurse -ErrorAction SilentlyContinue
& reg.exe import $reg
Set-ItemProperty $key SettingsChangeTime ([int][DateTimeOffset]::UtcNow.ToUnixTimeSeconds()) -Type DWord   # tells Windhawk to reload the mod
