# StarTrail Studio

[English](README.md) · [Guía de usuario](docs/GUIA_USUARIO.es.md)

Aplicación de escritorio para Windows que permite revelar fotografías nocturnas, apilar trazas estelares, revisar trazas de aviones y satélites y exportar vídeos timelapse. La interfaz y el manual sin conexión están disponibles en español e inglés.

![StarTrail Studio](docs/manual-assets/workspace.es.jpg)

Incluye revelado no destructivo, máscaras de cielo y suelo, apilado regional, efecto cometa, detección y corrección de trazas, relleno de huecos y reducción de ruido y contaminación lumínica. Guarda proyectos `.stproj` y exporta JPEG/PNG/TIFF, MP4 H.264 y secuencias de imágenes.

## Estado del proyecto y desarrollo con IA

StarTrail Studio es un proyecto personal y experimental. Su código se ha desarrollado casi en su totalidad con la ayuda de la IA de ChatGPT. Su autor comenzó este proyecto sin experiencia previa en el desarrollo de aplicaciones Windows, como un ejercicio de aprendizaje y exploración de lo que podía construir con estas herramientas.

La aplicación todavía necesita bastante desarrollo y numerosas pruebas con secuencias fotográficas reales y distintos tipos de apilado. Las pruebas automatizadas cubren casos concretos; no demuestran que todas las combinaciones de fotografías, ajustes y métodos de procesado produzcan resultados correctos. Considera la aplicación experimental, revisa sus resultados y conserva copias de seguridad de tus fotografías originales.

## Descargar 0.1.0 (versión preliminar)

- [Instalador para Windows 11 x64](https://github.com/fcojnavas/StarTrailStudio/releases/download/v0.1.0/StarTrailStudio-0.1.0-Setup.exe)
- [Notas de la versión y sumas SHA256](https://github.com/fcojnavas/StarTrailStudio/releases/tag/v0.1.0)

El instalador incluye .NET y los manuales sin conexión en español e inglés. Requiere permisos de administrador. Esta versión preliminar experimental no está firmada digitalmente y no se ha probado su instalación, actualización o desinstalación en un entorno limpio.

## Requisitos

- Windows 11 x64 para la aplicación distribuida.
- SDK .NET 10.0.202 o una revisión compatible según `global.json` para desarrollar.
- PowerShell 7 para los scripts y acceso inicial a NuGet.
- Inno Setup 6 para generar el instalador; ImageMagick solo para regenerar iconos.

La compilación de desarrollo necesita el runtime de escritorio .NET 10. El instalador publica una aplicación autónoma. La lectura RAW utiliza LibRaw para Windows x64.

## Compilar y ejecutar

Desde la raíz del proyecto en Windows:

```powershell
dotnet build src/StarTrailStudio.App/StarTrailStudio.App.csproj -c Release
dotnet run --project src/StarTrailStudio.App/StarTrailStudio.App.csproj -c Release --no-build
```

Conserva el ejecutable junto a sus DLL, recursos y carpeta `docs`.

## Pruebas

Las pruebas utilizan un ejecutable de regresión propio:

```powershell
dotnet build tests/StarTrailStudio.Tests/StarTrailStudio.Tests.csproj -c Release
dotnet tests/StarTrailStudio.Tests/bin/Release/net10.0-windows/StarTrailStudio.Tests.dll
```

Para una comprobación pequeña de lectura, apilado y escritura:

```powershell
dotnet tests/StarTrailStudio.Tests/bin/Release/net10.0-windows/StarTrailStudio.Tests.dll --test-filter 'PNG files decode'
```

La ejecución completa incluye comprobaciones WPF y requiere una sesión interactiva de Windows. Las pruebas generan entradas sintéticas temporales. Las revisiones opcionales con fotografías requieren aportar secuencias propias; las fotografías de trabajo y los resultados históricos quedan excluidos.

## Documentación y distribución

- [Manual en español](docs/GUIA_USUARIO.es.md) y [manual en inglés](docs/USER_GUIDE.en.md).
- Abre `docs/GUIA_USUARIO.es.html` para consultar la ayuda sin conexión, conservando los recursos y páginas junto al HTML.
- `./tools/Generate-UserGuides.ps1` regenera los HTML desde los Markdown.
- `./tools/Export-UserDocumentation.ps1` valida las referencias HTML y crea un ZIP del manual.
- [Instalador](installer/README.md), [calidad](docs/code-quality.md), [revelado RAW](docs/develop-and-raw.md) y [timelapse y apilado](docs/timelapse-and-processing.md).

## Organización

`src` contiene la aplicación WPF y sus cuatro bibliotecas; `tests`, las pruebas; `docs`, los manuales y notas técnicas; `tools`, las utilidades de generación; e `installer`, los fuentes del instalador.

## Límites

Revisa las trazas antes de aplicar correcciones. La clasificación es aproximada y puede dejar restos o afectar a estrellas en los cruces. La corrección temporal necesita fotografías vecinas. La alineación corrige pequeñas traslaciones. Consulta el manual para conocer los límites del revelado RAW y del procesado. Conserva copias de seguridad de tus originales.

## Componentes de terceros y licencia

LibRaw 0.22.3 se distribuye sin modificaciones, con sus avisos, licencias y distribución original que incluye los fuentes. Conserva los [avisos de LibRaw](src/StarTrailStudio.App/Resources/LibRaw/README.md) al redistribuirlo.

El código propio de la aplicación se distribuye bajo la [licencia MIT](LICENSE), copyright (c) 2026 Elessar. Los componentes de terceros conservan sus propias licencias. En particular, la biblioteca LibRaw incluida mantiene la licencia CDDL 1.0; la licencia MIT no sustituye sus condiciones, avisos de autoría ni obligaciones de distribución de los fuentes.
