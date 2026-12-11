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

## Generación y escaneabilidad de Códigos QR (noviembre de 2026)

Se corrigió la generación de códigos QR vectoriales en `QrCodeService` (`CatalogosQR.Infrastructure/Catalogs/QrCodeService.cs`) para garantizar su detección inmediata en cámaras de teléfonos inteligentes y lectores ópticos:

- **Cálculo dinámico de viewBox SVG**: La librería generadora (`QRCoder`) emite elementos `<svg>` con atributos `width` y `height`, pero sin atributo `viewBox`. El servicio ahora extrae dinámicamente el ancho y alto nativos de la matriz generada (`qrWidth`, `qrHeight`) y define `viewBox="0 0 {qrWidth} {qrHeight}"`. Se eliminó el valor estático anterior (`"0 0 200 200"`), el cual truncaba el 44 % del código QR e impedía visualizar los patrones de alineación y detección (finder patterns) superiores y laterales.
- **Zona de silencio obligatoria (Quiet Zones)**: Se habilitó `drawQuietZones: true`, preservando los 4 módulos de margen en blanco requeridos por el estándar ISO/IEC 18004. Sin esta zona de aislamiento perimetral, los sensores de cámara no lograban delimitar el código frente al fondo de flyers y plantillas.
- **Corrección de errores nivel H (High - 30 %)**: Se configuró `ECCLevel.H` (Reed-Solomon al 30 % de redundancia), permitiendo superponer el distintivo visual central sin comprometer la integridad de los datos codificados.
- **Aislamiento perimetral del distintivo central**: El icono central "CQ" (`56x56` px centrado en `300, 535` del flyer o centro del código) cuenta con un contenedor blanco perimetral con bordes redondeados (`rx="8" ry="8"`), evitando que los trazos del logotipo colisionen o fusionen con los módulos adyacentes del código.

## Identidad visual en contratos de pedidos (`BusinessContactSummary`)

Para permitir que los comprobantes de venta y comandas digitales rendericen la identidad del negocio de forma fidedigna:
- Se actualizaron los contratos en `CatalogosQR.Application/Orders/OrderContracts.cs` y su implementación en `OrderService.cs` para exponer `LogoUrl` y `PrimaryColor` dentro de `BusinessContactSummary`.
- El endpoint `GET /api/business/contact` entrega estos datos al frontend del negocio y del catálogo público, permitiendo tematizar dinámicamente las órdenes con el color corporativo y el logotipo oficial del establecimiento sin requerir llamadas adicionales.


## Módulo de Caja (`CASHIER`) y Gestión de Expansiones por Plan (noviembre de 2026)

Se incorporó el módulo de Caja (`CASHIER`) para operación Foodservice / HORECA con registro de cobros independientes por el negocio (sin pasarela de pagos al comprador final):

- **Catálogo de módulos y planes**:
  - `PlatformModules` incluye `CASHIER` ("Caja", Id `30000000-0000-0000-0000-000000000003`).
  - `PlanModules` habilita `CASHIER` exclusivamente para los planes `PROFESSIONAL` y `PREMIUM` (v1 y v2). `FREE` y `STANDARD` no lo incluyen.
- **Separación de estado operativo y financiero**:
  - `Order` conserva intacto `OrderStatus` y agrega `PaymentStatus` (`Unpaid = 0`, `Paid = 1`) y `PaidAtUtc`.
  - Nueva tabla multi-tenant `OrderCashPayments` (`OrderCashPayment`) que registra el método de pago (`Cash`, `CardTerminal`, `BankTransfer`, `Other`), monto total, efectivo recibido, cambio entregado, referencia opcional, cajero (`CashierUserId`) y fecha UTC, con índice único `(TenantId, OrderId)` para evitar doble cobro.
