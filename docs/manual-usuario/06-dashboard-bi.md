# 06. Dashboard BI

- **Audiencia:** Usuarios con permiso de módulo `DASHBOARD`.
- **Planes donde aplica:** `PROFESSIONAL` y `PREMIUM`.
- **Ubicación:** **Menú → Dashboard BI**.

## Reglas de negocio clave
- Calcula indicadores en tiempo real exclusivamente sobre los datos del negocio autenticado (`TenantId`), respetando su zona horaria (`TimeZoneId`).
- Permite comparar el desempeño por rango de tiempo: **Hoy (`today`)**, **Últimos 7 días (`7d`)**, **Últimos 30 días (`30d`)** y **Últimos 90 días (`90d`)**, mostrando la variación porcentual frente al periodo inmediato anterior.
- **Ingresos cobrados y ventas:** los KPIs de ingresos, pedidos cobrados, ticket promedio, ventas diarias, productos estrella, canales de entrega, métodos de pago y horas pico se calculan **únicamente sobre pedidos cobrados en Caja (`Paid`)** vinculados a clientes de la tabla `Clientes`, descartando históricos no registrados.
- **Seguimiento por estatus:** incluye el desglose completo de todos los estatus del pedido en el periodo (*Pendiente de confirmación*, *Aceptado*, *En preparación*, *Listo*, *Entregado*, *Cancelado* y *Rechazado*), además del resumen de **No entregados** y **Cancelados / Rechazados**.
- El indicador **"Entregados sin cobrar"** cuenta pedidos en estado `Delivered` con `PaymentStatus = Unpaid` para ayudarte a detectar cobros pendientes de registrar en Caja.

## Qué información puedes consultar
- **KPIs ejecutivos:** **Ingresos cobrados** (con monto por cobrar como referencia), **Pedidos cobrados** (con conteo de no entregados y cancelados/rechazados), ticket promedio (AOV), promedio de artículos por pedido y pulso operativo de pedidos en curso.
- **Tendencia de ventas diarias:** gráfico de ingresos cobrados y volumen de pedidos por día.
- **Top 5 productos estrella:** los más vendidos (en pedidos cobrados) por ingreso, cantidad y participación porcentual.
- **Canales de entrega y métodos de pago:** distribución entre Domicilio, Mesa y Recolección, y desglose de cobros en Caja (Efectivo, Terminal, Transferencia, Otro).
- **Horas pico y salud de clientes:** horarios con mayor demanda, **Top clientes con mayor consumo en el mes ($)**, **clientes nuevos vs. recurrentes**, **consumo promedio por cliente** y **clientes en riesgo (+30 días sin pedir)** (calculados exclusivamente sobre pedidos ya **cobrados en Caja** vinculados a clientes registrados en el directorio `Clientes`, excluyendo `Público en General`).
- **Pedidos por estatus (separados sin mezclar montos cobrados con no cobrados):**
  - **Pedidos NO cobrados (Saldos por cobrar):** desglose por *Pendiente de confirmación*, *Aceptado*, *En preparación*, *Listo* y *Entregado (sin cobrar)* con cantidad y monto pendiente.
  - **Pedidos cobrados por estatus:** desglose de órdenes con cobro confirmado en Caja (*Entregado y cobrado*, *Listo — cobro anticipado*) con cantidad y monto cobrado.
  - **Cancelados y rechazados:** cantidad y monto que representaban las órdenes no concretadas (*Cancelado* y *Rechazado*).
- **Alertas de inventario e insights accionables:** productos bajo mínimo y recomendaciones automáticas basadas en tus datos.

## Preguntas frecuentes
- **¿Por qué aparece un pedido entregado sin cobrar?** Porque en Pedidos se marcó como **Entregado**, pero todavía no se registra su cobro en el módulo **Caja**.
- **¿Qué pedidos se consideran en Top clientes y Consumo promedio por cliente?** Únicamente los pedidos con cobro registrado en Caja (`Paid`) que pertenecen a clientes del directorio **Menú → Clientes**, excluyendo `Público en General` y pedidos aún no cobrados.
- **¿Por qué no veo el Dashboard BI en mi menú?** Verifica que tu plan sea **Profesional** o **Premium**, que el módulo esté encendido en **Menú → Suscripción y pagos** y que tu rol tenga habilitado el permiso de `Dashboard BI`.
