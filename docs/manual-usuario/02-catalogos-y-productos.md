# 02. Catálogos, productos y diseño

- **Audiencia:** Usuarios con permiso de módulo `CATALOGS` (la edición de diseño digital es exclusiva de `OWNER`).
- **Planes donde aplica:** Todos (`FREE`, `STANDARD`, `PROFESSIONAL`, `PREMIUM`).
- **Ubicación:** **Menú → Productos**, **Menú → Catálogos** y **Menú → Resumen**.

## Reglas de negocio clave
- **Límites por plan** (validados en backend en cada escritura; **Producto terminado** y **Materia prima** tienen cuotas independientes con el mismo tope por plan):
  - **Gratis:** 1 catálogo, 1 categoría, hasta 5 productos terminados maestros y hasta 5 materias primas.
  - **Estándar:** 1 catálogo, 10 categorías, hasta 100 productos terminados maestros y hasta 100 materias primas.
  - **Profesional:** 3 catálogos, 20 categorías, hasta 500 productos terminados maestros y hasta 500 materias primas.
  - **Premium:** catálogos, categorías, productos terminados y materias primas ilimitados.
- **Maestro de Productos y reutilización multi-catálogo (`Menú → Productos`):** los **Productos terminados** se registran una sola vez (nombre, fotos, SKU, descripción, ingredientes e inventario único) y son los **únicos** que pueden vincularse a uno o más catálogos (ej. *Menú Local*, *Menú Delivery*) con una categoría propia y un **precio propio por catálogo (`PriceOverride`)** sin consumir cupo adicional ni duplicar existencias.
- **Materia prima independiente (`Menú → Productos → Materia prima`):** insumos internos con SKU automático (`MP-000001`), unidad (`kg`, `g`, `L`, `ml`, `pza`, `caja`), categoría, proveedor, costo unitario y nivel mínimo. Es de control estrictamente interno: **no se puede agregar ni publicar en catálogos públicos**.
- **Nombre único por negocio:** no se permiten dos productos terminados activos con el mismo nombre dentro del mismo negocio (sin importar categoría, catálogo o SKU; la validación ignora mayúsculas, acentos y espacios repetidos). Para variantes o presentaciones distintas utiliza un nombre diferenciador (por ejemplo, *Taco de Suadero (Sencillo)* y *Taco de Suadero (Con queso)*).
- **Categoría obligatoria en catálogos:** tanto al **crear**, **editar** o **vincular un producto existente** en un catálogo es obligatorio asignarlo a una **categoría activa** de ese catálogo (no se permiten productos sin categoría). En la vista pública, la pestaña **Todo** sigue existiendo como filtro general para ver todos los productos juntos.
- **Al menos 1 imagen obligatoria y edición en borrador:** se aceptan de **1 a 3 imágenes** por producto en formato JPEG, PNG o WebP (máximo 5 MB). No se permite guardar ni vincular a un catálogo un producto sin imágenes, ni eliminar su última imagen (sube otra primero si deseas reemplazarla). Tanto en **Menú → Productos** como en **Menú → Catálogos**, agregar fotos, marcar otra imagen como **Principal** (radio button *Establecer como principal*) o quitar una foto queda en **borrador** y solo se guarda al pulsar **Guardar producto**; si pulsas **Cancelar**, no se modifica nada.
- **Renombrado e histórico intacto:** si cambias el nombre de un producto en **Menú → Productos** por uno disponible, el nuevo nombre se refleja automáticamente en todos los catálogos donde esté vinculado; sin embargo, los **pedidos, tickets y cortes históricos conservan intacto el nombre original** que tenía el producto cuando se realizó la venta.
- El contador de productos incluye **productos activos y archivados** (puedes ver tu consumo en la tarjeta superior de `/app/catalogs`).
- **SKU único por negocio:** al crear un producto se sugiere automáticamente el siguiente folio (`PROD-00000001`, `PROD-00000002`, etc.) y no se permiten SKUs duplicados dentro del mismo negocio.
- **Personalización digital:** disponible en **todos los planes desde `FREE`** (colores, tipografía, logotipo, temas y fondos), editable únicamente por el propietario (`OWNER`). En la sección **Fondo del catálogo**, los fondos se organizan mediante un selector de categoría (*Todos los fondos*, *Primavera*, *Verano*, *Otoño*, *Invierno*, *Marcos editoriales* con 15 marcos para gastronomía y restaurantes, *Texturas y materiales*, *Gastronomía y cafetería*, *Belleza y bienestar*).
- **Precio habitual / oferta por catálogo (`Menú → Catálogos`):** la configuración de precio tachado (**Mostrar como oferta**) se gestiona exclusivamente dentro de cada catálogo (al crear, editar o vincular con **+ Agregar existente**), nunca en el maestro global. El **Precio habitual** debe ser estrictamente mayor al **Precio de venta** (`RegularPrice > Price`). En el editor se muestra una vista previa del ahorro y porcentaje (`-X%`); en el catálogo público se muestra primero el precio de venta, el precio habitual tachado (`<s>`) y la píldora `-X%`.
- **Precios en Maestro de Productos (`Menú → Productos` vs `Menú → Catálogos`):** en la columna **Catálogos donde se vende**, cada catálogo vinculado se muestra en su propia fila indicando si usa **Precio maestro** (hereda el precio base del producto maestro) o **Precio propio** (`PriceOverride`, definido directo en ese catálogo). Al editar un producto en **Menú → Productos**, el check **Aplicar este precio de venta a todos los catálogos vinculados al guardar** inicia **desmarcado por defecto** y conserva por producto la última preferencia guardada:
  - Si se guarda **marcado**, el nuevo precio reemplaza los precios propios previos para que todos los catálogos vinculados muestren el mismo precio.
  - Si se guarda **desmarcado**, solo actualiza el precio base maestro: los catálogos con **Precio maestro** se actualizan y los de **Precio propio** conservan su precio hasta editarse directo dentro de ese catálogo (mostrándose el desglose con enlace directo a cada catálogo).