- **Endpoints de Caja (`CashierController`)**:
  - `GET /api/cashier/orders?paymentStatus=&search=`: Lista pedidos por cobrar (excluyendo rechazados y cancelados) o ya cobrados, con filtrado y detalle.
  - `POST /api/cashier/orders/{orderId}/pay`: Registra el cobro en transacción `Serializable`, valida monto recibido en efectivo y calcula el cambio.
  - `GET /api/cashier/daily-cut?date=`: Calcula el corte de caja del día en la zona horaria del negocio (`TimeZoneId`), incluyendo total cobrado, subtotal base, IVA 16 % incluido, tickets cobrados/pendientes y desglose por método de pago.
- **Configuración de módulos del tenant (`ModulesController`)**:
  - `GET /api/modules/current` expone `IsIncludedInPlan` además de `IsAvailable` y `Status`.
  - `PUT /api/modules/current` permite a propietarios/administradores (`OWNER` / `ADMIN`) encender o apagar módulos incluidos en su plan vigente, validando entitlement en backend.
  - Al aprobarse pagos de planes (`ManualPaymentService` y `MercadoPagoPaymentService`), los módulos del plan quedan activos por defecto si no se especifica una selección distinta.
- **Migración EF Core**: Generada como `20261124015132_AddCashierModule` (pendiente de revisión y despliegue controlado; no se auto-aplica en producción).

## Autogeneración de SKU, Despublicación de Catálogos y Regla de Cobro en Caja (noviembre de 2026)

- **SKU autogenerado y único por negocio**:
  - Nuevo endpoint `GET /api/catalogs/next-sku` y validación de unicidad `EnsureUniqueSkuAsync` en `CatalogService` (incluyendo productos activos, inactivos y archivados), con índice único filtrado `IX_Products_TenantId_Sku` (`[Sku] IS NOT NULL`).
  - Migración EF Core: `20261124030130_AddProductSkuAutoGenerationAndBackfill` con backfill en SQL Server (`PROD-00000001`).
- **Activar / desactivar catálogos y QR obsoleto**:
  - Nuevo endpoint `POST /api/catalogs/{catalogId}/unpublish` que cambia el catálogo a `Draft` sin perder datos.
  - `PublicCatalog` incluye `IsActive` y `AlternativeCatalogs` para mostrar una vista de marca con menús vigentes o contacto cuando un QR apunta a un catálogo pausado.
- **Regla de cobro en Caja**:
  - `CashierService.RegisterPaymentAsync` valida que el pedido esté en estado `Delivered` antes de permitir registrar su cobro.
- **Webhooks y OXXO en Mercado Pago**:
  - `MercadoPagoPaymentService` agrega `?source_news=webhooks` a `notification_url` y persiste `ExternalPaymentId` y `PaymentEvent` desde el webhook inicial (`payment.created` / `pending` / `in_process`) de forma idempotente.

## Gestión de Equipo, Roles y Permisos por Módulo (RBAC), Perfil y Restricción de Propietario (noviembre de 2026)

- **Modelo de datos y migración EF Core (`20261125040539_AddUserJobTitleAndRoleModulePermissions`)**:
  - Columna opcional `JobTitle` (`nvarchar(80)`) en `Users` (`ApplicationUser`).
  - Roles de sistema inmutables en `DomainRoles`: `OWNER` (**Administrador**) y `MEMBER` (**General**).
  - Semilla de 4 permisos de módulos operativos en `Permissions` (`module.catalogs`, `module.orders`, `module.inventory`, `module.cashier`) y sus `RolePermissions` base.
- **Contexto multi-tenant y bloqueo de usuarios desactivados**:
  - `ITenantContext` y `TenantResolutionMiddleware` resuelven `IsTenantOwner`, `RoleId`, `RoleCode`, `RoleName` y `AllowedModuleCodes` (`HasModuleAccess`).
  - El filtro de `/api/identity/login` en `Program.cs` bloquea con `403 Forbidden` el acceso a usuarios desactivados (`TenantUsers.Status = 0` sin membresía activa ni invitación pendiente), verificando previamente credenciales válidas para evitar enumeración de correos.
