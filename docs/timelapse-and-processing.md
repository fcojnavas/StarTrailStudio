# Trails, Timelapse y procesamiento lineal

> Nota de distribución: las secuencias fotográficas y los resultados históricos citados no se incluyen. Para repetir revisiones con muestras, aporta imágenes propias y una carpeta de salida separada. Las cifras históricas no son resultados de validación de esta copia.

> Limpieza del 27-09-2026: se retiraron los archivos temporales de `artifacts/` citados en esta guía. Las mediciones se conservan como historial; las pruebas se conservan; las fotografías de muestra no se incluyen en esta copia.

## Uso

1. Importa y revisa las fotos en Trails. La inclusión y las correcciones de aviones/satélites son compartidas. La corrección sigue siendo optativa y utiliza las vecinas originales, incluso cuando se invierte o se selecciona un intervalo del vídeo.
2. Para separar cielo y terreno, abre **Editar máscara de cielo**. Haz clic para definir el polígono; usa pincel de añadir/borrar, deshacer, invertir y suavizar. La máscara se define sobre la primera toma y se aplica tras compensar la cámara. Marca únicamente cielo; las regiones protegidas no recibirán reconstrucción.
3. En Trails, activa el apilado mejorado y el método de relleno deseado. Apila, compara antes/después y usa la superposición para ver qué se ha reconstruido. El resultado lineal permanece en memoria para exportar sin repetir el cálculo si las entradas no cambian.
4. Cambia a Timelapse. Elige normal, acumulativo o trazas móviles; selecciona primera/última toma (0 significa hasta el final), salto y orden. La duración es el número de fotogramas resultantes dividido entre fps. No se interpolan fotogramas de vídeo adicionales.
5. Define encuadre, exposición y, si procede, una región de referencia estable para reducir parpadeo. Las curvas muestran luminosidad original (naranja) y corregida (cian). Los cambios graduales se conservan mediante un ajuste lineal local; la corrección por toma está limitada a ±1 EV.
6. Genera la previsualización y reproduce o recorre sus fotogramas. Cambiar entradas o ajustes exige regenerarla. Exporta MP4 o una secuencia en una carpeta nueva. La secuencia TIFF permite resolución original y 16 bits.

Elige acumulativo para conservar las tomas procesadas hasta cada instante, o trazas móviles para quedarte solo con las últimas N seleccionadas. En este segundo caso, las antiguas van saliendo de la ventana. Puedes añadir desvanecimiento temporal a ambos modos: la cabeza se mantiene a plena luminosidad y una máscara limita el efecto al cielo.

En modo normal, cada toma se reproduce individualmente y los controles de trazas no se aplican. En cualquiera de los modos, las fotos de los extremos reservadas únicamente como referencias de limpieza no producen fotogramas de vídeo.

### Duración y cometa de la animación

En **Secuencia y animación**, **Crecimiento (s; 0 = automático)** fija la duración a los FPS elegidos. Acortar el crecimiento agrupa todas las aportaciones de las tomas seleccionadas entre las salidas; alargarlo repite estados sin interpolar movimiento. Por ejemplo, 600 tomas en 12 s a 25 FPS producen 300 apilados con dos aportaciones nuevas por salida. **Salto entre tomas** sigue descartando entradas: déjalo en 1 para conservarlas todas.

Para presentar primero las estrellas en movimiento, ajusta **Inicio sin trazas (s)**. Ese tramo reproduce tomas individuales y el acumulativo comienza en la última de ellas, de modo que las anteriores no aparecen en las trazas finales. Si faltan tomas, se repiten estados y se reserva al menos una posterior para el crecimiento; con una sola toma no hay inicio animado.

Al terminar el crecimiento, **Mantener resultado final (s)** repite el último apilado sin continuar atenuando su cola. Las tres duraciones admiten 0–3600 s y se redondean a fotogramas completos, con al menos uno para cualquier duración positiva. Normal ignora estos controles; Trazas móviles permite ajustar crecimiento y pausa, pero no añadir un inicio sin trazas.

En **Trazas y reconstrucción**, activa cometa y elige cola **Proporcional al recorrido** o de **Longitud fija**. La primera usa un porcentaje del número de tomas del apilado actual; la segunda expresa la antigüedad de la cola en tomas seleccionadas, independientemente de los FPS. **Desvanecimiento** controla la curva (1 lineal; valores mayores concentran el brillo en la cabeza). **Brillo mínimo (%)** conserva señal antigua: 0 permite desaparecer y 100 elimina la atenuación. La ventana móvil sigue delimitando las tomas disponibles, incluso con brillo mínimo positivo.

