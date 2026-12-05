# Revisión de rendimiento — 20 de octubre de 2026

> Nota de distribución: las secuencias fotográficas y los resultados históricos citados no se incluyen. Para repetir revisiones con muestras, aporta imágenes propias y una carpeta de salida separada. Las cifras históricas no son resultados de validación de esta copia.

Se han revisado las rutas de importación, conversión, revelado, máscaras, alineación, apilado, ruido estelar, detección y limpieza temporal, relleno, fotometría de Timelapse, exportación y almacenamiento de proyectos/versiones. Se han aplicado cinco optimizaciones en los componentes compartidos de imagen. La interfaz, los formatos y los ajustes de calidad se conservan.

## Cambios aplicados

1. **Conversión de 8 bits a RGB lineal:** tabla de 256 valores calculados con la fórmula original. Es exacta para todo el dominio de entrada; evita tres potencias por píxel. La tabla ocupa aproximadamente 1 KiB. El decodificador TIFF de 16 bits ya tenía su propia tabla y se conserva.
2. **Reescalado bilineal:** coordenadas horizontales precalculadas una vez por columna y coordenada vertical una vez por fila. Se conserva la misma interpolación, el mismo encuadre y el orden aritmético. El trabajo de preparar coordenadas pasa a O(ancho + alto); la interpolación sigue siendo O(píxeles).
3. **Revelado:** exposición y exponente constante de contraste calculados una vez por imagen. No se aproximan las curvas ni se cambian las operaciones dependientes del píxel.
4. **Revelado por zonas:** la composición reutiliza un búfer privado ya revelado. Evita una imagen RGB float adicional, equivalente a 12 bytes por píxel. En el escenario medido, las asignaciones totales bajan aproximadamente un 20 %, de 37,50 a 29,87 MB por operación. Es una reducción temporal; las versiones terminadas siguen conservándose.
5. **Máscaras complejas:** tabla de aristas activas para polígonos de 64 vértices o más. Cada fila examina las aristas que pueden cruzarla. Se mantienen los cruces originales y las reglas de medio píxel; las intersecciones se recalculan con la expresión anterior para evitar deriva por sumas incrementales. Los polígonos pequeños conservan la ruta sencilla. En un contorno sintético de 30.000 aristas: 47,23 → 8,97 ms (aproximadamente 5,3 veces más rápido), con 2,33 MB adicionales de asignaciones transitorias en ese caso.

## Medición reproducible

La comparación se realizó con el banco independiente de `artifacts/performance-review/harness` (archivo histórico excluido), sin añadir dependencias. El equipo utilizaba .NET 10.0.13 y 16 procesadores lógicos, con el paralelismo de imagen existente limitado a 8 trabajadores.

Las entradas fueron seis tomas sintéticas RGB float de 1024 × 640 con estrellas desplazadas, fondo y suelo. Los escenarios indicados utilizaron máscaras de 2048 × 1365; para comprobar la alineación se prepararon texturas y desplazamientos conocidos.

Cada cifra es la mediana de cinco ejecuciones tras calentamiento; asignaciones administradas totales durante la llamada, no RAM máxima. La compilación por niveles se desactiva exclusivamente en los procesos del banco, para reducir variación. La aplicación mantiene su configuración normal. Antes y después usan el mismo ejecutable del banco y dos copias aisladas de las bibliotecas.

