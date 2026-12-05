# StarTrail Studio — Guía de usuario

**Versión 0.1.0**

Con StarTrail Studio puedes reunir las fotos de una noche en una imagen de rastros de estrellas o convertirlas en un timelapse. También puedes quitar pasos de aviones y satélites, corregir pequeños desplazamientos de cámara y mejorar el cielo. Todo se procesa en tu equipo; las fotos originales se quedan como están.

## 1. Instalación, actualización y desinstalación

Para usar StarTrail Studio necesitas Windows 11 de 64 bits. El instalador incluye .NET y puedes trabajar sin conexión, siempre que tengas las fotos en un disco accesible.

Si es tu primera prueba, empieza con unas pocas tomas. Ya habrá tiempo de cargar toda la noche cuando conozcas el programa. Deja espacio libre para los resultados: una secuencia de cientos de TIFF ocupa bastante más que un MP4.

### Instalar y abrir la guía

1. Ejecuta **StarTrailStudio-0.1.0-Setup.exe**.
2. Elige español o inglés y acepta la solicitud de permisos de Windows.
3. Elige la carpeta de instalación. Si quieres, crea un acceso directo en el escritorio y registra los proyectos **.stproj** en **Abrir con**. Esa asociación no cambia una aplicación predeterminada que ya hayas elegido en Windows.

Para abrir la guía, usa el acceso del menú Inicio, **Ayuda → Abrir guía de usuario** o **F1**. Desde la aplicación se abre el idioma de la interfaz; desde el menú Inicio, el elegido al instalar. Puedes leerla sin conexión e imprimir la página abierta o guardarla como PDF desde el navegador. Si la copias a otro equipo, lleva la carpeta completa para conservar las imágenes y los enlaces.

- **Actualizar:** guarda una copia de tus proyectos, cierra StarTrail Studio y ejecuta el nuevo instalador en la misma ubicación.
- **Desinstalar:** ve a **Configuración de Windows → Aplicaciones → Aplicaciones instaladas**. Tus fotos, proyectos, exportaciones y datos personales no se eliminan.

Antes de cargar una noche completa, ten en cuenta la resolución de tus fotos y los efectos que vas a usar: ambos influyen en la memoria necesaria. Como punto de partida, utiliza 16 GB de RAM; 32 GB ofrecen más margen con fotografías de unos 46 MP. También necesitarás espacio libre para resultados, secuencias y archivos temporales. Por eso no hay un número de fotos que pueda garantizarse para todos los equipos.

## 2. Primer apilado en seis pasos

Si todavía no tienes claro qué ajustes necesitas, haz primero un apilado sin efectos. Te servirá para ver qué merece la pena corregir. Después cambia una cosa cada vez; así sabrás si ha ayudado.

### Tu primera imagen, paso a paso

#### Prepara tu secuencia

Prepara una secuencia consecutiva del mismo encuadre. Puedes usar NEF de Nikon, RAF de Fujifilm, ARW/SRF/SR2 de Sony y CRW/CR2/CR3 de Canon directamente, además de JPG, PNG o TIFF; mantén dimensiones y ajustes coherentes.

![Fotografía individual · Muestra original](manual-assets/example-frame.jpg)

#### Añade las fotografías

Pulsa **Añadir imágenes** o **Añadir carpeta**, o arrastra archivos o carpetas al panel **Fotogramas**.

![Añadir imágenes o Añadir carpeta.](manual-assets/import-frames.es.jpg)

#### Revisa la selección

Revisa las imágenes y desmarca las que no quieras incluir. Comprueba que todas las incluidas tienen el mismo tamaño.

![Revisa las imágenes y desmarca las que no quieras incluir.](manual-assets/import-frames.es.jpg)

#### Apila sin efectos

En **Trails**, deja los efectos desactivados y pulsa **Apilar**. Así obtienes primero un resultado de referencia con el modo **Aclarar**.

![Resultado de Aclarar. Selecciona Imagen final para revisar el apilado.](manual-assets/stack-result.es.jpg)

#### Exporta la imagen

Pulsa **Exportar**, elige carpeta, nombre y formato, y guarda la imagen final.

![Exportar guarda una imagen independiente.](manual-assets/export.es.jpg)

#### Guarda el proyecto

Usa **Archivo → Guardar** para conservar las referencias a las fotos, las selecciones y los ajustes en un proyecto `.stproj`.

![Archivo → Guardar conserva el proyecto.](manual-assets/file-menu.es.jpg)

> **Originales siempre a salvo**
>
> Al terminar, conserva tanto la imagen exportada como el proyecto: la primera te servirá para compartir el resultado, mientras que el proyecto permite seguir trabajando. En él quedan todas las versiones terminadas del apilado, a resolución y precisión originales, junto con sus ajustes. Guarda también las fotografías originales, que siguen siendo archivos externos.

### ¿Por dónde empiezo?

| Quiero conseguir… | Empezar por… | Comprobar… |
| --- | --- | --- |
| Una fotografía de arcos estelares | **Trails**, **Cielo** en **Aclarar** y efectos desactivados | Continuidad de las trazas y luces pasajeras. |
| Arcos sobre un paisaje más limpio | **Cielo** en **Aclarar** y **Suelo** en **Promedio con rechazo** | Máscara del horizonte y detalle del terreno. |
| Arcos sobre mi toma favorita del paisaje | **Cielo** en **Aclarar** y **Suelo** en **Sin apilar** | Nombre de la referencia antes de **Apilar**. |
| Estrellas con cabeza brillante y cola suave | **Modo cometa** sobre un apilado de referencia | Longitud aparente y sentido del desvanecimiento. |
| Un vídeo con movimiento natural | **Timelapse** en **Normal** | Orden, duración, encuadre y parpadeo. |
| Un vídeo donde crecen o se desplazan las trazas | **Timelapse** en **Acumulativo** o **Trazas móviles** | Crecimiento o desaparición de las aportaciones antiguas. |
| Revelar una sola foto | Dejar una original incluida, ajustar y **Exportar** | Que no esté seleccionada una versión final anterior. |

## 3. Pantalla, idioma y tema

La ventana tiene tres zonas: las fotos a la izquierda, el visor en el centro y las herramientas a la derecha. La barra inferior te dice qué está haciendo el programa y permite cancelar una operación.

Hay dos formas de trabajar:

- **Trails** reúne el recorrido de las estrellas en una fotografía.
- **Timelapse** convierte las tomas en un vídeo. Puedes mostrar el movimiento de las estrellas o animar el crecimiento de sus trazas.

Ambos módulos usan las mismas fotos y las mismas decisiones de limpieza. Sus ajustes de reconstrucción y contaminación lumínica son independientes; la máscara de cielo para reconstrucción es compartida.

En la lista de fotos, la **casilla** decide si una toma participa en el cálculo. Hacer clic en su **fila** decide cuál ves y editas. Antes de revelar, fíjate también en si tienes seleccionada una original o una **Imagen final**.

### Orientarte en la ventana

Piensa en la ventana como un recorrido de izquierda a derecha: eliges el material en **Fotogramas**, examinas la imagen o el vídeo en el centro y decides cómo procesarlo en las herramientas de la derecha. Puedes arrastrar los separadores verticales para dar más espacio a la lista, al visor o a los ajustes.

La parte superior reúne los menús, el nombre del proyecto y una barra con los accesos para añadir imágenes o carpetas, los controles de visualización y los botones **Trails** y **Timelapse**. El módulo activo queda resaltado. Cambiar de módulo permite trabajar con las mismas originales para otro tipo de resultado; no crea un proyecto nuevo ni descarta las versiones que ya has apilado.

| Zona | Para qué la utilizarás | Qué cambia según el módulo |
| --- | --- | --- |
| **Fotogramas**, a la izquierda | Revisar las originales, decidir cuáles entran al procesado y recuperar versiones terminadas | La lista es compartida. Elegir una fila no equivale a elegir la posición del vídeo. |
| Visor, en el centro | Examinar una foto, un apilado, una máscara o la previsualización del vídeo | Trails ofrece la revisión fotográfica; Timelapse añade reproducción y recorrido por sus fotogramas de salida. |
| Herramientas, a la derecha | Preparar los ajustes del módulo activo | Trails organiza el revelado y el apilado de una imagen; Timelapse organiza la secuencia, la animación y la salida de vídeo. |
| Barra inferior | Saber qué está haciendo la aplicación, consultar el progreso y cancelar | El mensaje corresponde a la operación en curso, aunque estés mirando otra foto. |

### Fotogramas: originales, selección y resultados

En **Fotogramas** aparecen las fotos importadas, con su nombre y una casilla de inclusión. La cabecera muestra el número de originales y un resumen de sus dimensiones; si las incluidas tienen tamaños incompatibles, aparece un aviso. Tras detectar trazas, las filas muestran también el contador **↗** y distintivos por tipo. Esos números ayudan a localizar fotos que requieren revisión, pero no indican cuántos fotogramas tendrá el vídeo.

Haz clic en el nombre de una original para convertirla en la foto activa. En Trails se carga en el visor y sus ajustes de revelado pasan a los controles de la derecha; en Limpieza de trazas también aparecen sus candidatos. La casilla funciona por separado: puedes mirar una foto desmarcada sin volver a incluirla en el cálculo.

Cada apilado terminado añade al final de la lista una fila **Imagen final 1**, **Imagen final 2**, etc. No tienen casilla porque son resultados, no nuevas entradas de la secuencia. Selecciona una para ver esa versión, ajustar su propio revelado o exportarla. Si después cambias las opciones de apilado, esa versión conserva el resultado anterior hasta que crees otra con **Apilar**.

Por ejemplo, puedes dejar todas las originales incluidas, seleccionar una para revisar un avión y pasar después a **Imagen final 1** para valorar el conjunto. En ningún momento necesitas desmarcar las demás fotos para cambiar lo que estás mirando. El [capítulo de importación](manual-pages/import.es.html) explica cómo añadir o retirar entradas y trabajar con varias filas.

### Qué muestra el visor en cada momento

El visor no siempre muestra el resultado de los ajustes que acabas de elegir. Antes de interpretar la imagen, comprueba el módulo activo y la procedencia de la vista:

| Situación | Qué estás viendo | Cómo actualizarlo o revisarlo |
| --- | --- | --- |
| Una original seleccionada en Trails | La foto activa con su revelado y las opciones de visualización de limpieza que estén habilitadas | Cambia de fila para mirar otra toma. Oculta las máscaras para juzgar la fotografía. |
| Un apilado en marcha | Una vista de progreso cuando el cálculo llega a la combinación de tomas | Espera a que termine antes de valorar la nueva versión. |
| Una **Imagen final** seleccionada | El resultado guardado de esa versión, con su revelado posterior | Para aplicar otros métodos o efectos, vuelve a apilar y selecciona la versión nueva. |
| Edición de una máscara | La foto de referencia con la selección superpuesta y sus herramientas de edición | Retoca la selección y acepta o descarta antes de continuar con el ajuste. |
| Timelapse sin previsualización generada | La imagen disponible como referencia, que puede ser una original o un resultado de Trails | Pulsa **Previsualizar** para calcular la animación. Una imagen en el centro no significa que el vídeo ya esté generado. |
| Timelapse con previsualización generada | El fotograma de salida situado en la posición actual de la previsualización | Usa reproducción, avance o la barra de posición; si cambias ajustes, genera de nuevo la vista. |

Una vez generada la previsualización de Timelapse, hacer clic en otra original cambia la foto activa para los controles por foto, pero no sustituye el fotograma de vídeo visible por esa original. Para inspeccionarla como fotografía, vuelve a **Trails**. Esta diferencia permite revisar el vídeo sin confundir la selección de sus entradas con la posición de reproducción.

En Trails, los controles de zoom de la barra superior sirven para revisar la imagen y sus máscaras; la [guía del visor](manual-pages/viewer.es.html) explica cómo pasar al 100 % y desplazarte por ella. La previsualización de Timelapse se ajusta al espacio disponible y se examina con sus controles de reproducción. Cambiar el zoom fotográfico o la luminosidad del fondo del visor no modifica el encuadre ni el brillo exportados.

### Las herramientas de Trails

El panel derecho de Trails reúne lo que necesitas para preparar una fotografía de rastros. Sus bloques se pueden plegar para dejar a la vista solo los que estés utilizando. Encontrarás los siguientes, en este orden:

| Bloque | Para qué sirve | Qué conviene mirar antes de usarlo |
| --- | --- | --- |
| **Histograma RGB** | Valorar cómo se distribuyen luces, sombras y color en la imagen mostrada | Oculta las máscaras si quieres evaluar la foto. |
| **Revelado · Básicos** | Ajustar luz, color y detalle en **Imagen completa**, **Cielo** o **Suelo** | Comprueba si has seleccionado una original o una **Imagen final**: cada una conserva su revelado. |
| **Apilado** | Elegir métodos para cielo y suelo, preparar la máscara y la referencia, y configurar alineación, recorte, orden y guardado acumulativo | Estos valores preparan el siguiente apilado; no reemplazan una versión ya terminada. |
| **Reducción de ruido del cielo** | Combinar vecinas alineando estrellas antes de formar las trazas | Requiere una máscara revisada y es una función de Trails. |
| **Contaminación lumínica** | Corregir el fondo del cielo y su dominante de color en la original activa | Revisa la foto y el estado del enlace antes de compartir valores y máscara con las incluidas. |
| **Relleno de trazas** | Elegir cómo intentar unir discontinuidades y comparar lo reconstruido | Valora antes una versión sin relleno para distinguir lo observado de lo añadido. |
| **Modo cometa** | Dar forma a las trazas mediante su desvanecimiento | En Cielo debe estar elegido **Aclarar**. |
| **Limpieza de trazas** | Detectar candidatos, elegir cuáles corregir y revisar la foto activa antes de aplicar la limpieza | Detectar, mostrar máscaras y aplicar la corrección son decisiones distintas. |

Los botones **Apilar**, **Exportar** y **Cancelar** permanecen al pie del panel, fuera del área de ajustes que se desplaza. **Apilar** calcula otra versión con las originales incluidas; **Exportar** guarda la versión seleccionada cuando hay una **Imagen final** activa. Si estás preparando un nuevo resultado a partir de las originales, revisa el [flujo de exportación](manual-pages/export.es.html) para saber qué se calculará.

Algunos ajustes tienen un efecto visible inmediato, como el revelado de la imagen activa. Otros, como el método de apilado o el cometa, necesitan que pulses **Apilar**. Si cambias un efecto y la imagen parece no variar, comprueba primero si estás mirando una versión anterior.

### Las herramientas de Timelapse

Al pasar a Timelapse, el panel derecho se organiza alrededor del vídeo que vas a producir. No necesitas apilar antes una imagen en Trails: el vídeo se calcula a partir de las originales incluidas y del intervalo que elijas.

| Bloque | Qué decides aquí | Cuándo lo utilizarás |
| --- | --- | --- |
| **Secuencia y animación** | Modo Normal, Acumulativo o Trazas móviles; primera y última toma, salto, orden y tiempos de la animación | Para decidir qué parte de la noche mostrar y cómo se construyen las trazas. Los tiempos de crecimiento, inicio y pausa se habilitan según el modo. |
| **Formato y encuadre** | FPS, resolución y recorte fijo | Para preparar la duración y el formato de salida sin alterar las originales. |
| **Trazas y reconstrucción** | Ventana móvil, cometa, máscara, apilado mejorado y relleno | Para los modos que combinan tomas; estas herramientas no forman arcos en Normal. |
| **Exposición y parpadeo** | Exposición del vídeo, uso del revelado de las fotos, reducción de parpadeo y contaminación lumínica | Para ajustar el aspecto y la continuidad de brillo de la secuencia. |

