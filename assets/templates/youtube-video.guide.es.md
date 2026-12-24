# Cómo usar Crear vídeos de YouTube

> Una carpeta por vídeo, dividida en seis cajas según el orden de trabajo. No es un estándar oficial. Es una estructura que propone Foldy, basada en métodos que han compartido varios youtubers y en las guías de los programas de edición.

## Qué va en cada carpeta

| Carpeta | Qué va dentro | Qué no |
|---|---|---|
| **_Compartido** | Logo, intro y cierre, música y fuentes que usas en muchos vídeos | Lo que usas en un solo vídeo |
| **01_Plan** | Guion, lista de tomas, material de consulta y fuentes, condiciones del patrocinio | Grabaciones |
| **02_Grabación** | Originales de la cámara, el móvil o la grabación de pantalla | Vídeos ya editados y exportados |
| **03_Sonido** | Voz grabada aparte, música, efectos de sonido, licencias de la música | — |
| **04_Gráficos** | Fotos, rótulos, archivos de trabajo de la miniatura | La miniatura final |
| **05_Edición** | Archivos de proyecto de Premiere, DaVinci y otros editores | Grabaciones originales |
| **06_Publicación** | Vídeo terminado, Shorts, miniatura final, archivos de subtítulos | Archivos en curso |

## Árbol de ejemplo

```
YouTube/
├─ _Compartido/
└─ 2026/
   ├─ 2026-12-20_Producto_Aspiradora sin cable/
   └─ 2026-12-24_Libro_Título del libro/
      ├─ 01_Plan/
      ├─ 02_Grabación/
      ├─ 03_Sonido/
      ├─ 04_Gráficos/
      ├─ 05_Edición/
      └─ 06_Publicación/
```

## Reglas de nombres

- Patrón: `Fecha_Tema_Título`. Las carpetas se ordenan por fecha y el nombre ya dice qué tipo de vídeo es.
- Si tu canal trata un solo tema, deja el tema vacío y quedará `Fecha_Título`.
- Usa siempre la misma palabra para cada tema. Si mezclas "Libro" y "Libros", las búsquedas se dividen en dos. Busca `_Libro_` para ver solo los vídeos de libros.

## Qué guardar según el tema

| Tema | 01_Plan | Otras cajas |
|---|---|---|
| Producto | Datos del producto, condiciones del patrocinio | Tus tomas del producto en 02_Grabación |
| Película | Notas, permiso para usar escenas y carteles | Cartel en 04_Gráficos |
| Libro | Citas y números de página | Foto de la portada en 04_Gráficos |
| Actualidad | Enlaces a las noticias, fecha de consulta, fuentes de los datos | Gráficas en 04_Gráficos |

## Para mantenerlo en orden

- **Cuando empieces a editar, no muevas ni renombres los originales.** El archivo de edición recuerda dónde estaban; si cambian de sitio, los clips desaparecen en tu editor.
- El orden de carpetas de Foldy no mueve los archivos de una carpeta de vídeo, porque cada una lleva un archivo de marca oculto (`.foldy-project`).
- Elige la misma plantilla para el próximo vídeo. Si la creas dentro de la carpeta YouTube, se añade ahí y `_Compartido` queda igual.
- Después de publicar, copia la carpeta entera del vídeo a un disco externo. No borres los originales hasta comprobar la copia.
- ¿Falta espacio? Mira primero los originales sin usar de 02_Grabación. Conserva 05_Edición y 06_Publicación.

## Cuándo encaja mejor otro estilo

- Solo reúnes fotos y vídeos, sin editar → **Archivo de fotos y vídeos**
- Trabajas sobre todo con logos o carteles, no con vídeo → **Recursos de diseño y creación**
