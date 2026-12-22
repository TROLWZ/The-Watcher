param([switch]$Quick, [switch]$Warp,[switch]$Stress)
$ErrorActionPreference="Stop"
Set-Location "$PSScriptRoot\.."
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$vs=& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
& "$vs\MSBuild\Current\Bin\Roslyn\csc.exe" /nologo /noconfig /nostdlib /platform:x64 /optimize+ /codepage:65001 "/lib:$fx" "/r:mscorlib.dll,System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Web.Extensions.dll" /out:obj\Inspect.exe src\Graphics\Engine.cs src\Input.cs src\Settings.cs src\Mind.cs tools\Inspect.cs
if($LASTEXITCODE){throw 'Compile error'}
Copy-Item release\Watcher.Graphics.dll obj\Watcher.Graphics.dll -Force
$extra=@()
if ($Quick){$extra+='quick'}
if ($Warp){$extra+='warp'}
if ($Stress){$extra+='stress'}
& .\obj\Inspect.exe @extra
if($LASTEXITCODE){throw 'Inspection failed'}
