# Validación de calidad

La compilación usa SonarAnalyzer.CSharp y trata los avisos como errores. Las reglas se definen en .editorconfig y Directory.Build.props.

Desde la raíz, con el SDK indicado por global.json en Windows:

```powershell
dotnet build tests/StarTrailStudio.Tests/StarTrailStudio.Tests.csproj -c Release
dotnet tests/StarTrailStudio.Tests/bin/Release/net10.0-windows/StarTrailStudio.Tests.dll --test-filter 'PNG files decode'
```

El segundo comando comprueba con imágenes sintéticas la lectura, el apilado y la escritura. Para ejecutar la regresión completa, omite el filtro. Algunas comprobaciones usan WPF o Media Foundation y necesitan una sesión interactiva de Windows. El ejecutable de pruebas no utiliza dotnet test.

Los comandos opcionales --samples, --samples-full y --studio-review requieren fotografías propias y una carpeta de salida separada. No sobrescribas originales. Las fotografías de desarrollo y los informes históricos no forman parte del repositorio.

Las notas de validación y rendimiento conservadas en docs describen pruebas históricas, no resultados garantizados en otro equipo. Sus rutas relativas bajo samples/ y artifacts/ identifican entradas opcionales y salidas que deben generarse localmente.

Una compilación correcta no demuestra la corrección del procesado. Para cambios de algoritmos, ejecuta las pruebas dirigidas y comprueba la propiedad numérica o visual afectada; para cambios visibles en WPF, comprueba el flujo correspondiente mediante UI Automation.
