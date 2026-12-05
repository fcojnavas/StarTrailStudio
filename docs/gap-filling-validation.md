# Validación del relleno de huecos

> Nota de distribución: las secuencias fotográficas y los resultados históricos citados no se incluyen. Para repetir revisiones con muestras, aporta imágenes propias y una carpeta de salida separada. Las cifras históricas no son resultados de validación de esta copia.

> Limpieza del 27-09-2026: se retiraron los archivos temporales de `artifacts/` citados en esta guía. Las mediciones se conservan como historial; las pruebas se conservan; las fotografías de muestra no se incluyen en esta copia.

Revisión del 20 de septiembre de 2026 sobre los dos JPEG de `samples/apilado`, de 8256 × 5504 píxeles.

El método anterior buscaba segmentos en ocho direcciones discretas. En la muestra con reducción de huecos aparecen conexiones transversales entre trazas próximas, especialmente visibles en el cielo izquierdo. Aumentar únicamente su radio habría aumentado este riesgo.

Para reducir esas conexiones falsas, el nuevo método estima la tangente local mediante un tensor de gradientes y vuelve a medirla dentro de los segmentos intactos. Solo acepta un hueco si encuentra orientación compatible y contraste sostenido en ambos extremos.

La interpolación de color se calcula sobre una copia y conserva el alfa, de modo que los píxeles recién rellenados no se utilizan para detectar nuevas conexiones. Con este criterio, la intensidad predeterminada pasa de 0,5 a 0,85 y el radio de producción pasa de 3 a 6 píxeles por cada 2200 píxeles de lado mayor, con un máximo de 24.

## Comprobación sobre la muestra

Se ha procesado el JPEG sin relleno a resolución completa, con radio 23. El resultado está en `artifacts/gap-review/full-improved.png`. Esta comprobación aísla el relleno sobre el JPEG aportado; no equivale a repetir el apilado desde las tomas originales.

- Tiempo observado de relleno, cálculo de estadísticas y guardado PNG: 10,59 segundos, sin incluir la decodificación.
- Píxeles modificados: 1.111.469 (2,446 %). El incremento medio del máximo cambio RGB por píxel fue 1,0008 niveles sobre 255; no es una medición de luminancia.
- El recorte de terreno de 1200 × 800 situado en (3000, 4000) permanece idéntico, comprobado con comparación de píxeles.
- `artifacts/gap-review/comparison.png` muestra, de izquierda a derecha, original sin relleno, relleno anterior aportado y nuevo relleno. Son recortes sin redimensionar de 400 × 350 situados en (1170, 850). En este detalle se reducen las discontinuidades pequeñas sin la malla transversal visible en la versión anterior.

Las interrupciones largas siguen presentes. El método no garantiza reconstruir todos los huecos: rechaza los que superan el radio y aquellos cuya continuidad no puede confirmar. El contraste bajo, la proximidad de otras trazas y la curvatura también pueden limitar el relleno.

## Pruebas automatizadas

La batería de 23 pruebas pasa en Release. La regresión nueva cubre diez ángulos entre 0 y 173 grados, huecos fuera del radio, trazas paralelas, bordes de primer plano, imágenes pequeñas y conservación del alfa. La prueba previa verifica además interpolación de color y protección de estrellas aisladas.

Para repetir únicamente las pruebas de huecos:

```powershell
dotnet run -c Release --project tests/StarTrailStudio.Tests -- --gap-tests
```

Para procesar una imagen de comparación (radio opcional):

```powershell
dotnet run -c Release --project tests/StarTrailStudio.Tests -- --gap-review entrada.jpg salida.png 23
```
