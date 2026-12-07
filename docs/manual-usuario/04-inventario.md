# 04. Inventario y control de stock

- **Audiencia:** Usuarios con permiso de módulo `INVENTORY`.
- **Planes donde aplica:** `PROFESSIONAL` y `PREMIUM`.
- **Ubicación:** **Menú → Inventario**.

## Reglas de negocio clave
- **Dos pestañas independientes en Menú → Inventario:**
  1. **Producto terminado:** vinculado a los productos terminados maestros de tus catálogos, mostrando **Físico**, **Reservado**, **Disponible (`Físico - Reservado`)** y los catálogos donde se vende cada producto.
  2. **Materia prima:** inventario completamente independiente de los catálogos públicos (insumos dados de alta en **Menú → Productos → Materia prima** con su propia cuota `RawMaterialLimit` igual a `ProductLimit`), con movimientos de *Compra / Entrada*, *Salida a producción / cocina*, *Merma* y *Ajuste manual*.
- **`ControlStockEnabled`** pertenece a cada negocio y **comienza desactivado** por defecto.
- Cuando `ControlStockEnabled` está **activado** (el descuento físico está **desacoplado del cobro**):
  - Al **aceptar** un pedido (`Accepted`), el backend valida existencias **Disponibles** e incrementa **`Reservado`** (sin alterar `Físico`).
  - Durante `En preparación`, `Listo` y al registrar **cobros anticipados en Caja (`Paid`)**, el stock **permanece en `Reservado`**; Pedidos y Caja muestran un aviso recordando avanzar a **Entregado** para dar salida física definitiva.
  - Al marcar el pedido como **Entregado (`Delivered`)**, se descuenta simultáneamente **`Reservado` y `Físico`** (salida física definitiva registrada en kárdex).
  - Al **cancelar antes de entregar**, se libera únicamente **`Reservado`** (restaurando `Disponible`).
  - Al **cancelar después de entregar**, conserva el saldo físico actual y genera una notificación interna para registrar una entrada manual si el producto reingresa.
- Las existencias físicas, reservadas y niveles mínimos no pueden ser negativos; tampoco se permite una salida manual que baje el stock físico por debajo del stock reservado en pedidos activos.
- Los productos **archivados** que tenían inventario se conservan en la tabla mostrando su estado `Archivado` para mantener trazabilidad e historial de movimientos.

## Paso a paso

### Cómo activar el control automático de stock con pedidos
1. Ve a **Menú → Inventario**.
2. Activa el interruptor **Descontar existencias al aceptar pedidos**.

### Cómo dar de alta un producto en Inventario
1. Pulsa el botón **+ Agregar producto** en **Menú → Inventario → Producto terminado**.
2. Selecciona cualquiera de tus productos terminados maestros (el listado muestra nombre y SKU, incluso si el producto aún no ha sido vinculado a ningún catálogo), define la **cantidad inicial**, la **unidad** (ej. `pza`, `kg`, `lt`) y el **stock mínimo** (opcional, para alertas de stock bajo).
3. Guarda el registro.

### Cómo registrar una entrada, salida o ajuste
1. Selecciona el producto en la tabla de **Existencias** (puedes buscar por nombre/SKU, filtrar por categoría, estado o `Bajo mínimo`, y ordenar por columnas).
2. En la sección **Movimientos**, elige el tipo (`Entrada`, `Salida` o `Ajuste`), captura la cantidad y una **Nota (Opcional)**, y pulsa **Registrar movimiento**.
3. El historial inferior muestra cada cambio con saldo resultante, fecha y usuario.

## Preguntas frecuentes
- **¿Por qué un producto nuevo aparece como «Sin control de stock»?** Porque crear un producto terminado en **Menú → Productos** o en un catálogo no le asigna existencias automáticamente. Para controlar su stock debes darlo de alta en **Menú → Inventario → Producto terminado → + Agregar producto** con su existencia inicial y unidad.
- **¿Por qué aparece un producto como "Bajo mínimo"?** Porque su existencia actual es igual o menor al nivel mínimo (`ReorderLevel`) configurado; también aparecerá en las alertas del Dashboard BI.
- **¿Por qué veo un producto "Archivado" en Inventario?** Para no perder el historial de entradas, salidas y pedidos históricos asociados a ese producto.
