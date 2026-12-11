# Reglas permanentes del proyecto CatálogosQR

## Alcance y forma de trabajo
- Desarrollar la plataforma por módulos y etapas aprobadas; no generar la plataforma completa de una vez.
- Antes de iniciar una etapa posterior, presentar el resultado de la etapa actual y solicitar revisión.
- No inventar funcionalidades fuera de los requisitos acordados. Documentar supuestos y decisiones pendientes.
- Mantener separadas las capas Domain, Application, Infrastructure, API y Frontend, y los módulos comerciales acordados.
- Aplicar Clean Architecture: el dominio no depende de infraestructura ni de frameworks externos; las dependencias apuntan hacia el núcleo.

## Stack y calidad
- Stack objetivo: C#, ASP.NET Core .NET 10, Angular 20, SQL Server, Entity Framework Core, ASP.NET Core Identity y API REST.
- Diseñar la aplicación web responsiva y dejar preparada su evolución a PWA sin adelantar funcionalidades no aprobadas.
- Reservar `IChatClient` para una futura integración del agente de soporte; no incorporar proveedores externos sin aprobación.
- Ejecutar compilaciones y pruebas pertinentes para cada cambio de código. No instalar paquetes sin explicar su necesidad y alcance.

## Seguridad y SaaS
- Todo acceso a datos de negocio debe estar limitado por tenant en backend; nunca confiar en el tenant enviado por el cliente.
- El aislamiento multi-tenant se refuerza en 3 capas: filtros globales y guarda de escritura en `CatalogosQrDbContext` (`EnforceTenantWriteIsolation`), políticas de autorización en API (`TenantMember`, `RequireTenantOwner`, `RequireModuleAccess`, `PlatformAdmin`) y **Row-Level Security (RLS) nativo en SQL Server** (`[security].[TenantIsolationPolicy]` + `SESSION_CONTEXT` `TenantId`/`BypassRls` inyectado en cada apertura de conexión por `TenantSessionContextInterceptor`).
- No exponer ni consultar datos de un negocio desde el contexto de otro. Aplicar autorización también a lecturas, escrituras, exportaciones y procesos en segundo plano.
- No guardar secretos, credenciales ni datos de pago sensibles en el repositorio.
- Los precios, límites y parámetros comerciales deben ser configurables; no codificar importes como reglas de negocio.

## Documentación y cambios
- En Angular, separar los templates HTML y los estilos del código TypeScript del componente. Usar CSS plano; justificar el uso de Sass antes de incorporarlo.
- Actualizar la documentación de arquitectura y este archivo cuando cambien decisiones permanentes.
- Registrar decisiones relevantes, alternativas y consecuencias en documentos de arquitectura (ADR) cuando el proyecto tenga decisiones aprobadas.
- Implementar únicamente lo solicitado y aprobado por el usuario. El usuario puede aprobar expresamente varias etapas en una misma instrucción; respetar el orden y validar cada etapa antes de continuar.
- No aplicar migraciones automáticamente al iniciar producción; revisar scripts o bundles y desplegar con respaldo y ventana controlada.

