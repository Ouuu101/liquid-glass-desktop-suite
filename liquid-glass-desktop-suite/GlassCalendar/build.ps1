$ErrorActionPreference = 'Stop'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$dir = Join-Path $PSScriptRoot 'native'
$out = Join-Path $PSScriptRoot 'GlassCalendar.exe'

& $csc /nologo /target:winexe /platform:x64 /optimize+ /unsafe /out:$out `
  /reference:"System.Drawing.dll" `
  (Join-Path $dir 'GlassCalendar.cs') `
  (Join-Path $dir 'Events.cs') `
  (Join-Path $dir 'Neumorphic.cs')

if ($LASTEXITCODE -ne 0) { throw "编译失败 ($LASTEXITCODE)" }
Write-Host "编译成功: $out ($((Get-Item $out).Length) 字节)"
