# Gives the taskbar the Beetle Garage look: a rust taskbar and pixel-art icons on the pinned apps.
# Backs everything up first (only the first time, so the originals are never overwritten). Undo with restore.ps1.
$ErrorActionPreference = 'Stop'
$root   = $PSScriptRoot
$icons  = Join-Path $root 'icons'
$backup = Join-Path $root 'backup'
$pinned = "$env:APPDATA\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"

# Which icon a pinned shortcut gets, from what it opens (so it works whatever the shortcut is called).
# Pinned apps that match nothing here keep their own icon.
function Get-IconName($name, $target, $arguments) {
    $exe = [IO.Path]::GetFileName($target).ToLower()
    if ($exe -eq 'explorer.exe') {
        if ($arguments -match 'RecycleBin|645FF040-5081-101B-9F08-00AA002F954E') { return 'bin' }
        if ($arguments -match '20D04FE0-3AEA-1069-A2D8-08002B30309D|MyComputer') { return 'thispc' }
        return 'explorer'
    }
    if ($exe -eq '' -and $name -match 'Explorer') { return 'explorer' }   # File Explorer pins to a shell item, not a file
    switch -Regex ($exe) {
        '^code(-insiders)?\.exe$'      { return 'vscode' }
        '^devenv\.exe$'                { return 'vs' }
        '^idea(64)?\.exe$'             { return 'intellij' }
        '^githubdesktop\.exe$'         { return 'github' }
        '^msedge\.exe$'                { return 'edge' }
        '^pbidesktop\.exe$'            { return 'powerbi' }
        '^ssms\.exe$'                  { return 'ssms' }
    }
    if ($name -match 'mouse') { return 'mouse' }
    return $null
}

# 1. Backup (first run only)
if (-not (Test-Path (Join-Path $backup 'done.txt'))) {
    New-Item -ItemType Directory -Force (Join-Path $backup 'lnk') | Out-Null
    Copy-Item "$pinned\*.lnk" (Join-Path $backup 'lnk')
    reg export 'HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' (Join-Path $backup 'personalize.reg') /y | Out-Null
    reg export 'HKCU\Software\Microsoft\Windows\DWM' (Join-Path $backup 'dwm.reg') /y | Out-Null
    reg query 'HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent' 2>$null | Out-Null
    if ($LASTEXITCODE -eq 0) { reg export 'HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent' (Join-Path $backup 'accent.reg') /y | Out-Null }
    Set-Content (Join-Path $backup 'done.txt') (Get-Date) -Encoding utf8
    Write-Host 'Backed up the pinned shortcuts and colour settings.'
}

