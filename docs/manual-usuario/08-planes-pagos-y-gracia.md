# 08. Planes, pagos y periodo de gracia

- **Audiencia:** Propietario / Administrador (`OWNER`) y visitantes evaluando planes.
- **Planes donde aplica:** Todos (`FREE`, `STANDARD`, `PROFESSIONAL`, `PREMIUM`).
- **Ubicación:** **Menú → Suscripción y pagos** y **Menú → Historial de pagos**.

## Reglas de negocio clave
- **Planes vigentes (precios en USD con IVA incluido, cobro en MXN al tipo de cambio vigente):**
  - **Gratis (`FREE`):** 1 catálogo, 1 categoría, 5 productos, 1 usuario, personalización digital incluida.
  - **Estándar (`STANDARD` — \$10 USD/mes):** 1 catálogo, 10 categorías, 100 productos, 1 usuario, PDF incluido, personalización digital y módulo **Pedidos**.
  - **Profesional (`PROFESSIONAL` — \$15 USD/mes):** 3 catálogos, 20 categorías, 500 productos, hasta 5 usuarios (Equipo y roles), hasta **2 cajas físicas** en Caja, PDF incluido, personalización digital y módulos **Pedidos**, **Inventario**, **Caja** y **Dashboard BI**.
  - **Premium (`PREMIUM` — \$25 USD/mes):** catálogos, categorías y productos ilimitados, hasta 10 usuarios (Equipo y roles), hasta **10 cajas físicas** en Caja, PDF incluido, personalización digital y todos los módulos (**Pedidos**, **Inventario**, **Caja**, **Dashboard BI**).
- **Métodos de pago:**
  - **Mercado Pago** (tarjeta de crédito/débito y pago en efectivo OXXO) con acreditación automática vía webhook.
  - **Transferencia bancaria manual:** registras tu referencia y fecha; la activación o renovación ocurre cuando administración aprueba el pago.
- **Tipo de cambio:** se guarda una instantánea inmutable de importe USD, importe MXN y tasa en cada pago. Si falla el proveedor externo de tipo de cambio, nunca se impide iniciar sesión.
- **Periodo de gracia al vencer un plan pagado:**
  - Tienes **5 días de gracia base** conservando acceso completo.
  - Si envías una referencia de pago durante los **días 4 o 5** de la gracia base, obtienes **una única extensión de 3 días adicionales** por vencimiento impago (enviarla en días 1–3 no extiende el plazo, y no puede extenderse dos veces).
  - Si se agota la gracia sin pago aprobado, el negocio regresa a funciones **Gratis** sin borrar cuentas, productos ni historial.

## Paso a paso

### Cómo mejorar o renovar tu plan
1. Ve a **Menú → Suscripción y pagos**.
2. Selecciona el plan deseado y marca los módulos que quieres mantener activos.
3. Elige **Tarjeta / OXXO (Mercado Pago)** o **Transferencia manual** y completa el proceso.

### Cómo consultar tu historial de pagos
1. Ve a **Menú → Historial de pagos** para revisar todos tus pagos, método, moneda, tipo de cambio aplicado, referencia y estado (`Pendiente`, `Aprobado`, `Rechazado`).

## Preguntas frecuentes
- **¿Qué hago si mi plan vigente aparece como «Suspendida»?** Si tu plan aún no ha vencido y fue suspendido administrativamente, contacta a **Soporte técnico** para que administración revise tu caso y vuelva a **Habilitar** tu suscripción en el plan vigente sin necesidad de realizar un nuevo pago. Si tu plan ya venció, realiza tu pago de renovación en **Menú → Suscripción y pagos**.