Debajo de la imagen están el resumen de fotogramas y duración, la indicación de si la vista está actualizada y los controles para ir al principio, retroceder, reproducir o pausar y avanzar. **Fotograma (desde 0)** permite elegir una posición concreta. **Inicio**, **25 %**, **50 %**, **75 %** y **Final** llevan a puntos del crecimiento; para ver también la presentación y la pausa, recorre la reproducción completa.

Al pie del panel derecho tienes **Previsualizar**, **Exportar MP4…** y **Exportar secuencia…**, con el formato de imágenes de esta última. Generar una previsualización permite probar ajustes, pero no guarda el vídeo definitivo. También puedes exportar directamente sin previsualizar antes. Encontrarás ejemplos completos en la [guía de secuencia y animación](manual-pages/timelapse-sequence.es.html).

### Qué se comparte al cambiar de módulo

Las fotos incluidas y las decisiones de limpieza de aviones, satélites, meteoros y estrellas son comunes a ambos módulos. Por eso, si quieres cambiar qué candidato se corrige en el vídeo, vuelve a **Trails → Limpieza de trazas**, revisa la selección y regenera después Timelapse.

Los ajustes de apilado, relleno, cometa y contaminación lumínica de cada módulo se preparan por separado. La máscara común de cielo sirve para delimitar los efectos de apilado y reconstrucción; las máscaras por foto de revelado y contaminación tienen sus propias funciones. El revelado de las originales solo entra en Timelapse si activas **Aplicar revelado de las fotos**, y el revelado de una **Imagen final** no se convierte en un ajuste del vídeo.

Para trabajar con tranquilidad, sigue siempre el mismo recorrido: selecciona qué quieres revisar, ajusta la herramienta adecuada y actualiza el resultado con **Apilar** o **Previsualizar** cuando haga falta. Finalmente, exporta la salida y guarda el proyecto para conservar las decisiones.

### Qué encontrarás en cada menú

- **Archivo:** proyectos, importación y exportación. **Salir** cierra la aplicación con la misma confirmación de cambios sin guardar que el botón de cierre de la ventana.
- **Editar:** **Deshacer** para retroceder en los cambios del proyecto o en la máscara que estés editando.
- **Procesar:** separa las acciones en dos submenús. **Trails** permite detectar trazas y **Apilar**; **Timelapse** permite **Generar previsualización**, **Exportar MP4…** y **Exportar secuencia** en PNG, JPEG o TIFF. Solo están disponibles las acciones del módulo activo que pueden realizarse con las fotos y ajustes actuales; MP4 requiere 1080p o 4K. **Cancelar** detiene el proceso en curso. **F5** apila en Trails o genera la previsualización en Timelapse.
- **Ver:** cambiar entre **Trails** y **Timelapse** desde **Módulo**, ajustar la ampliación desde **Zoom**, elegir tema e idioma. El zoom se habilita cuando hay una imagen visible.
- **Ayuda:** **Abrir guía de usuario**, también con **F1**, y **Acerca de…** para consultar versión y autor. La guía se abre directamente en el idioma de la interfaz.

### Idioma, tema y estado de las herramientas

El **punto de estado** junto a una herramienta te ayuda a saber si tiene ajustes en uso:

- Con el color de acento, la configuración está activa.
- En gris, hay ajustes modificados, pero su aplicación está desactivada.

Deja el cursor encima si necesitas más información. Plegar una sección solo la oculta; sus efectos pueden seguir activos.

Si una herramienta está bloqueada durante el procesado, espera a que termine la operación o detenla desde la barra inferior o **Procesar → Cancelar**. En esa misma barra puedes consultar el tiempo transcurrido.

Puedes adaptar el aspecto de la ventana desde **Ver → Tema**, donde encontrarás claro, oscuro y sistema, y elegir español o inglés en **Ver → Idioma**. La aplicación arranca en español y tema oscuro; estas preferencias visuales no se guardan en el proyecto.

Un trabajo nuevo aparece como **Proyecto sin título** o **Untitled project** hasta que lo guardas, momento en el que adopta el nombre del archivo. Para consultar la descripción del programa, su versión y el autor, abre **Ayuda → Acerca de…**.

## 4. Importar y seleccionar fotografías

Una secuencia es una serie de fotos que se van a procesar juntas. Para unos rastros regulares, conviene que las tomas sean consecutivas, tengan el mismo tamaño y mantengan el encuadre.

Antes de apilar:

1. Añade la secuencia completa con **Añadir imágenes**, **Añadir carpeta** o arrastrándola al panel **Fotogramas**.
2. Mira algunas fotos del principio y del final. Si has importado varios lotes, revisa también dónde se unen.
3. Desmarca las tomas movidas o con una iluminación que no quieras sumar. Prueba antes de quitarlas: excluir una foto también puede dejar un hueco en la traza de una estrella.

Puedes conservar una foto del paisaje aunque no quieras sumarla a las trazas. Más adelante podrás elegirla como referencia con **Sin apilar**.

### Seleccionar, incluir y trabajar con varias filas

En la lista hay dos decisiones independientes: qué foto está activa y qué fotos participan en el trabajo. Esta distinción resulta especialmente útil cuando revisas una secuencia larga:

| Acción en Fotogramas | Qué decides | Ejemplo de uso |
| --- | --- | --- |
| Clic en una fila | La foto o versión activa que vas a revisar | Mirar una original con un avión o volver a un apilado terminado. |
| Marcar o desmarcar su casilla | Si esa original se incluye en los siguientes cálculos | Apartar una toma movida sin retirarla del proyecto. |
| <kbd>Ctrl</kbd> + clic en varias filas | Una selección de filas separadas | Elegir varias entradas para retirarlas con el menú contextual. |
| <kbd>Mayús</kbd> + clic | Una selección de filas consecutivas | Seleccionar un tramo de la lista sin ir foto por foto. |

Cuando seleccionas varias originales, la última incorporada a la selección pasa a ser la activa para los controles por foto. Las demás filas resaltadas siguen formando parte de la selección, pero eso no limita el apilado a ellas: se procesan las originales con la casilla marcada. Haz un clic simple si quieres volver a trabajar con una única fila seleccionada.

El enlace de **Revelado** o **Contaminación lumínica** tampoco utiliza el resaltado como lista de destinos: comparte los ajustes de la original activa con las otras originales incluidas mediante sus casillas. Revisa esas casillas antes de activar el enlace, aunque solo veas una fila resaltada. Las **Imágenes finales** quedan fuera de esa sincronización.

En Timelapse, las casillas son solo la primera selección. Después se aplican el intervalo, el salto y, cuando corresponde, la exclusión de extremos usados como referencias de limpieza. Por eso la cantidad de originales que aparece en Fotogramas puede ser distinta del número de salidas del vídeo.

### Formatos, orden y selección de fotos

Puedes importar varios archivos a la vez en JPG/JPEG, PNG, TIFF/TIF, NEF de Nikon, RAF de Fujifilm, ARW/SRF/SR2 de Sony y CRW/CR2/CR3 de Canon. En Sony y Canon, la compatibilidad depende de que la versión incluida de LibRaw admita la cámara y su codificación. Si trabajas con otros RAW, HEIC o XISF, conviértelos antes a uno de los formatos compatibles.

Al importar, el programa omite las rutas que ya estaban añadidas y ordena cada lote por nombre/ruta. Los lotes posteriores se colocan a continuación, por lo que conviene importar la secuencia completa de una vez y usar nombres numerados con ceros iniciales. Esto ayuda a conservar el orden temporal, ya que la lista no permite reordenar las fotos arrastrándolas.

Puedes **desmarcar** una foto para dejarla fuera del cálculo y conservarla en el proyecto. Para quitar su referencia del proyecto:

1. Selecciona una o varias filas con <kbd>Ctrl</kbd> o <kbd>Mayús</kbd>.
2. Haz clic derecho y elige **Eliminar de la pila**.
3. Vuelve a apilar si quieres un resultado con la lista nueva.

Ni esta acción ni desmarcar borran archivos del disco. Las versiones finales ya terminadas también se conservan. Si quieres recuperar una entrada eliminada, impórtala otra vez.

Mientras termina la importación o la detección, puedes seguir mirando las fotos que ya se han cargado. Aprovecha para comprobar si hay errores de lectura o tamaños distintos: las fotos que no se puedan leer no se procesarán, y tendrás que excluir las de dimensiones incompatibles porque el programa no las redimensiona para apilar.

Si has iniciado la detección, verás que el contador de trazas agrupa los candidatos por tipo. Espera a que termine la validación temporal antes de tomar esas cifras como definitivas.

Cuando quieras empezar otra secuencia, guarda los cambios que te interesen y crea un proyecto nuevo. Si el trabajo actual contiene imágenes, el programa te pedirá confirmación antes de vaciarlo.

## 5. Visor y datos fotográficos

El visor sirve tanto para encuadrar como para revisar el detalle. Cada escala responde a una pregunta distinta:

- Con **Ajustar**, mira la composición, el reparto entre cielo y suelo y la longitud de los arcos.
- Al **100 %**, busca estrellas dobles, huecos, halos y restos de aviones. Revisa también las ramas y el horizonte si has usado una máscara.
- Por encima del 100 %, puedes localizar mejor un defecto, pero la ampliación no añade detalle a la foto.

Para comparar versiones, alterna entre sus filas y mira la misma zona a una escala parecida. Oculta las máscaras para juzgar el color. Si estás viendo un apilado en marcha, espera a que termine antes de decidir si el resultado te convence.

### Distinguir la vista de los ajustes del resultado

Acercar la imagen no recorta la exportación: solo permite examinarla con más detalle. Del mismo modo, cambiar la luminosidad del fondo del visor afecta al entorno que rodea la foto, no a su exposición. Si quieres cambiar el encuadre o el brillo de la salida, utiliza las herramientas de recorte o revelado correspondientes.

Las máscaras de color son otra ayuda de revisión. Puedes ocultarlas para comprobar una corrección sin superposición, pero ocultar una máscara no desactiva el efecto que utiliza su selección. Para decidir si una traza se elimina, cambia su casilla y el estado de **Aplicar corrección al apilar y exportar**; para cambiar dónde actúa un ajuste de cielo, edita su máscara.

Mientras editas una selección, la barra sobre la imagen reúne las herramientas de dibujo y las acciones para aceptar o descartar. En ese momento estás delimitando una zona, por lo que conviene terminar esa edición antes de continuar ajustando la imagen. El color superpuesto indica la selección; no es una dominante que vaya a aparecer en el archivo exportado.

### Revisar una foto y revisar un vídeo

Para buscar defectos pequeños, usa **Trails**: selecciona la original o la versión final y amplía al 100 %. En **Timelapse**, la vista generada sirve sobre todo para valorar movimiento, ritmo, continuidad de las trazas y cambios de brillo. La posición del vídeo se elige con los controles bajo la imagen, no seleccionando una original en Fotogramas.

Si cambias una foto o un ajuste después de previsualizar, puede seguir visible un fotograma del cálculo anterior. Comprueba el aviso de vigencia y pulsa **Previsualizar** otra vez antes de juzgar el cambio. Tampoco des por terminado el vídeo a partir de una sola imagen pausada: recorre varios puntos y reproduce la secuencia completa.

### Zoom y datos de la toma

Para elegir la escala, usa **Ampliar**, **Reducir**, **100 %** y **Ajustar** en la barra del visor o en **Ver → Zoom**. El zoom abarca del 1 % al 800 %, con pasos de 25 puntos porcentuales.

También puedes trabajar directamente sobre la imagen: un clic pasa a tamaño real, arrastrar permite desplazarte y un doble clic devuelve la vista ajustada. Si prefieres el teclado, enfoca el visor y pulsa <kbd>Intro</kbd> o <kbd>Espacio</kbd> para alternar entre ambas escalas. Las barras de desplazamiento ayudan a recorrer la imagen ampliada; el control de luminosidad del fondo solo cambia el entorno del visor, sin alterar la foto.

Al ampliar una fotografía se carga su resolución original. Durante un apilado se muestran vistas reducidas de progreso; al terminar, el 100 % utiliza el resultado completo. El ajuste no amplía imágenes pequeñas por encima del 100 %.

Debajo del visor encontrarás fecha de captura, exposición, ISO, apertura, focal, balance de blancos disponible y zoom. Cuando aparece «—», el archivo no proporciona ese dato. Al seleccionar un apilado final solo se muestra el zoom, porque el resultado reúne varias tomas.

En los datos de color se distingue el balance de captura de los ajustes XMP de revelado incrustados. Si el XMP contiene temperatura y matiz, se muestran esos valores; cuando los ajustes son relativos, no se presentan como Kelvin. Para los RAW, el bloque **Revelado** indica además si la temperatura procede de la cámara o se ha estimado a partir del balance de captura. Esta lectura se limita a la información incrustada: no se leen archivos XMP separados.

## 6. Revelado básico e histograma RGB

### Revelar una foto o terminar un apilado

El **revelado** reúne los ajustes de luz, color y detalle. Puedes usarlos en dos momentos:

- En las **originales**, para preparar lo que entra al apilado; por ejemplo, corregir una dominante entre fotos. Después tendrás que volver a apilar.
- En una **Imagen final**, para darle el acabado que te guste sin repetir el cálculo.

Si una estrella ya estaba saturada en la toma, bajar exposición no recuperará el color que se perdió.

| Objetivo visual | Qué probar y en qué orden | Señal de exceso |
| --- | --- | --- |
| Un cielo menos naranja o verdoso | **Como se ha tomado** como referencia; después temperatura y matiz, o cuentagotas sobre una zona neutra real | Estrellas y paisaje adquieren la dominante contraria. Un fondo contaminado no es necesariamente neutro. |
| **Aclarar** una foto oscura | **Exposición**; después **Sombras** para abrir el terreno o elige **Suelo** para limitar el cambio | Estrellas recortadas o ruido muy visible en las sombras. |
| Mantener estrellas brillantes y recuperar el horizonte | Baja **Altas luces** y ajusta **Blancos** antes de aumentar contraste | Estrellas apagadas o halos alrededor de luces. |
| Un cielo profundo sin perder estrellas débiles | Ajusta **Negros** con moderación y vigila histograma y detalle al 100 % | Zonas negras sin transición y desaparición de señal débil. |
| Destacar detalle o bruma | **Textura** para detalle fino, **Claridad** para contraste local y **Borrar neblina** para bruma | Grano, bordes duros y halos cerca del horizonte. |
| Color más expresivo | Prueba **Intensidad** antes de elevar mucho **Saturación** | Colores planos, irreales o recortados. |
| Una interpretación monocroma | Elige perfil **Monocromo** o **Blanco y negro**; después ajusta contraste y extremos | Pérdida de separación entre cielo y terreno. |

Prueba los perfiles antes de afinar el color, porque cambian el punto de partida. **Tono automático** sirve para explorar una propuesta, especialmente si la imagen está muy oscura; evalúala y ajusta manualmente. Para volver a unos valores conocidos, restablece la zona activa y mira también los ajustes de las otras dos zonas.

### Aclarar el suelo sin tocar el cielo

Si el terreno necesita más luz y el cielo ya está bien, selecciona **Suelo** y aumenta exposición o sombras ahí. Si el cielo necesita otro balance o más contraste, selecciona **Cielo**. **Imagen completa** proporciona el ajuste común: los ajustes regionales se aplican después, de modo que un cambio global sigue afectando a ambas zonas.

