param(
    [string]$Dotnet = "$PSScriptRoot\.tools\dotnet\dotnet.exe",
    [string]$Python = "$PSScriptRoot\.venv\Scripts\python.exe",
    [string]$ProductDirectory,
    [switch]$SkipValidation
)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
if (-not (Test-Path -LiteralPath $Dotnet)) { $Dotnet = 'dotnet' }
$project = Join-Path $PSScriptRoot 'desktop\NekoVRC.Recovered\Neko-VRC.csproj'
[xml]$projectXml = Get-Content -LiteralPath $project -Raw
$releaseVersion = [string]$projectXml.Project.PropertyGroup.Version
if ($releaseVersion -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid release version' }
# Versioned product directories keep final packages separate from intermediates.
$productRoot = if ($ProductDirectory) { [System.IO.Path]::GetFullPath($ProductDirectory) } else { Join-Path $PSScriptRoot "products\v$releaseVersion" }
$releaseDir = Join-Path $productRoot 'Neko-VRC-WinUI-win-x64'
$targetExecutable = Join-Path $releaseDir 'Neko-VRC.exe'
$runningProduct = Get-Process -Name 'Neko-VRC' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $targetExecutable }
if ($runningProduct) { throw 'Target product is running. Exit it first, or use -ProductDirectory for a separate preview build.' }
$backendBuild = Join-Path $PSScriptRoot 'build\recovered-backend'
$publishObj = Join-Path (Split-Path -Parent $project) 'obj\RecoveredPackaging\'
Push-Location $PSScriptRoot
try {
    & $Dotnet publish $project -c Release -r win-x64 --self-contained true -o $releaseDir --nologo '-p:Platform=x64' '-p:AppxGeneratePriEnabled=false' "-p:MSBuildProjectExtensionsPath=$publishObj" '-p:IntermediateOutputPath=obj/RecoveredPackaging/Release/'
    if ($LASTEXITCODE -ne 0) { throw 'WinUI publish failed' }
    $xamlStage = Join-Path $backendBuild 'xaml-resources'
    New-Item -ItemType Directory -Force -Path $xamlStage | Out-Null
    & $Dotnet run --project tools/XamlRebuild/XamlRebuild.csproj -c Release -- desktop/NekoVRC.Recovered/Xaml $xamlStage
    if ($LASTEXITCODE -ne 0) { throw 'Recovered XAML compilation failed' }
    $makepri = Get-ChildItem 'C:\Program Files (x86)\Windows Kits\10\bin\*\x64\makepri.exe' | Sort-Object FullName -Descending | Select-Object -First 1
    if (-not $makepri) { throw 'Windows SDK makepri.exe not found' }
    $priConfig = Join-Path $backendBuild 'priconfig.xml'
    New-Item -ItemType Directory -Force -Path $backendBuild | Out-Null
    & $makepri.FullName createconfig /cf $priConfig /dq en-US /o
    if ($LASTEXITCODE -ne 0) { throw 'PRI configuration failed' }
    Copy-Item -Path (Join-Path $xamlStage '*') -Destination $releaseDir -Recurse -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'assets') -Destination $xamlStage -Recurse -Force
    & $Python recovery-tools/stage_pri.py (Join-Path $publishObj 'project.assets.json') $releaseDir $xamlStage
    if ($LASTEXITCODE -ne 0) { throw 'Dependency PRI staging failed' }
    & $makepri.FullName new /pr $xamlStage /cf $priConfig /of (Join-Path $releaseDir 'Neko-VRC.pri') /in Neko-VRC /o
    if ($LASTEXITCODE -ne 0) { throw 'PRI generation failed' }
    & cmake -S native/steamvr-launcher -B build/native-launcher -A x64
    if ($LASTEXITCODE -ne 0) { throw 'Native driver configuration failed' }
    & cmake --build build/native-launcher --config Release
    if ($LASTEXITCODE -ne 0) { throw 'Native driver compilation failed' }
    $driver = Join-Path $PSScriptRoot 'build/native-launcher/Release/driver_neko_vrc_launcher.dll'
    if ($env:GITHUB_ACTIONS -eq 'true') {
        & $Python tools/test-native-launcher.py $driver
        if ($LASTEXITCODE -ne 0) { throw 'Native driver launch test failed' }
    }
    $hash = (Get-FileHash $driver -Algorithm SHA256).Hash.ToLowerInvariant()
    $relativeDriver = 'steamvr-driver/' + $hash.Substring(0,16) + '/neko_vrc_launcher'
    $driverRoot = Join-Path $releaseDir $relativeDriver
    New-Item -ItemType Directory -Force -Path (Join-Path $driverRoot 'bin/win64'), (Join-Path $driverRoot 'resources/settings') | Out-Null
    Copy-Item $driver (Join-Path $driverRoot 'bin/win64')
    [IO.File]::WriteAllText((Join-Path $driverRoot 'driver.vrdrivermanifest'), '{"name":"neko_vrc_launcher","directory":"","alwaysActivate":true,"resourceOnly":false,"hmd_presence":[]}', [Text.UTF8Encoding]::new($false))
    [IO.File]::WriteAllText((Join-Path $driverRoot 'resources/settings/default.vrsettings'), '{"driver_neko_vrc_launcher":{"enable":true}}', [Text.UTF8Encoding]::new($false))
    @{driver_path=$relativeDriver;sha256=$hash;version=1} | ConvertTo-Json | Set-Content (Join-Path $releaseDir 'steamvr-launcher.json') -Encoding utf8NoBOM
    & $Python -m PyInstaller --clean --noconfirm --distpath (Join-Path $backendBuild 'dist') --workpath (Join-Path $backendBuild 'work') neko_recovered.spec
    if ($LASTEXITCODE -ne 0) { throw 'Backend build failed' }
    $backendDir = Join-Path $releaseDir 'backend'
    New-Item -ItemType Directory -Force -Path $backendDir | Out-Null
    Copy-Item -LiteralPath (Join-Path $backendBuild 'dist\Neko-VRC.Backend.exe') -Destination $backendDir
    foreach ($item in @('README.md', 'README_en.md', 'LICENSE', 'THIRD-PARTY-NOTICES.txt')) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $item) -Destination $releaseDir
    }
    foreach ($directory in @('doc', 'assets')) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $directory) -Destination $releaseDir -Recurse -Force
    }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'assets/openvr/win64/openvr_api.dll') -Destination $releaseDir
    if (-not $SkipValidation) {
        $probeFailures = @()
        foreach ($testMode in @('--probe-empty', '--probe-title', '--probe-navigation', '--probe-guide', '--probe-breadcrumb', '--probe-main-full', '--probe-main-plain-breadcrumb', '--probe-main-no-backdrop', '--smoke-test', '--smoke-test-close', '--smoke-response-style', '--smoke-channel-modes', '--smoke-panel-layout', '--smoke-waveforms')) {
            $testProfile = Join-Path $PSScriptRoot ('.validation\winui-package-' + [guid]::NewGuid().ToString('N'))
            $testProcess = Start-Process -FilePath (Join-Path $releaseDir 'Neko-VRC.exe') -ArgumentList $testMode, ('"' + $testProfile + '"') -WindowStyle Hidden -PassThru
            if (-not $testProcess.WaitForExit(120000)) {
                $testProcess.Kill()
                throw "Packaged WinUI integration test timed out: $testMode"
            }
            if ($testProcess.ExitCode -ne 0 -or -not (Test-Path -LiteralPath (Join-Path $testProfile 'result.txt'))) {
                Get-ChildItem -LiteralPath $testProfile -Recurse -File -ErrorAction SilentlyContinue | Where-Object { $_.Extension -in '.txt', '.log' } | ForEach-Object {
                    Write-Host $_.FullName
                    Get-Content -LiteralPath $_.FullName -Tail 40
                }
                if ($testMode.StartsWith('--probe-')) { $probeFailures += $testMode; continue }
                throw "Packaged WinUI integration test failed (exit $($testProcess.ExitCode)); see $testProfile"
            }
            Write-Host $testMode
            Get-Content -LiteralPath (Join-Path $testProfile 'result.txt')
        }
    }
    if ($probeFailures.Count -gt 0) { throw ("Layout probes failed: " + ($probeFailures -join ", ")) }
    $archive = Join-Path $productRoot "Neko-VRC-WinUI-v$releaseVersion-win-x64.zip"
    # Never ship runtime logs from a user running the unpackaged product.
    # Keep those files in place; exclude them only from the distributable ZIP.
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zipStream = [System.IO.File]::Open($archive, [System.IO.FileMode]::Create)
    $zip = New-Object System.IO.Compression.ZipArchive($zipStream, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        $productPrefix = (Split-Path -Leaf $releaseDir) + '/'
        foreach ($productFile in Get-ChildItem -LiteralPath $releaseDir -Recurse -File) {
            $relative = $productFile.FullName.Substring($releaseDir.Length + 1).Replace('\', '/')
            if ($relative.StartsWith('log/', [System.StringComparison]::OrdinalIgnoreCase)) { continue }
            [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $productFile.FullName, $productPrefix + $relative, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    } finally { $zip.Dispose(); $zipStream.Dispose() }
    Write-Host "Ready: $releaseDir\Neko-VRC.exe"
    Write-Host "Archive: $archive"
} finally { Pop-Location }
