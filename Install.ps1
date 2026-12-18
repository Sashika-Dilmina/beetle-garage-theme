# Beetle Garage Theme installer. Right-click this file and choose "Run with PowerShell".
# Keep this folder where it is afterwards: Claude Buddy and the taskbar icons run from it.
$ErrorActionPreference = 'Stop'
$root  = $PSScriptRoot
$buddy = Join-Path $root 'Claude Buddy'
$exe   = Join-Path $buddy 'ClaudeBuddy.exe'
$wall  = Join-Path $root 'Beetle Garage Wallpaper\01 - light 100%.png'
function Ask($q) { (Read-Host "$q [y/N]") -match '^(y|yes)$' }

Write-Host "`n== Beetle Garage Theme ==`n"

# 1. Your name, for Claude Buddy's greeting
$name = (Read-Host 'Your name, for Claude Buddy''s "Hey <name>!!!" (leave empty for "Hey there!!!")').Trim()
Set-Content (Join-Path $buddy 'settings.txt') "taskbarOffset=154`r`nwarnings=1`r`nname=$name" -Encoding ascii

# 2. Wallpaper (Fill). Claude Buddy swaps it for the empty-roof picture while he sits on the car.
Set-ItemProperty 'HKCU:\Control Panel\Desktop' WallpaperStyle '10'
Set-ItemProperty 'HKCU:\Control Panel\Desktop' TileWallpaper '0'
Add-Type -Namespace BG -Name W -MemberDefinition '[DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern bool SystemParametersInfo(int a,int b,string c,int d);'
[BG.W]::SystemParametersInfo(20, 0, $wall, 3) | Out-Null
Write-Host 'Wallpaper set.'

# 3. Start Claude Buddy with Windows
$lnk = Join-Path ([Environment]::GetFolderPath('Startup')) 'Claude Buddy.lnk'
$s = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk); $s.TargetPath = $exe; $s.WorkingDirectory = $buddy; $s.Save()
Write-Host 'Claude Buddy will start when you sign in.'

# 4. Optional: let Claude Code tell Buddy when it's done or needs an answer
if (Ask 'Do you use Claude Code and want Buddy to say "All done!" / "I need your answer!"?') {
    $file = "$env:USERPROFILE\.claude\settings.json"
    New-Item -ItemType Directory -Force (Split-Path $file) | Out-Null
    if (Test-Path $file) { Copy-Item $file "$file.before-buddy" -Force; $cfg = [IO.File]::ReadAllText($file) | ConvertFrom-Json } else { $cfg = [pscustomobject]@{} }
    if (-not $cfg.hooks) { $cfg | Add-Member hooks ([pscustomobject]@{}) }
    $cmd = '"' + ($exe -replace '\\', '/') + '" hook '
    $want = [ordered]@{ UserPromptSubmit = @($null, 'work'); PreToolUse = @('*', 'work'); Notification = @('permission_prompt', 'ask'); Stop = @($null, 'done'); SessionEnd = @($null, 'end') }
    foreach ($ev in $want.Keys) {
        $list = @($cfg.hooks.$ev | Where-Object { $_ -and -not (@($_.hooks | ForEach-Object { $_.command }) -match 'ClaudeBuddy\.exe') })
        $entry = [ordered]@{}; if ($want[$ev][0]) { $entry.matcher = $want[$ev][0] }
        $entry.hooks = @([ordered]@{ type = 'command'; command = $cmd + $want[$ev][1]; async = $true })
        $list += [pscustomobject]$entry
        $cfg.hooks | Add-Member $ev $list -Force
    }
    [IO.File]::WriteAllText($file, ($cfg | ConvertTo-Json -Depth 32))
    Write-Host 'Claude Code hooks added (takes effect in new Claude Code sessions).'
}

# 5. Start Buddy now
if (Get-Process ClaudeBuddy -ErrorAction SilentlyContinue) { Start-Process $exe 'quit' -Wait; Start-Sleep 2 }
Start-Process $exe -WorkingDirectory $buddy
Write-Host 'Claude Buddy is running. He jumps onto the car if no window covers it.'

# 6. Optional extras
if (Ask 'Theme the taskbar too (rust colour + pixel-art icons on pinned apps)? Explorer restarts for a moment.') {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'Taskbar Theme\apply.ps1')
}
if (Ask 'Recolour the Rainmeter "Mond" clock skin (only if you have it)?') {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'Rainmeter\patch-mond-clock.ps1')
}
Write-Host "`nDone. See README.md for how to undo each part."
Read-Host 'Press Enter to close'