El cometa temporal estima y resta el fondo con el motor estadístico existente antes de atenuar la señal estelar, y vuelve a añadir ese fondo. Conserva el método del terreno y requiere máscara. Esto añade pasadas de cálculo y puede cambiar los resultados respecto al cometa temporal anterior, que ponderaba directamente las imágenes. Con pocas tomas o nubes persistentes, la separación de fondo y estrellas es limitada. Los controles y el algoritmo de cometa de Trails no cambian.

Los botones **Inicio**, **25 %**, **50 %**, **75 %** y **Final** recorren el tramo de crecimiento de la previsualización generada, sin contar inicio ni pausa. Editar un ajuste invalida la previsualización. El resumen, la reproducción, las exportaciones y el registro `.export.json` utilizan la misma distribución temporal. Los proyectos antiguos conservan duración automática, sin inicio ni pausa; los nuevos valores se guardan en el proyecto.

**English.** Use **Growth (s; 0 = automatic)** in **Sequence and animation** to fit accumulation into a chosen duration. Shorter growth groups selected source contributions into fewer outputs; longer growth repeats states without motion interpolation. Keep **Frame step** at 1 to retain all sources.

For an opening section of moving stars, set **Intro without trails (s)**. Individual shots play first, and accumulation begins at the last intro shot, excluding earlier ones from the final trails. Short selections repeat intro states while reserving a later shot for growth; a single source has no animated intro. At the end, **Hold final result (s)** freezes the completed stack, including its comet. Durations accept 0–3600 s, rounded to complete frames with at least one for positive values. Normal ignores these controls, while Moving trails supports growth and hold only.

Comet offers **Proportional to trail** and **Fixed length** tails, percentage length or age in selected shots, **Fade curve** (1 linear; higher values concentrate brightness near the head) and **Minimum brightness (%)** (0 fades away; 100 preserves the full trail). The moving window still expires old shots. Comet now fades stellar residuals over an estimated sky background while preserving the foreground method and requiring a sky mask. Background estimation adds processing passes and is limited with few frames or persistent clouds. This intentionally differs from the earlier whole-image temporal weighting; Trails comet is unchanged. Preview checkpoints inspect the growth only. Preview, export, summary and export records share the same timeline; settings persist with automatic timing and no intro/hold as legacy defaults.

Al elegir 1080p o 4K se fija la altura máxima de salida, manteniendo el aspecto del encuadre sin ampliar imágenes pequeñas. Para conservar la resolución original, utiliza una secuencia de imágenes. MP4, por su parte, se genera con dimensiones pares, SDR BT.709, rango de vídeo y H.264, sin sonido.

La codificación se realiza con Media Foundation, que solicita primero un codificador hardware y vuelve a negociar por software si falla su inicialización. Si ocurre un error posterior, se informa del fallo y puedes recurrir a la exportación de imágenes.

## Procesamiento y decisiones

