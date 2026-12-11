# 05. Caja, sesiones, cortes y múltiples cajas físicas

- **Audiencia:** Usuarios con permiso de módulo `CASHIER` (la administración de cajas físicas es exclusiva del Propietario).
- **Planes donde aplica:** **Profesional** (hasta **2 cajas activas**) y **Premium** (hasta **10 cajas activas**).
- **Ubicación:** **Menú → Caja**.

## Reglas de negocio clave
- **Registro interno (sin pasarela al comprador):** Caja registra pagos recibidos por el negocio en **Efectivo**, **Terminal / Tarjeta**, **Transferencia** u **Otro**; no procesa cobros en línea al cliente final.
- **Límite de cajas físicas por plan:**
  - Cada negocio inicia automáticamente con **Caja Principal (`CAJA-1`)**.
  - **Plan Profesional:** máximo **2 cajas físicas activas** (por ejemplo *Caja Principal* y *Barra*).
  - **Plan Premium:** máximo **10 cajas físicas activas** (por ejemplo *Caja Principal*, *Barra*, *Terraza*, *Domicilio*, etc.).
  - En la parte superior de **Menú → Caja** siempre verás cuántas cajas activas tienes y cuántas te quedan disponibles por crear según tu plan.
  - No se puede desactivar una caja que tenga una sesión abierta ni dejar el negocio sin al menos 1 caja activa. Desactivar una caja conserva intactos todos sus cortes históricos.
- **Cuándo se puede cobrar un pedido:**
  - **Todas las modalidades (`Entrega a domicilio`, `Recoger en el negocio` y `Consumo en el local`):** permiten cobro anticipado desde **`Pendiente de confirmación`** hasta **`Entregado`** (exceptuando únicamente pedidos **`Rechazados`** o **`Cancelados`**).
  - Si cobras un pedido antes de **`Entregado`**, el pedido **permanece abierto** en **Menú → Pedidos** y los productos **se descuentan del inventario físico hasta que el pedido sea marcado como `Entregado`**.
  - **Pedidos ya cobrados:** si un pedido ya fue pagado en Caja no puede marcarse como `Rechazado`; solo podrá anularse mediante `Cancelar`.
- **Entradas y retiros de efectivo en sesión abierta:** mediante los botones **`+ Entrada`** y **`− Retiro`** en la sesión activa, el cajero puede registrar ingresos manuales (*Cambio / Morraya*, *Aporte de propietario*, *Otro*) o retiros (*Pago a proveedor*, *Gasto operativo*, *Retiro a caja fuerte / banco*, *Propinas*, *Otro*). Los retiros validan que exista saldo disponible en gaveta (`Fondo inicial + Cobros en efectivo + Entradas − Retiros`), son inmutables (sin borrado/edición) y no se suman como ventas ni afectan KPIs de ingresos.
- **Arqueo ciego en el cierre (Corte Z):** al pulsar **Cerrar sesión y generar corte**, el cajero captura el **Efectivo contado físicamente** sin ver previamente el esperado ni la diferencia; al confirmar el cierre se revela el desglose completo (`Fondo inicial`, `+ Cobros en efectivo`, `+ Entradas`, `− Retiros`, `= Efectivo esperado`, `Contado` y `Diferencia`) y se puede imprimir el **Corte Z** con el detalle de movimientos.
- **Sesiones independientes y cortes de caja (Corte Z):**
  - Al generar un corte de caja, la sesión se cierra de forma **inmutable** y esa caja física **bloquea nuevos cobros** hasta abrir una nueva sesión.
  - Si llega un nuevo pedido o cobro después del cierre, debes pulsar **Abrir nueva sesión de caja**: el sistema muestra los cortes previos del día (folio, fecha, cajero y total), solicita el **fondo inicial** y abre una nueva sesión independiente vinculada al corte anterior.
  - Si cancelas la apertura, la caja permanece cerrada y puedes consultar o imprimir cortes anteriores o seleccionar otra caja disponible (nunca se agregan ventas a un corte ya cerrado).
  - **Entrega de responsabilidad (relevo de turno) con arqueo rápido de efectivo:** si otro cajero ya tiene una sesión abierta en la misma caja física, no se genera una sesión duplicada y el cajero entrante queda bloqueado hasta pulsar **Continuar sesión (entrega de turno)**. En ese modal puede capturar el **efectivo contado físicamente al recibir (arqueo rápido)** para que el sistema calcule y guarde la diferencia (cuadrado, sobrante o faltante) exacta al momento del relevo, deslindando responsabilidades antes del corte final.
  - **Consolidado diario sin duplicados:** al cerrar la nueva sesión se genera un nuevo corte independiente; el resumen consolidado del día suma todos los cortes y la sesión activa sin duplicar ventas ni pagos.