| Escenario | Antes, ms | Después, ms | Asignaciones, MB antes → después |
| --- | ---: | ---: | ---: |
| 8-bit to linear | 8,37 | 1,01 | 7,87 → 7,87 |
| Linear preview | 10,88 | 10,64 | 2,62 → 2,62 |
| Linear resample | 2,12 | 1,42 | 5,17 → 5,18 |
| Develop tone and color | 18,26 | 17,07 | 7,87 → 7,87 |
| Develop with presence | 29,17 | 24,27 | 20,99 → 20,99 |
| Regional development | 51,45 | 43,45 | 37,50 → 29,87 |
| Light pollution model and apply | 21,29 | 29,43 | 18,87 → 19,34 |
| Complex mask 2048x1365 | 20,06 | 19,74 | 23,15 → 23,42 |
| Dense contour 30000 edges | 47,23 | 8,97 | 18,87 → 21,20 |
| Automatic sky detection | 102,36 | 76,36 | 3,71 → 3,71 |
| Stack lighten 6 | 9,33 | 6,07 | 7,88 → 7,88 |
| Stack rejection ground 6 | 38,76 | 27,24 | 23,65 → 23,65 |
| Regional mean and reference 6 | 41,27 | 28,67 | 34,14 → 34,14 |
| Sky noise 5-neighbor | 144,15 | 92,22 | 11,66 → 11,66 |
| Stellar matching 100 | 5,76 | 2,20 | 0,74 → 0,74 |
| Foreground alignment | 5,41 | 4,89 | 0,25 → 0,25 |
| Conservative gap fill | 0,69 | 0,62 | 0,32 → 0,32 |
| Temporal trail detection | 4,47 | 4,17 | 0,13 → 0,13 |
| Timelapse photometry | 4,16 | 3,77 | 1,05 → 1,05 |
| Decode TIFF linear | 22,27 | 16,10 | 11,84 → 11,84 |
| Encode TIFF 16-bit | 81,47 | 69,44 | 6,48 → 6,48 |
| Prepared float cache read | 3,34 | 3,21 | 7,87 → 7,87 |
| Save project float version | 66,92 | 57,15 | 3,14 → 3,15 |
| Load project float version | 23,25 | 15,85 | 8,06 → 8,08 |

Los tiempos absolutos dependen del equipo, la carga, el tipo de imagen y el disco. Las variaciones en rutas sin cambios muestran el ruido del entorno; no se atribuyen a estas optimizaciones. La máscara de 3.000 aristas con pinceladas y suavizado apenas cambia en esta pasada, mientras que la de 30.000 aristas sí se beneficia claramente. No se promete esa aceleración para todas las máscaras.

El escenario de contaminación lumínica mostró variación entre pasadas. Una comprobación aislada adicional con tres pares de ejecuciones dio medianas de 22,26–22,80 ms antes y 19,82–20,11 ms después, con el mismo resultado. Los datos completos, mínimos, máximos y hashes están en `before-final.json` (archivo histórico excluido), `after-final.json` (archivo histórico excluido) y pollution-before/after-1/2/3.json.

## Conservación de calidad y comprobaciones

- **23 resultados comparados conservan el SHA-256 completo**, incluyendo RGB float, cobertura de máscaras, salida TIFF, fotometría y resultados geométricos. El archivo ZIP de proyecto no se compara byte a byte porque contiene fechas de archivo y documento distintas entre procesos; los píxeles RGB recuperados sí coinciden exactamente.
- Tres pruebas nuevas de equivalencia comparan bits individuales contra implementaciones anteriores conservadas como referencias: 256 niveles de entrada, imágenes pequeñas y degeneradas, recorte, HDR/valores negativos, curvas y balances, presencia, composición regional, autointersecciones, huecos, pinceladas, inversión, suavizado y cancelación.
- **16 casos de prueba dirigidos pasan:** equivalencia (3), revelado, vegetación y cielo encerrado, contaminación lumínica, ruido estelar, rendimiento de Timelapse, precisión TIFF, apilado regional (3), fotometría/máscaras, modos Timelapse, alineación y PNG de extremo a extremo.
- Compilación Release de los componentes afectados y pruebas: correcta, sin advertencias ni errores. No se ejecuta toda la solución ni se cambia ninguna referencia numérica o tolerancia anterior.
- Diff revisado frente a copias previas. No se ha modificado el instalador, dependencias, configuración de compilación ni datos originales.

## Hallazgos que conviene preservar