- **Precisión:** conversión ICC a primarias sRGB en RGB48 antes de eliminar la curva sRGB. Los archivos sin perfil se interpretan como sRGB. El búfer de trabajo es RGB float32 lineal. TIFF se codifica RGB48 sRGB; las salidas JPG/PNG de secuencia son de 8 bits. Todos los apilados de Trails utilizan este motor, también sin RAW, revelado ni efectos. La implementación histórica de 8 bits permanece únicamente para pruebas de compatibilidad; la ventana principal ya no la utiliza.
- **Fondo:** estadísticos temporales de luminancia mediante Welford; media RGB con rechazo a 1,5 desviaciones muestrales. Se conserva el mismo conjunto de muestras en los tres canales. No se aplica rechazo temporal directamente a las trazas que queremos conservar.
- **Estrellas:** se resta el fondo estimado, se selecciona la señal positiva con mayor luminancia ponderada y se conserva el RGB de ese aporte. El terreno recibe la media robusta. Con muy pocas tomas, nubes persistentes o cambios reales de iluminación, la estimación de fondo es limitada.
- **Conservador:** utiliza las tangentes locales del método existente, con soporte a ambos lados. Añade restricción al cielo y compatibilidad cromática. La detección utiliza una vista de 8 bits, pero los colores de los extremos y la interpolación se toman del búfer lineal original; no se reduce todo el resultado a 8 bits.
- **Avanzado experimental:** detecta máximos estelares con soporte espacial para rechazar picos aislados. Refina posiciones y estima anchura a resolución de trabajo. Asocia estrellas con vecindad mutua, separación entre alternativas y compatibilidad de brillo, color y anchura. Un modelo de similitud 2D con consenso aleatorio exige al menos seis correspondencias y un 65 % de apoyo. Se interpolan arcos entre observaciones; no se extrapola fuera del intervalo.
- **Interrupciones:** se conservan hasta ocho conjuntos de estrellas de referencia dentro del máximo temporal. Esto permite atravesar una toma sin estrellas visibles. Los tiempos EXIF deben ser completos y crecientes; si no, se utiliza la cadencia manual para toda la secuencia. La exposición delimita aproximadamente la zona ya capturada alrededor de los extremos. El máximo temporal predeterminado es 60 s: es un límite de procesamiento, no una garantía de recuperación.
- **Recursos:** varias pasadas sobre las tomas, sin guardar toda la secuencia lineal. Caché de entrada hasta 128 MiB (se desactiva para tomas mayores); reproducción con hasta 16 fotogramas reducidos y caché temporal de previsualización limitada a 2 GiB. El acumulativo simple utiliza un acumulador incremental. El apilado mejorado y las ventanas móviles releen tomas para mantener la memoria independiente de su número y pueden tardar considerablemente más.

La compensación de cámara mantiene la alineación por traslación existente; no corrige movimientos de perspectiva. El modelo estelar global tampoco calibra la distorsión de la lente: campos muy amplios, rotaciones grandes, estrellas saturadas o trazas largas pueden ser rechazados o reconstruirse peor. Por eso el modo avanzado sigue etiquetado como experimental. No implementa el algoritmo propietario de Nebulb ni una coadición astronómica óptima.

### Coste del cometa temporal

Comparación sintética de 24 apilados acumulativos, 24 tomas RGB lineales de 256 × 128, sin decodificación y tras calentar ambos métodos: ponderación anterior de la imagen, **162,4 ms** y **9,1 MiB asignados**; atenuación de señal con estimación de fondo, **547,4 ms** y **39,2 MiB asignados**. Son asignaciones totales del ensayo, no memoria máxima ni una predicción para fotografías reales. La diferencia es intencionada: el nuevo cometa usa las pasadas estadísticas para conservar el fondo. Las repeticiones de un estado y la pausa final reutilizan el fotograma ya procesado. La comparación se reproduce con `--test-filter "Timelapse animation preserves"`.

## Validación reproducible

```powershell
dotnet run -c Release --project tests/StarTrailStudio.Tests
dotnet run -c Release --project tests/StarTrailStudio.Tests -- --studio-review samples/aircraft/sec03 artifacts/studio-review-final
```

La batería incluye compatibilidad de proyectos, precisión TIFF, máscaras, ruido/terreno, color estelar, huecos y rechazo por falta de evidencia, parpadeo, recorte, alineación, los tres modos de animación, MP4 hardware/software, duración, número de fotogramas y limpieza al cancelar, además de las regresiones previas y la construcción WPF de los módulos.

En doce trayectorias gaussianas sintéticas con un fotograma ausente y anchura sigma = 1 píxel, el error cuadrático medio bajó de 0,00027318037 a 0,00000031088413. El error absoluto en la relación verde/rojo reconstruida fue 0,00327063. La prueba verifica además anchura y rechazo de intervalos mayores que el límite. Es una validación de geometría conocida, no una medida de calidad general en fotografías.

La comparación del 21-09-2026 con cuatro JPEG de `samples/aircraft/sec03`, a 8256 × 5504, registró **20,86 s de render**, **34,86 s incluyendo TIFF y vistas**, y **8092,7 MiB de memoria máxima del proceso**. Se reconstruyeron 18 142 píxeles y ninguno en la región protegida inferior utilizada por la prueba. La máscara del benchmark es un polígono artificial hasta y=0,55, no una segmentación de las rocas. No se activó la limpieza del avión: esta comparación aísla el apilado y el relleno.