## Personalización digital y captura de pantalla
- La edición del diseño digital (colores, tipografía, logotipo, temas y fondos) está disponible en todos los planes desde `FREE`, requiriendo autorización de propietario/administrador (`OWNER`) comprobada en backend; la UI nunca concede permisos.
- En una aplicación web no se debe prometer ni simular bloqueo confiable de capturas de pantalla del sistema operativo. Documentar cualquier marca de agua como disuasión visual, no como protección técnica contra captura.
## Límites de planes y conectividad
- `SubscriptionPlans` en SQL Server es la fuente de verdad de precios y límites. La API valida cuotas al momento de cada escritura; el frontend solo presenta datos recibidos de la API y no incluye valores de sustitución.
- El alta de cuenta y negocio requiere persistencia SQL transaccional. Si la base de datos no está disponible, no simular registro local ni confirmar la cuenta como creada; informar el error y volver a consultar la configuración al recuperar conectividad.
- INVENTORY y ORDERS son módulos independientes disponibles según `PlanModules`; el tenant puede dejarlos apagados. La API valida que el plan vigente permita el módulo antes de activarlo. No agregar cobros por módulo ni WhatsApp Business API sin aprobación.
- CASHIER (Caja) es un módulo independiente disponible según `PlanModules` (`PROFESSIONAL` y `PREMIUM`) para registro de cobros internos y corte del día; permite el cobro anticipado en las 3 modalidades (`Delivery`, `Pickup` y `DineIn`) desde estado `PendingConfirmation` hasta `Delivered` (exceptuando `Rejected` y `Canceled`), manteniendo el pedido abierto hasta marcarse como `Delivered` y descontando el inventario físico únicamente al marcarse como `Delivered`; un pedido ya cobrado (`Paid`) no puede rechazarse (`Rejected`), únicamente cancelarse (`Canceled`); nunca procesa pagos al cliente final con pasarela.
- El acceso administrativo (suscripciones, pagos, expansiones, equipo, roles y edición de datos del negocio) es exclusivo de `OWNER` comprobado en backend (`[RequireTenantOwner]`). El acceso a `CATALOGS`, `ORDERS`, `INVENTORY` y `CASHIER` requiere que el módulo esté activo en el plan del negocio y habilitado en el rol del miembro (`[RequireModuleAccess]`). Un usuario desactivado (`Status = 0`) no puede iniciar sesión ni acceder al panel; no se puede desactivar al `OWNER` sin transferir antes la administración.
- Los pedidos publicos se guardan como PendingConfirmation antes de abrir WhatsApp con un mensaje prellenado. Nunca enviar automaticamente. La persistencia no depende de que el visitante envie el mensaje.
- `ControlStockEnabled` pertenece a cada tenant y comienza desactivado. El inventario se desacopla del cobro (`PaymentStatus`) y opera con **Físico (`QuantityOnHand`)**, **Reservado (`QuantityReserved`)** y **Disponible (`QuantityOnHand - QuantityReserved`)**: al aceptar un pedido (`Accepted`) se reserva stock en `QuantityReserved`; los cobros anticipados en Caja conservan la reserva; al marcar `Delivered` se descuenta simultáneamente `QuantityReserved` y `QuantityOnHand` (salida física definitiva); al cancelar antes de entregar se libera `QuantityReserved`; si se cancela después de entregar se conserva saldo y se avisa internamente para registrar una entrada manual.
- **Maestro de Productos, Catálogos N:M y Materia prima:** `Products` actúa como maestro de productos terminados vinculados a uno o más catálogos mediante `CatalogProducts` (con `PriceOverride` por catálogo sin duplicar fotos, SKU ni inventario). No se permiten nombres duplicados (normalizados sin acentos/mayúsculas/espacios extra) entre productos activos del mismo negocio; en catálogos es obligatorio asignar una categoría activa y contar con al menos 1 imagen (sin permitir eliminar la única imagen del producto). **Materia prima** usa tablas independientes (`RawMaterials` y `RawMaterialMovements`, protegidas por RLS) con cuota independiente `SubscriptionPlans.RawMaterialLimit` igual a `ProductLimit` (`FREE = 5`, `STANDARD = 100`, `PROFESSIONAL = 500`, `PREMIUM = -1`) y nunca se publica en catálogos.
- La pantalla superadmin muestra el plan y vigencia actuales por negocio. Deshabilita Activar para Free/Premium vencido, pero el backend debe seguir comprobando Premium vigente al procesar la activacion.

