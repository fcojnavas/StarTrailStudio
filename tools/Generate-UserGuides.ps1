#requires -Version 7.0
# Markdown is the source of both offline editions. Screenshots are shared local assets.
$ErrorActionPreference = 'Stop'
$docs = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../docs'))
Add-Type -AssemblyName System.Drawing
$imageSizes = @{}
function Set-ImageDimensions([string]$html) {
    # Read the actual asset, including localized dialogs whose dimensions differ.
    return [regex]::Replace($html, '<img\b[^>]*\bsrc="([^"]+)"[^>]*>', {
        param($match)
        $relative = $match.Groups[1].Value -replace '^\.\./', ''
        if ($relative -eq 'manual-assets/startrails-64.png') { return $match.Value }
        if (-not $imageSizes.ContainsKey($relative)) {
            $image = [Drawing.Image]::FromFile((Join-Path $docs $relative))
            try { $imageSizes[$relative] = @($image.Width, $image.Height) }
            finally { $image.Dispose() }
        }
        $size = $imageSizes[$relative]
        $tag = $match.Value -replace '\s+(width|height)="[^"]*"', ''
        return $tag -replace '\s*/?>$', (' width="' + $size[0] + '" height="' + $size[1] + '">')
    })
}
# Content versions give updated assets a fresh URL in online and offline guides.
$guideCssVersion = (Get-FileHash -LiteralPath (Join-Path $docs 'manual-assets/guide.css') -Algorithm SHA256).Hash.Substring(0, 12).ToLowerInvariant()
$guideJsVersion = (Get-FileHash -LiteralPath (Join-Path $docs 'manual-assets/guide.js') -Algorithm SHA256).Hash.Substring(0, 12).ToLowerInvariant()
$figures = @{
    1 = @(@('help-menu', 'Ayuda: acceso directo a la guía de usuario con F1 y a Acerca de.', 'Help: direct access to the user guide with F1 and to About.'))
    3 = @(@('workspace', 'Pantalla principal: fotogramas a la izquierda, visor central y herramientas a la derecha.', 'Main workspace: frames on the left, the viewer in the center and tools on the right.'))
    4 = @(@('import-frames', 'Fotografías importadas: la segunda toma está desmarcada y sigue en el proyecto. Los botones de añadir imágenes y carpetas están en la barra superior.', 'Imported photographs: the second frame is unchecked and remains in the project. Add images and folder buttons are in the top toolbar.'))
    5 = @(@('viewer-zoom', 'Visor ampliado: revisa el detalle con los controles de zoom de la barra superior; el porcentaje aparece debajo de la imagen. Ajustar devuelve la imagen completa al encuadre.', 'Zoomed viewer: inspect detail using the zoom controls in the top toolbar; the percentage appears below the image. Fit restores the whole image to the viewport.'))
    6 = @(@('develop', 'Revelado por zonas: elige Imagen completa, Cielo o Suelo antes de ajustar los controles.', 'Regional development: select Whole image, Sky or Ground before changing controls.'), @('develop-mask', 'Selección de Cielo en Revelado: máscara en el visor y barra de edición con Todas las fotos. Acepta o descarta antes de continuar.', 'Sky selection in Develop: mask in the viewer and editing toolbar with All photos. Apply or discard before continuing.'))
    7 = @(@('file-menu', 'Menú Archivo: Nuevo, Abrir y Guardar gestionan el proyecto; Exportar guarda una imagen independiente.', 'File menu: New, Open and Save manage the project; Export saves a separate image.'), @('project-versions', 'Versiones de Imagen final conservadas en el mismo proyecto. Selecciona una para revisarla o exportarla.', 'Final image versions retained in the same project. Select one to review or export it.'))
    8 = @(@('stack-comet', 'Apilado: métodos de cielo y suelo, alineación y guardado acumulativo. Estos ajustes se aplican al volver a apilar.', 'Stacking: sky and ground methods, alignment and cumulative saving. Restack to apply these settings.'))
    9 = @(@('comet-controls', 'Modo cometa activado: el desvanecimiento de ambos extremos y la longitud quedan disponibles. Vuelve a apilar para aplicar los cambios.', 'Comet mode enabled: fading both ends and length controls become available. Restack to apply changes.'), @('cumulative-controls', 'Guardado acumulativo activado: elige carpeta, formato y cada cuántas fotos guardar. La ruta mostrada es una carpeta de demostración.', 'Cumulative saving enabled: choose the folder, format and how often to save. The displayed path is a demonstration folder.'))
    10 = @(@('detection', 'Candidatos detectados con máscaras por tipo y controles de selección de trazas.', 'Detected candidates with masks by type and trail selection controls.'), @('cleaned', 'Previsualización con las trazas seleccionadas corregidas y las máscaras ocultas.', 'Preview with selected trails corrected and masks hidden.'))
    11 = @(@('stars', 'Estrellas activada y los demás tipos desmarcados: previsualización de eliminación estelar, conservando otras trazas.', 'Stars enabled with the other types unchecked: stellar-removal preview while retaining other trails.'))
    12 = @(@('sky-tools', 'Herramientas de cielo: reducción de ruido y métodos de relleno.', 'Sky tools: noise reduction and gap-filling methods.'), @('sky-mask', 'Editor de máscara de cielo en el visor principal: el color marca la zona afectada. Revisa el horizonte y retoca la máscara antes de aceptarla.', 'Sky mask editor in the main viewer: color marks the affected region. Review the horizon and refine the mask before applying it.'))
    13 = @(@('pollution-tools', 'Contaminación lumínica: intensidad, ganancia del cielo, transición y acceso a las máscaras.', 'Light pollution: strength, sky gain, transition and mask controls.'), @('pollution-mask', 'Revisión de la máscara de contaminación en el visor principal. La barra superior permite retocar, aceptar o descartar la selección.', 'Light pollution mask review in the main viewer. Use the top toolbar to refine, apply or discard the selection.'), @('pollution-compare', 'Reducción de contaminación lumínica al 60 %. Compara las estrellas, el fondo y el paisaje.', 'Light pollution reduction at 60% strength. Compare stars, background and landscape.'))
    14 = @(@('timelapse', 'Previsualización de Timelapse en modo Normal, con controles de formato, rango y reproducción.', 'Timelapse preview in Normal mode, with format, range and playback controls.'), @('crop', 'Selección rectangular de encuadre fijo. El área naranja es la región de salida.', 'Fixed rectangular crop selection. The orange area is the output region.'))
    15 = @(@('timelapse-tools', 'Exposición y parpadeo de Timelapse: revelado de las fotos, exposición, reducción de parpadeo y contaminación lumínica.', 'Timelapse exposure and flicker controls: photo development, exposure, deflicker and light pollution.'))
    16 = @(@('export', 'Exportación de fotografía: carpeta, nombre, formato, calidad JPEG y ruta resultante.', 'Photo export: folder, name, format, JPEG quality and resulting path.'))
    18 = @(@('file-menu', 'El menú Archivo muestra los atajos de proyecto, importación y exportación junto a cada acción.', 'The File menu displays project, import and export shortcuts beside each action.'))
    19 = @(@('sky-mask', 'Si la máscara incluye paisaje o deja huecos de cielo, revisa el borde y retócalo con los pinceles antes de aceptar.', 'If the mask includes landscape or misses sky areas, inspect the edge and refine it with the brushes before applying.'))
}
# Reuse the application's icon files for the guide brand and browser tab.
$applicationIcons = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../src/StarTrailStudio.App/Resources/Icons'))
foreach ($iconFile in 'startrails-64.png','startrails.ico') {
    Copy-Item -LiteralPath (Join-Path $applicationIcons $iconFile) -Destination (Join-Path $docs ('manual-assets/' + $iconFile)) -Force
}
$logo = '<img src="manual-assets/startrails-64.png" width="37" height="37" alt="" aria-hidden="true">'

