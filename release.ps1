# Publishes the current version on GitHub. Docks everywhere will offer it within a day.
#   release.ps1 -Notes "What is new"
param([Parameter(Mandatory)][string]$Notes)
$ErrorActionPreference='Stop';Set-Location $PSScriptRoot
if(git status --porcelain){throw 'There are uncommitted changes.'}
& "$PSScriptRoot\build.ps1"
$v=(Get-Item bin\LunaSetup.exe).VersionInfo;$tag="v$($v.FileMajorPart).$($v.FileMinorPart).$($v.FileBuildPart)"
if(git tag --list $tag){throw "$tag already exists. Raise the number in src\Version.cs first."}
git push;if($LASTEXITCODE){throw 'push failed'}
gh release create $tag bin\LunaSetup.exe --target (git rev-parse HEAD) --title "Luna Dock $($tag.Substring(1))" --notes $Notes
if($LASTEXITCODE){throw 'release failed'}
git fetch --tags
