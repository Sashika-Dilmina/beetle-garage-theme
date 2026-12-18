# Recolours the Rainmeter "Mond" Clock skin (by Connect-R) in the Beetle Garage colours:
# cream day name, orange date and time, a rust shadow, and a row of pixel blocks under the day.
# Needs Rainmeter with the Mond skin installed. Keeps a copy as Clock.ini.before-garage; copy it back to undo.
param([string]$Path)   # optional: a Clock.ini to patch instead of the installed one
$ErrorActionPreference = 'Stop'
if ($Path) { $clock = $Path } else {
    $ini = "$env:APPDATA\Rainmeter\Rainmeter.ini"
    if (-not (Test-Path $ini)) { Write-Host 'Rainmeter is not installed for this user; skipped.'; return }
    $skins = ((Get-Content $ini | Where-Object { $_ -match '^SkinPath=' }) -replace '^SkinPath=', '')
    if (-not $skins) { $skins = [Environment]::GetFolderPath('MyDocuments') + '\Rainmeter\Skins\' }
    $clock = Join-Path $skins 'Mond\Clock\Clock.ini'
}
if (-not (Test-Path $clock)) { Write-Host "Mond Clock skin not found ($clock); skipped."; return }
$text = Get-Content $clock
if ($text -match '^DayColor=') { Write-Host 'Mond Clock is already recoloured.'; return }
Copy-Item $clock "$clock.before-garage" -Force

$out = New-Object System.Collections.Generic.List[string]; $section = ''
foreach ($line in $text) {
    if ($line -match '^\[(.+)\]') { $section = $matches[1] }
    if ($line -match '^FontColor=#TextColor#') {
        $out.Add($(if ($section -eq 'MeterDay') { 'FontColor=#DayColor#' } else { 'FontColor=#DateColor#' }))
        $out.Add('StringEffect=Shadow'); $out.Add('FontEffectColor=#ShadowColor#'); continue
    }
    $out.Add($line)
    if ($section -eq 'Variables' -and $line -match '^Scale=') {
        'DayColor=255,225,200', 'DateColor=255,122,45', 'BlockColor=217,119,86', 'ShadowColor=74,34,21,220' | ForEach-Object { $out.Add($_) }
    }
}
$out.Add(''); $out.Add('; Row of pixel blocks between the day and the date (Beetle Garage theme)')
$out.Add('[MeterPixelDivider]'); $out.Add('Meter=Shape'); $out.Add('X=(301*#Scale#)'); $out.Add('Y=(64*#Scale#)')
$colours = 'DateColor', 'BlockColor', 'DayColor', 'DateColor', 'DayColor', 'BlockColor', 'DateColor'
for ($i = 0; $i -lt 7; $i++) {
    $key = if ($i -eq 0) { 'Shape' } else { "Shape$($i + 1)" }
    $out.Add("$key=Rectangle ($($i * 11)*#Scale#),0,(7*#Scale#),(7*#Scale#) | Fill Color #$($colours[$i])# | StrokeWidth 0")
}
$bytes = [IO.File]::ReadAllBytes("$clock.before-garage")
$enc = if ($bytes.Length -ge 2 -and $bytes[0] -eq 0xFF -and $bytes[1] -eq 0xFE) { 'Unicode' } else { 'Default' }   # keep the skin's own encoding
Set-Content $clock $out -Encoding $enc
$rm = 'C:\Program Files\Rainmeter\Rainmeter.exe'
if (-not $Path -and (Test-Path $rm)) { & $rm '!Refresh' 'Mond\Clock' }
Write-Host 'Mond Clock recoloured.'