# Topic URLs and internal chapter ids remain stable in both languages.
$topicSlugs = @('installation','first-stack','workspace','import','viewer','develop','projects','stacking','comet','trail-cleanup','star-removal','sky-mask','light-pollution','timelapse-sequence','timelapse-exposure','export','windows-progress','shortcuts','troubleshooting','workflows')
$siteGroups = @('start','trails','timelapse','reference')
function L([string]$es, [string]$en) { if ($spanish) { return $es }; return $en }
function PageName([string]$kind, [string]$language) {
    if ($kind -eq 'home') { if ($language -eq 'es') { return 'GUIA_USUARIO.es.html' }; return 'USER_GUIDE.en.html' }
    return $kind.ToUpperInvariant() + '.' + $language + '.html'
}
function TopicFile([int]$number, [string]$language) { return 'manual-pages/' + $topicSlugs[$number - 1] + '.' + $language + '.html' }
function TopicGroup([int]$number) {
    if ($number -le 7) { return 'start' }
    if ($number -le 13) { return 'trails' }
    if ($number -le 15) { return 'timelapse' }
    return 'reference'
}
function GroupTitle([string]$kind) {
    switch ($kind) {
        home { return (L 'Inicio' 'Home') }
        start { return (L 'Primeros pasos' 'Getting started') }
        trails { return 'Trails' }
        timelapse { return 'Timelapse' }
        reference { return (L 'Referencia' 'Reference') }
    }
}
function GroupNumbers([string]$kind) {
    switch ($kind) { start { return @(1..7) }; trails { return @(8..13) }; timelapse { return @(14..15) }; reference { return @(16..20) } }
}
function TopicTitle([int]$number) { return [regex]::Replace($headings[$number - 1].Groups[2].Value, '^\d+\.\s*', '') }
function TopicIcon([int]$number) {
    # Decorative SVGs complement the existing localized card titles.
    $shapes = @{
        1 = '<path d="M12 3v12m-4-4 4 4 4-4M4 16v5h16v-5"/>'
        2 = '<path d="m12 3 9 5-9 5-9-5 9-5ZM3 12l9 5 9-5M3 16l9 5 9-5"/><path d="m9 8 2 2 4-4"/>'
        3 = '<rect x="3" y="4" width="18" height="16" rx="2"/><path d="M3 8h18M8 8v12M16 8v12"/>'
        4 = '<rect x="3" y="7" width="14" height="14" rx="2"/><path d="m3 17 4-4 3 3 3-2 4 4M14 4h7m-3.5-3.5v7"/><circle cx="7" cy="11" r="1"/>'
        5 = '<circle cx="10" cy="10" r="6"/><path d="m15 15 6 6M7 10h6m-3-3v6"/>'
        6 = '<path d="M5 3v18M12 3v18M19 3v18"/><rect x="2" y="6" width="6" height="4" rx="1"/><rect x="9" y="14" width="6" height="4" rx="1"/><rect x="16" y="7" width="6" height="4" rx="1"/>'
        7 = '<path d="M4 3h13l4 4v14H3V3h1ZM7 3v6h10V3M7 21v-8h10v8"/>'
        8 = '<path d="m12 3 9 5-9 5-9-5 9-5ZM3 12l9 5 9-5M3 16l9 5 9-5"/>'
        9 = '<path d="m16 3 1.5 3.5L21 8l-3.5 1.5L16 13l-1.5-3.5L11 8l3.5-1.5L16 3ZM3 21l8-8M3 14l5-5m2 12 5-5"/>'
        10 = '<path d="m4 20 9-9m-6 1 5-5 5 5-5 5-5-5ZM5 3l1 2 2 1-2 1-1 2-1-2-2-1 2-1 1-2Zm13 12 4 4m0-4-4 4"/>'
        11 = '<path d="m12 3 2.7 5.5 6.1.9-4.4 4.3 1 6.1-5.4-2.9-5.4 2.9 1-6.1L3.2 9.4l6.1-.9L12 3ZM3 3l18 18"/>'
        12 = '<path d="M3 20h18M3 17l5-6 4 4 4-7 5 9M4 8V3h5m6 0h5v5M7 6h.01M12 5h.01"/>'
        13 = '<path d="M3 17h18M5 21h14M6 17V9h5v8m3 0V5h4v12M3 3l3 2m15-2-3 2M12 1v3"/>'
        14 = '<rect x="3" y="4" width="18" height="16" rx="2"/><path d="m10 8 6 4-6 4V8ZM3 8h3m-3 8h3m12-8h3m-3 8h3"/>'
        15 = '<path d="M3 15c3-12 5 12 9 0s6-2 9-5M3 21h18"/><circle cx="7" cy="5" r="2"/>'
        16 = '<path d="M12 15V3m-4 4 4-4 4 4M4 13v8h16v-8"/>'
        17 = '<rect x="3" y="4" width="18" height="12" rx="2"/><path d="M8 20h8m-4-4v4M6 12h12M6 12V8h7v4"/>'
        18 = '<rect x="2" y="5" width="20" height="14" rx="2"/><path d="M6 9h.01M10 9h.01M14 9h.01M18 9h.01M6 12h.01M10 12h.01M14 12h.01M18 12h.01M7 16h10"/>'
        19 = '<circle cx="12" cy="12" r="9"/><path d="M9 9a3 3 0 0 1 6 0c0 2-3 2-3 5m0 3h.01"/>'
        20 = '<circle cx="5" cy="5" r="2"/><circle cx="19" cy="19" r="2"/><path d="M7 5h9a3 3 0 0 1 0 6H8a4 4 0 0 0 0 8h9m-3-3 3 3-3 3"/>'
    }
    if (-not $shapes.ContainsKey($number)) { throw "Missing topic icon: $number" }
    return '<svg class="topic-icon" width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false">' + $shapes[$number] + '</svg>'
}