## Paso a paso

### Cómo administrar tus cajas físicas (Propietario)
1. Ve a **Menú → Caja** y consulta el recuadro superior de cuota de cajas de tu plan.
2. Pulsa **⚙ Administrar cajas** para crear nuevas cajas con nombre propio (ej. *Barra*, *Terraza*), renombrarlas o activarlas/desactivarlas.

### Cómo cobrar un pedido e imprimir el ticket
1. Ve a **Menú → Caja** (o pulsa **Cobrar / Ticket en Caja** desde **Menú → Pedidos**).
2. Selecciona la caja física activa en la barra superior y elige el pedido en la pestaña **Por cobrar**.
3. Selecciona el método de pago (**Efectivo**, **Terminal / Tarjeta**, **Transferencia** u **Otro**), captura el monto recibido en efectivo si aplica y pulsa **Registrar cobro**.
4. Pulsa **Imprimir ticket** para emitir el comprobante térmico.

### Cómo generar un corte de caja y abrir una nueva sesión si llegan más cobros
1. En **Menú → Caja**, pulsa **Generar corte de caja**, verifica el **Fondo inicial**, ingresa el **Efectivo contado físicamente** (el sistema calcula automáticamente si está Cuadrado, con Sobrante o con Faltante) y confirma.
2. La caja quedará cerrada y podrás imprimir el comprobante del corte desde el banner o desde **Cortes cerrados del día**.
3. Si posteriormente necesitas cobrar un nuevo pedido, pulsa **Abrir nueva sesión de caja**, revisa los cortes existentes, captura el fondo inicial y confirma.

## Preguntas frecuentes
- **¿Cuántas cajas físicas puedo tener según mi plan?** El plan **Profesional** permite hasta **2 cajas activas** y el plan **Premium** hasta **10 cajas activas**.
- **¿Qué pasa si otro cajero ya abrió la caja?** No se crea otra sesión duplicada; usa **Entrega de responsabilidad** para continuar la sesión activa registrando el relevo de turno.
- **¿Cómo registro entradas o retiros de efectivo durante el turno?** Con una sesión de caja abierta, pulsa **`+ Entrada`** o **`− Retiro`**, captura el monto y selecciona el motivo (si eliges *Otro*, agrega una nota descriptiva). Los retiros validan que haya saldo disponible en gaveta y se reflejan automáticamente en el arqueo y en el ticket del Corte Z.
- **¿Cómo funciona el arqueo ciego al cerrar la caja?** Al pulsar **Cerrar sesión y generar corte**, cuentas y capturas primero el efectivo físico sin ver el monto esperado. Al confirmar, el sistema revela el desglose completo (fondo, cobros en efectivo, entradas, retiros, esperado y diferencia) y habilita la impresión del comprobante.
- **¿Si genero dos cortes el mismo día se duplican mis ventas?** No. Cada corte incluye únicamente los cobros de su propia sesión y el consolidado del día suma todos sin duplicar ventas ni pagos.
- **¿Puedo cobrar un pedido antes de entregarlo?** Sí. En las tres modalidades (**Entrega a domicilio**, **Recoger en el negocio** y **Consumo en el local**) puedes registrar el cobro desde **Pendiente de confirmación** hasta **Entregado** (excepto pedidos rechazados o cancelados). El pedido permanecerá abierto y su inventario físico se descontará hasta marcarlo como **Entregado**; además, si ya está cobrado, no podrá rechazarse (solo cancelarse).
