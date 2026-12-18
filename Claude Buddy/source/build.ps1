# Builds ClaudeBuddy.exe with the C# compiler that comes with Windows. Close him first.
$out = Join-Path (Split-Path $PSScriptRoot) 'ClaudeBuddy.exe'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ "/out:$out" /r:System.Windows.Forms.dll /r:System.Drawing.dll "$PSScriptRoot\ClaudeBuddy.cs"