function TopicCards([int[]]$numbers) {
    $cards = [Text.StringBuilder]::new('<div class="topic-cards">')
    foreach ($topicNumber in $numbers) {
        [void]$cards.Append('<a class="topic-card" data-topic data-group="' + (TopicGroup $topicNumber) + '" href="' + $prefix + (TopicFile $topicNumber $language) + '">' + (TopicIcon $topicNumber) + '<strong>' + (TopicTitle $topicNumber) + '<span aria-hidden="true">→</span></strong><span>' + $summaries[$topicNumber] + '</span><small>' + (L 'Leer tema' 'Read topic') + ' →</small></a>')
    }
    [void]$cards.Append('</div>')
    return $cards.ToString()
}

function FormatRecipes([string]$content) {
    $recipeIds = @('recipe-trails','recipe-sky-noise','recipe-timelapse')
    $recipeFigures = @(
        @('detection', 'Revisa las máscaras de trazas antes de corregir y apilar.', 'Review trail masks before correcting and stacking.'),
        @('sky-tools', 'Localiza los controles de reducción de ruido y relleno; revisa también la máscara de cielo.', 'Locate the noise reduction and gap-filling controls; also review the sky mask.'),
        @('timelapse', 'Comprueba el rango, el formato y la reproducción de la vista previa antes de exportar.', 'Check range, format and preview playback before exporting.')
    )
    $blocks = [regex]::Matches($content, '<h3\b[^>]*>.*?(?=<h3\b|$)', 'Singleline')
    if ($blocks.Count -lt 4) { throw 'Expected three workflow recipes followed by the glossary.' }
    for ($recipeIndex = 2; $recipeIndex -ge 0; $recipeIndex--) {
        $block = $blocks[$recipeIndex]
        $label = (L 'RECETA' 'RECIPE') + ' ' + ($recipeIndex + 1).ToString('00')
        $figure = $recipeFigures[$recipeIndex]
        $imageName = $figure[0] + '.' + $language + '.jpg'
        if (-not (Test-Path -LiteralPath (Join-Path $docs ('manual-assets/' + $imageName)))) { throw "Missing recipe screenshot: $imageName" }
        $caption = [Net.WebUtility]::HtmlEncode((L $figure[1] $figure[2]))
        $shot = '<figure class="app-shot"><a class="zoom-image" href="../manual-assets/' + $imageName + '" target="_blank" rel="noopener"><img src="../manual-assets/' + $imageName + '" alt="' + $caption + '" loading="lazy" decoding="async"></a><figcaption>' + $caption + '</figcaption></figure>'
        $wrapped = '<section class="recipe" id="' + $recipeIds[$recipeIndex] + '"><p class="recipe-label">' + $label + '</p>' + $block.Value + $shot + '</section>'
        $content = $content.Remove($block.Index, $block.Length).Insert($block.Index, $wrapped)
    }
    $chooser = [regex]::Match($content, '<ul>.*?</ul>', 'Singleline')
    if ($chooser.Success) {
        $wrapped = '<nav class="recipe-index" aria-label="' + (L 'Elegir una receta' 'Choose a recipe') + '">' + $chooser.Value + '</nav>'
        $content = $content.Remove($chooser.Index, $chooser.Length).Insert($chooser.Index, $wrapped)
    }
    return $content
}