Revisa la máscara antes de compensar su error con los deslizadores. Una franja clara sobre los árboles suele requerir retocar selección o suavizado, no bajar la exposición de toda la foto. Usa poco suavizado en bordes definidos y una transición suficiente para que no se vea una unión artificial.

### Llevar los ajustes a otras fotos

El **enlace** copia los ajustes a las fotos marcadas y mantiene sincronizados los cambios siguientes. Para usarlo:

1. Prepara una foto que represente bien la serie.
2. Elige **Imagen completa**, **Cielo** o **Suelo**.
3. Marca las fotos de destino y activa el icono de enlace.
4. Mira otra toma del principio y del final para comprobar cómo ha quedado.
5. Desactiva el enlace antes de retocar una foto por separado; si lo dejas encendido, cambiarán también las demás.

Un **preset** es un conjunto de ajustes guardado con un nombre. Sirve para repetir un revelado en otro proyecto sin mover otra vez todos los controles. Se aplica a la zona activa; revisa la máscara si el encuadre es distinto. Para aplicarlo, elige su nombre y pulsa **Aplicar**: seleccionarlo en la lista no cambia todavía la foto.

### Dónde están los controles

**Histograma RGB** y **Revelado · Básicos** están al principio de **Trails**. Se abren desplegados; pulsa sus cabeceras para plegarlos. Los botones de zona muestran su nombre al dejar el cursor encima. En cada fila de revelado tienes la etiqueta, la barra y un valor que puedes escribir directamente.

En **Trails → Revelado · Básicos** puedes empezar por el perfil y el balance de blancos, continuar con exposición y tonos, y terminar con detalle y color. La tabla «Para qué sirve cada control de revelado» explica las opciones de cada grupo. Si necesitas una propuesta inicial, prueba **Tono automático**; para volver a los valores neutros de la zona activa, usa **Restablecer revelado**.

Las ayudas aparecen al mantener el cursor sobre los controles. Encontrarás el icono de enlace junto a **Imagen completa**, **Cielo** y **Suelo**; úsalo como se explica en «Llevar los ajustes a otras fotos» cuando quieras compartir un revelado entre varias tomas.

Para gestionar presets en **Revelado** o **Contaminación lumínica**:

- **Aplicar:** elige un nombre y pulsa el icono **Aplicar**.
- **Guardar:** pulsa **Guardar ajustes como preset** y escribe un nombre. Si ya existe, confirma que quieres sustituirlo.
- **Eliminar:** selecciona el preset y pulsa **Eliminar**. Se retira de la biblioteca, sin cambiar las fotos.

Los presets se guardan en este equipo y pueden usarse en otros proyectos. Los de **Revelado** afectan a la zona activa y conservan el balance de captura del destino. Los de Contaminación guardan activación, intensidad, ganancia y transición, pero no la geometría de la máscara. Si hay un enlace activo, los valores se propagan también a las fotos marcadas.

El **histograma RGB** es un gráfico de la distribución de luces y sombras, con los canales rojo, verde y azul superpuestos. Sirve para ver si estás concentrando demasiados valores en negro o en blanco; los avisos señalan esos extremos. Muestra una muestra de la vista sRGB, incluidas las máscaras visibles: ocúltalas para valorar la foto.

Para localizar los píxeles recortados en la imagen seleccionada, mantén pulsado uno de los dos recuadros de la parte superior del histograma:

- **Recuadro izquierdo — sombras:** marca en **azul** los píxeles con algún canal RGB a 0.
- **Recuadro derecho — altas luces:** marca en **rojo** los píxeles con algún canal RGB a 255.

El aviso permanece visible mientras mantienes pulsado el botón del ratón. Al soltarlo, vuelve la imagen normal y se conserva el zoom. Las marcas son solo una ayuda de visualización: no modifican las fotografías, los ajustes de revelado ni la exportación. Se calculan sobre la vista previa sRGB, no sobre los valores originales del sensor.

Puedes probar los controles sin que cada movimiento vuelva a aplicar el ajuste sobre el anterior. El proyecto conserva los valores elegidos y los utiliza tanto para la vista como para la exportación de **Trails**. Si revelas una **Imagen final**, se reutiliza su apilado lineal; si cambias las originales, tendrás que volver a apilar para incorporar esos cambios. En **Timelapse**, la exposición se ajusta por separado.

Para ajustar el balance de blancos, parte de «**Como se ha tomado**» si quieres conservar el balance inicial, o elige «**Automático**» en el desplegable para que el programa analice la imagen. También puedes usar el cuentagotas sobre una zona neutra sin recorte. Tanto el cuentagotas como la varita de **Tono automático** tienen botones de icono cuyo nombre aparece al dejar el cursor encima.

La temperatura se ajusta de 2000 a 25000 K sobre una barra azul–ámbar. En RAW, la etiqueta explica de dónde sale el valor: «**Temp. cámara**» usa los Kelvin guardados por la cámara y «**Temp. estimada**» los calcula a partir de los coeficientes de balance y la matriz de color. La ayuda muestra el valor de captura. Si no hay datos fiables o estás editando el apilado final, «**Temp. relativa**» toma 6500 K como referencia.

Abrir o restablecer una foto conserva su aspecto inicial, y sincronizar Kelvin mantiene la referencia propia de cada destino. Al comparar con otro revelador, juzga el aspecto de la imagen en lugar de copiar los números: los algoritmos y perfiles son propios y sus valores no equivalen a los de Lightroom Classic.

Al abrir un RAW compatible, LibRaw lee los datos del sensor y aplica el balance de cámara, sin exposición automática. Por eso la primera lectura puede tardar varios segundos y el resultado neutro puede verse más oscuro que el JPEG de cámara. La compatibilidad depende del modelo y de la variante de compresión; prepara el apilado con fotos de las mismas dimensiones y orientación.

Tanto los RAW como los demás formatos se procesan con el motor lineal de alta precisión. La vista al 100 % y la exportación utilizan la resolución original, y TIFF permite conservar 16 bits por canal para seguir editando. No se exporta a RAW.

![Detalle de Revelado: selección de zona, presets, perfil y balance de blancos de la foto activa.](manual-assets/develop-detail.es.jpg)

### Para qué sirve cada control de revelado

Selecciona primero la foto o **Imagen final** y después **Imagen completa**, **Cielo** o **Suelo**. Arrastra la barra o escribe el valor. Compara con valores neutros; **Restablecer revelado** afecta únicamente a esa zona.

| Control | Cómo utilizarlo |
| --- | --- |
| **Perfil** | **Neutro** es un punto de partida; **Color** cambia la interpretación de color y **Monocromo** ofrece una base monocroma. Son perfiles propios, no perfiles del fabricante. |
| **Blanco y negro** | Actívalo para retirar el color en la zona activa. |
| **Balance de blancos** | **Como se ha tomado** conserva el balance inicial. **Luz de día**, **Nublado**, **Sombra**, **Tungsteno**, **Fluorescente** y **Flash** son preajustes. **Automático** estima un balance; **Personalizado** permite modificar temperatura y matiz. |
| **Cuentagotas** | Pulsa el icono y selecciona una zona gris o neutra, evitando estrellas saturadas y luces de color. Haz clic en la zona neutra para seleccionarla y cerrar el cuentagotas; <kbd>Escape</kbd> cancela. |
| **Temperatura** y matiz | **Temperatura** cambia el equilibrio azul–ámbar; matiz ajusta verde–magenta. El origen de Kelvin se indica en la etiqueta; no iguala automáticamente a otros reveladores. |
| **Tono automático** | La varita propone ajustes tonales de partida; revísalos y modifícalos. |
| **Exposición** (−5 a +5 EV) | Modifica luminosidad general; evita llevar estrellas brillantes al recorte. |
| **Contraste** | Aumenta o reduce la separación tonal. |
| **Altas luces** / **Sombras** | Ajusta las zonas claras y oscuras respectivamente. |
| **Blancos** / **Negros** | Ajusta los extremos tonales; vigila los avisos del histograma. |
| **Textura** / **Claridad** | Modifica detalle fino o contraste local; un ajuste fuerte puede acentuar ruido y halos. |
| **Borrar neblina** | Modifica contraste de la bruma; revisa el fondo y el horizonte. |
| **Intensidad** / **Saturación** | Ajusta la fuerza del color; **Intensidad** actúa de forma más selectiva. No es la intensidad de limpieza ni de reducción de ruido. |

Los controles porcentuales de contraste, tonos, detalle y color admiten −100 a +100. El histograma muestra la vista sRGB: oculta las máscaras para evaluar la fotografía. Un aviso de recorte indica acumulación en los extremos de la vista; no sustituye la revisión al 100 %.

### Imagen completa, cielo, suelo y sincronización

La selección se edita en el visor principal. Para llevar la misma máscara a todas las originales del proyecto, incluidas las desmarcadas, activa **Todas las fotos**. Si dejas esa casilla sin marcar, la selección solo se guarda en la foto activa.

Cuando el encuadre o el horizonte cambien entre tomas, puedes añadir **Detectar por foto** para obtener una máscara independiente en cada una. En ese caso, los retoques de la activa no se copian y conviene revisar las propuestas. Estas dos casillas deciden cómo se guardan las máscaras; el enlace, en cambio, sincroniza los valores de revelado entre las fotos marcadas.

Usa los tres botones con iconos de **Revelado** para elegir **Imagen completa**, **Cielo** o **Suelo**. El borde resaltado indica dónde estás trabajando y puedes consultar sus nombres dejando el cursor encima.

Cada foto conserva ajustes independientes para las tres zonas. Primero se aplica el revelado completo y después se mezclan cielo y suelo mediante la máscara compartida y su inversa, con suavizado. Si todavía no hay máscara, elegir cielo o suelo abre el editor para que puedas prepararla.

El enlace solo copia los ajustes de la zona activa; conserva las otras zonas y las máscaras. Si lo mantienes encendido, **Restablecer** también se propaga a las fotos marcadas. Los enlaces de **Revelado** y de Contaminación empiezan desactivados al abrir un proyecto.

Al editar o sincronizar las originales estás cambiando lo que entrará en el próximo apilado, así que vuelve a apilar para ver el resultado. En cambio, el revelado de la imagen final se aplica después del cálculo y puede ajustarse sin repetirlo; esa versión tampoco participa en la sincronización entre fotos. Si cambias de encuadre, revisa además la máscara, que pertenece al encuadre de referencia de la secuencia.

## 7. Proyectos y recuperación

El proyecto es el archivo de trabajo de StarTrail Studio. Guarda las decisiones que has tomado —fotos incluidas, limpieza, máscaras y ajustes— y las versiones terminadas del apilado. La imagen exportada es el archivo que podrás compartir o abrir en otro editor.

Para poder retomar el trabajo:

1. Guarda un **.stproj** después de importar las fotos.
2. Vuelve a guardar tras una revisión larga de trazas o máscaras.
3. Conserva también las fotos originales. Si llevas el proyecto a otro equipo, sus rutas deben seguir siendo accesibles.

Una **versión final** es un apilado que ya ha terminado. Puedes volver a verlo, revelar esa versión o exportarla sin repetir el cálculo. Para probar otros métodos de limpieza o apilado sí necesitarás las originales.

### Guardar, abrir y recuperar un proyecto

Usa **Archivo → Nuevo** para empezar otro trabajo, **Abrir** para recuperar un `.stproj` y **Guardar** para crear o actualizar el archivo. Si registraste la extensión al instalar, también puedes elegir StarTrail Studio en **Abrir con**.

El proyecto conserva las rutas a las imágenes, cuáles están incluidas, las detecciones revisadas, las máscaras y los ajustes de **Trails** y **Timelapse**. Como las fotografías se guardan por separado, moverlas o renombrarlas puede romper esas referencias. Conviene mantener su ubicación: la aplicación no ofrece una herramienta para reenlazarlas todas a la vez.

Cuando abras de nuevo el proyecto, podrás ver las versiones guardadas de **Trails** sin volver a apilar. La previsualización de vídeo, en cambio, se genera de nuevo cuando la necesites.

Mientras trabajas, un asterisco junto al nombre te recuerda que hay cambios sin guardar. Si intentas crear o abrir otro proyecto, o cerrar la aplicación, podrás **Guardar**, **Descartar** o **Cancelar**. Si cancelas el diálogo Guardar como, el proyecto actual también permanecerá abierto.

La **copia de recuperación** es un guardado automático para retomar el trabajo después de un cierre inesperado. Se escribe tras unos segundos sin cambios en **%LOCALAPPDATA%\StarTrail Studio\Autosave\recovery.stproj**.

Si el programa te ofrece recuperarla al arrancar:

1. Acepta la recuperación.
2. Comprueba las fotos, máscaras y ajustes recuperados.
3. Guarda el proyecto con un nombre y una ubicación propios.

La copia conserva ajustes, referencias y todas las versiones terminadas de **Trails**. No incluye las originales ni la vista de vídeo. Puede faltarle el cambio más reciente, así que sigue guardando el proyecto durante el trabajo.

**Editar → Deshacer** o <span class="key-combination"><kbd>Ctrl</kbd> + <kbd>Z</kbd></span> permite retroceder en los cambios del proyecto durante la sesión. El historial no se guarda dentro del archivo. Revisa el resultado y vuelve a procesar cuando el cambio lo requiera.

## 8. Apilado y alineación

### Un método para el cielo y otro para el suelo

El **apilado** combina varias fotos en una sola. Tú eliges qué conservar de cada una: los píxeles más claros, un promedio, los más oscuros o una zona de una foto concreta.

El cielo se mueve entre tomas y el paisaje suele quedarse quieto. Por eso puedes usar un método para cada zona: **Aclarar** dibuja los arcos de las estrellas; **Promedio con rechazo** suele ser más útil para un terreno fijo. Si usas **Aclarar** también en el suelo, se quedarán luces pasajeras como faros o linternas.

| Resultado buscado | Cielo / Suelo | Cómo afinarlo |
| --- | --- | --- |
| Trazas y todas las iluminaciones del paisaje | **Aclarar** / **Aclarar** | Excluye o limpia las luces que no quieras acumular. |
| Trazas con terreno estable y menos ruido | **Aclarar** / **Promedio con rechazo** | Revisa vegetación movida y luces persistentes: el rechazo no elimina todo. |
| Trazas sobre una iluminación concreta del paisaje | **Aclarar** / **Sin apilar · foto de referencia** | Selecciona la original cuyo suelo prefieras y comprueba su nombre antes de **Apilar**. |
| **Reducir** iluminaciones ocasionales del terreno | **Aclarar** / **Oscurecer** | Comprueba sombras: también puede elegir aportaciones demasiado oscuras. |
| Estudiar un fondo sin potenciar trazas | **Promedio con rechazo** en **Cielo** | Compara estrellas débiles: su movimiento puede atenuarlas. |
| Conservar el cielo de una toma | **Sin apilar** en **Cielo** | Esa zona no genera arcos nuevos ni recibe efectos de **Aclarar**. |

![Detalle de Apilado: métodos independientes para Cielo y Suelo y acceso a la máscara.](manual-assets/stacking-detail.es.jpg)

### Usar el paisaje de una sola toma

La **foto de referencia** aporta una zona tal como aparece en esa toma, sin combinarla con las demás. Es útil, por ejemplo, si una foto tiene la iluminación del paisaje que prefieres.

1. Revela esa original y selecciona su fila.
2. En **Suelo**, elige **Sin apilar · foto de referencia**.
3. Comprueba el nombre que aparece en **Fotografía de referencia**. Si seleccionas otra original antes de empezar, puede cambiar.
4. Pulsa **Apilar**. La referencia puede estar excluida de la pila; su casilla no decide si se usa en esta zona.

