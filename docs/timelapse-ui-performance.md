# Interfaz y rendimiento de Timelapse — 25 de septiembre de 2026

> Nota de distribución: las secuencias fotográficas y los resultados históricos citados no se incluyen. Para repetir revisiones con muestras, aporta imágenes propias y una carpeta de salida separada. Las cifras históricas no son resultados de validación de esta copia.

La cabecera utiliza un selector de módulos de texto con el activo resaltado. Se eliminan la marca y el icono del extremo derecho; el nombre del proyecto queda en la fila del menú, con elipsis y nombre completo en la ayuda emergente.

Para ajustar el radio temporal, la exposición, la longitud de trazas o el salto entre tomas, puedes arrastrar el deslizador o escribir en su campo numérico. Enter aplica el valor, Escape restaura el vigente y salir del campo confirma una entrada válida.

Los recuentos requieren números enteros. Si introduces un valor que supera el rango sugerido, el deslizador se amplía sin recortarlo; los límites fijos siguen vigentes, como el de ±10 EV para la exposición.

## Optimizaciones sin reducir calidad

- Sin reducción de parpadeo, la luminosidad se mide al leer cada toma durante el render. Se conserva la curva de luminosidad y se elimina la pasada previa de decodificación. Con reducción de parpadeo se mantiene el análisis previo, necesario para calcular las correcciones temporales. Las medidas preceden a la exposición en ambos casos.
- La conversión RGB lineal → NV12 para H.264 distribuye filas independientes entre un máximo de ocho trabajadores en fotogramas de un millón de píxeles o más. Conserva las mismas operaciones, orden de suma dentro de cada bloque y redondeo. No altera resolución, perfiles, bitrate ni algoritmo de apilado.

La prueba dirigida con ocho tomas normales y orden inverso registra **9 decodificaciones** sin parpadeo (incluida la inicial), frente a 17 con análisis previo. Verifica igualdad exacta de muestras lineales, curvas originales y correcciones, con exposición distinta de cero. No significa que todos los modos se aceleren por igual: alineación, correcciones y composición avanzada tienen trabajo adicional; el apilado mejorado y las ventanas de trazas largas siguen siendo costosos.

## Medición 4K

Comparación de la versión publicada anterior con la nueva, sobre un fotograma sintético de 3840 × 2160, un calentamiento y tres conversiones por versión:

| Conversión NV12 | Mediana |
| --- | ---: |
| Anterior, secuencial | 789,71 ms |
| Nueva, filas paralelas | 145,54 ms |

Mejora aproximada de 5,4 veces **en esta etapa**, no en la exportación completa. Ambas salidas tienen SHA-256 `0B7E5F0606EF24640A55FF40F4E1A323443309110CE9FFC97E2F2D57D74946FB`. El resultado depende del equipo y de la carga; no se ha medido la secuencia particular de 500 fotos del usuario.

La utilidad puntual y el registro de esta comparación se retiraron durante la limpieza del 27 de septiembre de 2026. Las cifras anteriores se conservan como medición histórica.

## Comprobaciones dirigidas

Se añade `--test-filter` al ejecutable de pruebas para seleccionar por nombre:

```powershell
dotnet run -c Release --project tests/StarTrailStudio.Tests -- --test-filter Timelapse
dotnet run -c Release --project tests/StarTrailStudio.Tests -- --test-filter "WPF review"
dotnet run -c Release --project tests/StarTrailStudio.Tests -- --test-filter "H.264"
```

Pasan las tres comprobaciones de Timelapse, la integración WPF y la de H.264, incluidos orden, exposición, cancelación y fallo de escritura. La comprobación WPF ejercita escritura por encima del rango sugerido, rechazo de fracciones y recuperación tras una entrada inválida. Captura: `artifacts/timelapse-ui-validation.png`.

La validación original utilizó una carpeta de compilación independiente (`artifacts/ui-check`). Esa copia y la captura se retiraron durante la limpieza; los comandos anteriores compilan las pruebas desde el código conservado.
