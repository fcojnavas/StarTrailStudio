#requires -Version 7.0
param(
    [string]$CompilerPath = (Join-Path $env:LOCALAPPDATA 'Programs/Inno Setup 6/ISCC.exe'),
    [switch]$KeepStaging
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$stage = Join-Path $root 'artifacts/installer-stage'
$publish = Join-Path $stage 'publish'
$project = Join-Path $root 'src/StarTrailStudio.App/StarTrailStudio.App.csproj'
if (-not (Test-Path -LiteralPath $CompilerPath -PathType Leaf)) { throw "Inno Setup compiler not found: $CompilerPath" }

function Remove-Staging {
    if (Test-Path -LiteralPath $stage) {
        $resolved = (Resolve-Path -LiteralPath $stage).Path
        $expected = [IO.Path]::GetFullPath((Join-Path $root 'artifacts/installer-stage'))
        if ($resolved -ne $expected -or -not $resolved.StartsWith($root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw "Unsafe staging path: $resolved" }
        if ((Get-Item -LiteralPath $resolved).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Staging must not be a link.' }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}

Remove-Staging
& (Join-Path $PSScriptRoot 'Generate-UserGuides.ps1')
try {
    & dotnet publish $project -c Release -r win-x64 --self-contained true --artifacts-path (Join-Path $stage 'build') -o $publish -p:UseAppHost=true -p:DebugType=None -p:DebugSymbols=false
    if ($LASTEXITCODE -ne 0) { throw 'Self-contained publish failed.' }
    foreach ($file in 'StarTrailStudio.exe','StarTrailStudio.dll','coreclr.dll','PresentationFramework.dll','docs/GUIA_USUARIO.es.html','docs/USER_GUIDE.en.html','Resources/Icons/startrails-project.ico') {
        if (-not (Test-Path -LiteralPath (Join-Path $publish $file))) { throw "Incomplete installer payload: $file" }
    }
    $runtime = Get-Content -LiteralPath (Join-Path $publish 'StarTrailStudio.runtimeconfig.json') -Raw | ConvertFrom-Json
    $assets = Get-Content -LiteralPath (Join-Path $stage 'build/obj/StarTrailStudio.App/project.assets.json') -Raw | ConvertFrom-Json
    foreach ($framework in $runtime.runtimeOptions.includedFrameworks) {
        $package = $framework.name.ToLowerInvariant() + '.runtime.win-x64/' + $framework.version
        $packagePath = $assets.packageFolders.PSObject.Properties.Name | ForEach-Object { Join-Path $_ $package } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
        if (-not $packagePath) { throw "Cannot locate runtime notices for $package" }
        $licenseFiles = @(Get-ChildItem -LiteralPath $packagePath -File | Where-Object Name -Match '^(LICENSE|THIRD-PARTY-NOTICES)(\..*)?$')
        if (-not $licenseFiles.Count) { throw "Missing runtime license in $packagePath" }
        $licenseDestination = Join-Path $publish ('licenses/' + $framework.name)
        New-Item -ItemType Directory -Path $licenseDestination -Force | Out-Null
        $licenseFiles | Copy-Item -Destination $licenseDestination
    }
    & $CompilerPath "/DPublishDir=$publish" (Join-Path $root 'installer/StarTrailStudio.iss')
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compilation failed.' }
    [xml]$metadata = Get-Content -LiteralPath $project -Raw
    $version = $metadata.Project.PropertyGroup.Version
    $installer = Join-Path $root "installer-output/StarTrailStudio-$version-Setup.exe"
    if (-not (Test-Path -LiteralPath $installer)) { throw "Missing installer: $installer" }
    Get-FileHash -LiteralPath $installer -Algorithm SHA256
}
finally {
    if (-not $KeepStaging) { Remove-Staging }
}
