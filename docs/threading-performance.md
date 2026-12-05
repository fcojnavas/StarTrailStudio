# Paralelismo medido en el procesado de imágenes

Se revisaron conversión, reescalado, apilado, máscaras, detección, reconstrucción, lectura y escritura. Los cambios se concentran en cálculos intensivos sobre píxeles independientes. No se paraleliza toda la secuencia de fotos.

## Cambios conservados

- `LinearImage`: conversión RGB lineal ↔ píxeles de 8 bits y reescalado bilineal.
- `WpfImageCodec`: preparación de las muestras RGB de 16 bits para TIFF. La codificación WIC y la gestión de perfiles continúan en su hilo original.
- `LinearStacker`: máximo lineal, estadísticas temporales, rechazo del fondo y selección de señal estelar, divididos espacialmente. El orden de las tomas y de las operaciones aritméticas de cada píxel se conserva.
- `SkyMaskRasterizer`: rasterización del polígono y suavizado separable. Las pasadas horizontal y vertical se completan en orden. Los trazos de pincel siguen aplicándose secuencialmente para respetar añadir/borrar.

`ImageParallel` reparte rangos independientes entre un máximo de `min(8, Environment.ProcessorCount)` trabajadores. Las imágenes de menos de 262 144 píxeles y los equipos con un único procesador disponible mantienen la ejecución secuencial. Los trabajadores comparten los búferes ya necesarios; no se reserva una imagen completa por trabajador. Cada llamada espera a que terminen sus rangos antes de continuar. Las operaciones que reciben un token conservan su cancelación.

## Medición antes/después

La comparación utiliza imágenes sintéticas de 256 × 144, 960 × 540 y 3840 × 2160, con tres repeticiones medidas después del calentamiento. Para evitar que distintas fases de optimización del JIT distorsionen el resultado, la comparación final desactiva la compilación escalonada **solo en el proceso del benchmark**. Una primera medición con la configuración normal también mostró mejoras en las rutas grandes.

Medianas a 3840 × 2160, en milisegundos:

| Operación | Anterior | Nueva | Aceleración aproximada |
| --- | ---: | ---: | ---: |
| Lineal → 8 bits | 1261,26 | 143,55 | 8,8× |
| 8 bits → lineal | 925,09 | 121,68 | 7,6× |
| Reescalado con encuadre fraccional | 250,90 | 45,33 | 5,5× |
| Máximo lineal de tres tomas con máscara y pesos | 301,73 | 56,31 | 5,4× |
| Apilado mejorado de tres tomas con máscara y pesos | 795,31 | 329,44 | 2,4× |
| Máscara con suavizado | 900,35 | 164,97 | 5,5× |
| Preparación y escritura TIFF de 16 bits | 1852,00 | 769,55 | 2,4× |

Son tiempos de estas operaciones, no una predicción del tiempo total de exportación ni una garantía para otros equipos. La lectura de archivos, el número de tomas, los efectos y la presión sobre memoria/disco siguen influyendo.

Las **19 salidas** comparadas en los tres tamaños tienen el mismo SHA-256 antes y después. Se comparan los bytes de los búferes de salida, incluidos los floats del reescalado/apilado/máscaras, y el TIFF completo. Se preservan las muestras y el orden de cálculo; no se reduce precisión ni resolución.

## Rutas que permanecen secuenciales

- Decodificación y lectura de tomas: no se multiplican lecturas ni imágenes residentes; tampoco se comparte la caché mutable entre hilos.
- Media Foundation/WIC, objetos WPF y actualización de interfaz: se respeta su coordinación actual. La conversión NV12 ya disponía de paralelismo antes de esta revisión.
- Copias, exposición, tablas de conversión y máximo clásico de 8 bits con SIMD: no se introduce paralelismo sin una mejora medida; son operaciones de bajo coste aritmético o limitadas por memoria.
- Componentes conexos, asociación de trayectorias y reconstrucción sobre regiones solapadas: mantienen el orden determinista y evitan escrituras concurrentes sobre un mismo resultado.

## Validación y reproducción

La compilación Release con SonarAnalyzer termina sin avisos. Pasan **7 comprobaciones dirigidas**: partición y cancelación, las tres de Timelapse, apilado mejorado, precisión TIFF y fotometría/máscaras. No se ejecuta la batería completa para esta revisión.

```powershell
dotnet run -c Release --project tests/StarTrailStudio.Tests -- --test-filter "Parallel image"
dotnet run -c Release --project tests/StarTrailStudio.Tests -- --test-filter Timelapse
dotnet run -c Release --project tests/StarTrailStudio.Tests -- --test-filter "Improved stacking"
dotnet run -c Release --project tests/StarTrailStudio.Tests -- --test-filter "Linear TIFF"
dotnet run -c Release --project tests/StarTrailStudio.Tests -- --test-filter Deflicker
```

La comparación histórica se realizó con `DOTNET_TieredCompilation=0` solo en la terminal de medición; la aplicación no lo configura. La limpieza del 27 de septiembre de 2026 retiró la utilidad puntual, las DLL de referencia y sus registros. Los comandos anteriores ejecutan las pruebas actuales; repetir la comparación histórica requiere recuperar las versiones comparadas.
