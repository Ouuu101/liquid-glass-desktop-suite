@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo [Error] .NET Framework C# compiler not found at %CSC%
    exit /b 1
)
"%CSC%" /nologo /target:winexe /optimize+ /platform:x64 /out:"%~dp0GlassMonitor.exe" ^
    /reference:System.dll ^
    /reference:System.Drawing.dll ^
    /reference:System.Windows.Forms.dll ^
    /reference:System.Management.dll ^
    "%~dp0Program.cs" "%~dp0Win32Native.cs" "%~dp0Config.cs" "%~dp0HardwareMonitor.cs" "%~dp0GlassRenderer.cs" "%~dp0GlassWidgetForm.cs"
if errorlevel 1 (
    echo [Error] Compilation failed.
    exit /b 1
)
echo [OK] Built "%~dp0GlassMonitor.exe"
