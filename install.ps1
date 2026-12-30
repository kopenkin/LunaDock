# Installs the build from .\bin over the current Luna Dock, keeping a backup.
#   install.ps1             install
#   install.ps1 -Rollback   return the version saved by the last installation
# -Target and -NoStart are for a trial run in another folder.
param([switch]$Rollback,[string]$Target="$env:LOCALAPPDATA\Programs\LunaDock",[switch]$NoStart)
$ErrorActionPreference='Stop'
$programs='LunaDock.exe','LunaShell.exe'
$record=Join-Path $Target 'last-backup.txt'
Add-Type @"
using System;using System.Text;using System.Runtime.InteropServices;
public static class LunaClose{delegate bool E(IntPtr h,IntPtr l);
[DllImport("user32.dll")]static extern bool EnumWindows(E e,IntPtr l);
[DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int p);
[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
[DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
public static void Ask(int pid){EnumWindows(delegate(IntPtr h,IntPtr l){int p;GetWindowThreadProcessId(h,out p);var s=new StringBuilder(64);GetWindowText(h,s,64);
if(p==pid&&s.ToString()=="Luna Dock"){PostMessage(h,16,IntPtr.Zero,IntPtr.Zero);return false;}return true;},IntPtr.Zero);}}
"@
function Get-Luna{Get-Process LunaDock,LunaShell -ErrorAction Ignore|Where-Object{$_.Path -and (Split-Path $_.Path) -eq $Target}}
function Stop-Luna{
 # A normal close lets Luna return the Windows taskbar by itself.
 Get-Luna|Where-Object Name -eq LunaDock|ForEach-Object{[LunaClose]::Ask($_.Id)}
 for($i=0;$i -lt 40 -and (Get-Luna);$i++){Start-Sleep -Milliseconds 200}
 Get-Luna|Where-Object Name -eq LunaDock|Stop-Process -Force
 for($i=0;$i -lt 25 -and (Get-Luna);$i++){Start-Sleep -Milliseconds 200}
 if(Get-Luna){throw 'Luna Dock is still running, nothing was replaced.'}
}
function Test-Luna{
 # Healthy means that both processes are still there after the start has settled.
 Start-Process explorer.exe ('"'+(Join-Path $Target 'LunaDock.exe')+'"')
 Start-Sleep -Seconds 7
 return @(Get-Luna|Select-Object -ExpandProperty Name -Unique).Count -eq 2
}
function Restore-Backup([string]$From){foreach($f in $programs){Copy-Item (Join-Path $From $f) $Target -Force}}
if($Rollback){
 $from=(Get-Content $record -Raw).Trim()
 foreach($f in $programs){if(-not(Test-Path (Join-Path $from $f))){throw "Backup is incomplete: $from"}}
 Stop-Luna;Restore-Backup $from
 if(-not $NoStart){Start-Process explorer.exe ('"'+(Join-Path $Target 'LunaDock.exe')+'"')}
 "Previous version restored from $from";exit 0
}
foreach($f in $programs){if(-not(Test-Path "$PSScriptRoot\bin\$f")){throw 'Run build.ps1 first.'}}
$backup=Join-Path $Target ('previous-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory $backup|Out-Null
foreach($f in $programs+'pins.tsv','style.xml'){if(Test-Path (Join-Path $Target $f)){Copy-Item (Join-Path $Target $f) $backup}}
Stop-Luna
foreach($f in $programs){Copy-Item "$PSScriptRoot\bin\$f" $Target -Force}
New-Item -ItemType Directory -Force (Join-Path $Target 'Icons')|Out-Null
Get-ChildItem "$PSScriptRoot\bin\Icons"|Where-Object{-not(Test-Path (Join-Path $Target "Icons\$($_.Name)"))}|Copy-Item -Destination (Join-Path $Target 'Icons')
Set-Content $record $backup
if(-not $NoStart -and -not(Test-Luna)){
 Stop-Luna;Restore-Backup $backup;Start-Process explorer.exe ('"'+(Join-Path $Target 'LunaDock.exe')+'"')
 throw "The new version did not start properly, the previous one is back. See $env:LOCALAPPDATA\LunaDock\*.log"
}
"Installed. Backup: $backup"
