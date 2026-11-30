# 10. Clientes del negocio

- **Audiencia:** Usuarios con permiso de módulo `CUSTOMERS` (por defecto `Administrador`, `General` y el rol sugerido `Ventas`).
- **Planes donde aplica:** Módulo de expansión habilitable en todos los planes: **Gratis** (hasta 10 clientes), **Estándar** (hasta 200 clientes), **Profesional** (hasta 400 clientes) y **Premium** (ilimitados).
- **Ubicación:** **Menú → Clientes**.

## Reglas de negocio clave
- Cada cliente pertenece exclusivamente al negocio autenticado (`TenantId` + `BusinessId`); ningún negocio puede ver clientes de otro.
- **Cliente «Público en General»:** existe de forma predeterminada en cada negocio como registro del sistema; **no consume cupo** del límite de clientes de tu plan y no puede editarse ni inactivarse.
- **Guardado automático al cobrar en Caja:** cuando el módulo `Clientes` está encendido y se registra un cobro en **Menú → Caja**, el sistema guarda o actualiza automáticamente al cliente usando el nombre, teléfono y dirección capturados en la orden, sin cambiar la experiencia de quien levanta el pedido.
- **Deduplicación por teléfono:** si un cliente con el mismo teléfono vuelve a comprar, se actualiza su registro existente sin duplicarlo ni consumir un lugar adicional. Si el negocio alcanzó el límite de clientes de su plan, los nuevos cobros se asignan automáticamente a **«Público en General»** sin bloquear ninguna venta.
- **Teléfono obligatorio:** al registrar o editar un cliente manualmente, el nombre y el teléfono (mínimo 7 dígitos, único por negocio) son obligatorios. También puedes guardar un **correo electrónico para promociones** y su **dirección de entrega**.
- **Estado y antigüedad:** los clientes no se eliminan físicamente; puedes **Inactivar** o **Activar** clientes desde el listado para liberar o reutilizar cupo, y consultar su **antigüedad**, número de pedidos y consumo acumulado.

## Paso a paso

### Cómo activar el módulo de Clientes
1. Como propietario (`Administrador`), ve a **Menú → Suscripción y pagos** (o revisa su estado en **Menú → Expansiones**).
2. Marca la casilla **Clientes** y pulsa **Guardar módulos** para habilitar **Menú → Clientes** en la barra lateral.

### Cómo agregar, editar o inactivar un cliente
1. Ve a **Menú → Clientes** y revisa el recuadro superior con tu cupo de clientes activos y disponibles según tu plan.
2. Pulsa **+ Nuevo cliente**, captura **Nombre completo**, **Teléfono** (obligatorio), **Correo electrónico (para promociones)** y **Dirección de entrega**, y guarda.
3. Para modificar datos pulsa **Editar** en la fila del cliente; para darlo de baja temporalmente y liberar cupo, pulsa **Inactivar** (puedes reactivarlo después con **Activar** si tienes cupo disponible).

## Preguntas frecuentes
- **¿Cómo se guardan automáticamente los clientes?** Al registrar el cobro de un pedido en **Menú → Caja** (cuando el módulo `Clientes` está activo), el sistema guarda o actualiza al cliente con los datos de la orden.
- **¿Cómo se refleja el consumo de mis clientes en el Dashboard BI?** El Dashboard BI calcula Top clientes, clientes nuevos vs. recurrentes, consumo promedio por cliente y clientes en riesgo tomando únicamente los pedidos ya cobrados en Caja vinculados a clientes del directorio (excluyendo `Público en General`).
- **¿Qué pasa si alcanzo el límite de clientes de mi plan?** No se bloquea ninguna venta: los nuevos cobros se asocian automáticamente al cliente **«Público en General»**. También puedes inactivar clientes antiguos o mejorar tu plan.
- **¿Qué roles pueden ver a los clientes?** Por defecto `Administrador`, `General` y el rol sugerido `Ventas` (que incluye `Catálogos`, `Pedidos` y `Clientes`).