### Corregir movimiento de cámara y conservar el encuadre

Activa **Alinear pequeños desplazamientos** si ves el terreno duplicado por una traslación pequeña entre tomas. Compara con una versión sin alineación. **Recortar al área común** evita bordes que solo cubren algunas fotos, a costa de perder una franja del encuadre. La alineación del terreno y la alineación estelar para ruido persiguen fines distintos y se evalúan por separado.

Para hacer arcos más continuos, prueba **Reducir huecos entre rastros** después de obtener una base correcta. Si hay pausas largas, pasa a revisar la reconstrucción y los tiempos de captura; subir efectos no recupera observaciones que nunca se hicieron. Define una máscara de cielo para proteger el terreno: sin máscara, el cometa y el relleno clásicos pueden actuar en toda la imagen.

### Probar un cambio y conservar el resultado anterior

1. Haz un primer apilado.
2. Cambia el método o el efecto que quieras probar y vuelve a pulsar **Apilar**.
3. Alterna entre las dos **Imágenes finales** para compararlas.
4. Selecciona la que prefieras antes de **Exportar**.

Cada versión conserva su resultado. Cambiar las opciones prepara el próximo apilado, pero no modifica el que ya tienes seleccionado.

### Comparación de resultados

Para que se vea bien la diferencia, este ejemplo usa 41 tomas sintéticas, procesadas por la aplicación con el mismo revelado. En tus fotos, el resultado dependerá también del cielo y de la captura.

<figure class="app-shot"><a class="zoom-image" href="manual-assets/result-ground.es.png" target="_blank" rel="noopener"><img src="manual-assets/result-ground.es.png" alt="El terreno con Aclarar, Promedio con rechazo, Oscurecer y la primera foto como referencia. El cielo mantiene Aclarar." loading="lazy"></a><figcaption>El terreno con <strong>Aclarar</strong>, <strong>Promedio con rechazo</strong>, <strong>Oscurecer</strong> y la primera foto como referencia. El cielo mantiene <strong>Aclarar</strong>.</figcaption></figure>

### Métodos, versiones y progreso del apilado

**Trails** utiliza siempre el motor lineal de alta precisión, sin necesidad de activar efectos ni seleccionar una opción de calidad. Los datos de RAW y TIFF de 16 bits se conservan durante el cálculo; un JPEG de 8 bits no recupera información que no contenía, pero las operaciones posteriores evitan redondeos intermedios a 8 bits. La detección puede utilizar vistas de 8 bits para localizar trazas; el apilado conserva los valores lineales de las fotos. Cometa y relleno se calculan en luz lineal.

**Aclarar** conserva las aportaciones luminosas de las tomas para formar las trazas. Pulsa **Apilar** después de modificar fotos, selección o efectos. Cada apilado completado añade **Imagen final 1**, **Imagen final 2**, etc. a la lista de fotogramas. Selecciona una versión para verla, revelar su resultado o exportarla sin recalcularla; los cambios posteriores en fotos o ajustes de apilado no alteran las versiones anteriores. Exportar una versión no crea otra. Un proceso cancelado o fallido no añade versiones.

Las versiones conservan el resultado RGB lineal de 32 bits por canal, los ajustes usados, la máscara, el encuadre y los datos de comparación del relleno cuando existen. Cada versión tiene su propio revelado posterior. **Guardar** incorpora todas las versiones al mismo archivo `.stproj` con compresión sin pérdida; se restauran al abrirlo.

Puedes conservar las versiones que necesites: el programa no las descarta automáticamente ni impone un límite de cantidad. Ten en cuenta, sin embargo, que cada resultado RGB ocupa unos 12 bytes por píxel en memoria —unos 552 MB decimales para 46 MP—, además de las vistas y los datos opcionales de comparación y reconstrucción. Un proyecto con muchas versiones requerirá más tiempo y espacio al guardarlo y recuperarlo.

Retirar las fotos de la pila no elimina las versiones ya terminadas. Estas permanecen disponibles durante la sesión, pero debes guardar el proyecto antes de cerrarlo o crear otro para poder recuperarlas después.

Para seguir el cálculo, mira el estado de la barra inferior. Allí verás si se están detectando o limpiando trazas, preparando las tomas, midiendo luminosidad, calculando el promedio con rechazo o combinando las imágenes. Durante el apilado aparece **Fase actual/total**, por ejemplo **Fase 2/5 · Medir luminosidad**, junto con la zona —cielo, suelo o imagen completa— y la pasada en curso.

El total de fases depende de los métodos elegidos, el relleno y el guardado acumulativo. Si guardas una secuencia acumulativa, la numeración continúa entre sus imágenes hasta el revelado final; el contador de fotografías muestra cuánto se ha recorrido dentro de cada fase.

No te extrañes si el contador vuelve a la primera foto al cambiar de fase: los métodos estadísticos necesitan leer las tomas varias veces. La imagen del visor empezará a evolucionar durante **Combinar tomas**. Antes de ese momento, las fases de medición y rechazo están preparando los datos y todavía no construyen las trazas finales.

El porcentaje representa el conjunto de la operación y llega al 100 % cuando la nueva **Imagen final** está lista. Si está activado el guardado acumulativo, el estado identifica cada salida y su guardado. **Cancelar** evita crear una versión incompleta; los archivos acumulativos ya terminados se conservan.

### Elegir el apilado de cielo y suelo

En **Apilado**, elige por separado el método de **Cielo** y de **Suelo**. La máscara compartida delimita el cielo; el resto de la imagen es suelo. **Editar máscara…** y su estado aparecen al principio del bloque. Las explicaciones de los métodos están en sus tooltips.

| Método | Resultado en la zona elegida |
| --- | --- |
| **Aclarar** | Conserva los valores más luminosos. Es la opción inicial para formar trazas estelares; también puede conservar luces pasajeras. |
| **Promedio con rechazo** | Promedia las observaciones tras rechazar valores anómalos por luminosidad. Reduce ruido y luces ocasionales en zonas estáticas; en el cielo puede atenuar las trazas. |
| **Oscurecer** | Conserva el píxel RGB completo de la toma con menor luminosidad. Puede ayudar ante iluminaciones pasajeras, pero también oscurecer sombras y atenuar trazas. |
| **Sin apilar · foto de referencia** | Usa esa zona de la fotografía original seleccionada al iniciar el apilado. Si está seleccionada una **Imagen final**, utiliza la última original seleccionada. |

Con métodos distintos, la aplicación detecta automáticamente una [máscara de cielo](manual-pages/sky-mask.es.html) al apilar si todavía no hay una. Se guarda en el proyecto y se reutiliza; puedes retocarla con **Editar máscara…** si el horizonte, las ramas o las hojas necesitan ajustes. Una máscara ya definida no se reemplaza. El suavizado mezcla ambas zonas en la transición. Si ambos métodos son iguales, se aplican a toda la imagen y no es necesaria una máscara para separarlos; algunos efectos adicionales sí la requieren.

Al usar **Sin apilar**, el bloque muestra **Fotografía de referencia** y su nombre. Esa referencia permanece fija durante el cálculo, aunque el visor avance por otras tomas. Puede ser una foto excluida de la pila; conserva su revelado y el encuadre resultante de la alineación y el recorte. Si ya no está disponible, selecciona otra original antes de apilar. El nombre de la referencia y ambos métodos se conservan en el proyecto y en cada versión terminada.

**Mejorar fondo y señal estelar**, la reducción de ruido estelar, el modo cometa y el relleno están disponibles con **Aclarar** en **Cielo**. Los demás métodos no reciben esos efectos; en particular, **Sin apilar** no promedia ni desvanece la zona de referencia. Los valores de los efectos se conservan al cambiar de método, pero sus controles quedan desactivados mientras no sean aplicables. La elección de métodos en **Trails** no cambia el apilado de **Timelapse**.

Cuando tengas elegidos los métodos y la referencia, pulsa **Apilar** para crear otra **Imagen final** y compararla con las anteriores. Valora especialmente las luces que quieras retirar: si un defecto o resplandor está presente en todas las tomas, **Promedio con rechazo** u **Oscurecer** no lo harán desaparecer por sí solos.

Los ajustes que afectan a toda la secuencia —alineación, recorte, orden y guardado acumulativo— se encuentran en **Opciones generales**.

Para compensar pequeñas traslaciones de cámara, activa **Alinear pequeños desplazamientos**. El programa busca una referencia en el primer plano de la primera toma, por lo que necesita textura en el terreno. Si no encuentra una referencia fiable, detendrá el cálculo; en ese caso, desactiva la alineación o utiliza tomas más adecuadas. Esta corrección no resuelve rotaciones ni cambios de perspectiva, ni sigue el movimiento de las estrellas.

La alineación puede dejar bordes que no estén cubiertos por todas las fotos. **Recortar al área común** elimina esas franjas, de modo que es una opción útil cuando has activado la alineación.

Si quedan pequeñas interrupciones, **Reducir huecos entre rastros** intenta unirlas cuando coinciden con la dirección y el color de la traza. Úsalo para ese tipo de huecos; una pausa larga puede quedar fuera de lo que es posible reconstruir.

También puedes cambiar el sentido en que se construye el resultado con **Procesar imágenes en orden inverso**. Esto invierte el crecimiento de las trazas y el sentido del cometa, pero mantiene el orden de la lista y las vecinas utilizadas para la limpieza. Con **Aclarar** sin otros efectos, el resultado final será el mismo en ambos sentidos.

## 9. Modo cometa y guardado acumulativo

### Dar forma de cometa a las trazas

El **modo cometa** hace que las trazas tengan una cabeza brillante y una cola que se va apagando. Sirve para dar sensación de movimiento a los arcos. El nombre se refiere a esa forma: no busca cometas en las fotos.

1. Apila una referencia con **Cielo** en **Aclarar** y cometa desactivado. Define la máscara de cielo si quieres proteger el paisaje.
2. Activa **Modo cometa**. Empieza por **Longitud de las trazas** al 70 % y **Desvanecer ambos extremos** desmarcado.
3. Apila de nuevo y compara las cabezas y las colas al 100 %. Con el orden normal, la última toma procesada proporciona la cabeza brillante.
4. Si quieres una cola visualmente más corta y una cabeza más marcada, prueba 30–50 %. Para conservar más recorrido visible, prueba 80–90 %. Son puntos de partida, no longitudes garantizadas.
5. Para colocar la cabeza en el extremo contrario, activa **Procesar imágenes en orden inverso** y reapila. Para una traza con centro luminoso y extremos suaves, activa **Desvanecer ambos extremos**.

| Decisión | Efecto que debes esperar |
| --- | --- |
| Longitud baja | Atenuación más fuerte: buena parte de la cola puede perderse sobre el fondo. |
| Longitud alta | Más recorrido permanece luminoso; el desvanecimiento resulta menos acusado. |
| Longitud 50 % | Atenuación lineal de los pesos de las tomas; la percepción del brillo también depende del revelado. |
| Longitud 100 % | No hay atenuación; sirve para comparar con **Aclarar** sin cometa. |
| Un extremo | Cabeza al final del orden de procesado y cola hacia el comienzo. |
| Ambos extremos | Mayor brillo en la parte central de la secuencia; se desvanecen principio y final. |
| **Orden inverso** | Cambia qué extremo es reciente. Con dos extremos, el patrón de atenuación es simétrico. |

Al reducir la longitud, fíjate también en las estrellas débiles: su cola puede perderse sobre el fondo antes que la de las brillantes. El porcentaje cambia los pesos de luminosidad, por lo que no corresponde a un recorte exacto de píxeles o de arco.

Para valorar la forma necesitas suficiente recorrido temporal. Una sola toma no permite graduarlo, y dos tomas con ambos extremos activados tampoco producen una atenuación central útil. Haz la comparación con una secuencia más larga.

Si el suelo también se oscurece, define o corrige la máscara y el método de **Suelo** antes de compensarlo subiendo exposición global. Si el efecto apenas cambia, comprueba **Cielo** en **Aclarar**, longitud inferior a 100 % y que estás mirando la nueva **Imagen final**.

### Guardado acumulativo: guardar el apilado mientras crece

El **guardado acumulativo** guarda imágenes intermedias mientras se apilan las fotos. La primera muestra un tramo corto de las trazas; las siguientes van añadiendo recorrido. Puedes usarlas para elegir en qué momento te gusta más el apilado o montar una animación en otro editor. Cada archivo es un apilado parcial, no una copia de la foto original de ese paso.

Para guardar la secuencia:

1. En **Apilado → Guardado acumulativo**, activa **Guardar secuencia al apilar**.
2. Elige la carpeta de destino. Cada ejecución crea una subcarpeta nueva.
3. Selecciona **PNG** para evitar pérdidas adicionales o **JPG** si prefieres archivos más pequeños.
4. Indica cada cuántas fotos guardar y pulsa **Apilar**. **Exportar** solo guarda la imagen final.

Con 100 tomas procesadas e intervalo 10 tendrás diez imágenes. Si sobran tomas al final, se guarda también ese último paso. Un intervalo menor produce una animación más gradual, pero escribe más archivos.

La secuencia conserva el orden y los pesos del cálculo completo. En cometa, los primeros pasos pueden estar oscuros porque todavía no contienen la cabeza brillante; con ambos extremos, el brillo central llega a mitad del recorrido. La vista de progreso puede adelantarse mostrando una cabeza o un centro para facilitar la inspección, por lo que no representa necesariamente el primer archivo guardado.

Si quieres controlar la duración y los FPS, o que las trazas antiguas desaparezcan mientras avanza el vídeo, pasa a **Timelapse**. **Guardado acumulativo** deja una serie de imágenes; no crea el vídeo por sí solo.

### Comparación de resultados

Para que se vea bien la diferencia, este ejemplo usa 41 tomas sintéticas, procesadas por la aplicación con el mismo revelado. En tus fotos, el resultado dependerá también del cielo y de la captura.

<figure class="app-shot"><a class="zoom-image" href="manual-assets/result-comet.es.png" target="_blank" rel="noopener"><img src="manual-assets/result-comet.es.png" alt="La misma secuencia sin cometa, al 30 %, al 80 % y con ambos extremos al 50 %. La máscara protege el terreno." loading="lazy"></a><figcaption>La misma secuencia sin cometa, al 30 %, al 80 % y con ambos extremos al 50 %. La máscara protege el terreno.</figcaption></figure>

### Carpeta, formato y frecuencia de guardado

Con **Guardar cada N fotos** eliges cuántas aportaciones se añaden entre una imagen guardada y la siguiente; la barra propone valores de 1 a 100. Los archivos se numeran de forma consecutiva y siempre incluyen el último paso, aunque no complete el intervalo. Cada vez que pulses **Apilar** se generará una secuencia nueva, incluso si ya había un resultado en memoria.

La secuencia incorpora las correcciones activas y, si utilizas alineación y recorte, parte del encuadre común calculado antes de guardar las imágenes. Deja tiempo y espacio en disco para esa escritura adicional. Si necesitas cancelar, conservarás los pasos terminados; solo se eliminará el archivo que hubiera quedado a medias.

## 10. Detectar y limpiar aviones, satélites y otras trazas

La limpieza de trazas retira los pasos de aviones, satélites u otros objetos que no quieras en la imagen. El programa busca candidatos y propone un tipo; tú decides cuáles eliminar. Un meteoro puede ser lo mejor de la noche, aunque aparezca entre las detecciones.

La revisión tiene dos partes:

