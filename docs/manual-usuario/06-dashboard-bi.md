# 06. Dashboard BI

- **Audiencia:** Usuarios con permiso de módulo `DASHBOARD`.
- **Planes donde aplica:** `PROFESSIONAL` y `PREMIUM`.
- **Ubicación:** **Menú → Dashboard BI**.

## Reglas de negocio clave
- Calcula indicadores en tiempo real exclusivamente sobre los datos del negocio autenticado (`TenantId`), respetando su zona horaria (`TimeZoneId`).
- Permite comparar el desempeño por rango de tiempo: **Hoy (`today`)**, **Últimos 7 días (`7d`)**, **Últimos 30 días (`30d`)** y **Últimos 90 días (`90d`)**, mostrando la variación porcentual frente al periodo inmediato anterior.
- Los pedidos **rechazados** o **cancelados** se excluyen de ingresos válidos y se reportan por separado para calcular la tasa de cumplimiento.
- El indicador **"Entregados sin cobrar"** cuenta pedidos en estado `Delivered` con `PaymentStatus = Unpaid` para ayudarte a detectar cobros pendientes de registrar en Caja.

## Qué información puedes consultar
- **KPIs ejecutivos:** ingresos totales, cobrado vs. pendiente de cobro, pedidos válidos, tasa de cumplimiento, ticket promedio, promedio de artículos por pedido y pedidos activos en curso.
- **Tendencia de ventas diarias:** gráfico de ingresos y volumen de pedidos por día.
- **Top 5 productos estrella:** los más vendidos por ingreso, cantidad y participación porcentual.
- **Canales de entrega y métodos de pago:** distribución entre Domicilio, Mesa y Recolección, y desglose de cobros en Caja (Efectivo, Terminal, Transferencia, Otro).
- **Horas pico y recurrencia de clientes:** horarios con mayor demanda y porcentaje de clientes recurrentes.
- **Alertas de inventario e insights accionables:** productos bajo mínimo y recomendaciones automáticas basadas en tus datos.

## Preguntas frecuentes
- **¿Por qué aparece un pedido entregado sin cobrar?** Porque en Pedidos se marcó como **Entregado**, pero todavía no se registra su cobro en el módulo **Caja**.
- **¿Por qué no veo el Dashboard BI en mi menú?** Verifica que tu plan sea **Profesional** o **Premium**, que el módulo esté encendido en **Menú → Suscripción y pagos** y que tu rol tenga habilitado el permiso de `Dashboard BI`.