- **Perfil de usuario (`ProfileController` — `/api/profile`)**:
  - `GET /api/profile/me`, `PUT /api/profile/me` (edición de `DisplayName`, `PhoneNumber`, `JobTitle`; correo solo lectura) y `POST /api/profile/change-password` (`UserManager.ChangePasswordAsync`).
- **Equipo y Roles (`TeamController` — `/api/team`, exclusivo `OWNER`)**:
  - `GET /api/team`: resumen de asientos del plan (`ActiveUsers`, `PendingInvitations`, `OccupiedSeats`, `AvailableSeats`), miembros con puesto/rol/estado e invitaciones pendientes.
  - `PUT /api/team/members/{memberUserId}/status`: activa/desactiva miembros (bloquea desactivar al `OWNER` actual y valida límite de usuarios del plan al reactivar).
  - `PUT /api/team/members/{memberUserId}/role`, `PUT /api/team/members/{memberUserId}/job-title`, `POST /api/team/transfer-ownership` (intercambio atómico `OWNER` ↔ `General` en transacción `Serializable`) y `DELETE /api/team/invitations/{invitationId}`.
  - CRUD de roles personalizados por tenant (`GET/POST/PUT/DELETE /api/team/roles`) y `POST /api/team/roles/suggested` (Cajero, Cocinero, Mesero, Control, Almacén), impidiendo eliminar roles con usuarios o invitaciones asignadas.
  - `POST /api/tenant/invitations` acepta `roleId` opcional (por defecto `General`).
- **Autorización estricta en API (`TenantAuthorizationAttributes.cs`)**:
  - `[RequireTenantOwner]` aplicado a `TeamController`, `PaymentsController` (checkout, transferencias e historial), `SubscriptionsController` (historial), `ModulesController` (`PUT /current`), `BusinessContactController` (`PUT`) y `TenantInvitationsController` (`POST`).
  - `[RequireModuleAccess(...)]` aplicado a `CatalogsController` y `CatalogDesignsController` (`CATALOGS`), `OrdersController` (`ORDERS`), `InventoryController` (`INVENTORY`) y `CashierController` (`CASHIER`).
  - Nuevo endpoint de solo lectura `GET /api/business/active-catalogs` en `BusinessContactController` para que miembros sin permiso de `CATALOGS` consulten únicamente los catálogos publicados del negocio desde Resumen.

## Mejoras en Pedidos, Imágenes de Productos, Inventario y Resumen de Uso de Catálogos (noviembre de 2026)

- **Galería de imágenes en Pedidos**: `OrderItemSummary` incluye `PrimaryImageId` y `ImageIds` (lista completa ordenada por principal y `SortOrder`) poblados en lote por `OrderService.MapOrdersAsync`.
- **Eliminación individual de imágenes de producto**: `DELETE /api/catalogs/products/{productId}/images/{imageId}` en `CatalogsController` / `CatalogMediaService.DeleteProductImageAsync`; si la imagen eliminada era la principal, reasigna `IsPrimary = true` automáticamente a la siguiente disponible.
- **Estado del producto en Inventario**: `InventoryItemSummary` expone `ProductStatus` (`Active`, `Inactive`, `Archived`) para distinguir productos archivados que conservan saldo e historial en `InventoryItems`.
- **Resumen de uso y límites de Catálogos**: `GET /api/catalogs/usage` (`CatalogService.GetUsageSummaryAsync`) devuelve el plan efectivo vigente, catálogos usados/límite/restantes, categorías guardadas/límite/restantes y productos totales (incluyendo archivados, con desglose de activos y archivados)/límite/restantes.
- **Pruebas de integración**: Agregadas pruebas `Team_roles_and_module_permissions_enforce_owner_only_and_custom_role_access` y `Team_deactivation_blocks_login_and_ownership_transfer_swaps_roles` en `RegistrationFlowTests.cs` (aprobadas junto con `SqlServerSchemaModelTests`).