- **PDF del catálogo:** habilitado en planes pagados (`STANDARD`, `PROFESSIONAL`, `PREMIUM`). Al degradar a `FREE`, se conserva la excepción de imprimir el catálogo existente sin ampliar contenido.
- **Degradación a Free:** los productos que excedan la cuota Free permanecen visibles en modo **solo lectura** (no se borran, pero no pueden editarse, archivarse ni recibir nuevas imágenes hasta renovar).
- **Despublicar un catálogo:** lo regresa a borrador (`Draft`) sin borrar datos. Si alguien escanea un QR de un catálogo pausado, verá un aviso con la marca y los catálogos activos alternativos.

## Paso a paso

### Cómo crear un catálogo
1. Ve a **Menú → Catálogos**.
2. Captura el nombre y una breve descripción opcional, y pulsa **Crear catálogo**.
3. Haz clic en el catálogo creado para abrir su editor.

### Cómo agregar una categoría
1. Dentro de **Menú → Catálogos → selecciona tu catálogo**, ve a la sección **Categorías**.
2. Escribe el nombre de la categoría (ej. *Bebidas*, *Tacos*, *Postres*) y guárdala.

### Cómo insertar o reutilizar un producto en un catálogo
1. En **Menú → Catálogos → selecciona tu catálogo**, asegúrate de tener al menos una **categoría activa** creada y ve a la sección **Productos**.
2. Para crear uno nuevo desde cero sin salir del catálogo, pulsa **+ Crear producto nuevo**, completa **Nombre** (único), **Precio**, **Categoría \*** (obligatoria), **SKU** (autogenerado o personalizado), **Descripción**, **Ingredientes** y agrega **al menos 1 imagen** (hasta 3, JPEG/PNG/WebP máx. 5 MB).
3. Para reutilizar un producto terminado que ya existe en otro catálogo o en **Menú → Productos**, pulsa **+ Agregar existente**, busca y elige el producto en el selector con autocompletado (puedes escribir su nombre o SKU), selecciona su **Categoría en este catálogo \*** (también con búsqueda/autocompletado) y define opcionalmente un **precio específico para este catálogo** sin duplicar fotos, SKU ni inventario.
4. Al pulsar **Editar** en cualquier producto de la tabla del catálogo, la pantalla se desplaza automáticamente al inicio del recuadro **Productos**. Puedes subir nuevas fotos, elegir cuál será la principal con el radio button **Establecer como principal** o marcar una foto para quitar con la `×` (siempre conservando al menos 1). Todos los cambios se aplican juntos al pulsar **Guardar producto**; si pulsas **Cancelar**, nada se modifica.
5. Tanto la tabla de **Productos** dentro del editor del catálogo (con búsqueda por nombre, SKU o descripción, filtro por categoría y miniaturas en columna **Imagen**) como la tabla de **Producto terminado** en **Menú → Productos** muestran **10 productos por página** con controles de paginación.

### Cómo personalizar colores, logo, tema y fondo (Propietario)
1. En **Menú → Catálogos → selecciona tu catálogo**, abre la sección **Personalización del catálogo**.
2. Elige estilo/distribución, tipografía, color principal, color de acento, filtra el **Fondo del catálogo** por categoría (temporadas, **Marcos editoriales**, texturas, gastronomía o belleza) y sube tu logotipo.
3. Pulsa **Guardar personalización**; los cambios se reflejan de inmediato en tu enlace público.

