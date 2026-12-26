# Checks that a tag such as v1.2.0 is ready to be released, and writes its section of CHANGELOG.md to a file.
param(
    [Parameter(Mandatory)] [string]$Tag,
    [Parameter(Mandatory)] [string]$OutFile
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot

# An app that reports another version than its release would offer the same update over and over.
$version = dotnet msbuild "$root\src\FocusLoop" -getProperty:Version
if ($LASTEXITCODE -ne 0) { throw 'Could not read the version from FocusLoop.csproj.' }
if ($Tag -cne "v$version") { throw "The tag is $Tag, but <Version> in FocusLoop.csproj is $version. They have to match." }

$changelog = Get-Content "$root\CHANGELOG.md" -Raw
$section = [regex]::Match($changelog, "(?ms)^## $([regex]::Escape($version))[ \t]*\r?\n(.*?)(?=^## |\z)")
$notes = $section.Groups[1].Value.Trim()
if (-not $notes) { throw "CHANGELOG.md has nothing under '## $version'. The app shows that text before updating." }

Set-Content $OutFile $notes
Write-Host "Release notes for ${version}:`n$notes"
