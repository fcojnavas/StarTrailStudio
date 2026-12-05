# Primera validación de eliminación de trazas

> Nota de distribución: las secuencias fotográficas y los resultados históricos citados no se incluyen. Para repetir revisiones con muestras, aporta imágenes propias y una carpeta de salida separada. Las cifras históricas no son resultados de validación de esta copia.

> Limpieza del 27-09-2026: se retiraron los archivos temporales de `artifacts/` citados en esta guía. Las mediciones se conservan como historial; las pruebas se conservan; las fotografías de muestra no se incluyen en esta copia.

Esta revisión, realizada el 7 de septiembre de 2026, documenta la primera implementación experimental de limpieza de trazas. Combina comparación temporal, geometría lineal, contraste local y continuidad entre tomas vecinas, sin incorporar dependencias nuevas de terceros.

## Secuencias de desarrollo

| Secuencia | Tomas | Candidatos | Habilitados por continuidad |
|---|---:|---:|---:|
| `samples/aircraft/sec01` | 12 | 45 | 41 |
| `samples/aircraft/sec02` | 7 | 12 | 11 |
| `samples/satellites/sec01` | 16 | 102 | 99 |

Los recuentos corresponden a segmentos por fotograma, no al número de objetos. Las muestras contienen más trazas que las señaladas inicialmente por el usuario. No hay anotaciones exhaustivas de referencia: estos recuentos no miden precisión ni exhaustividad.

## Comprobaciones realizadas

- Compilación Release correcta, sin advertencias.
- Siete pruebas automatizadas: apilado Aclarar; persistencia; codificación y apilado; detección de varias trazas con estrellas y primer plano; máscaras, escalado y preservación de las entradas; integración con referencias, extremos y rechazo de análisis obsoleto; carga WPF y modificación de candidatos mediante su casilla.
- Procesamiento de las tres secuencias y revisión visual de apilados originales/corregidos. Las trazas principales indicadas por el usuario desaparecen de las comparaciones reducidas. Esto no acredita la eliminación completa de todos los rastros débiles.
- Corrección y escritura de una toma real de `aircraft/sec02` a 8256 × 5504 píxeles, utilizando las regiones detectadas a 2200 píxeles.
- Se detectaron falsos positivos sobre las piedras al cambiar la iluminación en DSC5233. La comprobación de contraste local descartó la mayoría y el candidato restante en la zona inferior quedó desactivado por falta de continuidad.

## Resultados locales

Los comandos opcionales de revisión de muestras generan en `artifacts/<secuencia>/`:

- `detections.txt`: posiciones normalizadas y estado de cada candidato (`+` habilitado, `?` pendiente de revisión).
- `NN-mask.jpg` y `NN-clean.jpg`: máscaras habilitadas y tomas corregidas a resolución de análisis.
- `stack-original.jpg` y `stack-clean.jpg`: apilados de comparación.
- `full-resolution-clean.jpg`: toma central a resolución nativa si se usa `--samples-full`.

`artifacts/comparison.jpg` muestra recortes del lado izquierdo: arriba sin corrección, abajo con corrección. Columnas: avión largo, avión junto al horizonte y satélite. Se ha aclarado por igual la presentación para facilitar la inspección; los archivos de los apilados conservan el brillo de procesamiento.

## Pendiente de validar o desarrollar

En esta primera revisión queda pendiente comprobar secuencias de otras noches, encuadres y exposiciones, así como la calidad del apilado final completo a resolución nativa. También necesitan más trabajo las trazas curvas o muy débiles y los casos en los que las referencias estén contaminadas.

Entre las funciones por desarrollar están las máscaras manuales de protección del primer plano, la edición de segmentos, la alineación y la reconstrucción estelar en los cruces. La implementación evaluada deja intactas la primera y la última toma, y los candidatos presentes en una sola foto requieren activación manual.