## Regla permanente de vencimiento de planes pagados
- La autenticación y el acceso al negocio siguen disponibles tras vencer cualquier plan pagado. Se aplica una gracia base configurable (`Subscriptions:GracePeriodDays`, inicial 5 días).
- Solo se añade una extensión de 3 días por cada vencimiento impago si una referencia se envía durante los días 4 o 5 de la gracia base. Referencias de los días 1–3 no extienden el plazo. No se puede extender dos veces el mismo vencimiento.
- Al agotarse la gracia aplicable sin pago aprobado, todos los miembros conservan acceso a las funciones Free; se bloquean capacidades avanzadas, sin borrar sus cuentas ni datos.
- Los nuevos usuarios sí respetan el límite de asientos del plan efectivo; los miembros existentes no se expulsan al bajar a Free.
- Los productos conservados que excedan la cuota Free permanecen visibles, pero el backend impide editarlos, archivarlos o agregarles imagenes. La interfaz muestra su estado de solo lectura; el frontend nunca sustituye la autorizacion del backend.
- No borrar datos al vencer ni al suspender una expansion. Registrar la expiracion de Premium en el historial de suscripciones y restaurar permisos al reactivarla.

## Precios, tipo de cambio y PDF
- Los planes pagados se configuran en USD con IVA incluido; el pago manual se cotiza y recibe en MXN. Guarda en SQL Server la tasa de referencia y una instantánea inmutable de moneda, importe y tasa en cada pago.
- Consulta la API gratuita de referencia solo cuando la tasa almacenada esté vencida; una falla externa nunca debe impedir autenticarse. No sustituir una tasa ausente con un valor codificado.
- El PDF se habilita para planes pagados. Al regresar a Free, conserva la excepción de imprimir el catálogo existente; no permite ampliar su contenido.

## Clientes, Horarios de atención, Recuperación SMTP y Superadministrador
- `CUSTOMERS` (Clientes) es un módulo de expansión configurable disponible en todos los planes con cuota en `SubscriptionPlans.CustomerLimit` (`FREE = 10`, `STANDARD = 200`, `PROFESSIONAL = 400`, `PREMIUM = -1` ilimitado). Cada negocio dispone del cliente del sistema `Público en General` (no consume cuota). El guardado automático ocurre al cobrar en Caja (`CASHIER`), deduplicando por teléfono y recurriendo a `Público en General` si se alcanzó la cuota para nunca bloquear ventas. El teléfono del cliente es obligatorio (mín. 7 dígitos) y la dirección es obligatoria en entregas a domicilio (`Delivery`).
- Los horarios de atención semanales (`BusinessOperatingHours`) y excepciones por fecha (`BusinessScheduleOverrides`) se configuran en `Menú → Datos del negocio → Horarios de atención` (`[RequireTenantOwner]`) y aplican únicamente para restringir la creación de pedidos en catálogos públicos fuera de horario; nunca bloquean Caja, cortes ni otros flujos internos.
- Las **tarifas de entrega a domicilio** se configuran por negocio en `Menú → Datos del negocio → Configurar tarifas` (`[RequireTenantOwner]`): sin envío (por defecto), tarifa base fija (`DeliveryBaseFee`) o cálculo automático por distancia (`DeliveryBaseFee + km × DeliveryFeePerKm` con ubicación del negocio `Latitude`/`Longitude` y pin obligatorio del cliente en el mapa). El cliente nunca captura el costo de envío manualmente; el backend siempre calcula y valida `DeliveryFee` y `DeliveryDistanceKm` al guardar el pedido, manteniendo la dirección obligatoria en toda entrega a domicilio (`Delivery`).
- El Superadministrador (`IsPlatformAdmin = true`) cuenta con plan `PREMIUM` activo de forma indefinida y acceso total a todos los módulos activos dentro de su propio negocio, manteniendo estricto aislamiento multi-tenant respecto a negocios regulares. Desde **Superadministrador → Suscripciones** puede reactivar (`Habilitar`) una suscripción en estado `Suspended` siempre que su periodo (`CurrentPeriodEndUtc`) siga vigente, conservando su plan y fechas originales y registrando el evento en `SubscriptionHistory`; las suscripciones vencidas o cerradas siguen requiriendo pago verificado.
- La recuperación de contraseña autoservicio (`/forgot-password` → `/reset-password`) usa ASP.NET Core Identity + SMTP (`SmtpEmailOptions`); las credenciales SMTP (`Username`, `Password`) deben almacenarse exclusivamente en `.NET User Secrets` o variables de entorno, nunca en el repositorio.