## Costo de envío, Dashboard BI, Dirección del negocio, Cobro anticipado en Caja y Personalización en todos los planes (noviembre de 2026)

- **Costo de envío a domicilio (`DeliveryFee`)**:
  - Agregada columna `DeliveryFee` (`decimal(19,4)`, default `0`, check `CK_Orders_DeliveryFeeNonNegative`) en `Orders` (migración `AddOrderDeliveryFee`).
  - `CreatePublicOrderRequest` valida que `DeliveryFee` sea `>= 0` y solo se acepte cuando `FulfillmentType == Delivery`.
  - `Order.Subtotal` incluye `DeliveryFee` y se expone en `OrderSummary`, `PublicOrderReceipt` y `CashierOrderSummary`.
- **Módulo de expansión Dashboard BI (`DASHBOARD`)**:
  - Registrado en `PlatformModules` (`30000000-0000-0000-0000-000000000004`), habilitado en `PlanModules` exclusivamente para `PROFESSIONAL` y `PREMIUM` (v1 y v2), con permiso `module.dashboard` (`40000000-0000-0000-0000-000000000005`) asignado a `OWNER` y `MEMBER` (migración `AddDashboardModule`).
  - Nuevo `DashboardController` (`[RequireModuleAccess("DASHBOARD")]`) con `GET /api/dashboard/overview?range=today|7d|30d|90d` y servicio `DashboardAnalyticsService` (ingresos, variación vs. periodo anterior, cobrado vs. pendiente, entregados sin cobrar, ticket promedio, productos estrella, ventas diarias, canales de entrega, métodos de pago, horas pico, recurrencia de clientes, stock bajo e insights).
- **Dirección estructurada del negocio**:
  - Agregados en `Business` / `Businesses` (migración `AddBusinessAddressFields`): `StreetAddress`, `Neighborhood`, `City`, `State`, `PostalCode` y `AddressReference` (todos opcionales).
  - Expuestos y persistidos en `GET/PUT /api/business/contact` (`BusinessContactSummary` / `UpdateBusinessContactRequest`).
- **Regla de cobro anticipado en Caja (`CashierService`)**:
  - `RegisterPaymentAsync` permite cobrar pedidos de `Delivery` y `Pickup` desde estado `Ready` o `Delivered` (el pedido permanece abierto hasta marcarse como `Delivered`), mientras que `DineIn` continúa requiriendo estado `Delivered`.
- **Personalización de catálogo digital para todos los planes (`CatalogDesignService`)**:
  - Se removió la restricción exclusiva de `PREMIUM` en `CatalogDesignService` (`GetAsync`, `UpdateAsync`, `UploadLogoAsync`, `OpenLogoAsync`, `GetPublicAsync`), habilitando la personalización (colores, tipografía, logotipo, temas y fondos) desde el plan `FREE`. Se conserva estrictamente la autorización de propietario (`CanManageCatalogDesign`) para modificar o subir logos.

## Sesiones de Caja, Cortes Independientes, Múltiples Cajas por Plan y Chat de Soporte RAG (noviembre de 2026)

- **Sesiones de Caja y Cortes Independientes (`AddCashRegisterSessionsAndCuts`)**:
  - `CashRegisterCut` (`Status`: `Open = 0`, `Closed = 1`) con índice único filtrado `(TenantId, RegisterCode) WHERE [Status] = 0` para impedir sesiones simultáneas en la misma caja física, `PreviousCutId` para vincular reaperturas y auditoría de entrega de responsabilidad (`ActiveCashierUserId`, `HandoverAtUtc`, `HandoverFromName`, `HandoverExpectedCash`, `HandoverCountedCash`, `HandoverCashDifference`; migración `AddHandoverCashCount`).
  - `OrderCashPayment.CashRegisterCutId` vincula cada cobro a su corte exacto garantizando cortes independientes y consolidado diario sin duplicar ventas ni pagos.
  - Endpoints: `POST /api/cashier/sessions/open`, `POST /api/cashier/sessions/{sessionId}/handover`, `POST /api/cashier/daily-cut/close`, `GET /api/cashier/daily-cut/history`.
