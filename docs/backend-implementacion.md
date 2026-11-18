# Backend CatálogosQR — estado de implementación

**Fecha:** 6 de noviembre de 2026 (America/Mexico_City).  
**Base arquitectónica:** Clean Architecture y modelo de datos aprobados.  
**Runtime:** .NET 10; solución `CatalogosQR.slnx`.

## Estructura

- `CatalogosQR.Domain`: entidades y estados de negocio.
- `CatalogosQR.Application`: DTOs/validaciones y puertos de registro, catálogo, pagos, entitlements y facturación futura.
- `CatalogosQR.Infrastructure`: Identity, EF Core SQL Server, contexto tenant, persistencia, migraciones y adaptadores locales.
- `CatalogosQR.Api`: REST, autenticación, autorización, Swagger UI, resolución tenant y errores Problem Details.
- `tests`: pruebas de dominio, de API integrada y generación de esquema SQL Server.

## Configuración y ejecución local

1. Configurar `ConnectionStrings:DefaultConnection` mediante `appsettings.Development.json`, variables de entorno o Secret Manager. El valor versionado de `appsettings.json` es una plantilla LocalDB sin credenciales.
2. Configurar `PublicCatalogBaseUrl` al dominio HTTPS donde se servirán los catálogos y `Cors:AllowedOrigins` con los orígenes exactos del frontend (Development incluye localhost:4200).
3. El almacenamiento local de imágenes usa `FileStorage:ImagePath`; se excluye de Git. En producción, montar almacenamiento persistente y protegerlo con la política de infraestructura elegida.
4. Desde la raíz:

```powershell
dotnet restore CatalogosQR.slnx
dotnet run --project src/CatalogosQR.Api/CatalogosQR.Api.csproj
dotnet test CatalogosQR.slnx
```

En entorno Development, la API aplica las migraciones pendientes al iniciar. Swagger UI está disponible en `/swagger` en ese entorno. En Testing y Production no se aplican migraciones al inicio; para producción, generar/revisar script o bundle y desplegar con respaldo y ventana controlada.

## Rutas implementadas

| Área | Rutas |
|---|---|
| Registro | `POST /api/auth/register` crea usuario, tenant, negocio, membresía de propietario y suscripción Free. |
| Identity | `/api/identity/login`, `/refresh`, `/manage/*` provistos por ASP.NET Core Identity API. El registro genérico de Identity está bloqueado para impedir cuentas sin tenant; usar siempre `POST /api/auth/register`. Para SPA, iniciar sesión con `POST /api/identity/login?useCookies=false`. |
| Catálogos | `GET/POST /api/catalogs`, `PUT/DELETE /api/catalogs/{id}`, `POST /api/catalogs/{id}/publish`. |
| Categorías | `GET/POST /api/catalogs/{id}/categories`, `PUT/DELETE /api/catalogs/{id}/categories/{categoryId}`. El borrado desactiva y desasocia productos sin eliminar filas. |
| Productos | `GET/POST /api/catalogs/{id}/products`, `PUT/DELETE /api/catalogs/{id}/products/{productId}`. El borrado archiva y conserva datos. |
| Imágenes | `POST /api/catalogs/products/{productId}/images` (JPEG/PNG/WebP, hasta 5 MB); `GET /api/catalogs/images/{imageId}` solo para catálogo publicado o tenant dueño autenticado. |
| Catálogo público y QR | `GET /api/public/catalogs/{slug}`, `GET /api/public/catalogs/{slug}/qr.svg`. Solo catálogos publicados; SVG agrega la marca de agua configurada. |
| Transferencias | `POST /api/payments/bank-transfers` registra monto/referencia/fecha en estado Submitted. |
| Revisión superadmin | `GET /api/payments/admin/pending`, `POST /api/payments/admin/{id}/review`. Aprobar cambia el pago a Verified y activa la suscripción asociada; rechazar deja registro y cancela esa activación pendiente. |
| Suscripciones | `GET /api/subscriptions/current`, `GET /api/subscriptions/history`; superadministrador: `GET /api/admin/subscriptions`, `PUT /api/admin/subscriptions/{id}/status` para suspender, cancelar o marcar vencida y registrar motivo/historial. La activación solo ocurre al aprobar el pago. |

## Reglas implementadas