function FirstStackContent([string]$content) {
    # Markdown owns the six actions, captions and notice; this reusable shell owns presentation.
    $stepHeading = [regex]::Match($content, '<h3 id="([^"]+)">(.*?)</h3>')
    $chooser = @([regex]::Matches($content, '<h3 id="([^"]+)">(.*?)</h3>'))[-1]
    $stepBlocks = [regex]::Matches($content, '<h4 id="([^"]+)">(.*?)</h4>(.*?)(?=<h4\b|<h3\b|$)', 'Singleline')
    if ($stepBlocks.Count -ne 6 -or -not $chooser.Success) { throw 'Expected six Markdown steps and the alternatives table.' }
    $stepLinks = [Text.StringBuilder]::new()
    $steps = [Text.StringBuilder]::new()
    for ($stepIndex = 0; $stepIndex -lt $stepBlocks.Count; $stepIndex++) {
        $stepNumber = $stepIndex + 1
        $block = $stepBlocks[$stepIndex]
        $current = if ($stepIndex -eq 0) { ' aria-current="step"' } else { '' }
        [void]$stepLinks.Append('<li><a href="#step-' + $stepNumber + '"' + $current + '><span>' + $stepNumber.ToString('00') + '</span>' + $block.Groups[2].Value + '</a></li>')
        $body = [regex]::Replace($block.Groups[3].Value, '<p><img src="([^"]+)" alt="([^"]*)"\s*/?></p>', {
            param($image)
            $src = $image.Groups[1].Value; $caption = $image.Groups[2].Value
            $hint = L 'Ampliar captura' 'Enlarge screenshot'
            if ($src -like '*example-frame.jpg') {
                return '<figure class="sequence-shot"><img src="' + $src + '" width="1200" height="800" alt="' + $caption + '" loading="lazy" decoding="async"><figcaption>' + $caption + '</figcaption></figure>'
            }
            $class = if ($src -like '*file-menu.*' -or $src -like '*export.*') { 'app-shot step-shot compact-shot' } else { 'app-shot step-shot' }
            $detailSrc = $src -replace 'import-frames', 'frames-detail'
            $detail = if ($src -like '*import-frames.*') { '<div class="screenshot-detail"><span>' + (L 'Detalle de la captura · Fotogramas' 'Screenshot detail · Frames') + '</span><a class="zoom-image detail-crop" href="' + $detailSrc + '" target="_blank" rel="noopener" aria-label="' + $hint + ': ' + $caption + '"><img src="' + $detailSrc + '" alt="' + $caption + '" loading="lazy" decoding="async"></a></div>' } else { '' }
            return '<figure class="' + $class + '"><a class="zoom-image" href="' + $src + '" target="_blank" rel="noopener" aria-label="' + $hint + ': ' + $caption + '"><img src="' + $src + '" alt="' + $caption + '" loading="lazy" decoding="async"><span class="zoom-label">' + $hint + ' ↗</span></a><figcaption>' + $caption + '</figcaption>' + $detail + '</figure>'
        })
        $previous = if ($stepNumber -gt 1) { '<a class="previous-step" href="#step-' + ($stepNumber - 1) + '">← ' + (L 'Anterior' 'Previous') + '</a>' } else { '<span></span>' }
        $next = if ($stepNumber -lt 6) { '<a class="next-step" href="#step-' + ($stepNumber + 1) + '">' + (L 'Siguiente' 'Next') + ': ' + $stepBlocks[$stepIndex + 1].Groups[2].Value + ' →</a>' } else { '<a class="next-step" href="' + $guideHome + '">' + (L 'Para continuar' 'Continue exploring') + ' →</a>' }
        [void]$steps.Append('<section class="step" id="step-' + $stepNumber + '" tabindex="-1"><p class="step-label">' + (L 'Paso' 'Step') + ' ' + $stepNumber + ' ' + (L 'de' 'of') + ' 6</p><h2 id="' + $block.Groups[1].Value + '">' + $block.Groups[2].Value + '</h2>' + $body + '<div class="step-actions">' + $previous + $next + '</div></section>')
    }
    $alternatives = $content.Substring($chooser.Index + $chooser.Length)
    return '<div class="chapter-layout" id="' + $stepHeading.Groups[1].Value + '"><nav class="step-nav" aria-label="' + (TopicTitle 2) + '"><div class="step-nav-heading"><strong>' + (L 'Tu primera imagen' 'Your first image') + '</strong><span>6 ' + (L 'pasos' 'steps') + '</span></div><ol>' + $stepLinks + '</ol></nav><div class="steps-body">' + $steps + '<details class="alternatives"><summary id="' + $chooser.Groups[1].Value + '">' + $chooser.Groups[2].Value + '</summary>' + $alternatives + '</details></div></div>'
}

