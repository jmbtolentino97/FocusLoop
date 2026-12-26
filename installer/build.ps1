# Makes dist\FocusLoop-Setup-<version>.exe. Needs the .NET SDK and Inno Setup 6.
$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot
$buildDir = "$PSScriptRoot\obj" # FocusLoop.iss takes the finished app from here.

$compiler = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" |
    Where-Object { Test-Path $_ } |
    Select-Object -First 1
if (-not $compiler) { throw 'Inno Setup 6 was not found. Install it with: winget install JRSoftware.InnoSetup' }

# Always build from scratch, so nothing left over from an earlier build ends up in the installer.
if (Test-Path $buildDir) { Remove-Item $buildDir -Recurse -Force }

# --self-contained: .NET is included, so people don't have to install it.
# PublishReadyToRun: compiled ahead of time, so the app opens faster.
# DebugType=none: debug info would reveal the folder names on this computer.
dotnet publish "$root\src\FocusLoop" -c Release -r win-x64 --self-contained -p:PublishReadyToRun=true -p:DebugType=none --artifacts-path $buildDir
if ($LASTEXITCODE -ne 0) { throw 'Publishing the app failed.' }

& $compiler /Qp "$PSScriptRoot\FocusLoop.iss"
if ($LASTEXITCODE -ne 0) { throw 'Compiling the installer failed.' }

Write-Host "`nDone. The installer is in $root\dist"