- El tenant se obtiene desde la membresía del usuario autenticado. `X-Tenant-Key`, si se envía, solo selecciona una membresía existente. Las entidades tenant-scoped aplican filtro EF Core y relaciones compuestas.
- Los límites salen del plan guardado en SQL Server mediante `IEntitlementService`: el plan Free inicial se configura con 1 catálogo, 1 categoría y 5 productos; Premium se configura en filas del plan. Las altas de catálogo/categoría/producto verifican las cuotas en backend dentro de transacción serializable.
- Un reporte de transferencia no activa Premium. La activación requiere acción autorizada del superadministrador y agrega historial de pago/suscripción. Si Premium ya está activo, una transferencia aprobada extiende el periodo desde su vencimiento actual; al activar Premium por primera vez se cierra la suscripción Free previa.
- Suscripciones, pagos y facturas son entidades distintas. Invoices admiten origen externo y la interfaz `IInvoiceProvider` define el límite futuro de integración; no se emite CFDI ni se llama PAC.
- No se borran imágenes/productos/categorías al desactivar contenido. El almacenamiento conserva archivos aun si luego se archiva el catálogo.

## Primer superadministrador

No existe alta pública de superadministrador. Una persona con acceso administrativo a la base debe promover una cuenta previamente registrada desde SQL Server y volver a iniciar sesión para obtener el claim actualizado:

```sql
UPDATE dbo.Users
SET IsPlatformAdmin = 1
WHERE NormalizedEmail = UPPER(@NormalizedEmail);
```

Ejecutar con parámetro SQL `@NormalizedEmail`; limitar este acceso y registrar la operación. No guardar la contraseña en SQL ni en el repositorio. El claim se agrega desde el servidor a partir de `Users.IsPlatformAdmin`; la API ignora propiedades de privilegio enviadas por el cliente.

## Persistencia y pruebas

- Migraciones EF Core actuales: `InitialCore`, `PremiumPlanMonthlyPeriod`, `FixPlanSeedEffectiveDates`, `CatalogDesignAndAssets`, `FreePlanFiveProducts`, `CatalogBackgroundPresets` e `InventoryOrdersModules`.
- La prueba SQL Server genera el DDL desde el provider para revisar tablas/índices/check constraints sin necesitar servidor local. Las pruebas HTTP usan EF InMemory y cubren alta, aislamiento entre tenants, cuotas, acceso público/QR y aprobación de transferencias.
- Para validar locking, FK/check constraints y comportamiento de migración en el motor real, correr el script contra una instancia SQL Server objetivo antes de publicar.

## Pendientes fuera de este alcance

No están implementados: despliegue productivo, correo de confirmación, administración web de planes, pasarela de pagos/webhooks, carga a blob storage, soporte y emisión/cancelación PAC. Los módulos de inventario y pedidos se documentan más abajo como implementados en esta etapa.


## Personalización del catálogo digital Premium

Implementada en la fase 1. La migración `CatalogDesignAndAssets` agrega `CatalogDesigns` y `CatalogAssets`, tenant-scoped, con el logo separado de `ProductImages` y FK compuesta al mismo catálogo/tenant. API: `GET/PUT /api/catalogs/{catalogId}/design`, `POST /api/catalogs/{catalogId}/design/logo` y `GET /api/catalogs/design-assets/{assetId}`. Requiere Premium vigente y rol OWNER para editar; el servidor valida ambos. La vista pública solo incorpora diseño con entitlement vigente. Free conserva su presentación previa. PDF impreso y compras adicionales quedan pendientes del segundo prompt; no hay emisión PAC. No ejecutar migraciones automáticamente en producción.
## Límite Free configurable desde SQL Server

El límite de productos del plan Free tiene valor inicial 5 en la semilla y en la migración `FreePlanFiveProducts`. `IEntitlementService` consulta `SubscriptionPlans.ProductLimit` al validar cada alta. Las modificaciones de ese registro afectan las cuentas vinculadas al plan: al bajar el límite se conservan los productos existentes y se bloquean nuevas altas mientras el total esté en o sobre la cuota; al subirlo se permiten altas hasta el máximo nuevo.

