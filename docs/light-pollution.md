# Reducción de contaminación lumínica / Light pollution reduction

> Nota de distribución: las secuencias fotográficas y los resultados históricos citados no se incluyen. Para repetir revisiones con muestras, aporta imágenes propias y una carpeta de salida separada. Las cifras históricas no son resultados de validación de esta copia.

## Uso

En **Trails → Contaminación lumínica** y **Timelapse → Exposición y parpadeo** aparece **Contaminación lumínica**. Cada módulo conserva sus propios ajustes y su máscara en el proyecto. La opción está desactivada inicialmente.

1. Pulsa **Revisar máscara…**. Si todavía no hay una máscara, se propone automáticamente el cielo de la primera toma incluida. El color identifica la zona corregible; revisa especialmente el horizonte, árboles y rocas. Puedes rehacer el polígono, añadir o borrar con pincel y ajustar el suavizado. Cancelar conserva la máscara anterior.
2. Ajusta **Intensidad (%)**. El valor inicial es 60; cero conserva los píxeles si la ganancia está en 0 EV. **Comparar antes / después…** muestra una comparación de la primera toma con los ajustes, incluso si la casilla aún está desactivada, para decidir si aplicarlos.
3. Activa **Reducir fondo y dominante de color** y vuelve a apilar o a generar la previsualización de Timelapse. Exportar utiliza la misma corrección, también en las secuencias acumulativas. Los originales no se modifican.

Si activas directamente la corrección, sin revisar la máscara, se genera la propuesta automática durante el procesado. **Volver a detectar cielo…** permite revisar una propuesta nueva sin sustituir la máscara guardada hasta aceptar. Una máscara vacía vuelve al modo automático. La máscara de contaminación es independiente de la máscara de reconstrucción; si esta última no está definida, el render puede emplear la propuesta del cielo para proteger el primer plano en las operaciones lineales.

## Qué hace

Después de sustraer la contaminación, puedes recuperar o reducir luminosidad con **Ganancia del cielo (EV)**. El valor inicial es 0 y el rango va de −5 a +5: +1 EV duplica la señal y −1 EV la divide por dos. La ganancia también funciona con intensidad cero mientras la casilla del módulo permanezca activada.

Para disimular la unión cerca del horizonte, ajusta **Transición del cielo**. Suaviza la corrección hacia el interior de la máscara; 0,02 equivale a un radio del 2 % del lado corto. Revisa la selección para que esa transición siga protegiendo el paisaje. Ambos ajustes se guardan en el proyecto y se aplican a la comparación, los apilados y los vídeos.

