param([switch]$Zoom)
$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$vs=& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
& "$vs\MSBuild\Current\Bin\Roslyn\csc.exe" /nologo /noconfig /nostdlib /platform:x64 /optimize+ /codepage:65001 "/lib:$fx,$fx\WPF" "/r:mscorlib.dll,System.dll,System.Core.dll,System.Xml.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Xaml.dll,System.Web.Extensions.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,WindowsFormsIntegration.dll" /out:obj\Integration.exe /win32manifest:src\Watcher.manifest /win32icon:obj\Watcher.ico /resource:src\Panel\Style.xaml,Style.xaml /recurse:src\*.cs /main:Watcher.Integration tools\Integration.cs
if($LASTEXITCODE){throw 'Compile error'}
Copy-Item release\Watcher.Graphics.dll obj\Watcher.Graphics.dll -Force
if($Zoom){ & .\obj\Integration.exe zoom } else { & .\obj\Integration.exe }
if($LASTEXITCODE){throw 'Test failed'}