El apilador estadístico ya trabaja por pasadas con memoria independiente del número de tomas; alterar el orden de sus sumas podría cambiar resultados. La dilatación temporal ya usa máximos deslizantes separables; los desenfoques de presencia usan sumas deslizantes. La aplicación ya dispone de cachés acotadas para vistas previas, RAW reducido y fotogramas preparados en exportación. El formato de proyecto escribe los float por bloques de 64 KiB con compresión rápida, evitando un segundo búfer del tamaño de toda la imagen.

## Siguientes oportunidades, aún sin aplicar

| Prioridad | Área | Observación y condición para intervenir |
| --- | --- | --- |
| Alta | Relecturas en apilado estadístico y ruido estelar | FramePipeline admite como máximo 128 MiB de imágenes preparadas en memoria. A gran resolución puede no caber una sola toma, y las pasadas vuelven a decodificar. Reutilizar la caché temporal de disco ya existente en rutas de apilado requiere medir con RAW grandes y SSD/HDD, porque añade escrituras y consume espacio temporal. |
| Alta | Modelos de contaminación por fotografía | SequenceRenderer conserva el último modelo individual; las pasadas sobre distintas tomas pueden reconstruirlo. Una caché acotada necesita contabilizar las máscaras a resolución completa para no disparar la RAM. |
| Media | Redibujado del editor | La vista de 2.000 píxeles conserva calidad, pero crea búferes grandes al retocar. Reutilizar búferes o un WriteableBitmap puede reducir GC; debe medirse con una sesión real de pincel y comprobarse su ciclo de vida. |
| Media | Catálogos y correspondencias de estrellas | Revisar asignaciones de selección de vecinos y catálogos si un perfil con secuencias reales los sitúa entre los costes dominantes. En el banco son pequeños frente al revelado y al ruido. |
| Media | Fotometría de Timelapse | Selección de la mediana en lugar de ordenar todas las muestras es una posibilidad, con tratamiento idéntico de empates y valores no finitos. El banco no la sitúa como prioridad principal. |
| Baja | Búferes temporales y SIMD adicionales | Pooling o vectorización pueden ayudar en rutas concretas, pero hay que medir retención de memoria y conservar el orden aritmético. No se modifican globalmente por suposición. |

No hay muestras RAW en el repositorio usadas por este banco. No se ha medido una secuencia de cámara de 24–46 MP, memoria máxima del proceso ni codificación H.264 de un vídeo largo. La detección temporal del banco usa una escena estática sin trazas nuevas y el relleno una escena estelar; sus cifras no caracterizan la peor carga de trabajo. Las verificaciones existentes de esos algoritmos y las de alineación ayudan a conservar comportamiento, pero no sustituyen esos perfiles reales.

## Referencias técnicas consultadas

- [Kent State University: Polygon Filling, tablas de aristas y aristas activas](https://www.cs.kent.edu/~farrell/cg02/lectures/cg06-6.pdf). Se aplica la selección de aristas activas, conservando el cálculo original de cada intersección.
- [Microsoft: Large Object Heap en Windows](https://learn.microsoft.com/en-us/dotnet/standard/garbage-collection/large-object-heap). Contexto sobre el coste de crear y recoger arrays grandes; motiva reducir copias privadas y perfilar antes de introducir pools.

## Reproducción

Para repetir la comparación, prepara por separado las bibliotecas que vas a evaluar:

1. Compila el banco con dotnet build y --artifacts-path en una carpeta aislada.
2. Guarda una copia completa del resultado antes de modificar las bibliotecas.
3. Ejecuta PerformanceAudit.dll con la ruta de salida JSON como primer argumento. Puedes añadir un fragmento del nombre del escenario como segundo argumento para limitar la medición.
4. Si quieres repetir la pasada estable, establece DOTNET_TieredCompilation=0 solo en ese proceso.

Conserva las referencias anteriores de las pruebas: no deben regenerarse a partir de la implementación nueva que se está evaluando.

El banco escribe sus imágenes de ensayo únicamente en artifacts/performance-review/fixtures. El ejecutable de usuario se ha actualizado con todas sus DLL y recursos en src/StarTrailStudio.App/bin/Release/net10.0-windows/StarTrailStudio.exe. Se han verificado los hashes de 107 archivos.
