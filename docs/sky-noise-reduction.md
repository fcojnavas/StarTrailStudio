# Reducción de ruido del cielo en Trails

> Nota de distribución: las secuencias fotográficas y los resultados históricos citados no se incluyen. Para repetir revisiones con muestras, aporta imágenes propias y una carpeta de salida separada. Las cifras históricas no son resultados de validación de esta copia.

Esta herramienta reduce el ruido de secuencias tomadas con cámara fija, sin seguimiento físico. La encontrarás en **Trails → Reducción de ruido del cielo** y necesitarás una máscara que separe el cielo del paisaje. Si falta la máscara principal y tienes activada la corrección de contaminación lumínica, puede reutilizar su propuesta como punto de partida; revísala antes de procesar para que el terreno quede protegido.

- Desactivado inicialmente; activar **Alinear estrellas para reducir ruido**.
- **Tomas vecinas por lado**: 1–4, inicialmente 2. Con 2 se intentan combinar la toma central y hasta dos anteriores y dos posteriores.
- **Intensidad**: 0–100 %, inicialmente 60 %. Cero conserva los píxeles; 100 % utiliza el promedio de muestras aceptadas.

Se detectan estrellas en las tomas corregidas y alineadas respecto a la cámara. Se seleccionan hasta 120 referencias brillantes y se refinan sus centros sobre los píxeles originales. Un consenso geométrico y un ajuste de mínimos cuadrados estiman desplazamiento, rotación y una pequeña variación de escala. Se exigen al menos ocho correspondencias distribuidas espacialmente y un error RMS máximo de 0,6 píxeles a escala de análisis de 1600 píxeles (proporcional a la resolución en imágenes mayores).

Cada vecina se remuestrea en las coordenadas de las estrellas de la toma central. Se excluyen bordes sin cobertura, muestras fuera del cielo y discrepancias RGB grandes. Se promedian las muestras válidas y se mezcla con la toma original según intensidad y máscara. No se modifica el suelo protegido. La corrección de contaminación lumínica, la exposición, el apilado de trazas, el efecto cometa y el relleno se aplican después.

Cada toma mantiene su propia posición estelar: no se alinean todas con una única referencia final, lo que borraría el recorrido de las trazas. Se respeta el orden inverso y solo se emplean las posiciones incluidas en cada salida acumulativa, sin tomas futuras ni extremos excluidos. La configuración forma parte de la firma que invalida el apilado guardado en memoria. Timelapse permanece fuera de esta función.

Al comparar el resultado, ten en cuenta que los promedios locales se solapan y su ruido no es independiente: la reducción será parcial y la interpolación puede suavizar detalles finos. Tampoco recuperará estrellas que ya hayan quedado movidas dentro de una exposición.

Los campos con distorsión intensa, nubes o pocas estrellas pueden no ajustarse al modelo. Cuando ocurre, se descartan las vecinas dudosas y los píxeles sin apoyo conservan su valor original. Por eso no se garantiza una reducción de ruido fija para cualquier captura. Aumentar el radio también añade lecturas, aunque en memoria se conservan catálogos pequeños en lugar de toda la secuencia a resolución original.

## Validación dirigida

El filtro `--test-filter "Sky noise"` cubre estrellas sintéticas con traslación y rotación subpíxel, descenso de varianza del fondo, color y señal estelar, extremos de las trazas, suelo, regiones excluidas, transitorios brillantes, cancelación, falta de correspondencias, desactivación, intensidad cero, persistencia, orden inverso, salidas acumulativas y apilado mejorado con cometa.

La revisión `--sky-noise-review-native samples/satellites/sec02 artifacts/sky-noise-native` procesa una toma central con hasta cuatro vecinas y genera PNG antes/después más un informe. Se comprobó la muestra a 8256 × 5504; se aceptaron aportaciones al cielo. Es una revisión visual con máscara automática, no una medición de reducción de ruido con referencia perfecta.

## English

This optional processing is available in Trails for fixed-camera sequences without a tracking mount. Start with the defaults of two neighboring frames per side and 60% strength. The software aligns neighboring stars to each central frame, averages valid sky samples and preserves that frame's star positions before trail stacking.

Review the sky mask first: foreground samples, uncertain matches and large RGB differences are excluded from the average. Settings persist in projects, but the benefit depends on the sequence. Overlapping windows provide partial denoising and may soften fine detail, while long in-frame trails or strongly distorted fields can prevent reliable registration.
