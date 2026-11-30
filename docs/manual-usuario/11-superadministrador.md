# 11. Consola de Superadministrador

- **Audiencia:** Exclusivo Superadministrador de plataforma (`IsPlatformAdmin = true`).
- **Ubicación:** **Consola administrativa → Suscripciones**, **Transferencias**, **Clientes**, **Negocios**, **Historial de pagos** y **Expansiones premium**.

## Reglas de negocio clave
- El acceso a la consola administrativa y a esta guía está protegido en backend exclusivamente para cuentas de Superadministrador.
- El Superadministrador cuenta con plan **Premium** activo de forma indefinida dentro de su propio negocio, manteniendo estricto aislamiento multi-tenant respecto a los demás negocios.
- Todos los cambios de estado en suscripciones (`Suspender`, `Habilitar`, `Cancelar`, `Marcar vencida`) se registran en `SubscriptionHistory` con usuario actor, motivo y fecha UTC.
- **Nunca se borran datos:** ninguna acción sobre una suscripción elimina cuentas, usuarios, catálogos, productos, clientes ni historial de ventas o inventario.

## Flujos de negocio de estados de suscripción (Qué pasa en cada acción)

### 1. Suspender (`Suspended`) — Temporal y reversible
- **Efecto inmediato:** el negocio conserva inicio de sesión y todos sus datos, pero pierde temporalmente el acceso al plan pagado y sus módulos avanzados (opera bajo capacidades **Gratis** y los productos que excedan el cupo Gratis quedan en solo lectura).
- **Cómo revertirlo:** mientras su fecha de vencimiento (`CurrentPeriodEndUtc`) siga vigente, en **Consola administrativa → Suscripciones** el botón cambia a **Habilitar**. Al pulsarlo, el negocio recupera de inmediato su plan vigente, sus módulos y fechas originales sin requerir un nuevo pago.

### 2. Habilitar (`Suspended` → `Active`) — Quitar suspensión de plan vigente
- **Condición:** solo aplica a suscripciones en estado **Suspendida** cuya fecha de vencimiento aún no haya expirado.
- **Efecto inmediato:** restaura el estado **Activa** conservando el mismo plan y fechas originales (`Inicio` y `Vencimiento`) y registra el evento en el historial.
- **Si ya venció:** el backend rechaza la reactivación manual; el negocio deberá realizar un nuevo pago verificado.

### 3. Cancelar (`Canceled`) — Cierre definitivo e irreversible
- **Efecto inmediato:**
  - Marca la suscripción como **Cancelada** y registra la fecha de cierre (`EndedAtUtc`).
  - Es un **registro cerrado e irreversible**: ya no aparecen botones de acción (ni **Habilitar**) y el backend impide volver a modificar ese registro.
  - El negocio **no pierde acceso a iniciar sesión ni se borran sus datos**, pero **regresa de inmediato a funciones Gratis (`FREE`) sin periodo de gracia**: se bloquean los módulos avanzados (`Pedidos`, `Inventario`, `Caja`, `Dashboard BI`), los productos que excedan la cuota Gratis permanecen visibles en **solo lectura**, los miembros existentes del equipo no se expulsan (pero no pueden invitar nuevos usuarios por encima del límite de 1 asiento) y **no aplica la excepción de impresión PDF** reservada a planes vencidos (`Expired`).
- **Cómo vuelve a un plan pagado:** el propietario del negocio debe contratar nuevamente un plan desde **Menú → Suscripción y pagos** (vía Mercado Pago o transferencia bancaria aprobada por administración).

### 4. Marcar vencida (`Expired`) — Vencimiento definitivo e irreversible
- **Efecto inmediato:**
  - Marca la suscripción como **Vencida** y registra la fecha de cierre (`EndedAtUtc`).
  - Es un **registro cerrado e irreversible**: no se puede habilitar manualmente.
  - El negocio conserva acceso con funciones **Gratis (`FREE`)** sin borrar datos ni usuarios (productos excedentes en solo lectura y módulos avanzados bloqueados), **conservando la excepción de imprimir en PDF el catálogo existente** sin ampliar su contenido.
- **Cómo vuelve a un plan pagado:** mediante un nuevo pago verificado (Mercado Pago o transferencia aprobada).

### 5. Activar o renovar un plan pagado (Transferencia o Mercado Pago)
- **Transferencia bancaria manual:** el propietario registra la referencia en **Menú → Suscripción y pagos**, y la activación ocurre únicamente cuando el Superadministrador pulsa **Aprobar** en **Consola administrativa → Transferencias**.
- **Mercado Pago (Tarjeta / OXXO):** se acredita automáticamente al recibirse el webhook firmado y confirmado.
- **Periodo de gracia automático al vencer:** 5 días base tras vencer el periodo; si el negocio envía una referencia de transferencia en los días 4 o 5, recibe una única extensión de 3 días adicionales (hasta el día 8) para dar tiempo a la revisión administrativa.

## Paso a paso

### Cómo quitar la suspensión de un plan vigente (Habilitar)
1. Ingresa a **Consola administrativa → Suscripciones**.
2. Ubica el negocio cuya suscripción aparezca con estado **Suspendida** y verifica que su fecha de vencimiento siga vigente.
3. Escribe un motivo opcional en el campo de texto de la fila.
4. Pulsa el botón verde **Habilitar** (que sustituye automáticamente al botón **Suspender**) y confirma la acción.
5. La suscripción regresará de inmediato al estado **Activa** conservando su plan y fechas vigentes.

### Cómo revisar y aprobar transferencias bancarias
1. Ingresa a **Consola administrativa → Transferencias**.
2. Valida el importe en MXN, la referencia bancaria y el plan/módulos solicitados.
3. Agrega una nota opcional y pulsa **Aprobar** para activar o renovar el plan, o **Rechazar** indicando el motivo.

### Cómo consultar clientes administradores y usuarios adjuntos por negocio
1. Ingresa a **Consola administrativa → Clientes**.
2. Verás el listado de administradores (`OWNER`) de cada local. Haz clic en cualquier fila para expandir la tabla con los usuarios adjuntos a ese negocio, y vuelve a hacer clic para contraerla.

## Preguntas frecuentes
- **¿Qué pasa si cancelo una suscripción?** La suscripción queda como **Cancelada** (registro cerrado e irreversible) sin borrar cuentas ni datos. El negocio regresa de inmediato a funciones **Gratis** sin periodo de gracia: se bloquean módulos avanzados, los productos excedentes pasan a solo lectura y no aplica la excepción de PDF. Para volver a un plan pagado, el propietario deberá realizar un nuevo pago verificado.
- **¿Cuál es la diferencia entre Suspender, Cancelar y Marcar vencida?** **Suspender** es temporal y reversible con el botón **Habilitar** mientras la fecha siga vigente. **Cancelar** y **Marcar vencida** cierran definitivamente la suscripción y requieren un nuevo pago para reactivar un plan pagado (la diferencia es que **Marcar vencida** conserva la excepción de impresión PDF del catálogo existente en Gratis, mientras que **Cancelar** no).
- **¿Cómo quito la suspensión de un plan vigente?** Ve a **Consola administrativa → Suscripciones**, ubica el negocio en estado **Suspendida**, escribe un motivo opcional y pulsa el botón **Habilitar**. El negocio volverá al estado **Activa** en su plan vigente sin requerir un nuevo pago.
- **¿Qué pasa si intento habilitar una suscripción suspendida cuya fecha ya venció?** El sistema rechaza la reactivación manual e indica que se requiere un nuevo pago verificado para reactivar el plan.
