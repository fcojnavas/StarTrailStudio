# Recursos del manual / Manual assets

Recursos compartidos por los manuales en español e inglés. Conserva esta carpeta y manual-pages junto a los HTML para consultar la ayuda sin conexión.

Shared resources for the Spanish and English manuals. Keep this folder and manual-pages alongside the HTML files for offline help.

Los fuentes son docs/GUIA_USUARIO.es.md y docs/USER_GUIDE.en.md. Ejecuta ./tools/Generate-UserGuides.ps1 desde la raíz para regenerar las páginas o ./tools/Export-UserDocumentation.ps1 para validar referencias y generar un ZIP.

The sources are the Markdown manuals above. Run the generation script from the repository root to regenerate pages, or the export script to validate references and create an offline ZIP.

Las capturas ilustran sesiones de demostración. Las rutas genéricas de los controles son ejemplos de uso. Las imágenes example-frame.jpg y example-trails.jpg ilustran una exposición individual y un apilado; no son una pareja exacta de antes/después.

Screenshots illustrate demonstration sessions. Generic paths displayed in controls are examples. The example photographs illustrate a single exposure and a stack; they are not an exact before/after pair.

Las comparaciones result-comet, result-ground y result-timelapse proceden de una secuencia sintética determinista. Su generador se conserva en tools/DocumentationExamples:

```powershell
dotnet run --project tools/DocumentationExamples/DocumentationExamples.csproj
```

The result comparisons use a deterministic synthetic sequence. Their generator is included at the path above. Screenshots explain controls and do not establish the accuracy of image processing.
