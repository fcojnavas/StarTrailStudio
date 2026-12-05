# Instalador de StarTrail Studio

Requisitos de desarrollo: Windows, SDK .NET 10 compatible con `global.json`, PowerShell 7 e Inno Setup 6. El SDK puede necesitar acceso a NuGet para obtener el runtime Windows x64. El equipo del usuario final no necesita descargar .NET.

Desde la raíz:

```powershell
./tools/Build-Installer.ps1
# Si Inno Setup está instalado en otra ubicación:
./tools/Build-Installer.ps1 -CompilerPath (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6/ISCC.exe')
```

El script regenera las guías HTML desde sus Markdown, publica la aplicación autónoma en una carpeta temporal dentro de `artifacts/installer-stage`, comprueba los archivos esenciales, incorpora licencias y avisos del runtime y compila `StarTrailStudio.iss`. La versión y el editor se toman de los metadatos del ejecutable, definidos en el proyecto de la app. El `AppId` de Inno es estable y debe conservarse en futuras versiones para permitir actualizaciones.

El resultado es `installer-output/StarTrailStudio-0.1.0-Setup.exe`. La instalación requiere permisos de administrador, se dirige a Windows 11 x64 compatible y ofrece español e inglés, acceso directo opcional al escritorio y registro opcional de `.stproj` en Abrir con. No sustituye la asociación predeterminada de Windows ni borra fotografías, exportaciones, proyectos o datos personales al desinstalar. Las guías se instalan como HTML local, sin depender de un editor Markdown. El paquete no está firmado digitalmente.

Por defecto se elimina la carpeta de preparación incluso si la compilación falla. Usa `-KeepStaging` para inspeccionar el contenido publicado. No se ejecuta la instalación en el equipo de desarrollo como parte de la generación. La prueba completa de instalación, actualización y desinstalación debe hacerse en un equipo de pruebas o máquina virtual.

La publicación del instalador se aísla del ejecutable local de desarrollo. Para actualizar también ese ejecutable:

```powershell
dotnet build src/StarTrailStudio.App/StarTrailStudio.App.csproj -c Release -p:UseAppHost=true
```

Comprobación dirigida de interfaz y guías:

```powershell
dotnet build tests/StarTrailStudio.Tests/StarTrailStudio.Tests.csproj -c Release -p:UseAppHost=false
dotnet tests/StarTrailStudio.Tests/bin/Release/net10.0-windows/StarTrailStudio.Tests.dll --test-filter 'WPF review'
```

Después de compilar las pruebas con `UseAppHost=false`, vuelve a compilar la app con `UseAppHost=true` para regenerar su `.exe` habitual. Los fuentes de las guías son `docs/GUIA_USUARIO.es.md` y `docs/USER_GUIDE.en.md`; `tools/Generate-UserGuides.ps1` actualiza las copias HTML.