- **Catálogo de Cajas Físicas y Límites por Plan (`AddCashRegistersAndPlanLimits`)**:
  - `SubscriptionPlan.CashRegisterLimit`: `PROFESSIONAL = 2`, `PREMIUM = 10` (`FREE`/`STANDARD = 0`), validado vía `PlanEntitlementService.GetLimitAsync("cash_registers.max")`.
  - Nueva tabla multi-tenant `CashRegisters` con aprovisionamiento automático de `CAJA-1` ("Caja Principal").
  - Endpoints: `GET /api/cashier/registers`, `POST /api/cashier/registers` (`[RequireTenantOwner]`), `PUT /api/cashier/registers/{registerId}` (`[RequireTenantOwner]`, impidiendo desactivar cajas con sesión abierta o la última caja activa).
- **Agente de Soporte RAG (`IChatClient`)**:
  - Contratos en `CatalogosQR.Application/Support/SupportContracts.cs`, `ResilientSupportChatClient` (OpenAI principal + conmutación automática a Anthropic; llaves únicamente en User Secrets / variables de entorno), `RagSupportAssistantService` (indexación por secciones de `docs/manual-usuario/` filtrada estrictamente por rol y módulos activos del usuario) y `POST /api/support/ask`.


## Actualización reciente (Superadmin, Centro de Ayuda, SMTP, Clientes y Horarios)
- **Superadministrador (`PlatformAdmin`):** plan `PREMIUM` indefinido y acceso total a módulos en su propio tenant (`IEntitlementService.IsPlatformAdminTenantAsync`), además de endpoints de plataforma en `AdminPlatformController` (`/api/admin/platform/customers` agrupado por propietario con usuarios adjuntos, `/businesses` y `/payments`).
- **Centro de Ayuda y visibilidad (`HelpController`):** `/api/help/access`, `/api/help/admin-articles` (`[Authorize(Policy = "PlatformAdmin")]`) y `/api/help/articles/{id}/access`; expansión de sinónimos en `RagSupportAssistantService` + manual `10-clientes.md`.
- **Recuperación de contraseña SMTP:** `SmtpEmailSenderService`, `PasswordRecoveryService` y endpoints `POST /api/auth/forgot-password` y `POST /api/auth/reset-password` (credenciales únicamente en User Secrets / variables de entorno).
- **Módulo de expansión `CUSTOMERS` y Horarios de atención:** migración `AddCustomersModuleAndBusinessHours` (`Customers`, `BusinessOperatingHours`, `BusinessScheduleOverrides`, `SubscriptionPlans.CustomerLimit`, `Orders.CustomerId`, `Businesses.EnforceOperatingHours`), `CustomersController`, `BusinessScheduleController`, auto-guardado al cobrar en `CashierService`, rol sugerido `Ventas`, dirección obligatoria en `Delivery`, validación de horario en `OrderService` y métricas de `DashboardAnalyticsService` basadas estrictamente en pedidos cobrados (`Paid`) vinculados a `Customers` (sin históricos no registrados) más desglose completo por cada estatus de pedido (`OrderStatusBreakdown` y `UndeliveredOrdersCount`).
- **RAG de Superadministrador (`11-superadministrador.md`):** `ISupportAssistantService.AskAsync` y `RagSupportAssistantService` aceptan `isPlatformAdmin` e indexan `docs/manual-usuario/11-superadministrador.md` con audiencia `admin` (visible únicamente para cuentas `IsPlatformAdmin`, documentando todos los flujos de suscripciones: `Suspender`, `Habilitar`, `Cancelar`, `Marcar vencida`, transferencias y tabla expandible de clientes).
- **SQL Server Row-Level Security (RLS) y aislamiento multi-tenant reforzado:** `TenantSessionContextInterceptor` (`DbConnectionInterceptor`) fija `SESSION_CONTEXT` (`TenantId` y `BypassRls`) en cada apertura de `SqlConnection` (seguro con *connection pooling*); `CatalogosQrDbContext.EnforceTenantWriteIsolation()` bloquea escrituras cruzadas o sin tenant; `CustomersController` y `BusinessScheduleController` exigen `[Authorize(Policy = "TenantMember")]`; migración `20261127235011_AddSqlServerRowLevelSecurity` crea `[security].[fn_tenant_access_predicate]` y `[security].[TenantIsolationPolicy]` con `FILTER` y `BLOCK PREDICATE` sobre las 31 tablas `ITenantOwned`. Validado con `Rls_and_tenant_write_guard_enforce_strict_multi_tenant_isolation`.
- **Reactivación de suscripciones suspendidas vigentes (`SubscriptionService.ChangeStatusAsync`):** permite al Superadministrador pasar de `Suspended` → `Active` conservando el plan y fechas vigentes (`StartedAtUtc` / `CurrentPeriodEndUtc`) con auditoría en `SubscriptionHistory`, rechazando con `409 Conflict` si el periodo ya expiró o si no estaba suspendida. Validado con `Superadmin_can_suspend_and_reenable_active_subscription`.
- **Maestro de Productos, Catálogos N:M (`CatalogProducts`), Materia prima e Inventario Físico/Reservado/Disponible (Camino B):** migración `20261130032902_AddMasterProductsCatalogLinksRawMaterialsAndReservedStock` con backfill de `CatalogProducts` y extensión de `[security].[TenantIsolationPolicy]` (RLS) a `CatalogProducts`, `RawMaterials` y `RawMaterialMovements`; `SubscriptionPlan.RawMaterialLimit` (`5 / 100 / 500 / -1`); `ProductsController` (`/api/products`), `POST/DELETE /api/catalogs/{id}/products/link` con `PriceOverride`, `RawMaterialsController` (`/api/raw-materials`) y reserva/entrega/liberación de stock en `OrderService` + `InventoryService`. Validado con `Master_products_catalog_price_override_reserved_stock_and_raw_materials_flow`.
- **Integridad de productos, categorías e imágenes (`CatalogService` + `CatalogMediaService`):** validación de nombre único normalizado en todo el maestro de productos del negocio (`EnsureUniqueProductNameAsync`, `409 Conflict`); categoría activa obligatoria en `CreateProductAsync`, `UpdateProductAsync` y `LinkProductToCatalogAsync`; al menos 1 imagen obligatoria al vincular un producto a un catálogo y prohibición de eliminar la última imagen en `CatalogMediaService.DeleteProductImageAsync` (`409 Conflict`).
- **Tarifas configurables de entrega a domicilio y cálculo por distancia (`20261203014753_AddBusinessDeliveryTariffsAndOrderDistance`):** campos `Latitude`, `Longitude`, `IncludeDeliveryFeeInOrders`, `AutoCalculateDeliveryFee`, `DeliveryBaseFee` y `DeliveryFeePerKm` en `Businesses` + `DeliveryDistanceKm` en `Orders`; endpoint `PUT /api/business/contact/delivery-tariffs` (`[RequireTenantOwner]`); exposición de `PublicDeliveryTariffConfig` en `PublicCatalog`; cálculo estricto en servidor (`OrderService.CreatePublicOrderAsync`, Haversine) para los 3 modos (sin envío, tarifa base fija o automático `Tarifa base + km × Tarifa/km` exigiendo coordenadas en mapa). Validado con `Delivery_tariff_modes_enforce_server_side_calculation_and_map_coordinates`.
- **Precio habitual por catálogo (`20261206054523_AddCatalogProductRegularPrice`), sincronización de precio maestro y marcos editoriales:**
  - `CatalogProducts.RegularPrice` (`decimal(19,4) NULL`, check `RegularPrice IS NULL OR RegularPrice > 0`) expuesto en `ProductSummary`, `PublicProductSummary`, `CreateProductRequest` y `LinkCatalogProductRequest` con validación `NormalizeAndValidateRegularPrice` (`RegularPrice > Price`, `400 Bad Request` si no es mayor).
  - `UpdateProductRequest.SyncPriceToCatalogs` (`bool`, default `false`): cuando es `true`, `CatalogService.UpdateMasterProductAsync` limpia `PriceOverride = null` en todos los vínculos `CatalogProducts` de ese producto (y limpia `RegularPrice` si quedara `<= Price`) para propagar el nuevo precio base; cuando es `false`, conserva los `PriceOverride` existentes.
  - `UpdateCatalogDesignRequest.BackgroundCode`: ampliado el patrón permitido con 12 fondos de temporada (`spring-*`, `summer-*`, `autumn-*`, `winter-*`) y 10 nuevos marcos editoriales gastronómicos (`frame-terracotta`, `frame-trattoria`, `frame-espresso`, `frame-steakhouse`, `frame-noir-gold`, `frame-street-pop`, `frame-fresh-botanical`, `frame-sushi-zen`, `frame-patisserie`, `frame-cantina-fest`).