- **Mostrar máscaras por tipo** señala dónde se han encontrado trazas. El color ayuda a localizarlas.
- **Mostrar foto con trazas eliminadas** enseña cómo queda la corrección. Oculta las máscaras para verla bien.

La casilla de cada candidato indica si se elimina. Cambiar su tipo no basta para conservarlo: comprueba también esa casilla. Si una corrección daña una estrella o el horizonte, desmarca el candidato y compara con la traza original.

### Detectar y revisar, paso a paso

1. Importa al menos tres tomas consecutivas con encuadre aproximadamente fijo. Para las trazas cortas pueden hacer falta más tomas consecutivas.
2. Pulsa **Detectar trazas**. No es necesario activar la corrección para analizar. Espera al final de la validación temporal antes de juzgar las detecciones.
3. Recorre las fotos. **Mostrar máscaras por tipo** superpone naranja para aviones, cian para satélites, violeta para meteoros y amarillo para trazas sin clasificar.
4. Marca o desmarca cada candidato y corrige su tipo con el selector. El tipo es una estimación, no una identificación astronómica. Desmarca meteoros u otros elementos que quieras conservar.
5. Los botones **Todas/Ninguna** y las casillas por tipo afectan a las detecciones existentes y a las futuras. **Todas** también activa **Estrellas**: vuelve a desmarcarla si deseas conservar el cielo estrellado. Un estado parcial indica excepciones individuales; pulsarlo selecciona de nuevo todas las del tipo.
6. **Mostrar foto con trazas eliminadas** permite revisar la corrección individual cuando hay detección válida y dos vecinas incluidas. Desactiva las máscaras para comparar sin color superpuesto.
7. Activa **Aplicar corrección al apilar y exportar** y apila o exporta. Esta casilla está inicialmente desactivada. Si el análisis falta o ha quedado obsoleto, se ejecuta antes del procesado.

### Qué ocurre con la primera y la última foto

Para limpiar una traza de avión o satélite, el programa compara la toma con una vecina anterior y otra posterior. En los extremos de la secuencia falta una de esas referencias, de modo que no puede hacer la misma corrección.

La opción **Usar primera y última foto solo como referencia** permite aprovechar esas dos tomas para limpiar las interiores sin incorporarlas al resultado ni al vídeo. La encontrarás marcada inicialmente, aunque solo tiene efecto cuando habilitas la corrección y dispones de al menos tres fotos. Si necesitas incluir también los extremos, desmárcala y comprueba qué trazas pueden haber quedado en ellos.

### Cuándo repetir la detección

Si cambias las tomas incluidas, puede ser necesario recalcular el análisis porque también cambian las referencias disponibles. Hazlo igualmente cuando hayas modificado los originales en otro programa. Ten presente que una detección nueva sustituye la revisión anterior, así que conviene terminar de preparar la secuencia antes de dedicar tiempo a clasificar candidatos.

### Cómo valorar una corrección difícil

Revisa con más atención las trazas débiles, curvas o superpuestas y las zonas donde las fotos de referencia también contienen luces de paso. En esos casos la limpieza puede quedar incompleta; además, un resplandor que se extienda fuera de la máscara de la traza puede permanecer. Si la corrección elimina detalle que quieres conservar, desmarca ese candidato y compara de nuevo.

La limpieza temporal no permite retocar manualmente los segmentos de una traza ni definir una máscara de terreno específica. Las máscaras de cielo, revelado y contaminación que se explican más adelante controlan otras herramientas, por lo que no servirán para limitar esta corrección.

## 11. Eliminar estrellas y conservar otras trazas

**Estrellas** sustituye la señal estelar detectada por una estimación del fondo que la rodea. Puede servirte para destacar un meteoro, un avión o un satélite sin que las estrellas compitan con él.

Aquí interesa eliminar unas cosas y conservar otras. Empieza con **Ninguna** y marca solo **Estrellas**; deja desmarcado el objeto que quieras mantener. Después mira la foto corregida y un apilado nuevo, porque los restos pequeños pueden hacerse más visibles al combinar muchas tomas.

Si lo que buscas son rastros estelares, deja esta opción desactivada. Para reducir el grano conservando estrellas, usa **Alinear estrellas para reducir ruido**.

### Quitar estrellas, paso a paso

Encontrarás la opción en **Trails → Limpieza de trazas → Selección de trazas → Estrellas**. Al activarla, la señal estelar detectada se sustituye por una estimación del fondo local. Sigue estos pasos para aplicarla sin retirar también el avión, satélite o meteoro que quieras destacar:

1. Importa al menos tres fotografías consecutivas del mismo encuadre y pulsa **Detectar trazas**. El análisis también prepara la detección de estrellas.
2. Si quieres conservar aviones, satélites o meteoros, desmarca sus tipos. Puedes partir de **Ninguna** y activar únicamente **Estrellas**. Evita **Todas** para este propósito.
3. Activa **Mostrar foto con trazas eliminadas** y desactiva las máscaras para revisar la fotografía seleccionada. Las estrellas tienen una selección global: no aparecen controles individuales por estrella en la lista de candidatos.
4. Comprueba estrellas brillantes, débiles, rastros alargados y bordes del paisaje. Puede quedar señal residual o alterarse detalle cercano: no garantiza eliminar todos los objetos estelares ni conservar cada textura.
5. Activa **Aplicar corrección al apilar y exportar** y vuelve a apilar. También se puede aplicar a **Timelapse**, que comparte la selección de limpieza.
6. Decide si necesitas la primera y la última foto en el resultado. La eliminación estelar puede previsualizarse en los extremos usando su vecina; la limpieza de aviones y satélites sigue requiriendo vecinas a ambos lados. **Usar primera y última foto solo como referencia** excluye esos extremos cuando está habilitada la corrección.

La opción Estrellas empieza desactivada. Cuando hayas revisado el resultado, guarda el proyecto para conservar tu selección. Recuerda que estás aplicando una sustitución automática de señal; la herramienta no identifica astronómicamente los objetos ni permite borrarlos a mano uno por uno.

## 12. Máscara de cielo, calidad y reconstrucción

### ¿Ruido, fondo irregular o huecos?

En este bloque encontrarás tres ayudas para mejorar el cielo. Conviene elegir según lo que veas en tu foto:

- **Reducción de ruido del cielo** combina tomas vecinas alineando las estrellas. Busca reducir el grano sin borrar su señal.
- **Mejorar fondo y señal estelar** calcula un fondo estadístico y lo combina con la señal de las estrellas. Puede ayudar cuando **Aclarar** acumula un fondo ruidoso.
- **Relleno de trazas** intenta unir los huecos entre observaciones. Úsalo si ves interrupciones en los arcos.

Prueba una cada vez antes de combinarlas.

| Problema visible | Herramienta y punto de partida | Qué comparar |
| --- | --- | --- |
| Grano en el cielo | Reducción de ruido: 2 vecinas por lado, 60 % | Fondo, estrellas débiles y ausencia de duplicaciones. |
| Fondo irregular y ruido acumulado con **Aclarar** | **Mejorar fondo y señal estelar** | Separación de señal estelar y textura del fondo. |
| Pequeñas interrupciones regulares | Relleno conservador | Que una las trazas sin engrosarlas ni unir estrellas diferentes. |
| Intervalos que necesitan estimar movimiento | Avanzado experimental | Reconstrucción localizada y concordancia con recorridos observados. |
| Terreno afectado por un efecto de cielo | Máscara de apilado | Que el paisaje quede fuera, incluidos árboles y edificios. |

### Ajustar ruido sin perder detalle

Más vecinas aportan más observaciones, pero también exigen que el movimiento y la señal se puedan alinear. Con nubes o estrellas alargadas, aumentar el radio puede empeorar la consistencia o no aportar mejora porque se descartan alineaciones dudosas. Empieza por dos y sube solo después de comparar. **Intensidad** baja conserva más de la toma original; alta da más peso al promedio alineado.

Compara al 100 % usando el mismo revelado en ambas versiones. Si elevas exposición o claridad solo en una, también harás visible más ruido y la comparación perderá utilidad. Revisa primero cielo limpio, después estrellas débiles y finalmente ramas contra el horizonte.

### Rellenar huecos entre tomas

Elige Conservador para intentar unir huecos pequeños antes de recurrir al modo experimental. **Hueco máximo (s)** limita el intervalo temporal que se intenta reconstruir; no representa píxeles ni promete rellenar cualquier pausa de esa duración. **Cadencia sin EXIF (s)** aporta la separación temporal de las tomas cuando faltan datos: usa la cadencia real entre capturas, no un número elegido para forzar más relleno.

Si el intervalómetro hizo una toma cada 30 s, usa 30 s como cadencia de respaldo cuando no haya datos temporales. Si hubo una pausa larga, conserva esa realidad y revisa si debe quedar un hueco. La reconstrucción estima lo que ocurrió entre observaciones; no prueba que una estrella o un objeto siguieran una trayectoria concreta durante la pausa.

Para ver qué ha añadido el relleno:

1. Apila con el método elegido.
2. Alterna **Ver antes del relleno** y **Ver resultado** sobre la misma zona.
3. Activa **Mostrar reconstrucción** para localizar lo añadido.
4. Comprueba que sigue la dirección y el color de la traza. Si ves puentes entre estrellas distintas, reduce **Hueco máximo**, prueba Conservador o desactiva el relleno y apila otra versión.

### Qué máscara está usando cada herramienta

La máscara de apilado separa cielo y suelo y protege el terreno de los efectos de cielo. Las máscaras de **Revelado** deciden dónde se ajusta cada foto; las de contaminación deciden dónde se estima y resta el fondo. Una propuesta puede reutilizarse como punto de partida, pero aceptar una máscara de apilado no actualiza automáticamente todas las selecciones por foto.

Una **máscara** delimita la zona donde actúa una herramienta. En el editor puedes retocarla con:

- **Polígono:** marca una región amplia mediante vértices.
- **Pincel añadir:** recupera cielo que ha quedado fuera de la selección.
- **Pincel borrar:** saca de la selección rocas, ramas o edificios.
- **Radio:** cambia el tamaño del pincel.
- **Suavizado:** mezcla el borde de la zona seleccionada con su entorno para disimular la unión.
- **Deshacer:** retira el último trazo o vértice.
- **Invertir:** intercambia la zona seleccionada y la protegida.
- **Vaciar:** borra la selección para empezar otra vez.

Pulsa **Aceptar** para guardar el cambio o descarta la edición para recuperar la máscara anterior.

### Herramientas de cielo y edición de la máscara

**Trails** organiza estas herramientas en cuatro bloques plegables: **Apilado**, **Reducción de ruido del cielo**, **Contaminación lumínica** y **Relleno de trazas**. Pasa el ratón por los controles para consultar su ayuda contextual. El estado abierto o cerrado de los bloques se conserva al cambiar de idioma.

La **Reducción de ruido del cielo** de **Trails** está pensada para secuencias de cámara fija, sin montura de seguimiento. Para probarla, revisa la máscara y activa **Alinear estrellas para reducir ruido**. El promedio se calcula alineando las tomas vecinas, pero cada foto recupera su posición estelar antes de formar las trazas.

Con **Tomas vecinas por lado** puedes elegir de 1 a 4, es decir, hasta 3–9 tomas contando la central; el valor inicial es 2. **Intensidad (%)**, inicialmente en 60, decide cuánto pesa ese promedio frente a la toma original. Aumentar las vecinas también aumenta el trabajo de cálculo, y no siempre mejora la imagen: las alineaciones dudosas se omiten, especialmente si hay nubes, pocas estrellas o exposiciones que ya las muestran muy alargadas.

La función empieza desactivada y su configuración se guarda en el proyecto. Se aplica a **Trails**, no a **Timelapse**.

Para preparar la máscara de apilado:

1. Pulsa **Apilado → Editar máscara…**. La edición se abre en el visor principal sobre la primera toma de referencia: el cielo aparece en azul.
2. Mira la propuesta. Se usa la máscara de apilado guardada; si no hay, se copia la de **Revelado** de esa foto, con sus retoques y suavizado. Si tampoco existe, se detecta el cielo.
3. Retoca el horizonte con los pinceles. En ramas y hojas, borra la vegetación y añade solo los huecos de cielo.
4. Ajusta **Suavizado** y mira el borde al 100 %. Un valor alto puede invadir el terreno.
5. Pulsa **Aceptar** para guardar la máscara común del apilado, o descarta para volver a la anterior. Las máscaras por foto no se modifican.

Si el problema está en el fondo acumulado, prueba **Mejorar fondo y señal estelar**: estima un fondo estadístico y conserva la señal de las estrellas dentro de la máscara. Puedes combinarlo con el tratamiento del terreno que elijas en **Apilado → Suelo**.

Cuando necesites unir discontinuidades, pasa a **Relleno del cielo** y elige conservador o avanzado experimental; también puedes dejarlo desactivado. El conservador intenta cerrar huecos pequeños. El avanzado utiliza estrellas observadas en distintas tomas para estimar su movimiento y reconstruir intervalos, por lo que necesita datos suficientes y puede fallar en escenas difíciles. Ajusta **Hueco máximo (s)** y **Cadencia sin EXIF (s)** a tu captura: aumentar sus valores no garantiza recuperar más detalle fiable.

Tras apilar, revisa el relleno con la fila de tres iconos. De izquierda a derecha encontrarás **Ver antes del relleno** —flecha de retorno—, **Ver resultado** —imagen— y **Mostrar reconstrucción** —región marcada—. Puedes consultar sus nombres dejando el cursor encima, o recorrerlos con <kbd>Tab</kbd> y activarlos con <kbd>Intro</kbd> o <kbd>Espacio</kbd>.

Estos botones solo cambian lo que ves: no recalculan el apilado ni modifican la exportación. Al comparar con otra herramienta, recuerda también que su máscara puede ser distinta; la de apilado no es una selección automática común a todas las operaciones.

## 13. Contaminación lumínica

### Quitar el resplandor del cielo

La **reducción de contaminación lumínica** estima el resplandor suave que cubre el cielo y lo resta de la imagen. Puede ayudarte a quitar una dominante de iluminación artificial y a distinguir mejor las estrellas del fondo. A diferencia de bajar **Negros**, intenta corregir ese fondo de color antes de dar el acabado tonal.

1. Elige una original representativa y revisa la máscara para que incluya cielo y proteja terreno, árboles y edificios.
2. Compara antes/después al 60 % como prueba inicial. Observa estrellas, gradiente cercano al horizonte y estructura difusa.
3. Baja **Intensidad** si desaparece nebulosidad, quedan manchas o el fondo parece demasiado vacío. Súbela de forma gradual solo si queda una dominante suave que quieras reducir.
4. Usa **Ganancia del cielo** para devolver luminosidad después de la sustracción, o reducirla si sigue demasiado clara. No uses ganancia como sustituto de una máscara correcta.
5. Ajusta **Transición del cielo** si aparece una unión cerca del horizonte. Demasiada transición puede dejar una franja con poca corrección; demasiado poca puede hacer visible el borde.
6. Activa la corrección, apila o regenera el vídeo y compara el resultado completo. La ventana de comparación puede enseñar el efecto aunque su aplicación todavía esté desactivada.

Para igualar una serie estable, activa el enlace después de preparar la foto de origen y revisar los destinos. El enlace de contaminación copia también la máscara; no conviene mantenerlo activo si cada foto requiere una geometría diferente. Un preset conserva valores, pero no sustituye las máscaras de destino. Revisa por separado **Trails** y **Timelapse**.

Un valor de **Intensidad** cero con ganancia distinta de cero sigue cambiando el cielo si el módulo está activado. Para comparar sin ninguna intervención del módulo, desactívalo. Comprueba siempre estructuras reales como Vía Láctea y nubes antes de aceptar una reducción fuerte.

