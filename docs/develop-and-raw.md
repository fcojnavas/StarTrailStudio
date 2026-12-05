# Revelado y RAW / Development and RAW

> Nota de distribución: las secuencias fotográficas y los resultados históricos citados no se incluyen. Para repetir revisiones con muestras, aporta imágenes propias y una carpeta de salida separada. Las cifras históricas no son resultados de validación de esta copia.

## Español

En **Trails**, abre **Revelado · Básicos**. Incluye perfil Neutro/Color/Monocromo, blanco y negro, balance de blancos con preajustes, automático y cuentagotas, temperatura en Kelvin con origen indicado, matiz, exposición (−5 a +5 EV), contraste, altas luces, sombras, blancos, negros, textura, claridad, borrar neblina, intensidad y saturación. Hay tono automático y restablecimiento independiente. Las ayudas están en tooltips.

El bloque **Histograma RGB** muestra los tres canales superpuestos, con sus mezclas de color e indicadores de recorte. Se calcula sobre una muestra de la vista previa sRGB; no representa los valores originales del sensor. Al mostrar máscaras, estas también forman parte del histograma.

Mantén pulsado el recuadro superior izquierdo para marcar en azul los píxeles con algún canal RGB a 0 (sombras recortadas), o el derecho para marcar en rojo los que tienen algún canal a 255 (altas luces recortadas). Al soltar, vuelve la imagen normal y se conserva el zoom. El aviso solo cambia la visualización; no modifica los originales, el revelado ni la exportación.

Cada foto guarda sus propios ajustes en el proyecto y conserva intacto el archivo original. Su revelado se aplica antes del apilado, mientras que el de la imagen final se aplica después. Para este último se reutiliza el resultado lineal conservado en memoria, por lo que mover los controles no acumula transformaciones ni obliga a volver a apilar.

Todos los apilados, incluso Aclarar sin efectos, se calculan desde el principio en RGB lineal de 32 bits en coma flotante. La previsualización y JPG/PNG utilizan 8 bits por canal; TIFF conserva una salida de 16 bits por canal para continuar el trabajo. Aunque la vista ajustada pueda tener resolución reducida, al ampliar al 100 % se utiliza la original.

Para llevar estos ajustes a un vídeo, activa «Aplicar revelado de las fotos» en «Exposición y parpadeo». Se reutilizarán el revelado individual y sus máscaras antes del procesamiento temporal, tanto al previsualizar como al exportar. La opción empieza desactivada para conservar el comportamiento de proyectos anteriores y no incorpora el revelado del apilado final. Timelapse mantiene además sus propios controles de exposición.

Los controles siguen la organización del panel Básicos de Lightroom Classic, pero utilizan algoritmos y perfiles propios, de modo que sus valores no equivalen a los de Adobe. Puedes neutralizar una dominante con el cuentagotas sobre una zona gris sin recorte y usar el tono automático como propuesta inicial basada en luminosidad; después ajusta el resultado al aspecto que busques para la escena nocturna.

La temperatura utiliza una escala de **2000 a 25000 K** con barra azul–ámbar. En RAW, «Temp. cámara» indica los Kelvin guardados por la cámara y «Temp. estimada» se calcula a partir de sus coeficientes de balance y matriz de color. Cuando no hay datos fiables o se edita el apilado final, «Temp. relativa» conserva la referencia de 6500 K. Los proyectos antiguos mantienen su corrección anterior hasta que se edita.

### RAW

Se pueden importar **NEF de Nikon**, **RAF de Fujifilm**, **ARW/SRF/SR2 de Sony** y **CRW/CR2/CR3 de Canon** desde archivos, carpetas o arrastrando. Se decodifican los datos del sensor con LibRaw 0.22.3 x64, utilizando el balance de cámara, sin exposición automática por fotograma. Se convierten a RGB lineal de 16 bits y después a coma flotante para el procesado. Todos los formatos usan el apilado lineal de alta precisión; TIFF conserva salida de 16 bits por canal. La exportación no escribe RAW.

La primera lectura puede tardar varios segundos. Las vistas reducidas utilizan un demosaico más rápido y una caché limitada; la exportación utiliza la decodificación completa. La apariencia neutra puede ser más oscura que el JPEG de cámara, que incorpora su propio revelado. Las dimensiones útiles también pueden diferir. No mezcles dimensiones u orientaciones distintas en un apilado.

La decodificación compensa la reducción de luminosidad introducida por la protección de altas luces de LibRaw, conservando valores por encima del blanco en coma flotante. La compensación depende del balance de blancos utilizado, sin exposición automática basada en el contenido de cada fotograma. Se aplica también a las vistas previas. En el NEF probado de la D850 recupera aproximadamente 0,68 EV respecto a la lectura anterior; los ajustes de revelado guardados se conservan, por lo que conviene revisar exposiciones que compensaban aquella oscuridad.

Actualización a LibRaw 0.22.3 comprobada con un RAW sintético RGGB de 16 bits: dimensiones, precisión, respuesta lineal, exposición de la vista previa, caché y conservación del original. También pasan las pruebas de importación, rechazo de RAW inválidos y revelado. No se han repetido las pruebas con archivos reales de cámara en esta actualización.

