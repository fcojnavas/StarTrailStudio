$ErrorActionPreference = 'Stop'
$iconRoot = Join-Path $PSScriptRoot '../src/StarTrailStudio.App/Resources/Icons'
$sizes = 16,20,24,32,40,48,64,96,128,256
foreach ($size in $sizes) {
    & magick -background none (Join-Path $iconRoot 'startrails-project.svg') -resize "${size}x${size}" (Join-Path $iconRoot "startrails-project-$size.png")
    if ($LASTEXITCODE -ne 0) { throw "Project icon generation failed: $size" }
}
$frames = $sizes | ForEach-Object { Join-Path $iconRoot "startrails-project-$_.png" }
& magick @frames (Join-Path $iconRoot 'startrails-project.ico')
if ($LASTEXITCODE -ne 0) { throw 'Project ICO generation failed' }