### Máscara, ganancia y transición

Al revisar esta máscara trabajarás en el visor principal. La barra sobre la imagen permite dibujar un polígono, retocar con los pinceles de añadir y borrar, cambiar radio y suavizado, deshacer, detectar de nuevo, invertir o vaciar la selección. Termina con **Aceptar selección** para guardar los cambios o **Descartar selección** para recuperar la máscara anterior.

Antes de aceptar, comprueba si el enlace de contaminación está activo: en ese caso, la máscara también se llevará a las fotos marcadas. Desactívalo si solo quieres retocar la activa. Si lo que aplicas es un preset con **Aplicar**, se conservan las geometrías de las máscaras de destino.

Amplía al 100 % las ramas y hojas al revisar la máscara automática de cielo: la detección puede incluir detalles finos de poco contraste. Usa **Pincel borrar** sobre la vegetación y **Pincel añadir** en los huecos de cielo. Un suavizado excesivo puede invadir sus bordes.

Los tres ajustes de contaminación cumplen funciones diferentes:

- **Intensidad (%):** cuánto fondo se resta. Empieza en 60; con cero no hay sustracción.
- **Ganancia del cielo (EV):** aclara u oscurece después de restar el fondo. Empieza en 0; +1 duplica la señal y −1 la divide por dos. Sigue funcionando con intensidad cero si el módulo está activado.
- **Transición del cielo:** suaviza el borde interior de la corrección. Un valor de 0,02 equivale a un radio del 2 % del lado corto de la imagen.

Los tres valores se guardan en el proyecto.

Encontrarás esta corrección en **Trails → Contaminación lumínica** y en **Timelapse → Exposición y parpadeo**. Empieza desactivada y cada módulo guarda sus propios ajustes, de modo que conviene revisarlos por separado.

Selecciona primero la foto que quieras ajustar. Si después activas el icono de enlace, se copiarán sus valores y su máscara a las fotos marcadas, y los cambios siguientes se mantendrán sincronizados. Desactívalo antes de retocar únicamente la foto activa.

Pulsa **Revisar máscara…** para revisar la propuesta automática. Corrige especialmente rocas, árboles y horizonte con las herramientas del editor. **Volver a detectar cielo…** crea otra propuesta, que solo sustituye a la anterior al aceptar. Una máscara vacía vuelve al modo automático. Ajusta **Intensidad (%)**, inicialmente 60; cero no aplica sustracción.

**Comparar antes / después…** muestra la foto activa corregida con la intensidad seleccionada, incluso con la opción todavía desactivada. Activa **Reducir fondo y dominante de color** y vuelve a apilar o generar la previsualización para aplicar el efecto completo. Si no revisaste una máscara, se genera durante el cálculo.

La corrección estima un fondo suave RGB en luz lineal y lo resta con menos fuerza cerca de los bordes de la máscara. Al ajustar fotos individuales, esa estimación se hace para cada toma. Se intenta conservar la señal de las estrellas sobre el fondo, aunque sus valores absolutos pueden bajar porque también incluían contaminación lumínica.

Observa especialmente la Vía Láctea, la nebulosidad y las nubes: parte de esas estructuras puede interpretarse como fondo. Si pierden detalle, modera la intensidad antes de continuar. La máscara de contaminación es independiente de la de reconstrucción, aunque el motor puede reutilizar su propuesta de cielo cuando todavía no existe esta última.

## 14. Timelapse: selección, encuadre y animación

### Elegir cómo se verán las estrellas

Un **timelapse** reproduce muchas fotos seguidas para mostrar en segundos lo que ocurrió durante la noche. Puedes elegir cómo se verá el paso del tiempo:

- **Normal:** cada foto sustituye a la anterior. Verás las estrellas moverse sobre el paisaje.
- **Acumulativo:** cada fotograma conserva lo que se ha apilado hasta entonces. Los arcos se van dibujando.
- **Trazas móviles:** solo conserva las últimas N tomas. Las cabezas avanzan y las partes antiguas desaparecen, como una cola que recorre el cielo.

Para empezar, usa **Normal** a 25 FPS. Para una animación de dibujo, cambia a **Acumulativo** y revisa el principio y el final. Para colas que viajan por el cielo, usa **Trazas móviles** y empieza con una ventana de 30 tomas: una ventana más corta deja menos recorrido; una mayor conserva más historia. Si la ventana cubre toda la selección, las primeras etapas pueden parecerse al acumulativo.

Cometa añade una atenuación temporal a los modos con trazas. No prolonga la ventana ni cambia las fotos de origen. Define la máscara para proteger el primer plano y compara sin cometa antes de usarlo. En **Normal**, las opciones de reconstrucción y apilado no forman arcos entre fotogramas.

### Controlar el crecimiento y el cometa

En **Secuencia y animación**, **Crecimiento (s; 0 = automático)** permite elegir cuánto tarda en dibujarse el rastro. En Acumulativo, una duración corta agrupa las aportaciones de varias fotos en cada salida sin omitirlas; una larga repite estados, sin interpolar movimiento. Por ejemplo, 600 fotos en 12 segundos a 25 FPS producen 300 fotogramas. Deja **Salto entre tomas** en 1 para conservar todas las fotos.

Si quieres presentar primero el cielo en movimiento, utiliza **Inicio sin trazas (s)**. Durante ese tramo se reproducen fotos individuales y, al terminar, el acumulativo empieza en la última de ellas; las anteriores no formarán parte del rastro final. Si la secuencia es corta, se repiten estados y se reserva una toma posterior para que pueda haber crecimiento. Con una sola foto no se genera un inicio animado.

Al otro extremo del vídeo, **Mantener resultado final (s)** deja inmóvil el último apilado, incluido su cometa, para dar tiempo a contemplarlo. Tanto estos tiempos como el de crecimiento admiten 0–3600 segundos y se redondean a fotogramas completos. Usa 0 para prescindir del inicio o de la pausa. Estos controles se aplican a las animaciones de trazas: Normal los ignora y Trazas móviles admite duración y pausa, pero no inicio sin trazas.

Para añadir cometa al acumulativo, define la máscara de cielo y activa **Desvanecimiento cometa** en **Trazas y reconstrucción**. Decide después cómo quieres que acompañe la cola al crecimiento: en **Tipo de cola**, **Proporcional al recorrido** se alarga con el apilado y expresa su longitud en porcentaje; **Longitud fija** se basa en la antigüedad de las tomas seleccionadas.

Con esa forma elegida, afina el brillo mediante **Desvanecimiento** y **Brillo mínimo (%)**. El primero modifica la curva —1 es lineal y los valores mayores destacan la cabeza—; el segundo decide cuánto queda de la señal antigua, desde 0 para permitir que desaparezca hasta 100 para quitar la atenuación. En Trazas móviles, esa señal solo se conserva mientras la toma permanezca dentro de la ventana.

Para atenuar las estrellas sin arrastrar todo el fondo, el cometa temporal estima primero ese fondo y aplica el desvanecimiento a la señal estelar. Así mantiene la cabeza a plena intensidad y conserva el método elegido para el terreno, aunque necesita más pasadas de cálculo. Con pocas tomas o nubes persistentes, revisa con cuidado la estimación. Los controles del cometa de Trails son independientes.

Tras generar la previsualización, **Inicio**, **25 %**, **50 %**, **75 %** y **Final** permiten revisar puntos del crecimiento sin contar el inicio ni la pausa. Cambiar ajustes exige regenerar la vista. Los controles se guardan en el proyecto. La configuración inicial utiliza duración automática, sin inicio ni pausa.

![Detalle de Secuencia y animación en modo Acumulativo: intervalo, presentación, crecimiento y pausa final.](manual-assets/animation-detail.es.jpg)

### Qué puedes crear con estas herramientas

Elige primero el resultado que quieres mostrar. Después ajusta el ritmo y el aspecto de la cola:

| Quiero conseguir… | Configuración de partida | Qué veré |
| --- | --- | --- |
| Mostrar cómo se dibujan los arcos de toda la noche | **Acumulativo**, cometa desactivado, inicio sin trazas en 0 | Cada salida añade recorrido y conserva las aportaciones anteriores sin desvanecimiento temporal. |
| Dibujar los arcos con una cabeza brillante y una cola que crece | **Acumulativo**, cometa activado, cola **Proporcional al recorrido** | El rastro crece y su parte antigua queda más tenue. Un brillo mínimo mayor que 0 ayuda a mantener visible la historia. |
| Seguir una cabeza con una cola de longitud estable | **Acumulativo**, cometa activado, **Longitud fija**, brillo mínimo en 0 | La señal antigua se atenúa según su antigüedad, aunque siga perteneciendo al acumulativo. |
| Hacer que las colas viajen y desaparezcan las tomas antiguas | **Trazas móviles**, ventana limitada y cometa opcional | Solo se conserva la ventana reciente; ninguna aportación permanece cuando sale de ella. |
| Presentar estrellas en movimiento, dibujar las trazas y dejar ver el resultado | **Acumulativo**, inicio sin trazas, duración de crecimiento y pausa final | Un único vídeo recorre las tres fases. Puedes combinarlo con cometa. |

La diferencia entre una cola fija y una ventana móvil está en qué se conserva. En Acumulativo, **Brillo mínimo (%)** puede dejar una señal tenue de todo el recorrido acumulado. En Trazas móviles, las fotos que salen de la ventana desaparecen incluso si ese brillo mínimo es mayor que 0.

### Ejemplo: dibujar las trazas con efecto cometa

Esta receta sirve para mostrar el crecimiento del rastro con una cabeza destacada y conservar una huella de su recorrido. Los valores son un punto de partida; el brillo de las estrellas, las nubes y la separación entre fotos cambian el resultado.

1. Importa la secuencia y revisa qué fotos están incluidas. Prepara las correcciones de aviones y satélites si las necesitas.
2. En **Timelapse → Secuencia y animación**, elige **Acumulativo**, el intervalo deseado y **Salto entre tomas: 1**. Deja **Inicio sin trazas (s): 0** para que todo el intervalo participe en el rastro.
3. En **Formato y encuadre**, elige **25 FPS** y **1080p** para la primera prueba. En **Secuencia y animación**, fija **Crecimiento: 12 s** y **Mantener resultado final: 3 s**.
4. En **Trazas y reconstrucción**, abre **Máscara de cielo…**. Comprueba el horizonte y deja el terreno fuera del cielo antes de activar **Desvanecimiento cometa**.
5. Elige **Tipo de cola: Proporcional al recorrido**, **Longitud cola: 70 %**, **Desvanecimiento: 2** y **Brillo mínimo: 15 %**. Así la cabeza destaca y queda una huella tenue de las aportaciones antiguas.
6. Pulsa **Previsualizar** o <kbd>F5</kbd>. Usa **Inicio**, **25 %**, **50 %**, **75 %** y **Final** para revisar el crecimiento. Reproduce también el vídeo completo para juzgar el ritmo y los tres segundos finales.
7. Si quieres una cola más visible, aumenta su longitud, baja el valor de desvanecimiento o sube el brillo mínimo. Si quieres concentrar la luz cerca de la cabeza, haz los cambios contrarios. Cambia un control cada vez y regenera la vista.
8. Recupera el intervalo completo si habías hecho una prueba corta y exporta el **MP4**. También puedes exportar una secuencia de imágenes para montarla en otro editor.

Con 600 fotos seleccionadas y esos ajustes, dejando el inicio en 0, el crecimiento produce 300 fotogramas: cada uno incorpora dos fotos. La pausa añade 75, de modo que el vídeo dura **15 segundos**. Si después prefieres ver todo el recorrido sin atenuación temporal, desactiva cometa y conserva los mismos tiempos.

### Añadir una presentación de estrellas sin trazas

Para que el vídeo empiece mostrando el movimiento de las estrellas y después dibuje los arcos, añade **Inicio sin trazas: 2 s** a la receta anterior. Con 600 fotos seleccionadas a 25 FPS, el inicio muestra las primeras 50; el acumulativo comienza en la foto 50 y continúa hasta la 600. Las fotos 1–49 se ven en el inicio, pero no forman parte del arco final. La duración total es **2 s de inicio + 12 s de crecimiento + 3 s de pausa = 17 s**, es decir, 425 fotogramas.

El inicio no convierte en puntuales unas estrellas que ya salgan alargadas en las fotos originales. Si quieres comenzar con puntos, la exposición de captura debe haber conservado ese aspecto. Si hay pocas fotos para el inicio solicitado, se repetirán estados: alargar el tiempo no añade nuevas posiciones de las estrellas.

Para conservar en el rastro final todo el intervalo seleccionado, deja el inicio en 0. La pausa final mantiene inmóvil el último apilado; la cabeza no sigue avanzando y la cola no continúa apagándose durante esa pausa.

### Elegir la cola y entender su longitud

**Proporcional al recorrido** conviene cuando quieres que la cola se alargue a medida que se dibujan los arcos. **Longitud cola (%)** se refiere al apilado que existe en ese momento: un porcentaje menor concentra el brillo en menos recorrido. Un valor de 100 % abarca todo ese recorrido, pero sigue aplicando desvanecimiento. Para eliminar la atenuación temporal, desactiva cometa o lleva **Brillo mínimo (%)** a 100.

**Longitud fija** conviene cuando quieres conservar una distancia temporal estable detrás de la cabeza. **Cola fija (tomas)** cuenta fotos seleccionadas, no fotogramas de vídeo ni segundos. Por ejemplo, una cola de 30 tomas alcanza su brillo mínimo a 30 fotos de antigüedad. Si el crecimiento añade dos fotos por salida, esa antigüedad equivale a 15 pasos del vídeo. Cambiar la duración modifica lo rápido que se recorre la cola; no cambia la unidad de ese control.

**Desvanecimiento** regula cómo cae el brillo dentro de la cola: 1 es lineal; por encima de 1 la luz se concentra más cerca de la cabeza; por debajo de 1 se conserva más brillo en el tramo intermedio. **Brillo mínimo (%)** decide qué señal queda al fondo de la cola. Un valor de 0 permite que desaparezca; un valor pequeño deja una huella del recorrido. En todos los casos, revisa el resultado sobre tus fotos.

### Si el crecimiento no se ve como esperabas

| Lo que observo | Qué revisar |
| --- | --- |
| Hay huecos entre tramos del rastro | Deja **Salto entre tomas** en 1. Acortar **Crecimiento** conserva las aportaciones del acumulativo, pero no rellena pausas que ya existían en la captura. Revisa las opciones de relleno si procede. |
| El vídeo se alarga, pero avanza a saltos o se queda quieto algunos pasos | Has pedido más salidas que estados disponibles y se repiten. Reduce la duración o utiliza más fotos; no se interpola movimiento nuevo. |
| La cola desaparece demasiado pronto | Aumenta su longitud, baja **Desvanecimiento** o aumenta **Brillo mínimo (%)**. En Trazas móviles revisa también el tamaño de la ventana. |
| Todo el rastro parece igual de brillante | Comprueba que cometa esté activado y que el brillo mínimo no esté en 100 %. Baja ese mínimo o aumenta el desvanecimiento para destacar la cabeza. |
| El arco final empieza más tarde de lo previsto | Revisa **Inicio sin trazas (s)**: el acumulativo comienza en su última foto, no en la primera del intervalo. |
| Los accesos porcentuales no muestran la presentación o la pausa | Esos botones revisan solo el crecimiento. Usa reproducción o el control de posición para recorrer todas las fases. |
| El terreno parece afectado por cometa o el cielo presenta cambios extraños | Revisa la máscara de cielo y compara con cometa desactivado. Pocas tomas, nubes persistentes o cambios de luz limitan la estimación del fondo. |

