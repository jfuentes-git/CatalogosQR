# 04. Inventario y control de stock

- **Audiencia:** Usuarios con permiso de módulo `INVENTORY`.
- **Planes donde aplica:** `PROFESSIONAL` y `PREMIUM`.
- **Ubicación:** **Menú → Inventario**.

## Reglas de negocio clave
- **`ControlStockEnabled`** pertenece a cada negocio y **comienza desactivado** por defecto.
- Cuando `ControlStockEnabled` está **activado**:
  - Al **aceptar** un pedido (`Accepted`), el backend descuenta automáticamente las existencias de cada producto (si falta configurar el producto o no hay existencia suficiente, bloquea la aceptación con un aviso claro).
  - Al **cancelar antes de entregar**, devuelve automáticamente las existencias con un movimiento registrado.
  - Al **cancelar después de entregar**, conserva el saldo actual y genera una notificación interna para registrar una entrada manual cuando el producto reingrese.
- Las existencias (`QuantityOnHand`) y niveles mínimos (`ReorderLevel`) no pueden ser negativos.
- Los productos **archivados** que tenían inventario se conservan en la tabla mostrando su estado `Archivado` para mantener trazabilidad e historial de movimientos.

## Paso a paso

### Cómo activar el control automático de stock con pedidos
1. Ve a **Menú → Inventario**.
2. Activa el interruptor **Descontar existencias al aceptar pedidos**.

### Cómo dar de alta un producto en Inventario
1. Pulsa el botón **+ Agregar producto**.
2. Selecciona el producto del catálogo, define la **cantidad inicial**, la **unidad** (ej. `pza`, `kg`, `lt`) y el **stock mínimo** (opcional, para alertas de stock bajo).
3. Guarda el registro.

### Cómo registrar una entrada, salida o ajuste
1. Selecciona el producto en la tabla de **Existencias** (puedes buscar por nombre/SKU, filtrar por categoría, estado o `Bajo mínimo`, y ordenar por columnas).
2. En la sección **Movimientos**, elige el tipo (`Entrada`, `Salida` o `Ajuste`), captura la cantidad y una **Nota (Opcional)**, y pulsa **Registrar movimiento**.
3. El historial inferior muestra cada cambio con saldo resultante, fecha y usuario.

## Preguntas frecuentes
- **¿Por qué aparece un producto como "Bajo mínimo"?** Porque su existencia actual es igual o menor al nivel mínimo (`ReorderLevel`) configurado; también aparecerá en las alertas del Dashboard BI.
- **¿Por qué veo un producto "Archivado" en Inventario?** Para no perder el historial de entradas, salidas y pedidos históricos asociados a ese producto.