`GET /api/plans/public` entrega límites publicados para la landing y las FAQ. `GET /api/subscriptions/current` incluye los límites efectivos asociados al plan de la suscripción del tenant. Ambos se calculan desde SQL Server. Las páginas muestran un texto neutral si no pueden consultar el límite; no sustituyen la validación de API. El alta de usuario, negocio, membresía y suscripción requiere SQL Server y transacción; no existe registro offline. Una excepción de conectividad se responde como 503 y nunca se presenta como alta confirmada.

## Fondos para catálogos digitales Premium

Se extendió `CatalogDesigns` con `BackgroundCode` y el contrato existente de personalización (`GET/PUT /api/catalogs/{catalogId}/design`) con la misma clave. `PUT` acepta únicamente `none` o uno de los 30 códigos predefinidos; se mantiene la validación Premium y de propietario existente. `GET /api/public/catalogs/{slug}` incluye el código solo cuando aplica el diseño Premium activo. La migración aditiva `CatalogBackgroundPresets` agrega el campo no nulo con valor predeterminado `none`, conservando la apariencia de diseños ya guardados.

Los 30 fondos son SVG originales locales bajo `src/CatalogosQR.Web/public/catalog-backgrounds`; no se descargan ni redistribuyen fotos de terceros. Incluyen texturas de materiales y 10 fondos adicionales con pequeños dibujos de platos, café, pastel, hamburguesas, tacos, hot dogs, pizza, cupcakes, donas y papas/bebida como marcas de agua tenues. El catálogo público muestra la textura en una capa visual al 50 % independiente del contenido, con tarjetas semitransparentes para legibilidad. La selección se conserva en la configuración del catálogo y no modifica productos, límites, pagos ni suscripciones. No se agregó paginación ni PDF en este alcance.

## Módulos Premium: inventario y pedidos

Implementados en la migración `InventoryOrdersModules` (generada, no aplicada a la base de datos de producción). Las entidades nuevas son `PlatformModules`, `TenantModuleSubscriptions`, `InventorySettings`, `InventoryItems`, `InventoryMovements`, `Orders`, `OrderItems`, `OrderStatusHistory` y `BusinessNotifications`. Las tablas tenant-owned usan `TenantId`, filtro global EF Core, índices y claves foráneas compuestas según corresponda. Los códigos iniciales son `INVENTORY` y `ORDERS`.

### Acceso y activación

- Cada expansión es independiente. Para estar disponible requiere Premium vigente y una suscripción del módulo en estado `Active`.
- La activación y suspensión se administran manualmente por superadministrador; aún no hay cobro o transferencia con concepto de módulo ni compra autoservicio. La operación guarda usuario otorgante, fecha, vencimiento opcional y motivo en `TenantModuleSubscriptions`.
- Rutas de negocio: `GET /api/modules/current`. Administración: `GET /api/admin/modules/subscriptions` y `PUT /api/admin/modules/{tenantId}/{moduleCode}`.
- Rutas de inventario: `GET /api/inventory/settings`, `PUT /api/inventory/settings/control-stock`, `GET /api/inventory/items`, `PUT /api/inventory/products/{productId}`, `GET /api/inventory/products/{productId}/movements` y `POST /api/inventory/products/{productId}/movements`.
- Rutas de pedido: `POST /api/public/catalogs/{slug}/orders` (anónimo, exige `Idempotency-Key`), `GET /api/orders`, `GET /api/orders/{id}`, `GET /api/orders/{id}/history`, `GET /api/orders/notifications`, lectura de notificación y acciones `accept`, `reject`, `prepare`, `ready`, `deliver`, `cancel`.
- El teléfono de WhatsApp del negocio se gestiona con `GET/PUT /api/business/contact`; el PUT requiere propietario.

### Reglas implementadas

