# 02. Catálogos, productos y diseño

- **Audiencia:** Usuarios con permiso de módulo `CATALOGS` (la edición de diseño digital es exclusiva de `OWNER`).
- **Planes donde aplica:** Todos (`FREE`, `STANDARD`, `PROFESSIONAL`, `PREMIUM`).
- **Ubicación:** **Menú → Catálogos** y **Menú → Resumen**.

## Reglas de negocio clave
- **Límites por plan** (validados en backend en cada escritura):
  - **Gratis:** 1 catálogo, 1 categoría, hasta 5 productos.
  - **Estándar:** 1 catálogo, 10 categorías, hasta 100 productos.
  - **Profesional:** 3 catálogos, 20 categorías, hasta 500 productos.
  - **Premium:** catálogos, categorías y productos ilimitados.
- El contador de productos incluye **productos activos y archivados** (puedes ver tu consumo en la tarjeta superior de `/app/catalogs`).
- **SKU único por negocio:** al crear un producto se sugiere automáticamente el siguiente folio (`PROD-00000001`, `PROD-00000002`, etc.) y no se permiten SKUs duplicados dentro del mismo negocio.
- **Imágenes:** se aceptan JPEG, PNG y WebP (máximo 5 MB). Cada producto admite múltiples fotos; si eliminas la imagen principal, la siguiente pasa a ser principal automáticamente.
- **Personalización digital:** disponible en **todos los planes desde `FREE`** (colores, tipografía, logotipo, temas y fondos), editable únicamente por el propietario (`OWNER`).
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

### Cómo insertar un producto
1. En **Menú → Catálogos → selecciona tu catálogo**, ve a la sección **Productos**.
2. Completa **Nombre**, **Precio**, **Categoría**, **SKU** (autogenerado o personalizado), **Descripción** e **Ingredientes** (opcionales).
3. Guarda el producto y, si deseas, sube una o varias imágenes (JPEG, PNG o WebP).
4. Para borrar una foto específica, haz clic en la `×` superior derecha de la miniatura y confirma.

### Cómo personalizar colores, logo, tema y fondo (Propietario)
1. En **Menú → Catálogos → selecciona tu catálogo**, abre la sección **Personalización del catálogo**.
2. Elige estilo/distribución, tipografía, color principal, color de acento, fondo y sube tu logotipo.
3. Pulsa **Guardar personalización**; los cambios se reflejan de inmediato en tu enlace público.

### Cómo publicar y descargar el código QR
1. Pulsa **Publicar catálogo** para hacerlo visible al público.
2. En **Menú → Resumen** o dentro del catálogo, usa **Ver catálogo**, **Compartir enlace** o **Ver QR** para descargar tu póster o código QR listo para imprimir.

### Cómo eliminar (archivar) un producto o un catálogo
1. **Productos:** Por integridad del historial de pedidos, tickets de Caja y movimientos de Inventario, **no existe borrado físico de productos**. En **Menú → Catálogos → selecciona tu catálogo → Productos**, pulsa **Archivar**; el producto desaparece del catálogo público, queda en estado **Archivado** y libera su lugar en el límite de productos activos.
2. **Categorías:** No se eliminan físicamente para evitar productos sin clasificación; puedes renombrarlas o mover los productos a otra categoría.
3. **Catálogos:** Puedes **Despublicar** un catálogo para pausarlo en borrador sin perder datos, o **Archivar** para quitarlo del catálogo público y liberar su espacio en tu cuota de catálogos.

## Preguntas frecuentes
- **¿Cómo elimino un producto?** No se borra físicamente de la base de datos; al pulsar **Archivar** en el editor del catálogo se quita del catálogo público, se marca como **Archivado** y libera su cupo de productos activos.
- **¿Por qué un producto aparece bloqueado como solo lectura?** Porque el negocio regresó a plan Gratis y supera el límite de productos de ese plan. Al renovar un plan pagado se recupera la edición.
- **¿Si pauso (despublico) un catálogo pierdo mis productos?** No, todo se conserva y puedes volver a publicarlo cuando quieras.
