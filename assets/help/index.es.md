# Guía de Foldy

> **Gracias.**
> Llegué hasta aquí gracias al código abierto y a muchas personas que me ayudaron. Con ese agradecimiento, les regalo Foldy. Es gratis para todos: úsenlo con tranquilidad.
>
> — CHA SEONG HYUN

**Foldy es un gestor de archivos multifunción que encuentra archivos rápido.** Prepara por sí solo todas las unidades —unidades del trabajo, memorias USB, tarjetas de memoria e incluso Google Drive— y encuentra mientras escribe. No hay nada que configurar y nunca vuelve lento el PC de repente.

Abra esta guía cuando quiera con **F1** o con el botón **?** abajo del menú izquierdo. Primero van las funciones más usadas. Pulse **▸ Ver detalles** solo donde quiera saber más.

| | |
| --- | --- |
| Versión | {{version}} |
| Autor | CHA SEONG HYUN |
| Repositorio | https://github.com/chadolkr/Foldy |
| Licencia | GPL-3.0-or-later (gratis para todos) |

**Contenido**

1. [Muchas herramientas en un solo Foldy](#muchas-herramientas-en-un-solo-foldy)
2. [Buscar cualquier cosa](#buscar-cualquier-cosa) · Ctrl+Space
3. [Copiar y mover](#copiar-y-mover) · dos paneles, Ctrl+Shift+F5·F6
4. [Ver sin abrir](#ver-sin-abrir) · F3
5. [Liberar espacio](#liberar-espacio) · análisis de carpetas
6. [Ordenar el Escritorio y Descargas](#ordenar-el-escritorio-y-descargas)
7. [Crear carpetas con una plantilla](#crear-carpetas-con-una-plantilla) · Ctrl+Shift+T
8. [Describir sus carpetas](#describir-sus-carpetas) · campos según su trabajo, fechas, etiquetas
9. [Comprimir y extraer](#comprimir-y-extraer) · contraseña, dividir, extraer, correo
10. [Deshacer errores](#deshacer-errores) · Papelera, versiones anteriores
11. [Notas y candados](#notas-y-candados) · notas bloqueadas, caja fuerte
12. [Comparar y sincronizar dos carpetas](#comparar-y-sincronizar-dos-carpetas)
13. [Conectar con la IA](#conectar-con-la-ia)
14. [Unidades del trabajo y unidades lentas](#unidades-del-trabajo-y-unidades-lentas)
15. [Funciones para desarrolladores](#funciones-para-desarrolladores) · Git, SFTP, terminal
16. [Primer inicio](#primer-inicio)
17. [Un recorrido por la pantalla](#un-recorrido-por-la-pantalla)
18. [Tamaño del texto y ajustes](#tamaño-del-texto-y-ajustes)
19. [Atajos de teclado](#atajos-de-teclado)
20. [Actualizaciones](#actualizaciones)
21. [Enviar una idea](#enviar-una-idea)
22. [Avisar de un problema](#avisar-de-un-problema)
23. [Elegir programas gratuitos con seguridad](#elegir-programas-gratuitos-con-seguridad)
24. [Preguntas frecuentes](#preguntas-frecuentes)
25. [Para saber más](#para-saber-más)

## Muchas herramientas en un solo Foldy

Buscar archivos, ver el espacio, comparar carpetas, conectarse a servidores: para cada cosa suele hacer falta instalar y aprender un programa distinto. Foldy reúne **lo básico de cada día** de lo que estas herramientas especializadas hacen bien. Instale una sola aplicación y úselo todo en la misma ventana.

![Lo que hacen diez herramientas especializadas, con lo básico de cada una disponible en Foldy](images/es/one-app.png)

<details>
<summary>Ver detalles</summary>

| Lo que quiere hacer | Una herramienta que lo hace bien | En Foldy |
| --- | --- | --- |
| Buscar archivos por nombre | Everything | [Buscar cualquier cosa](#buscar-cualquier-cosa) |
| Abrir aplicaciones, calcular | Flow Launcher | [Buscar cualquier cosa](#buscar-cualquier-cosa) |
| Ver qué ocupa espacio | WinDirStat | [Liberar espacio](#liberar-espacio) |
| Encontrar archivos idénticos | dupeGuru | [Ordenar Descargas y carpetas](#ordenar-el-escritorio-y-descargas) |
| Copiar y mover con dos paneles | Double Commander | [Copiar y mover](#copiar-y-mover) |
| Ver sin abrir | QuickLook | [Vista previa (F3)](#ver-sin-abrir) |
| Comparar dos carpetas | WinMerge | [Comparar y sincronizar dos carpetas](#comparar-y-sincronizar-dos-carpetas) |
| Guardar archivos con contraseña | VeraCrypt | [Caja fuerte](#notas-y-candados) |
| Intercambiar archivos con un servidor (SFTP) | WinSCP | [Pestaña SFTP](#funciones-para-desarrolladores) |
| Ver cambios, hacer commit | Git | [Vista de Git](#funciones-para-desarrolladores) (necesita Git for Windows) |

- Cada una de ellas es una excelente herramienta especializada, y Foldy no sustituye todo lo que hacen. Si necesita funciones más avanzadas, úselas junto con Foldy.
- Foldy no tiene relación con los creadores de estas herramientas ni incluye sus programas. Los nombres y logotipos son de sus dueños. Cuando no está claro que se pueda usar un logotipo, mostramos un dibujo hecho por nosotros.
- Logotipos: Git (Jason Long, CC BY 3.0) · WinDirStat (WinDirStat Team, CC BY 3.0) · Double Commander (Andryei Gudyak, GPL) · QuickLook (QL-Win, GPL) · dupeGuru (Jérôme Cantin, GPL) · WinMerge (GPL) · Flow Launcher (MIT)

</details>

## Buscar cualquier cosa

Esté en el programa que esté, pulse **Ctrl+Space** y aparece un cuadro de búsqueda grande en el centro. Escriba parte de un nombre y los resultados salen al momento. **Enter** abre, **Ctrl+Enter** abre la carpeta que lo contiene, **Esc** cierra.

Además de archivos, el mismo cuadro encuentra aplicaciones, ajustes de Windows ("Wi-Fi", "impresora") y hace cálculos (`12*3+4`, `5 km to mi`). Funciona incluso con Foldy cerrado.

![Buscar cualquier cosa](images/es/quicksearch.png)

<details>
<summary>Ver detalles</summary>

**Qué puede encontrar**

- **Archivos y carpetas** en todas las unidades. A la derecha se ve una vista previa (imagen, primeras líneas, tamaño, fecha).
- **Aplicaciones** del menú Inicio, por su nombre.
- **Ajustes de Windows y Panel de control**: "pantalla", "tamaño del texto", "Administrador de dispositivos", "variables de entorno". También palabras sencillas como "controlador" o "no responde".
- **Funciones de Foldy** por su nombre: "ajustes", "análisis de carpetas".
- **Escriba como hablaría**: "ordena mis descargas", "quiero escribir una nota", "vacía la papelera", "letra más grande".
- **Cálculos y unidades**: `200*15%`, `100F`, `2 GB MB`. Enter copia el resultado.

**Cómo leer los resultados**

- Lo más adecuado aparece grande arriba, y debajo aplicaciones, ajustes, carpetas y archivos agrupados.
- Con los botones bajo el cuadro (Todo · Aplicaciones · Ajustes · Carpetas · Archivos · Funciones de Foldy) o con **Tab** ve más de un grupo. Cada grupo muestra cuántos encontró.
- Los archivos siguen saliendo al bajar.
- Con el ratón, **un clic** abre la carpeta del archivo y **doble clic** abre el archivo.
- Arrastre la barra corta de arriba para mover la ventana. La próxima vez se abre ahí.
- Un sabueso olfatea sus archivos. Desactive "Mostrar efectos de movimiento" en Ajustes para ver solo texto.

**Se prepara de antemano**

Para encontrar rápido, Foldy guarda una lista de archivos de cada unidad. Bajo cada unidad del menú izquierdo verá "Lista para buscar" o "Creando la lista · 12.345 archivos".

- Solo la primera vez tarda un poco, y ya puede buscar lo reunido hasta ese momento.
- Después solo vuelve a leer las carpetas que cambiaron.
- Las unidades del trabajo, USB, Google Drive y NAVER WORKS Drive se reúnen con suavidad en segundo plano. Si la unidad va lenta descansa más, y se detiene mientras copia.
- Elija cada cuánto se actualiza en Ajustes → General → Búsqueda rápida (cada hora, cada 6 horas, una vez al día o solo cuando yo lo pida).
- Para rehacerla ya: clic derecho en la unidad → **Rehacer la lista ahora**.

**Si el atajo choca con otro**

Si otro programa o un método de entrada chino o japonés usa Ctrl+Space, Foldy le avisa al principio y le deja elegir otra tecla. Cámbiela cuando quiera en Ajustes → Atajos.

**Buscar solo en esta carpeta**: escriba un nombre en el cuadro sobre la lista (**Ctrl+F**) y pulse Enter. Los resultados se abren en una pestaña nueva.

Foldy nunca busca en internet. Lo que escribe no sale de su PC.

</details>

## Copiar y mover

Hay dos paneles uno al lado del otro. **Arrastre** de izquierda a derecha o pulse **Ctrl+Shift+F5** para copiar, **F6** para mover. **F5** actualiza, como en el Explorador. **Supr** envía a la Papelera.

Los menús del clic derecho, arrastrar y soltar y Ctrl+C·V funcionan igual que en el Explorador de archivos.

![La pantalla de Foldy](images/es/main.png)

<details>
<summary>Ver detalles</summary>

| Para | Tecla |
| --- | --- |
| Cambiar el nombre | **F2** (o dos clics lentos) |
| Copiar / Mover | **Ctrl+Shift+F5** / **F6** (a la carpeta del otro panel. Con un solo panel a la vista, no se envía nada al panel oculto) |
| Carpeta nueva | **F7** o **Ctrl+Shift+N** |
| A la Papelera / Borrar del todo | **Supr** (o **Ctrl+D**) / **Mayús+Supr** |
| Copiar · Cortar · Pegar | **Ctrl+C / X / V** (también con el Explorador) |

- **Arrastrar y soltar**: en la misma unidad mueve, a otra unidad copia. **Mayús** mueve, **Ctrl** copia. Si lo suelta sobre una carpeta, va dentro de ella. También puede soltar sobre una carpeta de la lista de la izquierda, un nombre de carpeta en la barra de ubicación o una pestaña. Si se detiene sobre una carpeta cerrada u otra pestaña, se abre.
- **Si arrastra con Ctrl a la misma carpeta, o hace Ctrl+C y Ctrl+V,** se crea una copia como en el Explorador: `Informe - copia.docx`, luego `Informe - copia (2).docx`. También con carpetas y varios elementos. Si lo suelta sin más, no pasa nada.
- Si ya existe un archivo con el mismo nombre, Foldy pregunta "Conservar ambos / Reemplazar / Omitir" y puede hacer lo mismo con el resto.
- Si no hay espacio libre suficiente, se lo dice antes de empezar.
- Cuando copiar tarda más de 1,5 segundos, dos niños juegan al baloncesto en el panel de tareas. ¿Terminado? ¡Triple! Se puede desactivar en Ajustes.

  ![Niños jugando al baloncesto mientras se copia](images/es/jobs-mascot.png)

- Si un archivo no se puede copiar porque otro programa lo está usando, Foldy dice qué programa es (por ejemplo "Microsoft Excel lo está usando").
- Escriba letras para saltar a un archivo que empiece por ellas.
- Pestañas: **Ctrl+T** nueva, **Ctrl+W** cerrar; arrastre una pestaña para reordenarla o pasarla al otro panel. Las pestañas abiertas vuelven la próxima vez. Haga clic en una carpeta con el botón central del ratón, o clic derecho → **Abrir en una pestaña nueva**, para abrirla en otra pestaña. Clic derecho en una pestaña: **Duplicar pestaña** y **Cerrar las demás pestañas**.

</details>

## Ver sin abrir

Seleccione un archivo y pulse **F3** para abrir una vista previa sobre la lista. Vea fotos, PDF, documentos de Office, texto y código sin abrirlos.

Las notas `.md` se ven bien dentro de Foldy, y **Ctrl+Shift+I** muestra solo las imágenes, en grande.

<details>
<summary>Ver detalles</summary>

- Arrastre el borde de la vista previa para cambiar su altura. Se cierra sola al ir a otra carpeta.
- Los archivos solo en la nube, las unidades de red o lentas y los archivos SFTP se leen solo al pulsar **[Vista previa]**, para que no empiece una descarga por sorpresa.
- Los archivos de Office con contraseña y los archivos con DRM muestran un aviso en lugar de un error.
- **Markdown (.md)**: tablas, casillas, código, imágenes y esquema. **Ctrl+F** busca dentro del documento. El lápiz (**Escribir**) permite editar. Las imágenes de internet se cargan solo al pulsar [Cargar imágenes].
- **Solo imágenes** (Ctrl+Shift+I): los demás archivos solo se ocultan, nunca se mueven. **Espacio** para verlas en grande (← → siguiente, rueda para ampliar, R girar), **Ctrl+rueda** para el tamaño de las miniaturas. [Mostrar todos los archivos] lo apaga.

</details>

## Liberar espacio

Cuando el disco esté lleno, pulse **Liberar espacio** en el menú izquierdo. Elija dónde mirar y Foldy muestra qué ocupa espacio en forma de cajas grandes. Cuanto más grande la carpeta, más grande la caja.

Solo sugiere lo que se puede borrar sin peligro (temporales, cachés, carpetas que se pueden rehacer), y borrar siempre va a la Papelera.

![Análisis de carpetas](images/es/analysis.png)

<details>
<summary>Ver detalles</summary>

**Cómo usarlo**

- Pulse una caja para entrar. Clic derecho, Retroceso o el botón atrás del ratón sube un nivel.
- También en listas: carpetas más grandes, archivos más grandes, carpetas con muchos archivos, por tipo, archivos antiguos, carpetas que crecieron desde la última vez.
- Clic derecho en una unidad del menú izquierdo → Analizar para empezar ya. **F5** analiza de nuevo, **Esc** detiene.
- Las unidades listas para buscar terminan en segundos, porque Foldy no vuelve a leer el disco.

**Solo sugerencias seguras**

Carpetas temporales, cachés del navegador, instaladores antiguos, descargas sin terminar, volcados de errores, cachés de paquetes (npm, NuGet, pip…) y resultados de compilación en proyectos (node_modules, bin·obj, target…). Cada una se sugiere solo si lleva tiempo sin usarse y es lo bastante grande.

- Nunca se sugieren carpetas del sistema como Windows o Program Files.
- Los archivos de Windows Update y las instalaciones antiguas de Windows es más seguro quitarlos con Windows, así que Foldy ofrece [Abrir recomendaciones de limpieza de Windows].
- Los archivos en cuarentena del antivirus se dejan fuera a propósito. Límpielos dentro del antivirus.

**Buscar carpetas que se pueden borrar**

![Buscar carpetas que se pueden borrar](images/es/rebuildable.png)

Encuentra carpetas que se pueden rehacer y se acumulan en proyectos (node_modules, bin·obj, target, __pycache__, .venv, dist·build, Library de Unity…). Menú Ordenar → **Buscar carpetas que se pueden borrar**.

- Solo dentro de la carpeta que está viendo, de mayor a menor. Verá cuántas carpetas revisó y [Parar] detiene.
- Solo se marcan si el archivo de proyecto correspondiente está al lado (node_modules junto a package.json). Una carpeta de fotos llamada "build" no se toca.
- No se marca nada usado en los últimos 30 días ni `.git`.

**Limpiar cachés de desarrollo**: vacía las cachés de npm, NuGet, pip, Yarn, compilación de Docker y más, solo con el comando oficial de cada herramienta. No se puede deshacer, así que Foldy muestra el tamaño y pregunta una vez.

**Borrar carpetas con muchísimos archivos**

![Borrar muchos archivos](images/es/bigdelete.png)

Al borrar una carpeta con más de 5.000 archivos, Foldy pregunta antes. Lo normal es la Papelera. **[Borrado rápido]** no pasa por la Papelera y es mucho más rápido, pero no se puede deshacer. En esa confirmación, el botón por defecto es [Cancelar]. Los enlaces (uniones) se quitan como enlace; la carpeta a la que apuntan no se toca.

</details>

## Ordenar el Escritorio y Descargas

**Para ordenar la carpeta que está viendo**, pulse **[Ordenar carpeta]** en la fila de botones sobre la lista de archivos, o haga clic derecho en una carpeta y elija **Ordenar esta carpeta…**. Elija una forma, por ejemplo por tipo o por fecha, y primero verá el resultado.

Pulse **Ordenar Escritorio, Descargas, carpetas** en el menú izquierdo y Foldy pregunta paso a paso, como quien ordena una habitación. Primero muestra lo que encontró y qué pasará, y luego usted elige **[Ordenar así] [Ver detalles] [Más tarde]**.

No tira nada por su cuenta. Le dice dónde dejó cada cosa, y **[Deshacer]** lo devuelve todo a su sitio.

![Ordenar conversando](images/es/guide.png)

<details>
<summary>Ver detalles</summary>

**Ordenar el Escritorio**: los archivos sin usar en 7 días pasan a la carpeta "Archivo del Escritorio\año-mes\tipo" en el Escritorio. Los accesos directos, los archivos usados en los últimos 7 días y las carpetas se quedan.

**Ordenar Descargas**: muestra por grupos los archivos que conviene ordenar.

| Qué busca | Regla |
| --- | --- |
| Instaladores de programas ya instalados | Solo si el nombre coincide claramente con un programa instalado |
| Archivos repetidos | Mismo tamaño y contenido. Se conserva el de nombre más corto |
| Comprimidos ya extraídos | Un .zip con una carpeta del mismo nombre al lado |
| Archivos antiguos | Sin usar en 90 días (los elige usted) |

Envíe lo elegido **[A la Papelera]** o **[Archivar]** (Descargas\Archivo\año-mes).

**Limpiar registros**: los `.log` antiguos que llegan a ocupar gigas se guardan en zip mensuales en la misma carpeta (normalmente un 85 % menos). Los originales van a la Papelera solo después de comprobar que el zip coincide. **Los registros que usa una base de datos (como Oracle) y los archivos que no son texto nunca se comprimen, mueven ni eliminan, aunque se llamen `.log`.**

**Ordenar una carpeta a su manera**

![Ventana de ordenar carpetas](images/es/organize.png)

Ordene una carpeta revuelta por tipo, por fecha o con un método como PARA. Primero ve el resultado y puede desmarcar lo que no quiera mover. Los archivos idénticos se agrupan para elegir cuál conservar. Con carpetas grandes, [Cerrar y seguir] trabaja en segundo plano y le avisa al terminar.

- Los repositorios Git y las carpetas de proyectos nunca se ordenan, porque se podría romper la compilación.
- Las carpetas con archivos de edición de vídeo o diseño (Premiere, DaVinci Resolve, VEGAS, CapCut, Photoshop, etc.) tampoco se separan: al mover los originales, los clips o las imágenes podrían desaparecer en su editor.
- No se mueven archivos en uso, programas ni accesos directos.

**Un método para cada carpeta**: clic derecho en una carpeta → **Elegir cómo gestionar esta carpeta…** (PARA, Johnny.Decimal, números y fechas, por fecha). De vez en cuando Foldy revisa y le avisa en una línea si hay algo que ordenar. Se guarda en un `.foldy.md` oculto de esa carpeta, así que sigue a la carpeta.

**Etiquetas de trabajo**: seleccione archivos y pulse **Ctrl+Shift+D** para marcarlos como "Hecho". Útil al revisar muchos archivos uno a uno. [Siguiente archivo] arriba salta al siguiente sin hacer.

**Un aviso suave**: cuando se acumulan muchos archivos en el Escritorio o en Descargas, Foldy lo pregunta en una línea al iniciarse. Como mucho una vez por semana. Se apaga en Ajustes → General → Avisos de orden.

</details>

## Crear carpetas con una plantilla

¿Alguna vez quiso probar un método como PARA y se quedó atascado creando carpetas? Pulse **[Plantilla]** junto a **Nueva carpeta**, sobre la lista de archivos (**Ctrl+Shift+T**, también en el menú izquierdo), elija una y las carpetas aparecen de golpe, cada una con una nota de qué va dentro.

![Elegir una plantilla](images/es/para-template.png)

<details>
<summary>Ver detalles</summary>

**Plantillas incluidas (métodos y normas conocidos, más dos propuestas por Foldy: administración pública de Corea y YouTube)**

- **Personal y trabajo**: PARA, Johnny.Decimal, números y fechas, GTD, trabajo con clientes y proyectos, etapas de un documento, investigación y estudio, papeles de casa, documentos de la administración pública (Corea)
- **Proyectos (etapas de normas internacionales)**: gestión de proyectos (PMBOK), documentos de desarrollo de sistemas (ISO/IEC/IEEE 12207), información de construcción y diseño (ISO 19650), registros de la organización (ISO 15489)
- **Investigación y datos**: Cookiecutter Data Science, BIDS (neuroimagen), TIER investigación reproducible
- **Fotos, creación, archivo**: archivo de fotos y vídeos, recursos de diseño y creación, crear vídeos de YouTube, archivo por fecha

**PARA** reparte en cuatro lugares según "¿cuándo termina?".

| Carpeta | Qué va dentro |
| --- | --- |
| 1_Projects | Lo que hace ahora (con fecha de fin) |
| 2_Areas | Lo que cuida siempre (salud, dinero, casa) |
| 3_Resources | Material de consulta para algún día |
| 4_Archives | Lo terminado (muévalo aquí en vez de borrarlo) |

- Primero ve el resultado. Desmarque las carpetas que no necesite.
- Las carpetas que ya existen no se tocan; solo se crean las que faltan.
- Guarde su propia estructura como "Mi plantilla" y úsela de nuevo.
- ¿No sabe cuál le va? El **asistente de carpetas** hace unas preguntas y le recomienda una.

💡 Use el método que use, ponga arriba una `00_Entrada`. Deje ahí primero los archivos nuevos y repártalos una vez por semana: así nada se acumula.

**Documentos de la administración pública (Corea)** crea una carpeta por tarea, dividida por años. Si cambia el responsable, basta con entregar una carpeta. Sigue la práctica de los organismos públicos de Corea; en otros países, consulte antes las normas de su organismo.

- Cada tarea tiene `00_Traspaso`, para procedimientos y notas de traspaso, y una carpeta por año con 01_Plan, 02_Ejecución y 03_Resultados. Lo entregado al parlamento, a auditorías y a solicitudes de información va en `98_Solicitudes de datos`; los formularios y directrices, en `99_Común`.
- Para la siguiente tarea, use la plantilla dentro de Archivos de trabajo con otro número. En un año nuevo, con el mismo número y nombre solo se añade el año, y sus archivos no cambian.
- Termine los nombres en V1 si es un borrador, F1 si lo corrigió tras enviarlo a aprobación y FF si ya está aprobado.
- No guarde aquí documentos secretos ni reservados. Registre los documentos oficiales en el sistema de su organismo.
- La división por tarea y periodo y los nombres de archivo se basan en los consejos publicados por el Ministerio de Gestión de Personal de Corea. Las carpetas de plan, ejecución y resultados son una propuesta de Foldy, no una norma oficial.

**Crear vídeos de YouTube** crea una carpeta por vídeo, dividida en 01_Plan, 02_Grabación, 03_Sonido, 04_Gráficos, 05_Edición y 06_Publicación.

- Los nombres siguen `Fecha_Tema_Título`, como `2026-12-24_Libro_Título del libro` o `2026-12-24_Producto_Aspiradora sin cable`, así que el nombre ya dice qué tipo de vídeo es. Si solo trata un tema, déjelo vacío.
- Use la misma plantilla para el próximo vídeo. Si la crea dentro de la carpeta YouTube, se añade ahí y `_Compartido` (logo, música) queda igual.
- Cuando empiece a editar, no mueva los originales: los clips desaparecerían en su editor. El orden de carpetas de Foldy tampoco toca estas carpetas.
- No es un estándar oficial. Es una estructura que propone Foldy, basada en métodos que han compartido varios youtubers.

</details>

## Describir sus carpetas

El nombre de una carpeta rara vez dice hasta dónde llegó el trabajo o quién lo llevaba. Abra la carpeta y pulse **Describir**, junto a la ubicación. La ubicación completa de la carpeta, como `C:\app`, se ve en grande arriba y Foldy solo pregunta tres cosas: qué es, cómo va y para cuándo es. Basta con rellenar una. Lo que escriba se ve en la lista de carpetas y arriba, al abrir la carpeta.

![La ventana pequeña que se abre al pulsar Describir](images/es/folder-note-new.png)

![Descripciones en la lista y en la parte superior](images/es/folder-note-list.png)

<details>
<summary>Ver detalles</summary>

**Si quiere escribir más**

En la misma ventana, pulse **Añadir más** y elija su tipo de trabajo para ver los campos adecuados.

![Elegir el trabajo y describir la carpeta](images/es/folder-note-edit.png)

| Trabajo | Campos que aparecen primero | Para qué sirve |
| --- | --- | --- |
| Oficina | Estado, responsable, fecha límite, conservar hasta | Anotar quién lleva un informe o contrato y cuándo vence |
| Diseño, foto, vídeo | Cliente, estado, fecha límite, archivo final, derechos de fuentes y fotos | Saber cuál es el archivo final y hasta cuándo puede usar una foto |
| Sector público | Número, responsable, estado, conservar hasta, quién puede verlo | Copiar la lista como tabla al traspasar el puesto |
| Consultoría | Cliente, estado, responsable, fecha límite, quién puede verlo | Marcar lo terminado como "reutilizable" y encontrarlo en la próxima propuesta |
| Derecho e impuestos | Cliente, número, estado, fecha límite, conservar hasta | Buscar por número de caso o fecha |
| Investigación | Número, responsable, estado, quién puede verlo, conservar hasta | Anotar cuándo y cómo se recogieron los datos |

- También puede ver cómo se usa en **New**, arriba del menú izquierdo.
- Si la ventana es estrecha, solo se ve el lápiz o el botón pasa a la fila de abajo. También puede hacer clic derecho en una carpeta → **Editar la descripción de la carpeta…**.
- Al abrir una carpeta con varios archivos llamados "final" o "v2", Foldy pregunta una sola vez si quiere anotar cuál es el definitivo.
- No hace falta rellenarlo todo. Con elegir un estado ya se ve en la lista. Foldy recuerda su tipo de trabajo para la próxima carpeta.
- Escriba la fecha límite, por ejemplo `2026-12-31`. Si faltan 7 días o menos, o ya pasó, aparece una marca roja junto al nombre. Al poner el estado "Terminado", desaparece.
- Pulse una etiqueta sugerida para añadirla o escriba las suyas separadas por comas.

**Verlas todas juntas**: menú izquierdo **Buscar** → **Carpetas con descripción…**. Primero salen las que vencen antes.

![Todas las carpetas con descripción](images/es/folder-notes.png)

- Escriba un nombre, cliente o persona, o una etiqueta como `#entregado`. Los botones de arriba muestran solo "Vence en 7 días" o un estado.
- **Copiar como tabla para Excel** y pegar: ya tiene una lista de traspaso o de avance.
- En **Ctrl+Space**, al escribir un cliente o una etiqueta también sale la carpeta.

**Crear un índice de carpetas para el traspaso**

Abra la carpeta que va a traspasar y elija **Buscar**, a la izquierda → **Crear índice de carpetas…**. Las carpetas de dentro salen numeradas 1, 1.1, etc., con su descripción, responsable, estado, fecha límite y plazo de conservación.

- Elija cuántos niveles incluir, de 1 a 3. Las carpetas sin descripción muestran "(sin descripción)".
- **Copiar para un documento** y Ctrl+V en su informe de traspaso: aparece como tabla.
- **Guardar como archivo…** y elija Word (DOCX), Excel (XLSX), texto (TXT), Markdown (MD) o Hangul (HWPX). No hace falta una suite ofimática.
- Solo se incluyen los nombres de las carpetas y sus descripciones, no los archivos. Las carpetas ocultas no salen y solo se listan las primeras 1.000.

**Conviene saber**

- La descripción se guarda en un archivo oculto, `.folder_description.md`, dentro de la carpeta. Si copia o mueve la carpeta, va con ella. Si borra ese archivo, la descripción desaparece.
- En una carpeta compartida, quien pueda abrirla también puede leer la descripción. No escriba contraseñas.
- Si no se puede escribir en la carpeta, la descripción se guarda solo en este PC.
- En unidades lentas y de red no se muestra en la lista, solo arriba al abrir la carpeta. Las carpetas de servidor (SFTP) no admiten descripción.
- "Conservar hasta" y "Quién puede verlo" son notas para personas. Foldy no borra ni bloquea nada por ellas.

</details>

## Comprimir y extraer

Seleccione archivos o carpetas, haga clic derecho y elija **Comprimir…**. También está en **Ordenar**, en el menú izquierdo, o escriba "comprimir" en Ctrl+Space. Foldy pregunta paso a paso.

Primero aparece una lista con los archivos y carpetas del lugar actual. Lo que seleccionó ya está marcado, y también funciona sin seleccionar nada. Marque la casilla a la izquierda de lo que quiera añadir y pulse **Siguiente**. Lo marcado se conserva aunque pulse **Abrir** en una carpeta o vaya a otra.

![Elegir con casillas los archivos y carpetas que se van a comprimir](images/es/compress-pick.png)

1. **¿Poner una contraseña?** Con ella se ocultan hasta los nombres de los archivos.
2. **¿Dividir en varios archivos?** Elija el tamaño para correo (18 MB cada uno) o el que quiera.
3. **¿Dónde lo guardo?** En la misma carpeta, en el escritorio o donde prefiera.

Los originales no se tocan. La primera vez, Foldy pregunta si quiere **ajustar la compresión a su equipo** ahora. Mide una sola vez cuántos archivos conviene comprimir a la vez y recuerda el resultado. Suele tardar unos 10 segundos, o unos minutos en un equipo lento. Si está ocupado, elija **Hacerlo después**. Puede comprimir de inmediato y elegir **Ajustar a mi equipo** al terminar cualquier compresión.

**Enviar programas (.exe, etc.) por correo**: ponga una contraseña. Sin ella, servicios como Gmail bloquean el archivo. Incluso con contraseña puede bloquearse. En ese caso, súbalo a Google Drive u otra nube y envíe el enlace. No escriba la contraseña en el mismo correo; dígala por teléfono o por mensaje.

![La ventana Comprimir pregunta por la contraseña](images/es/compress-steps.png)

### Extraer un archivo comprimido

Clic derecho en el archivo comprimido → **Extraer…** y elija dónde dejarlo. Si tiene contraseña, Foldy la pide primero. También está en **Ordenar**, en el menú izquierdo, o escriba "extraer" en Ctrl+Espacio.

El archivo comprimido no se toca y no se sobrescribe nada. Si el nombre ya existe, se añade (2). Si dentro hay archivos que pueden ejecutar programas, Foldy le avisa antes.

![La ventana Extraer pregunta dónde extraer](images/es/extract-steps.png)

<details>
<summary>Ver detalles</summary>

![Medición del mejor número de tareas en paralelo](images/es/compress-tune.png)

- **Sin contraseña: `.zip`**. Se abre directamente en Windows. Con muchos archivos o con uno grande, el trabajo se reparte entre varios núcleos.
- **Con contraseña: `.7z`**. Usa cifrado fuerte (AES-256). Para abrirlo hace falta Foldy o un programa como 7-Zip. Si se olvida la contraseña, nadie podrá abrirlo, y Foldy no la guarda.
- **Archivos divididos: `.001`, `.002`…**. Póngalos todos en una carpeta y abra el `.001` con Foldy o un programa como 7-Zip.
- No se incluyen los enlaces ni los archivos que solo están en línea. Si algún archivo no se puede leer, Foldy le dice cuál.
- Si lo detiene, se quita el archivo a medio hacer. No se pueden comprimir juntos elementos de unidades distintas.
- El número de tareas en paralelo se basa en los núcleos lógicos y se mide por separado para muchos archivos pequeños y para uno grande. Se guarda solo en este PC.
- Los archivos con contraseña los crea [7-Zip](https://www.7-zip.org) (Igor Pavlov, GNU LGPL), que viene con Foldy.
- **Qué puede extraer**: zip, 7z, tar, gz, bz2, xz, rar, alz y egg, también con contraseña o divididos (`.001`, `.part1.rar`, etc.). Ponga todas las partes en una carpeta; puede elegir cualquiera. Al comprimir, Foldy solo crea zip y 7z.
- rar, alz y egg los abre un pequeño programa auxiliar basado en código abierto con licencia MIT (rarchive, unalz, unegg). Si un archivo usa un método poco común que no puede leer, Foldy se lo dice.
- **Dónde queda**: si dentro hay una sola carpeta o archivo, se deja tal cual. Si hay varios, van a una carpeta nueva con el nombre del archivo comprimido. Si lo detiene o algo falla, se quita lo ya extraído.
- **Extracción segura**: se bloquean los archivos que intentan salir de la carpeta elegida y no se crean enlaces. Si el archivo vino de Internet, lo extraído conserva esa marca para que Windows lo compruebe al abrirlo.
- Los nombres de los zip antiguos se leen según el idioma de este PC.

</details>

## Deshacer errores

Pulse **Ctrl+Z** para deshacer lo último que hizo en Foldy. Un cambio de nombre vuelve al nombre anterior, lo movido vuelve a su carpeta, las copias y carpetas nuevas van a la Papelera, y lo enviado a la Papelera vuelve a su sitio. Púlselo otra vez para retroceder más (hasta 30 pasos; se olvida al cerrar Foldy). Lo que cambió mientras tanto no se toca.

Lo que borra en Foldy va a la **Papelera**. Su tamaño se ve abajo del menú izquierdo; púlsela para abrirla.

Si al copiar en Foldy **sobrescribe** un archivo con el mismo nombre, el original se guarda 7 días. Clic derecho en el archivo → **Versiones anteriores…** para recuperarlo.

<details>
<summary>Ver detalles</summary>

- **Versiones anteriores**: elija un momento y pulse [Restaurar] (el archivo actual también se guarda, así que puede volver) o [Sacar al lado]. Se guardan en una carpeta oculta de la misma unidad, así que es al instante. Pasados 7 días, o por encima de 2 GB (o el 5 %) por unidad, se van los más antiguos. No cubre lo sobrescrito fuera de Foldy.
- **Vaciar la Papelera** no se puede deshacer, así que Foldy pregunta otra vez.
- **Borrar del todo** (Mayús+Supr) y borrar en un servidor (SFTP) tampoco se pueden deshacer, así que Foldy siempre pregunta.
- Foldy solo pregunta cuando algo no se puede deshacer. Lo que se puede deshacer, lo hace sin más.

</details>

## Notas y candados

Apunte cosas en una **Nota nueva**. Lo que deba ocultar, como la contraseña del Wi-Fi, en una **Nota bloqueada**, y los archivos y carpetas importantes en una **Caja fuerte** con contraseña. Todo está en **Proteger** del menú izquierdo.

![Nota bloqueada](images/es/memo.png)

**Copia de seguridad en un disco externo** (menú izquierdo, **Proteger**): conecta un disco externo o una memoria USB y pulsa [Hacer copia]. Solo se copian los archivos nuevos o cambiados de Escritorio, Documentos, Imágenes y Vídeos. Nunca se borra nada de la copia y, si un archivo cambió, la copia anterior se queda en la carpeta "Versiones anteriores". No se incluyen los archivos ocultos ni los que solo están en línea. Para recuperar un archivo, cópialo desde la carpeta "Copia de Foldy" del disco. Al terminar, desconecta el disco.

**Revisión contra ransomware** (menú izquierdo, **Proteger**): busca carpetas compartidas que otros PC pueden abrir sin contraseña. Solo mira, no cambia nada. Si de repente sus archivos no se abren, pulse [Creo que ya me afectó] para ver qué hacer, paso a paso. No bloquea el ransomware, así que deje el antivirus activado.

<details>
<summary>Ver detalles</summary>

**Nota nueva**: aparece `Nota nueva.md` en la carpeta actual y se abre la ventana de notas. Escriba a la izquierda y vea el resultado a la derecha. Pegue imágenes con **Ctrl+V**, arrástrelas o pulse **[Captura de pantalla]**. Con imágenes, la nota se guarda como un solo archivo `.textpack`. **Ctrl+S** guarda, y al cerrar también.

**Nota bloqueada**: crea `Nota nueva.memo.foldylock`. Pide la contraseña cada vez y se bloquea sola tras 5 minutos sin uso. El texto desbloqueado nunca queda en el disco.

**Bloquear un archivo**: clic derecho → **Bloquear (contraseña)…**. Obtiene `contrato.pdf.foldylock`; tras comprobar que se abre bien, Foldy pregunta si enviar el original a la Papelera.

**Caja fuerte**: clic derecho en una carpeta → **Guardar en una caja fuerte…**. La carpeta se convierte en un solo archivo `nombre.foldyvault`. Ábrala para ver, sacar o añadir archivos.

- **Si olvida la contraseña, ni Foldy puede abrirla.** La contraseña no se guarda en ningún sitio.
- Cifrado fuerte (AES-256), y también se ocultan los nombres de archivo. 7-Zip y similares no la abren; use Foldy.
- Las contraseñas nuevas necesitan 8 caracteres o más. Lo mejor es una frase de varias palabras.
- En un PC del trabajo, compruebe antes que cifrar archivos cumple su política de seguridad.

</details>

## Comparar y sincronizar dos carpetas

¿No sabe si es más nueva la carpeta de la memoria USB o la del PC? Ábralas en los dos paneles y pulse **Buscar → Comparar y sincronizar paneles**. Foldy le dice algo como "El lado derecho es más nuevo. Cambiaron 12 archivos."

<details>
<summary>Ver detalles</summary>

- Muestra los archivos que solo están en un lado y qué lado es más nuevo (por tamaño y fecha de cambio; 2 segundos de diferencia cuentan como iguales).
- Elija [Izquierda → Derecha], [Derecha → Izquierda] o [Lo más nuevo en ambos]. Primero muestra la lista a copiar y sincroniza cuando usted confirme.
- Nunca borra archivos que solo están en un lado ni sobrescribe uno nuevo con uno antiguo. Lo sobrescrito se guarda y [Deshacer] lo devuelve.
- Los archivos cambiados en los dos lados no se eligen solos; Foldy pregunta uno a uno.
- Si algunos archivos parecen bloqueados por ransomware (un programa malo que bloquea archivos y pide dinero), Foldy se detiene y pregunta antes de sobrescribir los buenos.
- Los repositorios Git y las carpetas de proyectos de desarrollo se omiten. Las carpetas de vídeo y diseño sí se comparan.

</details>

## Conectar con la IA

Un clic en **[Conectar con la IA]** para una aplicación de IA como Claude, y cuando pregunte "busca el presupuesto del año pasado", Foldy lo encuentra en su PC. Solo lee; nunca mueve ni borra. Todas las funciones de Foldy funcionan también sin IA.

![Conexión con IA](images/es/mcp.png)

<details>
<summary>Ver detalles</summary>

**Conectar**: **⋯ (Más) → Conectar con la IA…** abajo del menú izquierdo, o "conexión con IA" en Ctrl+Space. Solo aparecen las aplicaciones de IA instaladas en este PC (Claude Desktop, Claude Code, Codex, Gemini CLI, Cursor, VS Code, Antigravity). Al pulsar, Foldy se añade a los ajustes de esa aplicación (se guarda una copia de los ajustes originales).

**Después de conectar** (se muestra en pantalla para cada aplicación)

![Después de conectar](images/es/mcp-next.png)

1. **Cierre la aplicación de IA del todo y vuelva a abrirla.** Cerrar la ventana de Claude Desktop con la X no la cierra; use [Reiniciar Claude] en pantalla.
2. Abra una **conversación nueva**.
3. Compruebe que **foldy** está activado en la lista de herramientas y pulse [Permitir] si se lo pide.

**Pruebe a preguntar**

- "Busca el presupuesto del año pasado"
- "¿Qué carpetas ocupan más en la unidad D?"
- "Resume qué hay en mi carpeta Descargas"
- "¿Qué archivos de la carpeta de informes siguen en revisión?"

**Tranquilidad**

- Solo puede buscar archivos, listar carpetas, ver tamaños, notas de carpeta, etiquetas de trabajo y el estado de las unidades. **Todo es de solo lectura.**
- Solo ve lo que su cuenta puede ver, y nada se abre a internet.
- Viene apagado; apáguelo cuando quiera en la misma pantalla.
- Para otras aplicaciones de IA, copie los ajustes de "Añadir a mano" (`Foldy.exe --mcp`). ChatGPT solo se conecta por internet, así que no se admite por seguridad.

</details>

## Unidades del trabajo y unidades lentas

Los lugares donde las carpetas tardan en abrirse, como una unidad segura del trabajo o una unidad de red, se detectan **solos**. Foldy muestra primero la lista y deja para después el trabajo pesado, así que nunca se congela. No hay nada que configurar.

<details>
<summary>Ver detalles</summary>

- Foldy mide cada carpeta que abre. En una unidad lenta aparece **Unidad lenta** junto a la barra de ubicación.
- En unidades lentas se omiten miniaturas, iconos por archivo y comprobaciones de Git, y la vista previa se abre solo al pulsar [Vista previa].
- Si alguien añade archivos desde otro sitio, Foldy solo consulta con suavidad la hora de la carpeta cada segundo y los muestra enseguida (cada 5 segundos si la unidad va lenta).
- Una unidad que no responde nunca frena las demás pestañas ni paneles. Pulse **Esc** en esa pestaña para parar.
- Las carpetas superiores marcadas como "sistema" u "ocultas" se muestran igual que en el Explorador.
- Estas unidades también se preparan para buscar en segundo plano. Aunque cierre la ventana, Foldy sigue reuniendo hasta terminar y luego se cierra solo.
- ¿Quiere saber cómo lo hace? Vea las [notas técnicas](https://github.com/chadolkr/Foldy/blob/main/docs/TECHNICAL.en.md) (en inglés).

</details>

## Funciones para desarrolladores

Al entrar en un repositorio Git ve la rama y cuántos archivos cambiaron. Abra servidores SFTP como pestañas y suba o baje archivos arrastrando. Abra una terminal en la carpeta actual.

![Vista Git](images/es/git-changes.png)

<details>
<summary>Ver detalles</summary>

**Git** (necesita Git for Windows)

- La **barra Git** sobre la lista: rama, commits por subir y bajar (↑↓), número de cambios, [Pull] [Push] [Commit…] [Abrir vista Git].
- Junto a los nombres: **Modificado**, **Añadido**, **Nuevo**, **Conflicto**, en palabras sencillas.
- **Vista Git**: cambios (marque para hacer commit, diferencias unidas o lado a lado), historial (gráfico de ramas), Blame (quién cambió cada línea y cuándo), stash, cambiar de rama.
- El push forzado usa solo `--force-with-lease`, tras un aviso.

**SFTP y SSH**

- Conecte con el botón **SFTP** a la derecha de la barra de pestañas o **Ctrl+Shift+O**. Admite contraseñas, archivos de clave y `~/.ssh/config`.
- Un servidor nuevo muestra su huella y pregunta antes. Las contraseñas guardadas las cifra Windows.
- Al sobrescribir se escribe primero un archivo temporal y luego se cambia, así que el original sobrevive a un fallo.
- En una pestaña SFTP el botón de terminal pasa a **SSH** y abre en el mismo servidor y carpeta.

**Terminal**: el botón de la barra o **Ctrl+`** abre Símbolo del sistema o PowerShell en la carpeta actual. **Ctrl+Shift+`** lo abre como administrador (siempre lo pide Windows). Si está instalado, usa Windows Terminal.

</details>

## Primer inicio

La primera vez, Foldy ajusta lo necesario para ver bien: **tamaño del texto** (eligiendo con el aspecto real), **brillo** (claro, oscuro, como Windows) y el **atajo de búsqueda**. Luego se ve una **presentación corta** de 30 segundos.

![Presentación corta](images/es/tour.png)

<details>
<summary>Ver detalles</summary>

- La presentación se ve como un vídeo corto vertical, con la pantalla real de Foldy, una función cada vez. Pulse a la derecha para seguir, a la izquierda para volver, [Omitir] cuando quiera.
- Las escenas vistas no vuelven; tras una actualización, solo las funciones nuevas tienen escena.
- Para verla otra vez: **?** abajo del menú izquierdo → "Ver la presentación corta".
- Tras una actualización Foldy no vuelve a preguntar; una línea dice "Actualizado".

</details>

## Un recorrido por la pantalla

A la izquierda del todo está el **menú izquierdo** y a su lado **dos paneles**. El panel que usa tiene una línea de color bajo las pestañas. **Tab** pasa al otro panel.

<details>
<summary>Ver detalles</summary>

**Menú izquierdo** (de arriba abajo)

- **New**: muestra cómo se usan las novedades y para qué sirven, y le deja probarlas al momento. Desaparece al abrirlo; para verlo otra vez, pulse **?** abajo → **New: cómo usar las novedades**. También marca el lugar real de la función hasta que la use una vez. Ambos desaparecen a las dos semanas.
- **Los cuatro botones de debajo**: Buscar cualquier cosa, Liberar espacio, Ordenar Escritorio·Descargas·carpetas, Crear carpetas con una plantilla.
- **Favoritos**: la chincheta junto al título fija la carpeta actual.
- **Carpetas recientes**: Escritorio, Descargas, Documentos, Imágenes y Vídeos siempre arriba, y luego las 5 últimas que abrió. Las carpetas movidas a OneDrive se abren en su sitio real. Si usas OneDrive, su carpeta también aparece aquí, con una nube. Los archivos que solo están en línea llevan una pequeña nube en el icono y se descargan solo al abrirlos.
- **Unidades**: nombre, barra de uso (roja por encima del 90 %), espacio libre y si está lista para buscar.
- **Herramientas** en cuatro grupos: Buscar · Ordenar · Proteger · Conectar.
- **Papelera**, y abajo del todo Ajustes (**Ctrl+,**), Ayuda (**F1**) y Más (⋯).
- El botón de arriba (**Ctrl+Shift+B**) pliega el menú a solo iconos.

![La ventana que se abre desde New, arriba del menú izquierdo](images/es/new.png)

**Un panel** (de arriba abajo)

1. **Barra de pestañas**: cada pestaña tiene su color. A la derecha, botones de unidades y el botón SFTP.
2. **Barra de ubicación**: pulse una parte para ir ahí; pulse en vacío o **Ctrl+L** para escribir. Aunque la ventana sea estrecha, el hueco del extremo derecho muestra la ubicación completa, y el botón de copiar que está al lado copia la ruta de la carpeta actual.
3. **Barra de herramientas**: mostrar u ocultar la lista de carpetas (**Ctrl+B**), atrás·adelante·arriba, cuadro de búsqueda, actualizar, terminal.
4. **Fila de botones**: Nueva carpeta, Plantilla, Ordenar carpeta, Copiar, Mover, Cambiar nombre, Eliminar, Vista previa. Cada panel tiene la suya, y cada botón actúa en su propio panel. La flecha de Copiar y Mover señala el otro panel. Si el panel es estrecho, algunos botones muestran solo el icono; pase el ratón por encima para ver el nombre.
5. **Lista de carpetas | Lista de archivos**: la lista de carpetas sigue a la carpeta en la que está. Si elimina o crea una carpeta, se actualiza al momento. Siempre se ve desde el borde izquierdo; para ver el final de un nombre largo, mueva la barra de desplazamiento de abajo. Arrastre el borde para cambiar el ancho.
6. Debajo de los dos paneles: el **panel de tareas** (progreso de copia) y la **barra de estado**.

Para ver un solo panel en grande, use el botón de un panel de la barra. Solo funciona un Foldy a la vez; si lo abre otra vez, la ventana abierta pasa al frente.

</details>

## Tamaño del texto y ajustes

Si la letra es pequeña, pulse **Ctrl+=** para agrandarla y **Ctrl+-** para reducirla. **Ctrl+0** vuelve a seguir el tamaño de Windows. Abra Ajustes con **Ctrl+,**.

<details>
<summary>Ver detalles</summary>

- Por defecto sigue Configuración de Windows → Accesibilidad → **Tamaño del texto**. Texto y botones crecen a la vez, y los cuadros de diálogo y las notas se abren al mismo tamaño.
- Páginas de Ajustes: General, Apariencia, Lista, Terminal, Copia, Actualizaciones, Atajos.
- **Brillo**: como Windows · claro · oscuro · retro. **Color de acento**: naranja de Foldy o el de Windows.
- **Espaciado de la lista** (compacto · normal · amplio) y **Mostrar archivos ocultos** (**Ctrl+H**) también están en Más (⋯).
- **Idioma**: sigue a Windows (한국어, English, Español, 日本語, 简体中文; si no, inglés). Se cambia en Ajustes.
- Efectos de movimiento (baloncesto, sabueso): Ajustes → General → "Mostrar efectos de movimiento".
- Los ajustes están en `%LOCALAPPDATA%\Foldy`.

</details>

## Atajos de teclado

Cualquier orden se encuentra por su nombre con **Ctrl+Shift+P**. Cambie las teclas en Ajustes → Atajos.

<details>
<summary>Ver detalles</summary>

| Tecla | Acción |
| --- | --- |
| **Ctrl+Space** | Buscar cualquier cosa (desde cualquier programa) |
| **F1** | Esta guía |
| **F2** / **Ctrl+Shift+F5** / **F6** / **F7** | Cambiar nombre / Copiar / Mover / Carpeta nueva |
| **F3** | Vista previa |
| **Supr** / **Ctrl+D** / **Mayús+Supr** | A la Papelera / A la Papelera / Borrar del todo |
| **Tab** | Otro panel |
| **Ctrl+T** / **Ctrl+W** | Pestaña nueva / Cerrar pestaña |
| **Ctrl+Tab** / **Ctrl+Shift+Tab** | Pestaña siguiente / anterior |
| **Alt+←** / **Alt+→** / **Alt+↑** | Atrás / Adelante / Arriba |
| **Ctrl+L** | Escribir una ubicación |
| **Ctrl+Z** | Deshacer lo último que hizo |
| **Ctrl+Shift+C** | Copiar ruta (archivos y carpetas elegidos o, si no hay ninguno, la carpeta actual) |
| **Ctrl+F** | Buscar en esta carpeta |
| **F5** / **Ctrl+R** | Actualizar |
| **Ctrl+H** | Mostrar archivos ocultos |
| **Ctrl+B** | Mostrar la lista de carpetas |
| **Ctrl+Shift+B** | Plegar el menú izquierdo |
| **Ctrl+Shift+I** | Solo imágenes |
| **Ctrl+Shift+N** | Carpeta nueva |
| **Ctrl+Shift+T** | Crear carpetas con una plantilla |
| **Ctrl+Shift+O** | Conectar a un servidor SFTP |
| **Ctrl+Shift+D** | Marcar como hecho |
| **Ctrl+`** / **Ctrl+Shift+`** | Terminal / Terminal de administrador |
| **Ctrl+=** / **Ctrl+-** / **Ctrl+0** | Más grande / Más pequeño / Como Windows |
| **Ctrl+Shift+P** | Todas las órdenes |
| **Ctrl+,** | Ajustes |

</details>

## Actualizaciones

Foldy consigue las versiones nuevas por sí solo. Cuando hay una lista, aparece una ventana "Hay una versión nueva"; pulse **[Actualizar ahora]** y listo. Si hay una copia en marcha, se instala al terminar.

![Progreso de la actualización](images/update-progress.png)

<details>
<summary>Ver detalles</summary>

- Comprueba 5 segundos después de iniciarse y cada 6 horas. Solo instala tras comprobar que la hizo Foldy (firma digital).
- Mientras se instala, dos niños juegan al baloncesto en una ventanita que se cierra cuando se abre el nuevo Foldy.
- Si abres Foldy mientras se actualiza, avisa "Foldy se está actualizando" y se cierra solo. Vuelve a abrirlo en un momento.
- Funciona tras proxies de empresa usando la configuración de Windows tal cual.
- Para comprobar ya: Más (⋯) → **Buscar actualizaciones…**. Si falla, verá el motivo.
- Los ajustes y las listas para buscar se conservan tras actualizar.

</details>

## Enviar una idea

¿Algo le resulta incómodo o echa en falta una función? Pulse **Hazme esto** abajo del menú izquierdo, escríbala y pulse **Enviar**. No hace falta registrarse ni dar un correo.

![El botón Hazme esto abajo del menú izquierdo](images/es/ideas-button.png)

El desarrollador lee todas las ideas y decide. No todo se podrá incluir, pero en **Tus ideas**, en la misma ventana, verá qué pasó con la suya.

![El cuadro para escribir la idea y, debajo, el estado de tres ideas enviadas](images/es/ideas.png)

<details>
<summary>Ver detalles</summary>

- **Estado**: En revisión → Se va a incluir → Incluida. Si no es posible, dice "Esta vez no será posible". Si el desarrollador dejó una respuesta, también se ve.
- **Foldy avisa cuando está incluida.** Cuando use la versión que lleva su idea, una línea arriba de la ventana se lo dirá una sola vez.
- **¿Sin conexión?** La ventana muestra una dirección de correo. También puede escribirla y pulsar **Enviar**: se guarda en este PC y se envía sola cuando haya conexión.
- **¿Un PC que nunca tiene Internet?** Escriba la idea y pulse **Enviar desde el móvil**. Apunte al código QR con la cámara del móvil y se abrirá un correo con la dirección ([foldyfilemanager@gmail.com](mailto:foldyfilemanager@gmail.com)) y el texto ya escritos. Si el texto es largo, solo se rellena la dirección. El estado de las ideas enviadas por correo no aparece en la aplicación.

  ![El código QR que abre un correo en el móvil](images/es/ideas-phone.png)

- **Qué se envía**: su texto, el tipo de idea, la versión de Foldy y el idioma de la pantalla. No se envían su nombre ni sus archivos. Las ideas no se publican, pero no escriba nada secreto.
- **El estado solo se ve en el PC desde el que la envió.**
- Si algo falla o muestra un error, use [Avisar de un problema](#avisar-de-un-problema). Incluye registros que ayudan a encontrar la causa.

</details>

## Avisar de un problema

Si algo no va bien, pulse **Avisar de un problema** abajo del menú izquierdo. Se abre una página de GitHub con las versiones de la aplicación y de Windows y los registros recientes ya rellenados.

<details>
<summary>Ver detalles</summary>

- Foldy anota los problemas cuando ocurren y la primera vez pregunta si enviarlos (siempre / solo esta vez / no enviar). Se cambia en Ajustes → General.
- Los informes solo llevan las versiones, el error y los registros recientes. **Se quitan las ubicaciones de archivos y los nombres de usuario.**
- **Grabar un problema**: para problemas que solo pasan a veces, pulse Más (⋯) → **Empezar a grabar el problema**, repita lo que pasó y deténgalo; Foldy pregunta si enviarlo. Se apaga solo a las 24 horas.
- Archivos de registro: Más (⋯) → **Abrir la carpeta de registros**.

</details>

## Elegir programas gratuitos con seguridad

Hay muchos programas gratuitos excelentes. Pero también hay quien esconde programas dañinos en **instaladores falsos** que imitan a aplicaciones conocidas, así que no instale archivos de cualquier sitio. Antes de instalar cualquier programa (también Foldy), compruebe esto.

1. **Descargue desde el sitio oficial.** Los sitios falsos pueden salir en anuncios o arriba en los resultados de búsqueda, así que mire la dirección letra por letra. Evite los archivos de blogs o recibidos por mensajería.
2. **Compruebe quién lo hizo.** Haga clic derecho en el instalador → **Propiedades** → **Firmas digitales** para ver quién lo firmó. Si no aparece esa pestaña, el archivo no está firmado.
3. **Lea las pantallas de instalación.** Desmarque los otros programas que quiera instalar.
4. **Mantenga activados el antivirus y las actualizaciones.** No instale un archivo que le pida desactivar el antivirus. Tampoco instale archivos que prometen gratis programas de pago.

<details>
<summary>Ver detalles</summary>

**Cómo comprobar Foldy.** Todo su código fuente es público, así que cualquiera puede ver qué hace. Que sea público no garantiza por sí solo que no haya ningún problema; por eso publicamos también pruebas que usted mismo puede comprobar.

- **Direcciones oficiales**: https://github.com/chadolkr/Foldy, https://chadolkr.github.io/Foldy/ y "Foldy Desktop" en Microsoft Store. Un Foldy de cualquier otro sitio puede ser falso.
- **Firmante**: la firma digital del instalador muestra "Open Source Developer SEONG HYUN CHA".
- **Registro de creación**: los instaladores se crean con el código público en los servidores de GitHub, que guarda una [prueba de origen](https://github.com/chadolkr/Foldy/attestations).
- **Revisiones de seguridad automáticas**: el análisis de GitHub (CodeQL) busca puntos débiles cada vez que cambia el código y cada semana.
- **Nunca pide dinero**: si le pide un pago, una cuenta o una clave de licencia, es un Foldy falso.
- La [página de seguridad](https://github.com/chadolkr/Foldy/blob/main/SECURITY.md) explica cómo comprobar que su archivo es auténtico, empezando por lo más fácil.

</details>

## Preguntas frecuentes

<details>
<summary>La búsqueda solo encuentra cosas de la carpeta actual.</summary>

La preparación para buscar aún no ha terminado o está apagada. Mire el estado bajo la unidad en el menú izquierdo. La primera vez tarda de decenas de segundos a unos minutos según la unidad, y ya puede buscar lo reunido. Revise también Ajustes → General → Búsqueda rápida.

</details>

<details>
<summary>¿De verdad es gratis? ¿Funciona sin internet?</summary>

Sí. Sin anuncios ni funciones de pago. Todo funciona sin conexión. Internet solo se usa para buscar actualizaciones, los informes de problemas que acepte, las ideas que envíe y las conexiones SFTP·Git que haga usted.

</details>

<details>
<summary>¿Tengo que dejar el Explorador de archivos?</summary>

Puede usar los dos. Los menús del clic derecho, arrastrar y soltar y los atajos son como en el Explorador, así que hay poco que aprender.

</details>

<details>
<summary>La unidad segura del trabajo sale en blanco.</summary>

Pulse Más (⋯) → **Empezar a grabar el problema**, abra otra vez esa unidad, detenga la grabación y envíela.

</details>

<details>
<summary>Las actualizaciones no funcionan en la red de la empresa.</summary>

Pulse Más (⋯) → **Buscar actualizaciones**. Si sigue fallando, pegue el motivo en [Avisar de un problema](#avisar-de-un-problema). En un PC sin internet, lleve el instalador (MSI) desde otro PC en una memoria USB.

</details>

<details>
<summary>No tengo permisos de administrador.</summary>

Descargue el instalador "Solo para mí". Se instala solo para este usuario, sin pedir administrador, y se actualiza solo. La primera vez tarda un poco más en crear la lista de archivos.

</details>

<details>
<summary>Quiero quitar los dibujos animados (baloncesto).</summary>

Desactive Ajustes → General → "Mostrar efectos de movimiento".

</details>

## Para saber más

- **Notas técnicas** (en inglés): cómo está hecho Foldy (diagrama de arquitectura) y los trucos ocultos que lo hacen rápido y sin bloqueos → [docs/TECHNICAL.en.md](https://github.com/chadolkr/Foldy/blob/main/docs/TECHNICAL.en.md)
- **Sitio web**: https://chadolkr.github.io/Foldy/es/
- **Código fuente y avisos**: https://github.com/chadolkr/Foldy
- **Contacto**: [foldyfilemanager@gmail.com](mailto:foldyfilemanager@gmail.com)
- **Privacidad**: sin anuncios, sin estadísticas, sin rastreo. Sus archivos se quedan en su PC.
- **Licencia**: GPL-3.0-or-later. Cualquiera puede usarlo, cambiarlo y compartirlo gratis.
