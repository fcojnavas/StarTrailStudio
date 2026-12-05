$ErrorActionPreference = 'Stop'
$iconRoot = Join-Path $PSScriptRoot '../src/StarTrailStudio.App/Resources/Icons'
$source = Join-Path $iconRoot 'startrails.svg'
$sizes = 16,20,24,32,40,48,64,96,128,256,512,1024
foreach ($size in $sizes) {
    & magick -background none $source -resize "${size}x${size}" (Join-Path $iconRoot "startrails-$size.png")
    if ($LASTEXITCODE -ne 0) { throw "Icon generation failed: $size" }
}
$frames = $sizes | Where-Object { $_ -le 256 } | ForEach-Object { Join-Path $iconRoot "startrails-$_.png" }
& magick @frames (Join-Path $iconRoot 'startrails.ico')
if ($LASTEXITCODE -ne 0) { throw 'ICO generation failed' }