Resultados y métricas: `artifacts/studio-review-final/`, `artifacts/reconstruction-metrics.txt` y `artifacts/timelapse-ui-validation.png`. La medición inicial detectó ensanchamiento de estrellas al escalar el radio con la resolución; se sustituyó por anchura medida y se añadió una regresión cuantitativa. No se afirma equivalencia con Nebulb ni recuperación fiable de pausas de varios minutos.

## Referencias

- [StarStaX, documentación de uso](https://markus-enzweiler.de/software/starstax/starstax-usage/): composición acumulativa y modo cometa como referencias del flujo.
- [Create a Star Trails Timelapse Video](https://www.youtube.com/watch?v=zSjCeg3VxyE): tutorial localizado para el flujo secuencia de apilado → vídeo; no se tomó código del vídeo.
- [Nebulb: Smooth and fill star trails](https://help.nebulb.com/portal/en/kb/articles/smooth-and-fill-star-trails): referencia funcional de reconstrucción desde varias tomas y uso del movimiento estelar. La documentación no revela su implementación.
- [LRTimelapse, tutorial básico](https://lrtimelapse.com/tutorial/basic/complete/): uso de una región estable para medir parpadeo. Nuestro ajuste lineal local es una implementación propia, no el algoritmo de LRTimelapse.
- [Zackay y Ofek, How to coadd images? II](https://arxiv.org/abs/1512.06879): delimita las condiciones de optimalidad de coadición de escenas constantes con ruido dominado por fondo. Esas garantías no se trasladan al máximo temporal de estrellas en movimiento; fundamenta separar el objetivo del fondo del de las trazas.
- [Adaptive Anisotropic Morphological Filtering Based on Co-Circularity of Local Orientations, IPOL](https://www.ipol.im/pub/art/2022/397/): referencia científica para continuidad de estructuras curvas. El código implementado utiliza sus propios criterios de tangentes y un modelo estelar medido, no reproduce ese filtro.
- [Microsoft: usar Sink Writer para codificar vídeo](https://learn.microsoft.com/en-us/windows/win32/medfound/tutorial--using-the-sink-writer-to-encode-video): interfaces nativas de Media Foundation. No se añade un binario de terceros ni una dependencia de FFmpeg.

## Exportación reproducible y protección de proyectos / Reproducible export and project protection

**Español.** Una exportación terminada guarda junto al MP4 o junto a la carpeta de secuencia un archivo con sufijo **.export.json**. Incluye versión de la aplicación, orden de entradas, ajustes del proyecto, correcciones, dimensiones, cadencia y duración. Es un registro de diagnóstico; no contiene copias de las fotografías. Las previsualizaciones no generan este registro.

Los modos temporales y el análisis de parpadeo pueden reutilizar fotogramas preparados en una caché temporal de hasta 8 GiB. Conserva las muestras RGB float32 sin cuantización, se elimina al finalizar o cancelar y continúa sin caché si no puede almacenarla. El límite no es un límite de RAM del proceso. El apilado estadístico mantiene sus pasadas originales para conservar el resultado.

Mientras trabajas, el asterisco del título señala los cambios pendientes. Tras tres segundos sin nuevas ediciones se guarda una copia de recuperación, que se ofrece al iniciar la aplicación. Si la recuperas, tendrás que guardar el proyecto en una ubicación propia para conservarlo.

Al cerrar, crear o abrir otro proyecto puedes guardar, descartar o cancelar. Estas decisiones afectan al trabajo del proyecto; la edición de fotos y máscaras sigue siendo no destructiva.

**English.** A completed export writes an **.export.json** sidecar beside the MP4 or sequence directory. It records the application version, ordered inputs, project settings, corrections, dimensions, frame rate and duration. It is a diagnostic record and does not copy source photographs. Previews do not write this record.

Temporal modes and deflicker analysis can reuse prepared frames in a temporary cache capped at 8 GiB. RGB float32 samples are preserved without quantization; the cache is removed on completion or cancellation, and processing falls back if storage is unavailable. This is not a process RAM limit. Statistical stacking retains its original passes to preserve results.

As you work, an asterisk in the title marks unsaved changes. A recovery copy is saved after three seconds without further edits and offered at startup. If you recover it, save the project to a location of your choice to retain that work.

When closing, creating or opening a project, you can Save, Discard or Cancel. These choices affect the project; photo and mask edits remain non-destructive.
