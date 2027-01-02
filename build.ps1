# Builds Luna Dock into .\bin. Pass -Test to build the checks into .\bin-test as well.
param([switch]$Test)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fx="C:\Windows\Microsoft.NET\Framework64\v4.0.30319";$md="C:\Windows\System32\WinMetadata"
$common='/nologo','/utf8output','/codepage:65001','/platform:x64','/optimize+','/warn:3','/r:System.Windows.Forms.dll','/r:System.Drawing.dll'
$wpf='/r:System.Xaml.dll','/r:System.Xml.Linq.dll',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll",'/r:Microsoft.CSharp.dll',"/r:$fx\WPF\UIAutomationClient.dll","/r:$fx\WPF\UIAutomationTypes.dll","/r:$md\Windows.UI.winmd","/r:$md\Windows.Foundation.winmd","/r:$md\Windows.System.winmd","/r:$md\Windows.Graphics.winmd","/r:$md\Windows.Media.winmd","/r:$md\Windows.Storage.winmd","/r:$md\Windows.ApplicationModel.winmd","/r:$md\Windows.Data.winmd","/r:$md\Windows.Globalization.winmd",'/r:System.Runtime.InteropServices.WindowsRuntime.dll','/r:System.IO.Compression.dll','/r:System.Web.Extensions.dll','/r:System.IO.Compression.FileSystem.dll','/r:System.Runtime.WindowsRuntime.dll','/r:System.Runtime.dll','/r:System.Numerics.dll','/r:System.Numerics.Vectors.dll'
$dock='Luna','Feed','Toasts','Monitors','Sound','SoundPanel','Peek','Attention','Media','MediaPanel','Jump','MenuLook','Folders','Apps','Faces','Mic','Agents','Shelf','DeskIcons','Arrivals','Stacks','Steady','Keys','Aim','Gaps','Packs','Launching','Profiles','Update','Island','Language','Notices','NoticePanel','Bin','Weather','Look','OwnIcons','Snow','Motion','Reader','Snip','Switcher','Extras','Detach','Profile','Paths','Version','Tiles','Studio','Status','Native','Tasks','Tray','Backdrop','Genie','Flight','DisplayClock'|ForEach-Object{"src\$_.cs"}
$dock+=Get-ChildItem assets\fluent -File|ForEach-Object{"/res:assets\fluent\$($_.Name),fluent/$($_.Name)"}
$shell='Shell','WorkAreas','DeskIcons','Paths','Version'|ForEach-Object{"src\$_.cs"}
function Invoke-Compiler([string[]]$Options){& "$fx\csc.exe" @Options;if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}}
New-Item -ItemType Directory -Force bin|Out-Null
Invoke-Compiler ($common+$wpf+'/target:winexe','/win32icon:Luna.ico','/out:bin\LunaDock.exe'+$dock)
Invoke-Compiler ($common+'/target:winexe','/win32icon:Luna.ico','/out:bin\LunaShell.exe'+$shell)
if(Test-Path Icons){Copy-Item Icons bin -Recurse -Force}
$embed='/res:bin\LunaDock.exe,LunaDock.exe','/res:bin\LunaShell.exe,LunaShell.exe'
Invoke-Compiler ($common+$wpf+$embed+'/target:winexe','/win32icon:Luna.ico','/out:bin\LunaSetup.exe','src\Setup.cs','src\Version.cs')
if($Test){
 New-Item -ItemType Directory -Force bin-test|Out-Null
 Invoke-Compiler ($common+'/target:winexe','/define:TEST','/out:bin-test\LunaShell.exe'+$shell)
 Invoke-Compiler ($common+$wpf+'/target:exe','/define:TEST','/main:Checks','/out:bin-test\Checks.exe','tests\Checks.cs'+$dock)
 if(Test-Path Icons){Copy-Item Icons bin-test -Recurse -Force}
}
