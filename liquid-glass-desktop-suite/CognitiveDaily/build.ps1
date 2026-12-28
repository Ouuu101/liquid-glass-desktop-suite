$ErrorActionPreference = 'Stop'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$src = Join-Path $PSScriptRoot '组件源码.cs'
$out = Join-Path $PSScriptRoot '认知拓展日报组件.exe'

& $csc /nologo /target:winexe /platform:x64 /optimize+ /unsafe /out:$out `
  /reference:"System.Drawing.dll" `
  /reference:"System.Web.Extensions.dll" `
  $src

if ($LASTEXITCODE -ne 0) { throw "编译失败 ($LASTEXITCODE)" }
Write-Host "编译成功: $out ($((Get-Item $out).Length) 字节)"