- Los pedidos no requieren cuenta para el comprador y no dependen de Inventario. El backend captura nombre, contacto, entrega/recolección/consumo en mesa, nota, productos y cantidades. Valida que catálogo/productos estén publicados/activos, conserva nombre, SKU, precio, moneda y total como snapshot y guarda estado inicial `PendingConfirmation`, historial y notificaciones internas a miembros.
- Después de guardar el pedido en la API, el frontend abre el WhatsApp del visitante con un mensaje prellenado dirigido al negocio. El visitante pulsa Enviar manualmente. No existe integración con WhatsApp Business API ni envío automático del servidor; aunque no envíe el mensaje, el pedido queda guardado y aparece al negocio.
- Las alertas de pedidos nuevos son internas al panel. El negocio puede abrir su bandeja aunque el visitante no haya enviado el mensaje complementario de WhatsApp.
- `InventorySettings.ControlStockEnabled` es por tenant y comienza apagado. Los movimientos se guardan con el cambio de saldo dentro de una transacción, y conservan usuario/fecha e historial en `InventoryMovements`.
- Con control activo, el descuento ocurre al aceptar el pedido y valida stock para todos sus productos. Solicitudes rechazadas o no aceptadas no mueven existencias. Apagar el control no borra ni altera los movimientos previos.
- Cancelar antes de entregar devuelve automáticamente los artículos descontados. Cancelar después de `Delivered` conserva el saldo y crea una notificación interna que pide registrar la entrada cuando el producto vuelva a existir. Los datos permanecen al suspender o vencer el módulo.
- Las acciones de inventario usan idempotencia; descuentos y devoluciones llevan claves relacionadas al pedido para prevenir duplicados.
- No hay cobro al comprador final, cálculo de envío, zonas/costo de entrega ni notificaciones externas.

La migración está pendiente de revisión/aplicación en cada ambiente. Producción requiere script revisado, respaldo y despliegue controlado; no actualizar la base de producción al iniciar la aplicación.

## Verificacion de esta etapa

`dotnet build CatalogosQR.slnx --no-restore` compila sin advertencias. `dotnet test CatalogosQR.slnx --no-restore` pasa 15 pruebas: 2 de dominio y 13 de integracion. Las pruebas de integracion incluyen tenant scope, pedido sin inventario, idempotencia, stock en aceptacion/rechazo, devolucion antes de entrega aviso sin reposicion automatica despues de entrega y habilitacion solo para Premium vigente.

La migracion `InventoryOrdersModules` esta generada pero no se ha aplicado a la base local/prod en este cambio. Revisar el SQL antes de aplicar en el ambiente objetivo.

## Habilitacion administrativa de expansiones

La respuesta de `GET /api/admin/modules/subscriptions` incluye `hasActivePremium`, `currentPlanCode`, `currentPlanStatus` y `currentPlanEndsAtUtc` por negocio. La interfaz presenta ese plan y bloquea visualmente Activar para Free, Premium vencido o negocios sin Premium vigente; muestra el motivo en la fila. La API mantiene su validacion de entitlement y rechaza la activacion aunque se omita el frontend. Suspender modulos existentes sigue permitido.

## Vencimiento Premium y degradacion a Free

El acceso a la cuenta y a los datos no depende de una suscripcion activa. `Subscriptions:GracePeriodDays` define el periodo de gracia (valor inicial: 5 dias, configurable por ambiente). Durante la vigencia y la gracia, Premium y sus expansiones contratadas siguen habilitados. Al terminar la gracia, `IEntitlementService` aplica los limites actuales del plan `FREE` consultados desde SQL Server, aunque la fila Free historica se haya cerrado al activar Premium.

La expiracion efectiva se calcula desde `CurrentPeriodEndUtc`; no requiere una columna nueva ni migracion. `SubscriptionExpiryHostedService` revisa cada 15 minutos, cambia la suscripcion Premium a `Expired`, agrega `SubscriptionHistory` y establece `EndedAtUtc`. Los permisos se degradan por fecha aun antes de la siguiente revision periodica. Una suscripcion marcada manualmente `Expired` se degrada de inmediato.

La API mantiene visibles todos los productos no archivados y devuelve `isReadOnly` para los que exceden la cuota vigente, seleccionados de forma estable por antiguedad de creacion. El backend bloquea editar, archivar y agregar imagenes a esos productos. Las altas nuevas respetan la cuota Free vigente. Reactivar Premium recupera los permisos sin borrar configuracion ni productos. El catalogo publico conserva todos los productos; la personalizacion Premium deja de aplicarse cuando vence el entitlement.

`GET /api/subscriptions/current` devuelve `effectivePlanCode`, `hasPremiumAccess`, `isInGracePeriod` y `gracePeriodEndsAtUtc`; tras el vencimiento presenta limites Free y estado derivado `Expired`, aun antes de que el proceso periodico registre la transicion.

## Planes, cotización USD/MXN, PDF e invitaciones (noviembre de 2026)