### Preparar el ritmo y el encuadre

1. Usa **Primera toma** y **Última** para elegir qué parte de la secuencia quieres mostrar.
2. Deja **Salto entre tomas** en 1 para empezar. Este ajuste decide si se usa cada foto o una de cada N: un salto mayor acorta el vídeo, pero el movimiento puede dar tirones.
3. Elige los **FPS**, es decir, cuántos fotogramas se reproducen por segundo.
4. Selecciona la resolución y, si hace falta, prepara un **Encuadre fijo**. Es un recorte que se mantiene durante todo el vídeo.
5. Activa **Orden inverso** si quieres reproducir la noche hacia atrás.

Con crecimiento automático, sin inicio ni pausa, 300 salidas a 25 FPS duran 12 s y a 50 FPS duran 6 s. Si usas salto 2 sobre 300 tomas, quedan 150 salidas y 6 s a 25 FPS, antes de otros descartes. Usa el resumen real de la aplicación para conocer el número final cuando fijes una duración.

Elige 1080p para una prueba rápida y 4K para más detalle si las fuentes lo permiten. Original conserva resolución para secuencias destinadas a otro editor. Recorte fijo sirve para retirar un borde o centrar el interés; revisa inicio, mitad y final para asegurarte de que el motivo no sale del rectángulo. El recorte permanece fijo durante el vídeo.

### Comparación de resultados

Para que se vea bien la diferencia, este ejemplo usa 41 tomas sintéticas, procesadas por la aplicación con el mismo revelado. En tus fotos, el resultado dependerá también del cielo y de la captura.

<figure class="app-shot"><a class="zoom-image" href="manual-assets/result-timelapse.es.png" target="_blank" rel="noopener"><img src="manual-assets/result-timelapse.es.png" alt="Salida 41 en Normal, Acumulativo y Trazas móviles con ventana de 10 tomas. Muestran el recorrido conservado; no son una reproducción animada." loading="lazy"></a><figcaption>Salida 41 en <strong>Normal</strong>, <strong>Acumulativo</strong> y <strong>Trazas móviles</strong> con ventana de 10 tomas. Muestran el recorrido conservado; no son una reproducción animada.</figcaption></figure>

### Rango, formato y encuadre

Los tres modos se eligen en **Secuencia y animación**.

- **Primera toma:** posición donde empieza el rango, contando desde 1 entre las fotos incluidas.
- **Última:** posición donde acaba; escribe 0 para llegar al final.
- **Salto entre tomas:** separación entre fotos usadas. Con 1 se usan todas; con 2, una de cada dos.
- **Orden inverso:** reproduce el rango de atrás hacia delante.

Los extremos que hayas reservado como referencias de limpieza no generan fotogramas. La duración es el número de salidas dividido entre FPS: 300 a 25 FPS duran 12 segundos. Los tiempos de inicio y pausa añaden salidas; un crecimiento largo puede repetir estados, pero el programa no interpola posiciones estelares nuevas. Comprueba el resumen para conocer la duración total.

En **Formato y encuadre** puedes elegir 24, 25, 30, 50 o 60 FPS y la resolución de salida. **1080p** y **4K** fijan alturas máximas de 1080 y 2160 píxeles: se mantiene la proporción y no se amplían las imágenes pequeñas. Si vas a continuar el trabajo en otro editor, **Original · secuencias** conserva la resolución nativa de las imágenes; esa opción no está disponible para MP4.

Para cambiar la composición, abre **Encuadre fijo…**, arrastra el rectángulo que delimitará la salida y acepta o cancela la selección. El mismo recorte se mantiene durante todo el vídeo, sin paneo ni zoom animado.

En **Trazas y reconstrucción**, ajusta la longitud de la ventana móvil, cometa, máscara, apilado mejorado y relleno. El modo normal no aplica apilado ni reconstrucción de trazas. El cometa temporal necesita una máscara de cielo para proteger el terreno.

## 15. Exposición, parpadeo y reproducción

Un timelapse puede estar demasiado oscuro o puede dar saltos de brillo entre fotos. Para el primer caso tienes **Exposición**; para el segundo, **Reducir parpadeo**. Empieza viendo una prueba sin corrección para saber cuál de los dos problemas tienes.

### Quitar saltos de brillo

1. Genera una previsualización de un tramo donde se note el salto.
2. Activa **Reducir parpadeo** y abre **Región de referencia…**. Escoge una zona amplia y estable, sin faros ni luces que aparezcan solo en algunas tomas.
3. Prueba un **Radio temporal** de 10 tomas. Este valor indica cuántas tomas vecinas se consideran a cada lado al suavizar la luminosidad; un radio mayor abarca más tiempo.
4. Regenera la vista y reproduce el mismo tramo. Comprueba que se suavicen los saltos sin borrar la evolución del amanecer o el anochecer.
5. Si un destello local hace cambiar el brillo de toda la imagen, elige otra región de referencia antes de aumentar el radio.

Las curvas ayudan a ver qué ha cambiado: naranja es la luminosidad original y cian la corregida. Mira también el vídeo; una curva suave por sí sola no asegura que la transición quede bien.

### Revisar sin exportar cada prueba

La **previsualización** es una copia temporal y reducida del vídeo para probar ajustes. Usa reproducir/pausa, los botones de avance o el control de posición para recorrerla. Si cambias las fotos o los ajustes, vuelve a generarla: mover la posición no calcula los cambios pendientes.

Antes de exportar:

- Recupera el rango completo si habías trabajado con un tramo corto.
- Mira el principio, la mitad, el final y los cambios de luz.
- Comprueba la duración. La velocidad de la vista depende del equipo; la del archivo depende del número de fotogramas y los FPS.

### Ajustes de exposición y reproducción

En los deslizadores que tienen un valor predeterminado, haz doble clic sobre la barra para recuperarlo sin restablecer los demás controles. En un control con campo numérico, el doble clic debe hacerse en la barra, no en el texto. Esta acción también está disponible en los controles correspondientes de **Trails** y del editor de máscaras.

Si ya has preparado las originales en **Trails**, activa **Aplicar revelado de las fotos** para llevar sus ajustes al vídeo, incluidas las zonas **Cielo** y **Suelo**. La opción empieza desactivada y toma el revelado de cada foto, no el de **Imagen final**. Como tampoco interpola valores entre tomas, comprueba que las diferencias de ajuste no produzcan saltos de brillo o color.

Para cambiar el brillo de todo el vídeo, utiliza **Exposición (EV)**, entre −10 y +10 EV. Si el problema son variaciones entre tomas, utiliza **Reducir parpadeo**: calcula compensaciones a partir de la región de referencia y del radio temporal, limitando la corrección de cada foto para intentar conservar los cambios graduales.

Puedes arrastrar los controles numéricos o escribir el valor y confirmarlo con <kbd>Intro</kbd>; <kbd>Escape</kbd> recupera el valor vigente. En los recuentos tendrás que usar números enteros. Algunos deslizadores amplían su rango sugerido si escribes una cifra mayor, mientras que otros mantienen límites fijos, como los de exposición o intensidad porcentual.

Las vistas se guardan temporalmente con un límite de 2 GB. Si lo superas, reduce el tramo elegido y genera otra prueba. Una vista reducida no mide el rendimiento de la exportación a resolución original.

## 16. Exportación de imágenes y vídeos

### ¿JPG, PNG, TIFF o vídeo?

| Necesidad | Salida recomendada | Qué conservar o revisar |
| --- | --- | --- |
| Compartir una fotografía | JPG de calidad alta | Revisa compresión en estrellas y gradientes oscuros. |
| Imagen sin nueva pérdida por compresión | PNG | La salida sigue siendo de 8 bits por canal. |
| Seguir revelando con más margen | TIFF de 16 bits por canal | Más tamaño; no recupera detalle ya saturado en origen. |
| Ver o compartir un vídeo | MP4, 1080p o 4K | Reproduce el archivo final para revisar movimiento y duración. |
| Montar o etalonar vídeo en otro editor | Secuencia TIFF, Original si procede | Espacio suficiente y FPS elegidos al montarla en el editor. |
| Volver a modificar decisiones | Proyecto .stproj y originales | El archivo exportado no reemplaza al proyecto. |

### Qué se va a exportar

Si está seleccionada una **Imagen final**, Exportar guarda esa versión y su revelado, aunque hayas cambiado las opciones para el próximo apilado. Para obtener esos cambios, pulsa **Apilar** y selecciona la nueva versión. Si no hay una versión seleccionada y se necesita un apilado, se calcula con la configuración actual; no confundas este caso con exportar una versión ya terminada.

### Revelar y exportar una sola foto

No necesitas una secuencia para aprovechar el revelado:

1. Deja una original incluida y selecciona su fila, en lugar de una **Imagen final** anterior.
2. Ajusta **Revelado** y, si hace falta, **Contaminación lumínica**.
3. En **Trails**, utiliza métodos que no necesiten foto de referencia para esta salida individual.
4. Pulsa **Exportar** y elige el archivo.

Se guarda a resolución original, con el revelado por zonas y la contaminación del módulo activo. No se crea una **Imagen final** ni hace falta apilar. Con una sola toma, **Timelapse** también exporta una imagen.

Después de guardar, abre el archivo y mira el color y los detalles que más hayas trabajado. Si es un vídeo, reprodúcelo hasta el final y comprueba la duración. La exportación calcula la salida; no guarda una captura reducida del visor.

### Guardar la imagen o el vídeo

En **Trails**, pulsa **Exportar** para elegir carpeta, nombre y formato. Si vas a compartir la foto, JPG suele ser una salida práctica; PNG evita pérdidas adicionales por compresión, y TIFF conserva 16 bits por canal para continuar el revelado.

La diferencia importa porque todos los apilados de **Trails**, incluido **Aclarar** sin efectos, se calculan en RGB lineal de 32 bits en coma flotante. La previsualización y las salidas JPG/PNG usan 8 bits por canal, de modo que TIFF ofrece más margen para seguir editando. Al guardar, el programa impide sobrescribir los originales importados; ten en cuenta también que no se garantiza conservar todos sus metadatos EXIF.

Para guardar una imagen:

1. Selecciona **Trails** y pulsa **Exportar**. Si falta un resultado válido, se calcula con los ajustes actuales.
2. Pulsa **Examinar…** para elegir la carpeta; escribe el **Nombre** y selecciona JPG, PNG o TIFF. El campo de carpeta se cambia con Examinar, no escribiendo directamente.
3. En JPG, ajusta **Calidad JPEG** de 10 a 100, en pasos de 10; una calidad mayor suele producir un archivo más grande. PNG y TIFF no utilizan ese control. Comprueba **Archivo resultante** y pulsa **Exportar** para confirmar. Si la salida ya existe, se pide confirmar su sustitución.

### Guardar un vídeo o una secuencia

- **MP4:** un vídeo listo para reproducir, en H.264 y sin audio. Se codifica con Windows Media Foundation.
- **Secuencia:** una carpeta de imágenes numeradas, una por fotograma. Sirve para montar el vídeo o trabajar el color en otro editor.

Para exportar desde **Timelapse**:

1. Comprueba el rango y los FPS.
2. Para un vídeo, elige **Exportar MP4…** con 1080p o 4K. Sus dimensiones se ajustan a números pares.
3. Para imágenes, elige **Exportar secuencia…**, selecciona PNG, JPG o TIFF y una carpeta. Se crea una subcarpeta propia. TIFF permite resolución original y 16 bits por canal.

Si Windows no puede codificar el MP4, exporta una secuencia y móntala en otro editor.

Cuando la previsualización te convenza, exporta para generar el archivo o la secuencia con los ajustes actuales. Si tienes que pulsar **Cancelar**, conservarás los fotogramas de secuencia ya terminados, pero se eliminará el archivo parcial. Así se evita presentar un MP4 incompleto como una exportación terminada.

Al completar una exportación de **Timelapse** se guarda también un archivo **.export.json** junto al vídeo o a la carpeta de secuencia. Conserva el orden de las tomas, los ajustes y los datos de salida para revisar cómo se generó el resultado. No es otro vídeo ni incorpora los originales. Si aparece un problema, conserva ese archivo junto al proyecto y al registro de la aplicación.

## 17. Progreso en la barra de tareas de Windows

Mientras se procesa una secuencia, el icono de StarTrail Studio en la barra de tareas muestra el avance. Te permite ver si el trabajo sigue en marcha aunque tengas la ventana minimizada.

- Una **barra con porcentaje** sigue el progreso que muestra la aplicación.
- Un **indicador en movimiento** significa que está trabajando en una fase sin porcentaje calculable, como la preparación.
- Al terminar, cancelar o fallar, el indicador desaparece. La siguiente operación empieza desde cero.

Interpreta ese porcentaje como avance del trabajo, no como una cuenta atrás. En un apilado abarca el conjunto de sus fases; en otras operaciones puede volver a empezar al pasar a la fase siguiente.

Si quieres saber qué está pasando, vuelve a la ventana: allí verás la fase, los errores o el resultado. Usa el botón de cancelación de la aplicación para detenerla y guarda el proyecto cuando termine si quieres conservar el trabajo.

## 18. Atajos

Cuando estés probando ajustes, **F5** te permite volver a calcular sin ir al menú. Puedes guardar el trabajo con **Ctrl+S** y exportarlo con **Ctrl+E**. Antes de usar este último, fíjate en el módulo activo: en **Trails** exporta una imagen y en **Timelapse**, con varias tomas, un vídeo.

Para introducir números:

- Escribe el valor y pulsa **Intro** para confirmarlo.
- Pulsa **Escape** para abandonar la entrada y recuperar el valor anterior.
- Si el deslizador tiene un valor predeterminado, haz doble clic en su barra para recuperarlo. Los otros controles se quedan como estaban.

### Lista de atajos

| Atajo | Acción |
| --- | --- |
| <kbd>F1</kbd> | Abrir la guía de usuario en el idioma de la interfaz. |
| <span class="key-combination"><kbd>Ctrl</kbd> + <kbd>N</kbd></span> | Nuevo proyecto. |
| <span class="key-combination"><kbd>Ctrl</kbd> + <kbd>O</kbd></span> | Abrir proyecto. |
| <span class="key-combination"><kbd>Ctrl</kbd> + <kbd>S</kbd></span> | Guardar proyecto. |
| <span class="key-combination"><kbd>Ctrl</kbd> + <kbd>Z</kbd></span> | **Deshacer** el último cambio del proyecto. |
| <span class="key-combination"><kbd>Ctrl</kbd> + <kbd>I</kbd></span> | **Añadir imágenes**. |
| <kbd>F5</kbd> | Apilar en **Trails**; generar previsualización en **Timelapse**. |
| <span class="key-combination"><kbd>Ctrl</kbd> + <kbd>E</kbd></span> | Exportar imagen en **Trails**; MP4 en **Timelapse**. |
| <kbd>Intro</kbd> / <kbd>Espacio</kbd> en el visor | Alternar ajuste y tamaño real. |
| <kbd>Intro</kbd> / <kbd>Escape</kbd> en entrada numérica | Confirmar / recuperar el valor anterior. |

## 19. Problemas habituales y límites

### Si el resultado no es el que esperabas

