# Turns Claude Buddy off: closes him, removes his Startup shortcut and his lines in the Claude Code settings.
# Your files are left alone; delete the theme folder yourself afterwards if you want them gone.
# To run it: right-click this file and choose "Run with PowerShell".
$dir = $PSScriptRoot
$exe = Join-Path $dir 'ClaudeBuddy.exe'
if (Test-Path -LiteralPath $exe) { Start-Process $exe 'quit' -Wait; Start-Sleep 2 }   # also puts the painted wallpaper back

$file = "$env:USERPROFILE\.claude\settings.json"
if (Test-Path -LiteralPath $file) {
    $s = [IO.File]::ReadAllText($file) | ConvertFrom-Json
    if ($s.hooks) {
        Copy-Item -LiteralPath $file "$file.before-buddy-uninstall" -Force
        foreach ($name in @($s.hooks.PSObject.Properties.Name)) {
            $keep = @($s.hooks.$name | Where-Object { -not (@($_.hooks | ForEach-Object { $_.command }) -match 'ClaudeBuddy\.exe') })
            if ($keep.Count) { $s.hooks.$name = $keep } else { $s.hooks.PSObject.Properties.Remove($name) }
        }
        if (-not @($s.hooks.PSObject.Properties).Count) { $s.PSObject.Properties.Remove('hooks') }
        [IO.File]::WriteAllText($file, ($s | ConvertTo-Json -Depth 32))
    }
}
foreach ($r in (Join-Path ([Environment]::GetFolderPath('Startup')) 'Claude Buddy.lnk'),
               (Join-Path ([Environment]::GetFolderPath('Programs')) 'Claude Buddy.lnk')) {
    if (Test-Path -LiteralPath $r) { Remove-Item -LiteralPath $r }
}
Write-Host 'Claude Buddy has been turned off and removed from Startup.'