Validación anterior con LibRaw 0.22.2 y archivos reales proporcionados por el usuario el 29/09/2026:

| Cámara | Archivo | Dimensiones decodificadas | Comprobación |
|---|---|---|---|
| Nikon D850 | `_DSC5112.NEF` | 8288 × 5520 | Sensor, EXIF, vista previa y TIFF |
| Fujifilm X-H2 | `DSCF6777.RAF` | 5178 × 7752 | Sensor, EXIF, orientación vertical, vista previa y TIFF |

Las huellas SHA256 de ambos originales permanecieron idénticas después de las pruebas. Los informes están en `artifacts/raw-d850` y `artifacts/raw-xh2`. Esto valida las variantes probadas; no garantiza todas las combinaciones de cámara, compresión y firmware. Otros formatos RAW siguen necesitando conversión previa.

## English

**Trails → Develop · Basic** provides StarTrails Neutral/Color/Monochrome profiles, black and white, white balance presets, automatic balance and picker, Kelvin temperature with source indication, tint, exposure (−5 to +5 EV), contrast, highlights, shadows, whites, blacks, texture, clarity, dehaze, vibrance and saturation. Auto tone and an independent reset are included. Help appears in tooltips.

**RGB histogram** shows overlapping red, green and blue channels, combined colors and clipping indicators. It samples the displayed sRGB preview, including visible masks, rather than the original sensor data. Hide masks when judging the photograph's tones.

Press and hold the top-left box to mark pixels with any RGB channel at 0 in blue (clipped shadows), or the right box to mark pixels with any channel at 255 in red (clipped highlights). Release to restore the normal image and retain the zoom. This warning only changes the view; it does not alter originals, development settings or exports.

Settings are saved in the project and applied to Trails previews and exports without modifying the originals. Final-image adjustments reuse the original linear stack, so trying controls neither accumulates transformations nor repeats stacking. Every stack, including plain Lighten without effects, uses 32-bit floating-point linear RGB from the start. Previews and JPG/PNG use 8 bits per channel, while TIFF retains 16-bit output per channel. Fit previews may be reduced; viewing at 100% uses native resolution.

To bring individual adjustments into a video, enable “Apply photo development” under “Exposure and flicker”. It reuses per-photo development and masks before temporal processing in both preview and export, while Timelapse retains its own exposure controls. The option starts disabled to preserve older projects and does not incorporate final-stack development.

Controls follow Lightroom Classic's Basic panel organization, but StarTrail Studio uses its own algorithms and profiles, so values are not Adobe equivalents. Use the picker on an unclipped neutral patch to correct a cast, and treat Auto tone as an initial luminance-based suggestion. Refine the result to suit the intended appearance of the night scene.

Temperature uses a **2000–25000 K** scale with a blue–amber track. For RAW, Camera temp. uses Kelvin stored by the camera, while Est. temp. is calculated from white balance coefficients and the color matrix. Relative temp. retains the 6500 K reference when reliable data is unavailable or you are editing the final stack. Old projects keep their previous correction until it is edited.

Nikon **NEF**, Fujifilm **RAF**, Sony **ARW/SRF/SR2** and Canon **CRW/CR2/CR3** are decoded from sensor data with LibRaw 0.22.3 x64, using camera white balance and no automatic per-frame exposure. Processing uses linear floating-point RGB from 16-bit decoded data. All supported formats use high-precision linear stacking; TIFF export preserves 16-bit output per channel. RAW export is not supported. Reduced previews use faster demosaicing and a bounded cache; full exports use native decoding. Neutral output can appear darker than camera JPEGs and useful image dimensions can differ. Other RAW formats require conversion first. Sony and Canon compatibility depends on the camera and encoding supported by the bundled LibRaw version.

The LibRaw 0.22.3 update was checked with a synthetic 16-bit RGGB RAW: dimensions, precision, linear response, preview exposure, caching and source preservation. Import, invalid RAW rejection and development tests also pass. Real camera files were not retested for this update.

Previously, with LibRaw 0.22.2, real Nikon D850 NEF (8288 × 5520) and Fujifilm X-H2 RAF (5178 × 7752, portrait) files passed sensor decoding, EXIF, preview and TIFF checks. Original SHA256 hashes remained unchanged. These checks cover the tested variants, not every compression or firmware combination.

RAW decoding compensates for the brightness reduction introduced by LibRaw highlight protection, retaining floating-point values above white. The compensation follows the white balance actually used, without content-based automatic exposure per frame, and also applies to previews. The tested D850 NEF gains approximately 0.68 EV compared with the previous decoder. Saved development settings are preserved; review exposure adjustments previously used to compensate for the darker decoding.

## Referencias / References

### Temperatura de captura / Capture temperature

El lector integrado consulta MakerNotes de Nikon (temperatura automática) y Fujifilm (temperatura manual cuando el modo Kelvin está activo). Si no hay un dato utilizable, estima la temperatura con el balance de captura y la matriz de color de LibRaw, buscando el blanco equivalente en la curva de temperatura. No necesita ExifTool instalado. El valor no es una medición de todas las fuentes de luz de la escena.

