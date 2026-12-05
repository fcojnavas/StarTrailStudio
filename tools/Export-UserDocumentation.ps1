#requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$docs = Join-Path $root 'docs'
$output = Join-Path $root 'artifacts/documentation-export'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$stage = Join-Path $output ([Guid]::NewGuid().ToString('N'))
$archive = Join-Path $output 'StarTrailStudio-UserDocumentation.zip'

& (Join-Path $PSScriptRoot 'Generate-UserGuides.ps1')
try {
    New-Item -ItemType Directory -Path $stage | Out-Null
    # This archive is the offline manual, without the product landing or installer.
    Get-ChildItem -LiteralPath $docs -Filter '*.html' -File |
        Where-Object { $_.Name -notin 'index.html', 'index.en.html' } | Copy-Item -Destination $stage
    foreach ($folder in 'manual-pages', 'manual-assets') {
        Copy-Item -LiteralPath (Join-Path $docs $folder) -Destination $stage -Recurse
    }
    $instructions = @(
        'STARTRAIL STUDIO - DOCUMENTACIÓN DE USUARIO / USER DOCUMENTATION',
        '',
        'ESPAÑOL',
        '1. Extrae TODO el ZIP en una carpeta de tu ordenador o portátil.',
        '2. Abre GUIA_USUARIO.es.html con tu navegador habitual.',
        '3. Conserva los HTML, manual-pages y manual-assets en la misma carpeta.',
        '',
        'No requiere instalación, Internet, .NET ni un servidor web.',
        'Puedes copiar la carpeta completa a otro equipo o a una memoria USB.',
        'El manual se puede consultar en Windows, macOS y Linux con un navegador actual.',
        'La aplicación se distribuye por separado y está dirigida a Windows 11 x64.',
        'Este ZIP contiene únicamente la documentación.',
        'El botón Imprimir / PDF imprime la página que estés consultando.',
        '',
        'ENGLISH',
        '1. Extract the ENTIRE ZIP into a folder on your computer or laptop.',
        '2. Open USER_GUIDE.en.html in your usual browser.',
        '3. Keep the HTML files, manual-pages and manual-assets in the same folder.',
        '',
        'No installation, Internet, .NET or web server is required.',
        'You can copy the complete folder to another computer or a USB drive.',
        'The manual can be read on Windows, macOS and Linux with a current browser.',
        'The application is distributed separately and targets Windows 11 x64.',
        'This ZIP contains only the documentation.',
        'The Print / PDF button prints the page you are currently reading.'
    )
    $instructions | Set-Content -LiteralPath (Join-Path $stage 'LEEME-README.txt') -Encoding utf8

    # Check every local HTML reference before creating the distributable.
    $referenceCount = 0
    foreach ($page in Get-ChildItem -LiteralPath $stage -Filter '*.html' -Recurse -File) {
        $html = Get-Content -LiteralPath $page.FullName -Raw
        foreach ($match in [regex]::Matches($html, '(?:href|src)="([^"]+)"')) {
            $reference = [Net.WebUtility]::HtmlDecode($match.Groups[1].Value)
            if ($reference -match '^(#|https?://|mailto:|data:)') { continue }
            $relative = [Uri]::UnescapeDataString(($reference -split '[#?]', 2)[0])
            $target = [IO.Path]::GetFullPath((Join-Path $page.DirectoryName $relative))
            if (-not $target.StartsWith($stage + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or
                -not (Test-Path -LiteralPath $target -PathType Leaf)) {
                throw "Missing or external local reference in $($page.Name): $reference"
            }
            $referenceCount++
        }
    }
    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $archive -Force
    Write-Output "Validated $referenceCount local references. Export: $archive"
    Get-FileHash -LiteralPath $archive -Algorithm SHA256
}
finally {
    if (Test-Path -LiteralPath $stage) {
        $resolved = (Resolve-Path -LiteralPath $stage).Path
        if (-not $resolved.StartsWith($output + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or
            (Get-Item -LiteralPath $resolved).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Unsafe staging path: $resolved"
        }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