Estas mejoras toman como referencia el ajuste de ganancia y la fusión cielo/suelo descritos en [Nebulb](https://help.nebulb.com/portal/es/kb/articles/como-hacer-un-apilado-para-reducir-mucho-la-contaminacion-luminica). No reproducen su algoritmo ni añaden alineación sideral. En el apilado mejorado también se conserva el residual RGB completo de la toma seleccionada, incluidos los canales por debajo del fondo estadístico, para evitar dominantes al mezclar estrellas, máscara y efecto cometa.

Estima un fondo RGB de baja frecuencia en una cuadrícula de 12 × 12, usando medianas de muestras interiores del cielo para reducir la influencia de estrellas aisladas. Interpola el fondo y resta su exceso sobre una referencia oscura neutra. Se trabaja en RGB lineal, antes del apilado, la exposición y la reconstrucción, con una transición hacia cero en el interior de los bordes de la máscara. No se aplica una reducción global de exposición ni un multiplicador que atenúe también la señal estelar.

La señal de una estrella sobre su fondo se conserva al sustraer el mismo fondo local. Sus píxeles absolutos también contienen contaminación y, por tanto, sí pueden bajar de valor. No se recupera información ya saturada o perdida en el JPEG. El resultado se limita a valores no negativos.

Una misma estimación, obtenida de la primera toma incluida, se aplica a toda la secuencia para evitar variaciones de corrección entre fotogramas. Si la contaminación o el encuadre cambian mucho durante la secuencia, la corrección puede quedar incompleta. La alineación, cuando está activa, mantiene las coordenadas de referencia; el recorte y el escalado de salida se aplican después. Activar la opción en Trails utiliza el motor lineal, incluso con Aclarar clásico.

La detección de cielo es una propuesta heurística para paisajes nocturnos, basada en cambios de color, luminosidad y textura. No es una segmentación infalible: nubes, horizonte poco contrastado, árboles, reflejos o cielo sin paisaje pueden requerir edición. Cuando no encuentra un límite claro, propone una región superior conservadora. La estimación del fondo puede confundir nebulosidad extensa o Vía Láctea con contaminación; utiliza una intensidad moderada y revisa la comparación. Las zonas excluidas de la máscara se conservan; la exactitud de esa protección depende de delimitar correctamente el paisaje.

El enfoque de estimar y sustraer un fondo aditivo se apoya en la [extracción de gradientes de Siril](https://siril.org/tutorials/gradient/) y la [estimación de fondo mediante mallas de Photutils](https://photutils.readthedocs.io/en/2.3.0/user_guide/background.html). La implementación es propia y no incorpora dependencias nuevas.

## English

After background subtraction, use **Sky gain (EV)** to restore or reduce sky brightness. It starts at 0 within a −5 to +5 range: +1 EV doubles the signal and −1 EV halves it. Gain still works at zero reduction strength while the module remains enabled.

Use **Sky transition** to soften the join near the horizon. It feathers the inner mask boundary, with 0.02 meaning a radius of 2% of the image's shorter side. Review the mask to keep the landscape protected. Both settings persist in projects and apply to comparisons, stacks and videos.

To preserve color during mask and comet blending, improved stacking also retains the signed RGB residuals from the selected observation.

Find **Light pollution** under **Trails → Light pollution** or **Timelapse → Exposure and deflicker**. Settings are independent for each module, saved with the project and disabled by default. Review the automatically proposed sky mask, adjust strength, compare the first frame before/after, then enable **Reduce background and color cast** and regenerate the stack or video preview. Exports use the same processing; originals remain untouched.

The correction subtracts an estimated smooth RGB background in linear light, with inward feathering at the sky boundary. It preserves stellar signal above the estimated background rather than dimming the entire image. A fixed first-frame model avoids frame-to-frame estimation flicker. Automatic sky selection may need manual adjustment, and diffuse astronomical structures or changing illumination can limit the correction. The before/after window previews the selected strength even while the option is disabled.

## Validación dirigida

```powershell
dotnet build tests/StarTrailStudio.Tests/StarTrailStudio.Tests.csproj -c Release -p:UseAppHost=false
dotnet tests/StarTrailStudio.Tests/bin/Release/net10.0-windows/StarTrailStudio.Tests.dll --test-filter "Light pollution"
dotnet tests/StarTrailStudio.Tests/bin/Release/net10.0-windows/StarTrailStudio.Tests.dll --test-filter Timelapse
dotnet tests/StarTrailStudio.Tests/bin/Release/net10.0-windows/StarTrailStudio.Tests.dll --test-filter "WPF review"
dotnet tests/StarTrailStudio.Tests/bin/Release/net10.0-windows/StarTrailStudio.Tests.dll --light-pollution-review samples/aircraft/sec02/02092026-_DSC5223.jpg artifacts/light-pollution-review
```

Las pruebas sintéticas comprueban reducción de fondo y dominante, conservación del perfil y color de estrellas y trazas por encima del fondo, ausencia de cambios en el terreno excluido, intensidad cero, cancelación, máscara automática, persistencia, igualdad de los modos normal/acumulativo/móvil y exportación TIFF. La revisión visual usa además las tomas DSC5223 y DSC5545 de las muestras. No acredita una segmentación correcta en cualquier escena.