- **Métodos de entrega configurables por negocio (`AddBusinessFulfillmentMethods`):**
  - Columnas `AllowDelivery`, `AllowPickup` y `AllowDineIn` en `Businesses` (por defecto `true`, con restricción `CK_Businesses_AtLeastOneFulfillmentMethod`).
  - Endpoint `PUT /api/business/contact/fulfillment-methods` (`[RequireTenantOwner]`, `UpdateBusinessFulfillmentMethodsRequest`) exigiendo al menos 1 modalidad habilitada.
  - Exposición en `BusinessContactSummary` y `PublicDeliveryTariffConfig`, y validación estricta en `OrderService.CreatePublicOrderAsync` rechazando modalidades deshabilitadas (`400 Bad Request`).
- **Cobro anticipado universal en Caja (`CashierService`, `OrderService`):**
  - `CashierService.RegisterPaymentAsync` habilita el cobro en las 3 modalidades (`Delivery`, `Pickup`, `DineIn`) desde `PendingConfirmation` hasta `Delivered`, rechazando únicamente `Rejected` y `Canceled`.
  - `OrderService.ChangeStatusAsync` bloquea pasar a `Rejected` cuando `PaymentStatus == Paid` (permitiendo únicamente `Canceled`).
- **Activación de módulos por plan (`PlatformModuleService`):**
  - `SaveCurrentTenantModulesAsync` limpia `EndsAtUtc = null` al reactivar módulos incluidos en el plan vigente y sincroniza `Subscription.PendingModules` cuando existe un cambio programado ya iniciado, garantizando consistencia con `PlanEntitlementService.HasActiveModuleAsync` y `GetActivePaidPlanIdAsync`.
- **Entradas y retiros de efectivo en Caja (`AddCashRegisterMovements`):**
  - Nueva tabla multi-tenant `CashRegisterMovements` (`ITenantOwned`, protegida por `[security].[TenantIsolationPolicy]` RLS y constraint `CK_CashRegisterMovements_Amount_Positive`) + columnas `CashInTotal` y `CashOutTotal` en `CashRegisterCuts`.
  - Endpoint `POST /api/cashier/sessions/{sessionId}/movements` (`RegisterCashMovementRequest`): valida sesión abierta, motivo obligatorio (nota obligatoria si `Otro`) y saldo disponible en gaveta (`InitialFloat + CashTotal + CashIn − CashOut`) para retiros.
  - `HandoverSessionAsync`, `CloseDailyCutAsync`, `GetDailyCutAsync` y `GetCutHistoryAsync` integran `CashInTotal` / `CashOutTotal` en `ExpectedCash` y devuelven `Movements`.
