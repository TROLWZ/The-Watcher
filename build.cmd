@echo off
setlocal
cd /d "%~dp0"
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
for /f "usebackq tokens=*" %%V in (`"%VSWHERE%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSROOT=%%V"
if not defined VSROOT (echo Install VS Build Tools with Desktop development with C++ & exit /b 1)
call "%VSROOT%\VC\Auxiliary\Build\vcvars64.bat" || exit /b 1
if not exist obj mkdir obj
if not exist release mkdir release
for %%P in (field ascii) do fxc /nologo /O3 /T ps_5_0 /E %%P /Fh obj\%%P.h /Vn code_%%P src\Graphics\Watcher.hlsl || exit /b 1
fxc /nologo /O3 /T vs_5_0 /E vs /Fh obj\vs.h /Vn code_vs src\Graphics\Watcher.hlsl || exit /b 1
cl /nologo /std:c++17 /EHsc /O2 /W4 /MT /LD /Iobj /Foobj\ src\Graphics\Renderer.cpp /link d3d11.lib /out:release\Watcher.Graphics.dll /implib:obj\Graphics.lib || exit /b 1
if "%1"=="graphics" exit /b 0
set "CSC=%VSROOT%\MSBuild\Current\Bin\Roslyn\csc.exe"
set "FX=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
set "FLAGS=/nologo /noconfig /nostdlib /langversion:latest /optimize+ /platform:x64 /codepage:65001 /lib:%FX%,%FX%\WPF /r:mscorlib.dll,System.dll,System.Core.dll,System.Xml.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Xaml.dll,System.Web.Extensions.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,WindowsFormsIntegration.dll"
"%CSC%" %FLAGS% /out:obj\Icon.exe tools\Icon.cs || exit /b 1
obj\Icon.exe || exit /b 1
"%CSC%" %FLAGS% /target:winexe /out:release\TheWatcher.exe /win32icon:obj\Watcher.ico /win32manifest:src\Watcher.manifest /resource:src\Panel\Style.xaml,Style.xaml /recurse:src\*.cs || exit /b 1
copy /y README.md release\README.md >nul || exit /b 1
copy /y obj\Watcher.ico release\Watcher.ico >nul || exit /b 1
if not exist release\portable.flag type nul >release\portable.flag
if "%1"=="dev" exit /b 0
"%CSC%" %FLAGS% /r:System.IO.Compression.dll /out:obj\Pack.exe tools\Pack.cs || exit /b 1
obj\Pack.exe || exit /b 1
echo Built TheWatcher-Portable-x64.zip

