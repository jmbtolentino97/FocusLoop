# Makes dist\FocusLoop-Store-<version>.msix for the Microsoft Store. Needs the .NET SDK and the Windows SDK (for makeappx).
# The package isn't signed: the Store signs it. To install it on your own PC first, sign it with a test certificate
# (see "Microsoft Store package" in docs/GUIDE.md).
$ErrorActionPreference = 'Stop'

$root = Split-Path (Split-Path $PSScriptRoot)
$buildDir = "$PSScriptRoot\obj"
$layout = "$buildDir\layout" # Becomes the package's contents, with AppxManifest.xml at the top.

$makeappx = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\makeappx.exe" -ErrorAction SilentlyContinue |
    Sort-Object { [version]$_.Directory.Parent.Name } |
    Select-Object -Last 1
if (-not $makeappx) { throw 'makeappx.exe was not found. Install the Windows SDK.' }

# The Store wants four parts with 0 at the end, e.g. 1.2.1 becomes 1.2.1.0.
$version = dotnet msbuild "$root\src\FocusLoop" -getProperty:Version
if ($LASTEXITCODE -ne 0) { throw 'Could not read the version from FocusLoop.csproj.' }
$packageVersion = "$version.0"

# Always build from scratch, so nothing left over from an earlier build ends up in the package.
if (Test-Path $buildDir) { Remove-Item $buildDir -Recurse -Force }

# The same build as the installer's (installer/build.ps1).
dotnet publish "$root\src\FocusLoop" -c Release -r win-x64 --self-contained -p:PublishReadyToRun=true -p:DebugType=none -o $layout
if ($LASTEXITCODE -ne 0) { throw 'Publishing the app failed.' }

# The fonts are built into the app. Their licence requires its text to come along.
Copy-Item "$root\src\FocusLoop\Assets\FontLicenses" "$layout\FontLicenses" -Recurse
Copy-Item "$PSScriptRoot\Assets" "$layout\Assets" -Recurse
(Get-Content "$PSScriptRoot\AppxManifest.xml" -Raw).Replace('$(Version)', $packageVersion) |
    Set-Content "$layout\AppxManifest.xml" -Encoding utf8

New-Item "$root\dist" -ItemType Directory -Force | Out-Null
$package = "$root\dist\FocusLoop-Store-$version.msix"
& $makeappx pack /o /d $layout /p $package
if ($LASTEXITCODE -ne 0) { throw 'Packing the MSIX failed.' }

Write-Host "`nDone. The Store package is $package"