New-Item -ItemType Directory -Path (Join-Path $docs 'manual-pages') -Force | Out-Null
foreach ($language in 'es','en') {
    $spanish = $language -eq 'es'
    $source = if ($spanish) { 'GUIA_USUARIO.es' } else { 'USER_GUIDE.en' }
    $body = (ConvertFrom-Markdown -LiteralPath (Join-Path $docs ($source + '.md'))).Html
    $headings = [regex]::Matches($body, '<h2 id="([^"]+)">(.*?)</h2>')
    if ($headings.Count -ne $topicSlugs.Count) { throw "Expected $($topicSlugs.Count) topics in $source." }
    $summaries = @{}; $contents = @{}
    for ($i = 0; $i -lt $headings.Count; $i++) {
        $end = if ($i + 1 -lt $headings.Count) { $headings[$i + 1].Index } else { $body.Length }
        $content = $body.Substring($headings[$i].Index, $end - $headings[$i].Index)
        $content = [regex]::Replace($content, '^<h2[^>]*>.*?</h2>\s*', '')
        $content = [regex]::Replace($content, '<p><img src="([^"]+-detail\.(?:es|en)\.jpg)" alt="([^"]*)"\s*/?></p>', {
            param($image)
            $src = $image.Groups[1].Value; $caption = $image.Groups[2].Value
            return '<figure class="app-shot compact-shot"><a class="zoom-image" href="' + $src + '" target="_blank" rel="noopener"><img src="' + $src + '" alt="' + $caption + '" loading="lazy" decoding="async"></a><figcaption>' + $caption + '</figcaption></figure>'
        })
        if ($i + 1 -eq 20) { $content = FormatRecipes $content }
        $contents[$i + 1] = $content
        $paragraph = [regex]::Match($content, '<p>(.*?)</p>', 'Singleline').Groups[1].Value
        $summary = [Net.WebUtility]::HtmlDecode([regex]::Replace($paragraph, '<[^>]*>', ''))
        if ($summary.Length -gt 170) { $summary = $summary.Substring(0, 167).TrimEnd() + '…' }
        $summaries[$i + 1] = [Net.WebUtility]::HtmlEncode($summary)
    }
    $pages = @('home','start','trails','timelapse','reference') | ForEach-Object { [pscustomobject]@{ Kind = $_; Number = 0 } }
    $pages += @(1..20) | ForEach-Object { [pscustomobject]@{ Kind = (TopicGroup $_); Number = $_ } }
    foreach ($spec in $pages) {
        $kind = $spec.Kind; $number = $spec.Number
        $isArticle = $number -gt 0
        $prefix = if ($isArticle) { '../' } else { '' }
        $page = if ($isArticle) { TopicFile $number $language } else { PageName $kind $language }
        $module = GroupTitle $kind
        $guideHome = $prefix + (PageName 'home' $language)
        $brandLogo = $logo.Replace('manual-assets/', $prefix + 'manual-assets/')
        $title = if ($isArticle) { TopicTitle $number } else {
            switch ($kind) {
                home { L 'Tu próxima noche empieza aquí.' 'Your next night starts here.' }
                start { L 'Prepara tus fotos y tu proyecto.' 'Prepare your photos and your project.' }
                trails { L 'De puntos de luz a trazas de estrellas.' 'From points of light to star trails.' }
                timelapse { L 'Dale movimiento a la noche.' 'Bring the night to life.' }
                reference { L 'Una respuesta para cada paso.' 'Answers for every step.' }
            }
        }
        $lead = if ($isArticle) { $summaries[$number] } else {
            switch ($kind) {
                home { L 'Elige un módulo o busca un tema. Cada guía tiene su propia página, con instrucciones, capturas y enlaces para continuar tu trabajo.' 'Choose a module or find a topic. Each guide has its own page, with instructions, screenshots and links to continue your work.' }
                start { L 'Instala la aplicación, organiza tu secuencia y conoce el revelado. Estas guías te acompañan desde la primera importación hasta tu primer resultado.' 'Install the app, organize your sequence and get to know development. These guides take you from your first import to your first result.' }
                trails { L 'Apila tu secuencia, decide qué trazas conservar y cuida el cielo y el paisaje. Abre la guía de cada herramienta para seguir su flujo paso a paso.' 'Stack your sequence, choose which trails to keep and refine sky and landscape. Open each tool guide for its step-by-step workflow.' }
                timelapse { L 'Elige el ritmo, encuadra la escena y controla la exposición. Sigue las guías de secuencia y revelado para preparar tu vídeo.' 'Choose the pace, frame your scene and control exposure. Follow the sequence and exposure guides to prepare your film.' }
                reference { L 'Exportación, atajos, solución de problemas y flujos recomendados. Consulta el tema que necesitas y vuelve a tu módulo cuando quieras.' 'Export, keyboard shortcuts, troubleshooting and suggested workflows. Find the topic you need and return to your module at any time.' }
            }
        }
        $nav = [Text.StringBuilder]::new()
        foreach ($navKind in $siteGroups) {
            $current = if (!$isArticle -and $kind -eq $navKind) { ' aria-current="page"' } else { '' }
            [void]$nav.Append('<a class="nav-group" href="' + $prefix + (PageName $navKind $language) + '"' + $current + '>' + (GroupTitle $navKind) + '</a>')
            foreach ($topicNumber in (GroupNumbers $navKind)) {
                $id = 'chapter-' + $topicNumber.ToString('00')
                $current = if ($isArticle -and $topicNumber -eq $number) { ' aria-current="page"' } else { '' }
                [void]$nav.Append('<a data-chapter="' + $id + '" href="' + $prefix + (TopicFile $topicNumber $language) + '"' + $current + '>' + (TopicTitle $topicNumber) + '</a>')
            }
        }
        $tabs = ''; $footerLinks = ''
        foreach ($tabKind in @('home') + $siteGroups) {
            $current = if ($tabKind -eq $kind) { if ($isArticle) { ' aria-current="location"' } else { ' aria-current="page"' } } else { '' }
            $link = '<a href="' + $prefix + (PageName $tabKind $language) + '"' + $current + '>' + (GroupTitle $tabKind) + '</a>'
            $tabs += $link; $footerLinks += $link
        }
        $mainContent = [Text.StringBuilder]::new()
        if ($isArticle) {
            $id = 'chapter-' + $number.ToString('00')
            $content = $contents[$number].Replace('href="manual-pages/', 'href="' + $prefix + 'manual-pages/')
            $content = $content.Replace('href="manual-assets/', 'href="' + $prefix + 'manual-assets/').Replace('src="manual-assets/', 'src="' + $prefix + 'manual-assets/')
            $content = $content.Replace('<table>', '<div class="table-wrap" tabindex="0"><table>').Replace('</table>', '</table></div>')
            $intro = ''
            if ($number -eq 2) {
                $intro = [regex]::Match($content, '^\s*<p>(.*?)</p>', 'Singleline').Groups[1].Value
                $content = FirstStackContent $content
            }
            $articleClass = if ($number -eq 2) { 'chapter first-stack' } else { 'chapter' }
            [void]$mainContent.Append('<article class="' + $articleClass + '" id="' + $id + '" aria-labelledby="page-title">' + $content)
            $chapterFigures = $figures[$number]
            if ($chapterFigures -and $chapterFigures[0] -is [string]) { $chapterFigures = ,$chapterFigures }
            foreach ($figure in $chapterFigures) {
                $imageName = $figure[0] + '.' + $language + '.jpg'
                if (-not (Test-Path -LiteralPath (Join-Path $docs ('manual-assets/' + $imageName)))) { throw "Missing screenshot: $imageName" }
                $caption = [Net.WebUtility]::HtmlEncode((L $figure[1] $figure[2]))
                $hint = L 'Ampliar captura' 'Enlarge screenshot'
                $shotClass = if ($figure[0] -in @('file-menu','help-menu','export','comet-controls','cumulative-controls','about-guide')) { 'app-shot compact-shot' } else { 'app-shot' }
                [void]$mainContent.Append('<figure class="' + $shotClass + '"><a class="zoom-image" href="' + $prefix + 'manual-assets/' + $imageName + '" target="_blank" rel="noopener" aria-label="' + $hint + ': ' + $caption + '"><img src="' + $prefix + 'manual-assets/' + $imageName + '" alt="' + $caption + '" loading="lazy" decoding="async"><span class="zoom-label">' + $hint + ' ↗</span></a><figcaption>' + $caption + '</figcaption></figure>')
            }
            if ($number -eq 12) {
                $caption = L 'Los tres iconos de Relleno de trazas: antes, resultado y reconstrucción. El nombre aparece al mantener el cursor encima.' 'The three Trail gap filling icons: before, result and reconstructed regions. Hover over a button to see its name.'
                [void]$mainContent.Append('<figure class="detail-shot"><img src="' + $prefix + 'manual-assets/gap-controls.' + $language + '.png" alt="' + $caption + '" loading="lazy"><figcaption>' + $caption + '</figcaption></figure>')
            }
            [void]$mainContent.Append('</article>')
            $related = switch ($kind) { start { @(2,4,7) }; trails { @(8,12,16) }; timelapse { @(14,15,16) }; reference { @(7,16,19) } }
            $related = @($related | Where-Object { $_ -ne $number })
            [void]$mainContent.Append('<section class="related-topics" aria-labelledby="related-title"><h2 id="related-title">' + (L 'Para continuar' 'Continue exploring') + '</h2>' + (TopicCards $related) + '</section>')
            [void]$mainContent.Append('<nav class="article-pagination" aria-label="' + (L 'Continuar la lectura' 'Continue reading') + '">')
            if ($number -gt 1) {
                [void]$mainContent.Append('<a href="' + $prefix + (TopicFile ($number - 1) $language) + '"><small>← ' + (L 'Anterior' 'Previous') + '</small><strong>' + (TopicTitle ($number - 1)) + '</strong></a>')
            } else { [void]$mainContent.Append('<a href="' + $guideHome + '"><small>← ' + (L 'Volver a' 'Back to') + '</small><strong>' + (GroupTitle 'home') + '</strong></a>') }
            if ($number -lt 20) {
                [void]$mainContent.Append('<a href="' + $prefix + (TopicFile ($number + 1) $language) + '"><small>' + (L 'Siguiente' 'Next') + ' →</small><strong>' + (TopicTitle ($number + 1)) + '</strong></a>')
            } else { [void]$mainContent.Append('<a href="' + $guideHome + '"><small>' + (L 'Volver a' 'Back to') + ' →</small><strong>' + (GroupTitle 'home') + '</strong></a>') }
            [void]$mainContent.Append('</nav>')
            $headingClass = if ($number -eq 2) { 'article-header chapter-heading' } else { 'article-header' }
            $subtitle = if ($number -eq 2) { '' } else { '<p class="eyebrow">' + (L 'GUÍA DE USUARIO' 'USER GUIDE') + ' · ' + $module + '</p>' }
            $header = '<header class="' + $headingClass + '"><nav class="breadcrumbs" aria-label="' + (L 'Ruta de navegación' 'Breadcrumb') + '"><a href="' + $guideHome + '">' + (L 'Guía de usuario' 'User guide') + '</a><span aria-hidden="true">/</span><a href="' + $prefix + (PageName $kind $language) + '">' + $module + '</a></nav>' + $subtitle + '<h1 id="page-title">' + $title + '</h1>' + $(if ($intro) { '<p>' + $intro + '</p>' }) + '</header>'
        } else {
            if ($kind -eq 'home') {
                [void]$mainContent.Append('<section class="site-directory directory" id="all-topics" aria-labelledby="all-topics-title"><span id="directory-title" class="sr-only">' + (L 'Explora la documentación' 'Explore the documentation') + '</span><div class="section-title"><h2 id="all-topics-title">' + (L 'Todos los temas' 'All topics') + '</h2><button class="open-contents" type="button" aria-haspopup="dialog">☰ ' + (L 'Índice' 'Contents') + '</button></div><div class="module-filters" role="group" aria-label="' + (L 'Explora la documentación' 'Explore the documentation') + '"><button type="button" data-filter="all" aria-pressed="true">' + (L 'Todos los temas' 'All topics') + '</button>')
                foreach ($group in $siteGroups) {
                    [void]$mainContent.Append('<button type="button" data-filter="' + $group + '" aria-pressed="false">' + (GroupTitle $group) + '</button>')
                }
                [void]$mainContent.Append('</div><nav id="topic-list" aria-label="' + (L 'Todos los temas' 'All topics') + '">' + (TopicCards @(1..20)) + '</nav></section>')
            } else {
                [void]$mainContent.Append('<section class="site-directory" id="topics" aria-labelledby="topics-title"><h2 id="topics-title">' + (L 'Guías de esta sección' 'Guides in this section') + '</h2>' + (TopicCards (GroupNumbers $kind)) + '</section>')
                if ($kind -in 'trails','timelapse') {
                    [void]$mainContent.Append('<aside class="callout"><strong>' + (L '¿Listo para guardar el resultado?' 'Ready to save your result?') + '</strong><p><a href="' + (TopicFile 16 $language) + '">' + (L 'Consulta la guía de exportación de imágenes y vídeos' 'Open the image and video export guide') + ' →</a></p></aside>')
                }
            }
            $startLink = if ($kind -eq 'home') { TopicFile 2 $language } else { TopicFile ((GroupNumbers $kind)[0]) $language }
            $header = '<section class="hero" aria-labelledby="page-title"><div class="hero-orbit" aria-hidden="true"></div><div class="hero-content"><p class="eyebrow">' + (L 'FOTOGRAFÍA NOCTURNA · DOCUMENTACIÓN' 'NIGHT PHOTOGRAPHY · DOCUMENTATION') + '</p><p class="module-name">' + $module + '</p><h1 id="page-title">' + $title + '</h1><p class="hero-lead">' + $lead + '</p><a class="hero-link" href="' + $startLink + '">' + (L 'Comenzar' 'Get started') + ' →</a><div class="hero-meta">' + (L 'ESPAÑOL' 'ENGLISH') + ' · v0.1.0</div></div></section>'
            if ($kind -eq 'home') {
                $header = '<section class="guide-opening" aria-labelledby="page-title"><div class="guide-heading"><h1 id="page-title">' + $title + '</h1><p>' + $lead + '</p></div><div class="search-area"><label for="topic-search">' + (L 'Buscar un tema' 'Find a topic') + '</label><div class="search-field"><span aria-hidden="true">⌕</span><input id="topic-search" type="search" placeholder="' + (L 'Máscaras, exportar…' 'Masks, export…') + '" aria-controls="topic-list" autocomplete="off"></div><p id="topic-empty" class="empty" role="status" hidden>' + (L 'No hay temas con ese nombre.' 'No matching topics.') + '</p></div><div class="quick-start"><a href="' + (TopicFile 1 $language) + '"><span class="quick-num">01</span><span><strong>' + (L 'Instalación y requisitos' 'Installation and requirements') + '</strong><small>Windows 11 · x64 · .NET</small></span><span aria-hidden="true">→</span></a><a href="' + (TopicFile 2 $language) + '"><span class="quick-num">02</span><span><strong>' + (TopicTitle 2) + '</strong><small>' + (L 'De tus fotos a la imagen final' 'From your photographs to the final image') + '</small></span><span aria-hidden="true">→</span></a></div></section>'
            } else {
                $header = '<section class="guide-heading" aria-labelledby="page-title"><h1 id="page-title">' + $title + '</h1><p>' + $lead + '</p><a class="text-link" href="' + $startLink + '">' + (L 'Comenzar' 'Get started') + ' →</a></section>'
            }
        }
        $esPage = $prefix + $(if ($isArticle) { TopicFile $number 'es' } else { PageName $kind 'es' })
        $enPage = $prefix + $(if ($isArticle) { TopicFile $number 'en' } else { PageName $kind 'en' })
        $esAttrs = if ($spanish) { ' aria-current="page"' } else { ' data-other-language="' + $esPage + '"' }
        $enAttrs = if ($spanish) { ' data-other-language="' + $enPage + '"' } else { ' aria-current="page"' }
        $chapterId = if ($isArticle) { 'chapter-' + $number.ToString('00') } else { '' }
        $safeDescription = if ($isArticle) { $lead } else { [Net.WebUtility]::HtmlEncode($lead) }
        $mainClass = if ($number -eq 2) { 'chapter-main' } elseif ($isArticle) { 'article-main' } else { 'guide-main' }
        $html = @"
<!doctype html>
<html lang="$language">
<head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="description" content="$safeDescription">
<title>$title — StarTrail Studio</title>
<link rel="icon" type="image/x-icon" href="$($prefix)manual-assets/startrails.ico">
<link rel="stylesheet" href="$($prefix)manual-assets/guide.css?v=$guideCssVersion">
<script src="$($prefix)manual-assets/guide.js?v=$guideJsVersion" defer></script>
</head>
<body class="a guide" data-module="$kind" data-chapter="$chapterId">
<a class="skip" href="#manual">$(L 'Saltar al contenido' 'Skip to content')</a>
<div class="shell">
<header class="site-header topbar">
<a class="brand" href="$guideHome">$brandLogo<span>StarTrail <strong>Studio</strong></span></a>
<nav class="primary-nav" aria-label="$(L 'Guía de usuario' 'User guide')"><a class="guide-home-link" href="$guideHome">$(L 'Guía de usuario' 'User guide')</a><button class="menu-button open-contents" type="button" aria-haspopup="dialog" aria-expanded="false" aria-controls="contents-dialog">☰ $(L 'Índice' 'Contents')</button></nav>
<nav class="languages" aria-label="$(L 'Idioma' 'Language')"><a href="$esPage" lang="es"$esAttrs>ES</a><a href="$enPage" lang="en"$enAttrs>EN</a></nav>
<div class="reading-progress" aria-hidden="true"></div>
</header>
<main id="manual" class="$mainClass">
$header
<div class="body-content">$mainContent
<footer class="site-footer"><strong>StarTrail Studio</strong><span>$(L 'Procesado local. Tus originales se conservan.' 'Local processing. Your originals are preserved.')</span><nav aria-label="$(L 'Navegación final' 'Footer navigation')">$footerLinks</nav></footer></div>
</main>
</div>
<dialog class="contents-dialog" id="contents-dialog" aria-labelledby="contents-title"><div class="dialog-head"><h2 id="contents-title">$(L 'Índice' 'Contents')</h2><button type="button" class="close-contents">$(L 'Cerrar' 'Close') ×</button></div><div class="sidebar-meta"><span>v0.1.0 · $(L 'Disponible sin conexión' 'Available offline')</span><button class="print-button" type="button">$(L 'Imprimir / PDF' 'Print / PDF')</button></div><div class="search-wrap"><label for="guide-search">$(L 'Buscar un tema' 'Find a topic')</label><input type="search" id="guide-search" placeholder="$(L 'Máscaras, exportar…' 'Masks, export…')" aria-controls="contents" autocomplete="off"><p id="search-empty" class="empty" hidden role="status">$(L 'No hay temas con ese nombre.' 'No matching topics.')</p></div><nav class="module-tabs" aria-label="$(L 'Secciones' 'Sections')">$tabs</nav><nav class="contents" id="contents" aria-label="$(L 'Documentación' 'Documentation')">$nav</nav></dialog>
<dialog class="image-dialog" aria-label="$(L 'Captura ampliada' 'Enlarged screenshot')"><div class="dialog-head"><p></p><button class="close-image" type="button" autofocus>$(L 'Cerrar' 'Close') ×</button></div><div class="image-scroll" tabindex="0" role="region" aria-label="$(L 'Captura ampliada' 'Enlarged screenshot')"><img alt=""></div><div class="zoom-controls"><button type="button" data-zoom="fit">$(L 'Ajustar' 'Fit')</button><button type="button" data-zoom="actual">100%</button></div></dialog>
</body></html>
"@
        $html = Set-ImageDimensions $html
        [IO.File]::WriteAllText((Join-Path $docs $page), $html, [Text.UTF8Encoding]::new($false))
    }
    Write-Output "Generated site ($language): 5 index pages and 20 topic pages."
}