# 2. Icons
# Shortcuts that point at a shell item (File Explorer) are changed through IShellLink, which keeps the
# item link and its taskbar identity; WScript.Shell would drop them.
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
[ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShellLinkW
{
    void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder f, int n, IntPtr fd, int fl);
    void GetIDList(out IntPtr p); void SetIDList(IntPtr p);
    void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
    void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
    void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
    void GetHotkey(out short h); void SetHotkey(short h);
    void GetShowCmd(out int c); void SetShowCmd(int c);
    void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
    void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, int r);
    void Resolve(IntPtr h, int f);
    void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
}
[ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLinkCo { }
public static class LinkIcon
{
    public static void Set(string lnk, string ico)
    {
        var link = (IShellLinkW)new ShellLinkCo(); var file = (IPersistFile)link;
        file.Load(lnk, 2); link.SetIconLocation(ico, 0); file.Save(lnk, true);
        Marshal.ReleaseComObject(link);
    }
}
'@
$sh = New-Object -ComObject WScript.Shell
foreach ($f in Get-ChildItem "$pinned\*.lnk") {
    $l = $sh.CreateShortcut($f.FullName)
    $icon = Get-IconName $f.BaseName $l.TargetPath $l.Arguments
    if (-not $icon) { Write-Host "No theme icon, left as it is: $($f.BaseName)"; continue }
    $ico = Join-Path $icons "$icon.ico"
    if ([string]::IsNullOrEmpty($l.TargetPath)) { [LinkIcon]::Set($f.FullName, $ico); Write-Host "Icon set (shell link): $($f.BaseName)"; continue }
    $l.IconLocation = "$ico,0"; $l.Save()
    Write-Host "Icon set: $($f.BaseName)"
}

# 3. Colour: dark rust shades, light to dark (R,G,B,A per entry)
$shades = @('F2B89E','E08A66','C4673F','B0552E','9C4A2A','8A4024','7A3A22','B0552E')  # the taskbar uses the darker entries
$palette = [byte[]]@(); foreach ($h in $shades) { $palette += [Convert]::ToByte($h.Substring(0,2),16), [Convert]::ToByte($h.Substring(2,2),16), [Convert]::ToByte($h.Substring(4,2),16), 0xFF }
function ConvertTo-Dword([uint32]$u) { [BitConverter]::ToInt32([BitConverter]::GetBytes($u), 0) }
function Get-Abgr($hex) { ConvertTo-Dword ([Convert]::ToUInt32('FF' + $hex.Substring(4,2) + $hex.Substring(2,2) + $hex.Substring(0,2), 16)) }
$accentKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent'
New-Item -Force $accentKey -ErrorAction SilentlyContinue | Out-Null
Set-ItemProperty $accentKey AccentPalette $palette -Type Binary
Set-ItemProperty $accentKey AccentColorMenu (Get-Abgr '9C4A2A') -Type DWord
Set-ItemProperty $accentKey StartColorMenu (Get-Abgr '8A4024') -Type DWord
$dwm = 'HKCU:\Software\Microsoft\Windows\DWM'
Set-ItemProperty $dwm AccentColor (Get-Abgr '9C4A2A') -Type DWord
Set-ItemProperty $dwm ColorizationColor 0xC49C4A2A -Type DWord      # hex literal is already a signed 32-bit value
Set-ItemProperty $dwm ColorizationAfterglow 0xC49C4A2A -Type DWord
Set-ItemProperty 'HKCU:\Control Panel\Desktop' AutoColorization '0'
# With Windhawk's Taskbar Styler, Windhawk paints the taskbar rust and the accent stays off Start/taskbar,
# which keeps the notification center and search dark. Without it, Windows' own accent makes the taskbar rust.
$styler = 'HKLM:\SOFTWARE\Windhawk\Engine\Mods\windows-11-taskbar-styler'
if (Test-Path $styler) {
    Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' ColorPrevalence 0 -Type DWord
    $wb = Join-Path $backup 'windhawk-taskbar-styler.reg'
    if (-not (Test-Path $wb)) { reg export 'HKLM\SOFTWARE\Windhawk\Engine\Mods\windows-11-taskbar-styler' $wb /y | Out-Null }
    Write-Host 'Windhawk Taskbar Styler found: setting the rust taskbar (asks for admin).'
    Start-Process powershell -Verb RunAs -Wait -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$(Join-Path $root 'windhawk-rust.ps1')`""
} else {
    Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' ColorPrevalence 1 -Type DWord
}
Add-Type -Namespace TB -Name Msg -MemberDefinition '[DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern System.IntPtr SendMessageTimeout(System.IntPtr h,int m,System.IntPtr w,string l,int f,int t,out System.IntPtr r);'
$r = [IntPtr]::Zero; [TB.Msg]::SendMessageTimeout([IntPtr]0xffff, 0x1A, [IntPtr]::Zero, 'ImmersiveColorSet', 2, 3000, [ref]$r) | Out-Null
Write-Host 'Taskbar and Start colour set.'

# 4. Refresh icons and restart Explorer
& "$env:WINDIR\System32\ie4uinit.exe" -show
Stop-Process -Name explorer -Force
Start-Sleep 3
if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer.exe }
Write-Host 'Done.'
