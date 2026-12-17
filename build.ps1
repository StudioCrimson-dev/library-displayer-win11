<#
.SYNOPSIS
  Builds Library Displayer for Windows into the dist folder.
.DESCRIPTION
  Makes a standalone LibraryDisplayer.exe (no .NET install needed to run it), a portable zip,
  and, if Inno Setup 6 is installed, an installer.
.EXAMPLE
  .\build.ps1
  .\build.ps1 -Arch arm64 -Version 1.2.0
#>
param(
    [ValidateSet('x64', 'arm64')] [string] $Arch = 'x64',
    [string] $Version = '1.0.0'
)
$ErrorActionPreference = 'Stop'
$env:AVALONIA_TELEMETRY_OPTOUT = '1'
Set-Location $PSScriptRoot

$rid = "win-$Arch"
$out = Join-Path 'dist' $rid
dotnet publish LibraryDisplayer.csproj -c Release -r $rid -o $out -p:Version=$Version
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

$zip = Join-Path 'dist' "LibraryDisplayer-$Version-$rid-portable.zip"
Copy-Item README.md, Assets\Fonts\OFL.txt $out -Force
Compress-Archive -Path "$out\LibraryDisplayer.exe", "$out\README.md", "$out\OFL.txt" -DestinationPath $zip -Force
Write-Host "Portable: $zip"

$iscc = (Get-Command iscc.exe -ErrorAction SilentlyContinue).Source
if (-not $iscc) {
    $iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
              "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if ($iscc) {
    & $iscc /Qp "/DAppVersion=$Version" "/DArch=$Arch" "/DSourceExe=..\$out\LibraryDisplayer.exe" installer\LibraryDisplayer.iss
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup failed.' }
    Write-Host "Installer: dist\LibraryDisplayer-$Version-$rid-setup.exe"
} else {
    Write-Host 'Inno Setup 6 not found, so no installer was made. Install it with: winget install JRSoftware.InnoSetup'
}