Las migraciones generadas `PlansPricingAndExchangeRates`, `TenantInvitations`, `ScheduledPlanChanges` y `LegacyPremiumModuleEntitlements` agregan los límites de usuarios, el catálogo de módulos permitidos por plan, el historial interno de tasas, los snapshots de cotización, las columnas de extensión de gracia, enlaces de invitación y compatibilidad de módulos con suscripciones Premium v1. No se aplican a producción al iniciar la API; deben revisarse y desplegarse mediante script/bundle controlado.

`SubscriptionPlans` contiene FREE, STANDARD, PROFESSIONAL y PREMIUM v2. PREMIUM v1 queda preservado pero no publicado para nuevas contrataciones, conservando los contratos existentes. Los precios pagados se almacenan en USD con IVA incluido; la transferencia y `Payments.Amount` son MXN. `PlanModules` señala qué módulos puede activar cada plan, y `TenantModuleSubscriptions` conserva la selección vigente. En la aprobación administrativa, el backend cambia plan y módulos; la referencia pendiente nunca concede el entitlement.

`GET /api/plans/public/exchange-rate/usd-mxn` consulta Frankfurter solo si la última observación guardada tiene más de 24 horas. El valor USD/MXN y fecha de publicación se guardan en `ExchangeRates`; ante indisponibilidad se devuelve la última observación indicando que está desactualizada. Sin tasa almacenada no se genera una cotización. La fuente es Frankfurter, API de referencia sin clave y con tasas mid-market que no son una cotización bancaria en tiempo real: [documentación oficial](https://frankfurter.dev/). La autenticación no hace llamadas a ese proveedor.

`POST /api/payments/bank-transfers` recibe el plan objetivo, los módulos opcionales seleccionados, el importe MXN mostrado y la referencia. El servidor recalcula el importe y rechaza una diferencia mayor a un centavo. Cada Payment guarda USD original, tasa, fecha de tasa, plan y módulos como snapshot inmutable; se impide que el mismo tenant tenga más de una transferencia pendiente de revisión.

La gracia base es `Subscriptions:GracePeriodDays` (5 días iniciales). `GraceExtensionUsed` limita a una sola extensión por vencimiento. Si la referencia se envía entre `CurrentPeriodEndUtc + 3 días` y `+ 5 días`, se fija `GraceReviewExtendedUntilUtc` en el día 8; en los días 1–3 no se amplía. El proceso de expiración y `IEntitlementService` consultan la fecha aplicable. Al aprobar una renovación, comienza el nuevo periodo y se reinicia la marca; al terminar el plazo sin aprobación, la cuenta conserva acceso Free y las funciones avanzadas quedan bloqueadas.

El endpoint público `GET /api/public/catalogs/{slug}` agrega `canPrintPdf` para planes pagados con acceso vigente y para negocios cuyo plan pagado terminó en `Expired`. Free normal no ofrece el botón. La interfaz usa el diálogo de impresión/guardar como PDF del navegador, con papel Carta, estilos de impresión, identidad del catálogo y todos sus productos vigentes. Durante Free, el botón solo aparece para el catálogo que conserva la excepción de impresión al downgrade. No se agregó motor/paquete de generación PDF del lado servidor.

Las rutas de equipo son `POST /api/tenant/invitations` (propietario; token aleatorio de un uso, solo se almacena su hash y vence en 7 días), `POST /api/tenant/invitations/accept` (crea una nueva cuenta y membresía) y `POST /api/tenant/invitations/accept-existing` (agrega una cuenta existente autenticada cuyo correo coincide). No hay correo externo: el propietario comparte el enlace. El backend cuenta miembros activos y pendientes al crear la invitación y vuelve a validar el cupo al aceptar. En Free se limita a nuevas altas; no desactiva ni elimina miembros preexistentes si el tenant supera el límite tras una degradación.

### Verificación del cambio

La cobertura de integración incluye: referencia en el día 4 concede una extensión hasta el día 8; un reenvío posterior no concede otra; referencia durante el día 2 no extiende; planes y pagos manuales conservan aprobación explícita; una invitación expirada/consumida no puede reutilizarse; y miembros existentes continúan consultando la aplicación al degradarse a Free mientras se bloquean nuevas invitaciones por encima de su cupo.

El detalle compartido de datos, endpoints, UI y las migraciones está en [planes-pagos-y-gracia.md](planes-pagos-y-gracia.md).
