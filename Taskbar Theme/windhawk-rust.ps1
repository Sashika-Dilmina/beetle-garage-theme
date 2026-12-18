# Adds a rust taskbar background on top of the Windhawk "Windows 11 Taskbar Styler" Matter theme.
# Needs admin (Windhawk keeps mod settings in HKLM). apply.ps1 runs it for you. Undo: restore.ps1.
$k = 'HKLM:\SOFTWARE\Windhawk\Engine\Mods\windows-11-taskbar-styler'
Set-ItemProperty "$k\Settings" 'controlStyles[0].target' 'Taskbar.TaskbarFrame > Grid#RootGrid > Taskbar.TaskbarBackground > Grid > Rectangle#BackgroundFill' -Type String
Set-ItemProperty "$k\Settings" 'controlStyles[0].styles[0]' 'Fill=#7A3A22' -Type String
Set-ItemProperty $k SettingsChangeTime ([int][DateTimeOffset]::UtcNow.ToUnixTimeSeconds()) -Type DWord   # tells Windhawk to reload the mod
