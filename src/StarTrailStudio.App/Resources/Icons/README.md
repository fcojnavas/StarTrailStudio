# Icono de StarTrail Studio

Diseño vectorial original: arcos de estrellas en cian, lavanda y blanco sobre fondo nocturno, con una estrella cálida. El fondo exterior es transparente.

- `startrails.svg`: fuente editable, 1024 × 1024 y viewBox de 256 unidades.
- `startrails.ico`: imágenes de 16, 20, 24, 32, 40, 48, 64, 96, 128 y 256 píxeles para Windows.
- PNG de esos tamaños y de 512 y 1024 píxeles.
- El proyecto incorpora el ICO como icono del ejecutable y de la ventana; la cabecera usa el PNG de 64 píxeles.

Para regenerar los archivos, desde la raíz del proyecto ejecuta `./tools/Generate-AppIcon.ps1`. Requiere ImageMagick (`magick`) en PATH; no es necesario para compilar porque los recursos generados se incluyen en el proyecto.

Los proyectos `.stproj` tienen un icono propio: la misma marca dentro de una hoja con esquina doblada. Su fuente es `startrails-project.svg`; `./tools/Generate-ProjectIcon.ps1` genera los PNG y el ICO multirresolución. El ICO se copia a la salida de compilación y publicación para que Windows pueda usarlo.
