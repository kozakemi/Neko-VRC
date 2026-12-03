# Compatibility entry point for the recovered v2.0.3 source build.
param(
    [string]$Dotnet,
    [string]$Python,
    [string]$ProductDirectory,
    [switch]$SkipValidation
)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build-recovered.ps1') @PSBoundParameters
