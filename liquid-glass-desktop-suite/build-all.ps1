$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

Write-Host "=== Building C# Widgets (.NET Framework 4.x built-in csc.exe) ===" -ForegroundColor Cyan

& (Join-Path $root 'GlassCalendar\build.ps1')
& (Join-Path $root 'GlassTodo\build.ps1')
& (Join-Path $root 'CognitiveDaily\build.ps1')
& cmd /c (Join-Path $root 'GlassMonitor\build.bat')

Write-Host "`n=== Building C++17 Widgets (requires MSVC cl.exe) ===" -ForegroundColor Cyan
$cppBuilds = @(
    (Join-Path $root 'MacShelf\build.bat'),
    (Join-Path $root 'LiquidGlassDock\build.bat')
)
foreach ($bat in $cppBuilds) {
    cmd /c $bat
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "Skipped or failed: $bat (install Visual Studio C++ Build Tools to compile C++ widgets)"
    }
}

Write-Host "`nDone!" -ForegroundColor Green
