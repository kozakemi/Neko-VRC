# Compatibility entry point for the recovered v2.0.3 installer.
param(
    [string]$ISCC,
    [string]$ProductDirectory,
    [switch]$SkipAppBuild,
    [switch]$SkipValidation
)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build-recovered-installer.ps1') @PSBoundParameters