El revelado aplica la corrección sobre RGB lineal respecto al balance de captura, conservando exactamente la imagen inicial al elegir ese mismo valor. Es una aproximación de revelado propia, no una reproducción de los perfiles de Adobe o del fabricante. Las zonas cielo/suelo mantienen su ajuste adicional al global. Sin datos fiables, y en el resultado apilado, se mantiene la escala relativa. Sincronizar copia el Kelvin elegido y utiliza la referencia de cada destino; restablecer conserva los datos de captura. Los proyectos anteriores mantienen la referencia con la que se guardaron sus ajustes Kelvin hasta que se editen.

The built-in reader checks Nikon MakerNotes for automatic temperature and Fujifilm MakerNotes for manual temperature while Kelvin mode is active. When neither supplies a usable value, it estimates temperature from as-shot white balance and the LibRaw camera color matrix, without requiring ExifTool. That value describes a white-balance reference rather than every light source in the scene.

Corrections operate on linear RGB relative to capture balance and preserve the initial pixels exactly at that value. This is a StarTrail Studio approximation rather than an Adobe or manufacturer profile, with sky and ground adjustments applied in addition to global development. Without reliable data, and for the final stack, the scale remains relative.

When settings are synchronized, each destination uses its own reference. Reset preserves capture metadata, and existing projects retain their saved Kelvin reference until edited.

Comprobado / Checked: D850 `_DSC5112.NEF`: **4070 K (cámara / camera)**; X-H2 `DSCF6777.RAF`: **4320 K (estimada / estimated)**; X-H2 `DSCF2979.RAF`: **5100 K (estimada / estimated)**. Las estimaciones pueden diferir de otros reveladores / Estimates may differ from other converters.

- [Adobe: Develop module tools](https://helpx.adobe.com/lightroom-classic/desktop/process-and-develop-photos/develop-module-tools.html).
- [LibRaw downloads and source](https://www.libraw.org/download).
- [LibRaw supported cameras](https://www.libraw.org/supported-cameras).
- LibRaw license, notices and corresponding source archive: `src/StarTrailStudio.App/Resources/LibRaw/`.

## Revelado por zonas y sincronización / Regional development and synchronization

### Español

Los tres botones con iconos de **Revelado · Básicos** seleccionan **Imagen completa** (marco de fotografía), **Cielo** (estrella sobre el horizonte) y **Suelo** (montañas bajo el horizonte). El borde resaltado identifica la zona activa; sus nombres aparecen como tooltips. Cada zona conserva ajustes independientes. El resultado combina primero el revelado completo y después los ajustes de cielo y suelo.

Cielo utiliza la máscara compartida del proyecto y suelo su inversa, con el mismo suavizado de horizonte. Si todavía no existe, al elegir una zona se abre el editor. También puedes abrir **Máscara de cielo/suelo…**. Esta máscara corresponde al encuadre de referencia de la secuencia; revísala antes de sincronizar fotografías con otro encuadre.

Para sincronizar:

1. Selecciona las fotos de destino con Ctrl o Mayús en Fotogramas y selecciona en último lugar la foto que contiene los ajustes que quieres copiar. Esa foto se muestra en el visor y proporciona los ajustes.
2. Elige el botón de la zona que quieres copiar.
3. Pulsa **Sincronizar zona con seleccionadas**. Se copian todos los controles de esa zona a las demás fotos resaltadas, manteniendo las otras zonas y las fotos no seleccionadas.

Las casillas de inclusión en el apilado no determinan la selección para sincronizar. El botón se activa con dos o más fotos seleccionadas. Las copias son independientes: posteriores cambios en la foto de origen no se transmiten automáticamente. **Restablecer revelado** afecta únicamente a la zona activa de la foto visible.

Al modificar el revelado de las fotografías, vuelve a apilar para actualizar el resultado. La imagen final mantiene sus propios tres ajustes y no es un destino de sincronización. Estos ajustes posteriores reutilizan el apilado en memoria. Los proyectos anteriores conservan su revelado global como revelado completo de la imagen final. Timelapse sigue usando sus propios ajustes.

### English

The three icon buttons select **Whole image** (photo frame), **Sky** (star above the horizon) and **Ground** (mountains below the horizon). A highlighted border marks the active target; tooltips provide their names. Each photo has independent settings for each target. Whole-image development is applied first, then sky and ground adjustments are blended using the shared sky mask and its feathered inverse. Choosing a regional target opens the mask editor if no mask exists. The mask belongs to the sequence's reference framing; check it before syncing differently framed photos.

Select destination photos with Ctrl or Shift, selecting the source photo last so it appears in the viewer. Choose a region and click **Sync region to selected photos**. This copies all controls for that region to the other highlighted photos, preserving their other regions and unselected photos. Stacking inclusion checkboxes do not control synchronization. Copies remain independent; later edits are not automatically propagated. Reset affects only the active region of the visible photo.

Photo adjustments are applied before stacking; stack again after editing or syncing them. The final image has separate regional adjustments applied after stacking and cannot be a synchronization destination. Existing projects retain their previous global development as whole-image development of the final result. Timelapse retains its own settings.
