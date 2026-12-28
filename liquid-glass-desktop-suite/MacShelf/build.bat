@echo off
chcp 65001 >nul
setlocal
where cl >nul 2>nul
if errorlevel 1 (
    set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
    if exist "%VSWHERE%" (
        for /f "usebackq tokens=*" %%i in (`"%VSWHERE%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSDIR=%%i"
    )
    if defined VSDIR (
        call "%VSDIR%\VC\Auxiliary\Build\vcvars64.bat" >nul
    ) else (
        echo [Error] MSVC cl.exe not found. Please run from "x64 Native Tools Command Prompt for VS" or install Visual Studio C++ Build Tools.
        exit /b 1
    )
)
cl /nologo /O2 /std:c++17 /utf-8 /EHsc /MT "%~dp0MacShelf.cpp" /Fe:"%~dp0MacShelf.exe" /Fo:"%~dp0MacShelf.obj" /link /SUBSYSTEM:WINDOWS
if exist "%~dp0MacShelf.obj" del "%~dp0MacShelf.obj"
if errorlevel 1 exit /b 1
echo [OK] Built "%~dp0MacShelf.exe"