| Resultado inesperado | Prueba dirigida |
| --- | --- |
| Cambio un efecto pero exporto lo mismo | Comprueba si seleccionaste una **Imagen final** anterior. Apila de nuevo y selecciona la nueva. |
| Cometa oscurece el paisaje | Revisa máscara de cielo y método de **Suelo**; compara con cometa desactivado. |
| No puedo activar cometa o relleno | Elige **Aclarar** en **Cielo**; otros métodos conservan los valores pero no los aplican. |
| El suelo no corresponde a la foto deseada | Revisa **Fotografía de referencia** justo antes de **Apilar** y selecciona la original correcta. |
| El promedio atenúa mis estrellas | Usa **Aclarar** en **Cielo**; reserva **Promedio con rechazo** para zonas estáticas si quieres arcos. |
| Veo una costura en el horizonte | Revisa la máscara usada por ese efecto, su suavizado y si el ajuste regional es excesivo. |
| Aparecen estrellas dobles con reducción de ruido | Reduce intensidad o vecinas, compara sin reducción y revisa señal y máscara. |
| El relleno une estrellas diferentes | Compara Antes/Resultado y reconstrucción; reduce el intervalo o usa Conservador. |
| La contaminación borra estructura difusa | Reduce intensidad y revisa la máscara; la estructura puede haberse interpretado como fondo. |
| La serie cambia de color o brillo bruscamente | Revisa revelado por foto, enlaces y **Aplicar** revelado en **Timelapse** antes de aumentar antiparpadeo. |
| El vídeo pierde el principio o final | Comprueba rango, salto y uso de extremos como referencias de limpieza. |
| Una sola foto no ofrece Apilar | Expórtala con su revelado; el apilado ordinario necesita más de una entrada. |

Para buscar la causa, prueba con unas pocas fotos donde se vea el problema y cambia un ajuste cada vez. Conserva el proyecto y una versión anterior que te sirva de comparación.

### Otros problemas y límites

| Situación | Qué comprobar |
| --- | --- |
| Apilar o detectar está deshabilitado | No debe haber otra operación activa; incluye fotos válidas del mismo tamaño. La detección requiere al menos tres. |
| No se ve una corrección | Comprueba su casilla, candidatos seleccionados y vigencia del análisis; reapila o regenera la vista. |
| El resultado de cometa empieza oscuro | Los pasos acumulativos solo contienen tomas ya procesadas y sus pesos finales. |
| La máscara incluye paisaje | Edítala antes de aplicar reconstrucción o contaminación; estas propuestas no son infalibles. |
| La alineación falla | Usa primer plano con textura o desactívala; no corrige rotación ni perspectiva. |
| Faltan fotos al abrir un proyecto | Restaura sus rutas originales o vuelve a importarlas en otro proyecto. |
| Consumo alto de RAM o procesado lento | Prueba menos tomas, desactiva reconstrucción avanzada y cierra otras aplicaciones. Exportar a resolución nativa es más costoso que previsualizar. |
| No se exporta MP4 | Comprueba espacio, carpeta y disponibilidad de componentes multimedia de Windows; exporta una secuencia como alternativa. |
| Aparece un error | Copia sus detalles y conserva el contexto de fotos, ajustes y versión. Los registros están en `%LOCALAPPDATA%\StarTrail Studio\Logs`. |

Si tu flujo depende de otros formatos RAW, calibración dark/bias/flat o edición general con curvas, tendrás que preparar o terminar ese trabajo en otra herramienta: StarTrail Studio no incorpora esas funciones. Tampoco incluye actualizaciones automáticas ni sincronización en la nube. Puedes trabajar sin iniciar sesión y el procesado no envía fotografías a servicios externos.

En cuanto al resultado, la precisión de la detección y la reconstrucción depende de la escena. Por eso conviene revisar las zonas corregidas antes de dar por definitiva una exportación.

## 20. Flujos recomendados y conceptos

Aquí tienes tres recorridos completos, desde las fotos hasta la exportación. Elige el que se parezca a lo que quieres hacer; los valores de ejemplo sirven para empezar y luego puedes afinarlos con tus tomas.

- [Rastros de estrellas con limpieza](#recipe-trails): una fotografía de trazas continuas, retirando aviones o satélites que no quieras conservar.
- [Un cielo menos ruidoso con primer plano protegido](#recipe-sky-noise): reducir el grano del cielo sin arrastrar el paisaje ni borrar las trazas.
- [**Timelapse** limpio](#recipe-timelapse): un vídeo donde las estrellas se desplazan de forma natural y la exposición cambia con suavidad.

### Rastros de estrellas con limpieza

#### Cuándo te puede servir

Tienes una secuencia tomada desde un trípode y quieres reunir el recorrido de las estrellas en una sola imagen. Algunas fotos contienen aviones o satélites. El objetivo es conservar las estrellas y los meteoros que te interesen, y corregir únicamente las trazas no deseadas.

#### Antes de empezar

Necesitas al menos tres tomas consecutivas del mismo encuadre y tamaño para la limpieza temporal; las trazas cortas pueden necesitar más. Importa la secuencia completa y guarda el proyecto. RAW o TIFF de 16 bits conservan más información de entrada; también puedes trabajar con JPEG.

Como punto de partida, utiliza **Trails → Aclarar**, con cometa, relleno, apilado mejorado y reducción de ruido desactivados. Activa la alineación de cámara solo si hay pequeños desplazamientos: no es un seguimiento de las estrellas.

#### Paso a paso

1. **Crea una referencia.** Revisa las fotos incluidas y aparta las trepidadas o las que tengan luces que no quieras sumar. Deja la corrección desactivada y pulsa **Apilar** para conocer el resultado de partida.
2. **Detecta las trazas.** En **Limpieza de trazas**, pulsa **Detectar trazas** y espera a que termine la validación temporal. Puedes analizar sin activar todavía la corrección.
3. **Decide qué conservar.** Recorre las fotos con **Mostrar máscaras por tipo**. Desmarca los candidatos que quieras mantener. Deja **Estrellas** desmarcada; si has usado **Todas**, vuelve a desmarcarla.
4. **Comprueba la limpieza.** Activa **Mostrar foto con trazas eliminadas** y oculta las máscaras. Revisa la zona corregida y las estrellas que la cruzan. Si una corrección estropea detalle, desmarca ese candidato.
5. **Elige cómo tratar los extremos.** Activa **Aplicar corrección al apilar y exportar**. Con **Usar primera y última foto solo como referencia**, las dos fotos ayudan a limpiar las interiores pero no aparecen en el resultado. Si desactivas esa opción, se incluyen; las trazas de avión o satélite de los extremos pueden quedar sin corregir porque faltan vecinas a ambos lados.
6. **Apila y revela el resultado.** Pulsa **Apilar** de nuevo. Selecciona **Imagen final** para ajustar exposición, balance de blancos y contraste. Si cambias el revelado de las fotos de entrada, vuelve a apilar.
7. **Guarda la imagen y el proyecto.** Exporta TIFF de 16 bits por canal si vas a seguir editando, o JPG para compartir. Guarda también el proyecto para conservar las selecciones y los ajustes.

#### Antes de darlo por terminado

Comprueba al 100 % las zonas donde había aviones, los cruces con estrellas y el horizonte. Las estrellas deben seguir presentes y los candidatos desmarcados deben conservarse. Revisa que excluir los extremos no haya recortado más recorrido estelar del que esperabas.

Si todavía ves una traza que querías quitar, comprueba que su candidato esté marcado y que la corrección esté activada, y vuelve a apilar. Si, por el contrario, han desaparecido estrellas, revisa que no hayas seleccionado su eliminación. Una vez que la base esté limpia, podrás añadir cometa o relleno y valorar cada efecto por separado.

Consulta los detalles de [detección y limpieza](manual-pages/trail-cleanup.es.html), [revelado](manual-pages/develop.es.html) y [exportación](manual-pages/export.es.html).

### Un cielo menos ruidoso con primer plano protegido

#### Cuándo te puede servir

El paisaje está fijo y las estrellas se desplazan entre tomas. Quieres formar rastros de estrellas con un fondo menos granulado, manteniendo rocas, árboles y edificios nítidos. Esta receta está pensada para cámara fija sin montura de seguimiento.

#### Antes de empezar

Prepara tomas consecutivas con suficiente señal estelar. Para empezar con dos vecinas por lado conviene disponer de al menos cinco fotos; en los extremos se utilizan las vecinas disponibles. Estrellas ya muy alargadas, nubes o pocas estrellas pueden dificultar la alineación.

Empieza con **Tomas vecinas por lado: 2** e **Intensidad: 60 %**. Mantén desactivados apilado mejorado, cometa y relleno durante la primera comparación. Si ya revisaste la limpieza con la receta anterior, puedes conservarla.

#### Paso a paso

1. **Guarda una referencia sin reducción de ruido.** Apila con **Alinear estrellas para reducir ruido** desactivado y exporta un TIFF. Te permitirá comparar el mismo encuadre sin depender de la memoria visual.
2. **Delimita el cielo.** Abre **Apilado → Editar máscara…**. Protege el terreno y revisa el horizonte al 100 %. En ramas y hojas, borra la vegetación de la selección y añade solo los huecos de cielo.
3. **Activa la reducción.** En **Reducción de ruido del cielo**, marca **Alinear estrellas para reducir ruido**, con dos vecinas por lado e intensidad del 60 %. Esta alineación del cielo es distinta de compensar movimientos de cámara.
4. **Vuelve a apilar.** La aplicación combina tomas vecinas alineando su señal estelar antes de formar las trazas. El cálculo tarda más; las alineaciones dudosas se omiten.
5. **Compara al 100 %.** Exporta el nuevo resultado y compáralo con el TIFF de referencia. Examina el grano del fondo, las estrellas débiles y el borde del paisaje; evita juzgar solo la vista ajustada.
6. **Ajusta una cosa cada vez.** Si aparecen estrellas dobles o halos, reduce la intensidad o el número de vecinas y reapila. Si la secuencia es estable, puedes probar tres o cuatro vecinas por lado y comprobar si aporta una mejora.
7. **Termina el revelado y exporta.** Cuando la comparación te convenza, ajusta **Imagen final** y exporta TIFF de 16 bits por canal. Prueba **Mejorar fondo y señal estelar** en una comparación independiente si también quieres evaluar su tratamiento estadístico del fondo.

#### Antes de darlo por terminado

Busca una reducción del grano sin estrellas duplicadas, pérdida de señal débil ni cambios en la textura del terreno. Comprueba especialmente los árboles y las ramas contra el cielo.

Si notas cambios en el paisaje, corrige la máscara y vuelve a apilar antes de retocar la intensidad. Si las estrellas siguen deformándose, desactiva esta reducción para esa secuencia y conserva la versión de referencia. El objetivo es reducir el ruido manteniendo la posición estelar de cada toma al formar los rastros, no convertir los arcos acumulados en estrellas puntuales.

Consulta la guía de [máscara de cielo y reducción de ruido](manual-pages/sky-mask.es.html) y las opciones de [apilado](manual-pages/stacking.es.html).

### Timelapse limpio

#### Cuándo te puede servir

Quieres un vídeo de una noche donde las estrellas se mueven sobre un paisaje fijo, sin acumular rastros de una foto a la siguiente. El modo de partida es **Normal**. **Acumulativo** y **Trazas móviles** buscan otros tipos de animación.

#### Antes de empezar

Revisa el orden de la secuencia y excluye las tomas que no quieras reproducir. Si vas a eliminar aviones o satélites, prepara primero la limpieza en **Trails** como en la primera receta: las fotos incluidas y esas decisiones se comparten entre módulos.

Calcula la duración con los **fotogramas de salida**, no solo con las fotos importadas: 300 fotogramas a 25 FPS duran 12 segundos. El rango, el salto y los extremos reservados para limpieza pueden reducir esa cantidad. Comprueba el resumen de **Timelapse**.

Como punto de partida, utiliza **Normal**, **25 FPS**, **1080p**, salto **1** y orden inverso desactivado. Deja la reducción de parpadeo desactivada hasta comprobar si hace falta.

#### Paso a paso

1. **Haz una prueba corta.** En **Timelapse**, elige un tramo de la secuencia con **Primera toma** y **Última**. Conserva **Salto entre tomas: 1** para revisar todos los fotogramas de ese tramo.
2. **Prepara el encuadre.** Selecciona 1080p y 25 FPS. Usa **Encuadre fijo…** si necesitas recortar; comprueba que las partes importantes de la escena permanezcan dentro del rectángulo.
3. **Genera y recorre la previsualización.** Pulsa **Generar previsualización**. Reproduce o mueve el control de posición hasta el principio, la mitad y el final. Una vista pausada muestra solo el fotograma actual: confirma que las estrellas cambian de posición al avanzar.
4. **Corrige el parpadeo si aparece.** Si la luminosidad salta entre tomas, activa **Reducir parpadeo** y elige una **Región de referencia…** amplia y estable, evitando faros, focos y nubes que entren o salgan. Un radio temporal de 10 tomas es un punto de partida. Regenera la vista y comprueba que se conserven las transiciones naturales de luz.
5. **Decide si usar el revelado de las fotos.** Activa **Aplicar revelado de las fotos** si quieres incorporar los ajustes individuales preparados en **Trails**. No utiliza el revelado de **Imagen final** ni interpola ajustes entre tomas; revisa posibles saltos si las fotos tienen valores distintos.
6. **Recupera el rango completo.** Para usar toda la secuencia incluida, vuelve a **Primera toma: 1**, **Última: 0** y **Salto entre tomas: 1**. Comprueba la duración y genera de nuevo la previsualización después de los cambios.
7. **Exporta y revisa el archivo.** Exporta MP4 en 1080p o 4K para reproducir el vídeo. Si vas a continuar el montaje o el tratamiento de color en otro editor, exporta una secuencia TIFF de 16 bits por canal. Reproduce el resultado exportado para verificar movimiento, encuadre y duración.

#### Antes de darlo por terminado

En modo **Normal**, el paisaje puede permanecer inmóvil mientras las estrellas avanzan. Revisa varios puntos de la secuencia, los cambios de luz y la duración indicada. Si has reservado las fotos de los extremos para limpieza, no deben generar fotogramas de salida.

Si el vídeo parece una imagen fija, recorre distintas posiciones de la previsualización y comprueba que haya más de un fotograma de salida y tomas diferentes dentro del rango. Si el movimiento es correcto pero el vídeo resulta demasiado corto, incluye más tomas, reduce el salto o elige menos FPS. En este modo, cambiar los FPS modifica la duración sin crear fotogramas intermedios.

Consulta las guías de [secuencia y encuadre](manual-pages/timelapse-sequence.es.html), [exposición y parpadeo](manual-pages/timelapse-exposure.es.html) y [exportación](manual-pages/export.es.html).

### Conceptos para seguir las recetas

| Concepto | Qué significa en StarTrail Studio |
| --- | --- |
| Fotograma / toma | Una fotografía de entrada; un fotograma de vídeo es una imagen de salida. |
| Incluida | Casilla que decide si una fotografía participa en el procesado. |
| Seleccionada | Fila resaltada para navegar o sincronizar; no cambia su inclusión. |
| Candidato | Traza detectada que debe revisarse; su tipo automático es orientativo. |
| Máscara | Zona a la que se aplica un efecto; las máscaras de trazas, cielo y contaminación tienen usos distintos. |
| EV | Paso de exposición: +1 duplica y −1 divide por dos la señal. |
| FPS | **Fotogramas** por segundo; más FPS acortan el vídeo para la misma cantidad de imágenes. |
| Proyecto | Referencias y decisiones guardadas en .stproj; necesita las fotos originales. |
| Previsualización | Vista de revisión; puede ser reducida y requiere regeneración tras cambios. |
| Exportación | Imagen, vídeo o secuencia final guardada en disco. |