### Cómo publicar y descargar el código QR
1. Pulsa **Publicar catálogo** para hacerlo visible al público.
2. En **Menú → Resumen** o dentro del catálogo, usa **Ver catálogo**, **Compartir enlace** o **Ver QR** para descargar tu póster o código QR listo para imprimir.

### Cómo eliminar (archivar) un producto o un catálogo
1. **Productos:** Por integridad del historial de pedidos, tickets de Caja y movimientos de Inventario, **no existe borrado físico de productos**. En **Menú → Catálogos → selecciona tu catálogo → Productos**, pulsa **Archivar**; el producto desaparece del catálogo público, queda en estado **Archivado** y libera su lugar en el límite de productos activos.
2. **Categorías:** No se eliminan físicamente para evitar productos sin clasificación; puedes renombrarlas o mover los productos a otra categoría.
3. **Catálogos:** Puedes **Despublicar** un catálogo para pausarlo en borrador sin perder datos, o **Archivar** para quitarlo del catálogo público y liberar su espacio en tu cuota de catálogos.

## Preguntas frecuentes
- **¿Puedo tener dos productos con el mismo nombre en distintas categorías o catálogos?** No. No se permiten dos productos activos con el mismo nombre en el mismo negocio (aunque tengan distinto SKU o categoría). Si quieres vender el mismo producto en varios catálogos, vincúlalo con **+ Agregar existente**; si es otra presentación, usa un nombre diferenciador.
- **¿Los productos de Materia prima se pueden agregar a los catálogos?** No. Solo los **Productos terminados** se publican en catálogos; la **Materia prima** es estrictamente para control interno de insumos en **Menú → Productos → Materia prima** y **Menú → Inventario → Materia prima**.
- **¿Sigue existiendo la pestaña «Todo» en el catálogo público si la categoría es obligatoria?** Sí. «Todo» no es una categoría guardada sino el botón de filtro inicial para que el cliente vea todos los productos del catálogo juntos además de filtrar por cada categoría real.
- **¿Por qué no puedo guardar un producto sin imagen o eliminar su última foto?** Todo producto terminado debe tener **al menos 1 imagen** (y hasta 3) para garantizar una buena presentación en el catálogo. Si deseas cambiar la única foto, agrega primero la nueva imagen y luego quita la anterior antes de pulsar **Guardar producto**.
- **¿Si cambio el nombre de un producto en Menú → Productos, qué pasa con los catálogos y pedidos anteriores?** El nuevo nombre se actualiza automáticamente en todos los catálogos donde esté vinculado, pero los pedidos, tickets y cortes anteriores conservan intacto el nombre histórico que tenía el producto cuando se realizó la venta.
- **¿Si cambio el precio en Menú → Productos, se actualiza en todos mis catálogos?** Depende del check **Aplicar este precio de venta a todos los catálogos vinculados al guardar** (desmarcado por defecto y que conserva tu última elección por producto). Si lo **marcas**, todos los catálogos vinculados adoptan el nuevo precio (reemplazando precios propios). Si lo **dejas desmarcado**, solo cambian los catálogos marcados como **Precio maestro**; los que tienen **Precio propio** solo se modifican entrando directo al editor de ese catálogo.
- **¿Cómo pongo un precio tachado o de oferta en un producto?** Entra a **Menú → Catálogos → selecciona tu catálogo**, edita o vincula el producto, activa **Mostrar como oferta (precio de comparación en este catálogo)** e ingresa un **Precio habitual** mayor al **Precio de venta**. La carta pública mostrará el precio final, el precio habitual tachado y el porcentaje de descuento (`-X%`).
- **¿Cuántos productos por página puedo ver en la tabla de productos?** Tanto la tabla de **Producto terminado** en **Menú → Productos** como la tabla de **Productos** dentro del editor de cada catálogo muestran **10 productos por página** (con botones «← Anterior» y «Siguiente →», además de buscador y filtro).
- **¿Cómo encuentro rápido un producto o categoría cuando tengo muchos registrados?** En el editor del catálogo cuentas con buscador por nombre, SKU o descripción, filtro por categoría y paginación de **10 productos por página** (igual que en **Menú → Productos → Producto terminado**). Además, los selectores de **Producto terminado** y **Categoría** permiten escribir para autocompletar y filtrar opciones al instante.
- **¿Cómo elimino un producto?** No se borra físicamente de la base de datos; al pulsar **Archivar** en el editor del catálogo se quita del catálogo público, se marca como **Archivado** y libera su cupo de productos activos.
- **¿Por qué un producto aparece bloqueado como solo lectura?** Porque el negocio regresó a plan Gratis y supera el límite de productos de ese plan. Al renovar un plan pagado se recupera la edición.
- **¿Si pauso (despublico) un catálogo pierdo mis productos?** No, todo se conserva y puedes volver a publicarlo cuando quieras.
