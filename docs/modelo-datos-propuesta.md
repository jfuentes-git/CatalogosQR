# CatálogosQR — modelo de datos (propuesta para revisión)

**Estado:** diseño lógico aprobado como base del backend inicial y llevado a migraciones EF Core.  
**Base propuesta:** SQL Server compartido, EF Core, esquema compartido con aislamiento por `TenantId`.  
**Convenciones:** nombres de tablas en plural y propiedades PascalCase en el documento; columnas físicas pueden mapearse a `snake_case` solo si se decide uniformemente. Claves primarias `uniqueidentifier` generadas en aplicación. Identity se personaliza a claves `Guid` para que Users y demás entidades tengan un tipo uniforme.

## 1. Decisiones de modelado

1. `Tenant` es el límite de seguridad y propietario de los datos. `Business` representa los datos comerciales visibles/configurables. Se modelan 1:1 para satisfacer ambos conceptos sin duplicar identidad del negocio: todo `Business` tiene exactamente un `TenantId` único.
2. Cada fila tenant-scoped lleva `TenantId`, incluso si la pertenencia se deduce por una FK. Se refuerza con claves foráneas compuestas `(TenantId, ParentId)` para impedir referencias cruzadas.
3. Los planes y módulos son datos de plataforma, no tenant-scoped. Sus versiones/configuración se modifican de forma controlada; contrataciones conservan snapshots de precio, moneda y condiciones.
4. Suscripciones, pagos y facturación son agregados separados. El vínculo de pago con suscripción es opcional para pagos no recurrentes u operaciones futuras; factura-pago es N:M mediante `InvoicePayments`.
5. Activar o desactivar un módulo cambia el acceso efectivo; no borra su suscripción ni su información. Datos de módulos conservan TenantId y tienen estado/archivo lógico.
6. Límites, precios, cuota incluida y disponibilidad son datos configurables por versión de plan y módulos. Una fila inicial de plan Free configurada con 1 catálogo, 1 categoría y 5 productos cumple la regla, sin constantes en código.
7. El historial importante es append-only desde la aplicación. Una actualización de estado crea evento/historial en la misma transacción; no se sustituye el estado actual por una consulta costosa del historial.
8. `Invoices` admite documentos externos en etapa 1 mediante origen `External`; campos de integración PAC permanecen opcionales hasta etapa 3. No se guardan certificados ni secretos.

## 2. Diagrama entidad-relación

```mermaid
erDiagram
  USERS ||--o{ TENANT_USERS : pertenece
  TENANTS ||--|| BUSINESSES : representa
  TENANTS ||--o{ TENANT_USERS : tiene
  ROLES ||--o{ TENANT_USERS : asigna
  ROLES ||--o{ ROLE_PERMISSIONS : incluye
  PERMISSIONS ||--o{ ROLE_PERMISSIONS : concede
  TENANTS ||--o{ CATALOGS : posee
  CATALOGS ||--o{ CATEGORIES : contiene
  CATALOGS ||--o{ PRODUCTS : publica
  CATEGORIES o|--o{ PRODUCTS : clasifica
  PRODUCTS ||--o{ PRODUCT_IMAGES : ilustra
  CATALOGS ||--o{ QR_CONFIGURATIONS : configura
  SUBSCRIPTION_PLANS ||--o{ SUBSCRIPTIONS : contratado
  TENANTS ||--o{ SUBSCRIPTIONS : mantiene
  SUBSCRIPTIONS ||--o{ SUBSCRIPTION_HISTORY : registra
  TENANTS ||--o{ PAYMENTS : realiza
  SUBSCRIPTIONS o|--o{ PAYMENTS : liquida
  PAYMENTS ||--o{ PAYMENT_REFERENCES : referencia
  PAYMENTS ||--o{ PAYMENT_EVENTS : historial
  TENANTS ||--o{ BILLING_PROFILES : configura
  TENANTS ||--o{ INVOICES : recibe
  INVOICES ||--o{ INVOICE_EVENTS : historial
  INVOICES ||--o{ INVOICE_PAYMENTS : aplica
  PAYMENTS ||--o{ INVOICE_PAYMENTS : relaciona
  PLATFORM_MODULES ||--o{ PLAN_MODULES : ofrece
  SUBSCRIPTION_PLANS ||--o{ PLAN_MODULES : incluye
  TENANTS ||--o{ TENANT_MODULE_SUBSCRIPTIONS : contrata
  PLATFORM_MODULES ||--o{ TENANT_MODULE_SUBSCRIPTIONS : instancia
  PLATFORM_MODULES ||--o{ MODULE_FEATURES : define
  TENANTS ||--o{ ENTITLEMENTS : obtiene
  TENANTS ||--o{ INVENTORY_ITEMS : administra
  INVENTORY_ITEMS ||--o{ INVENTORY_MOVEMENTS : registra
  TENANTS ||--o{ ORDERS : recibe
  ORDERS ||--|{ ORDER_ITEMS : contiene
  ORDERS ||--o{ ORDER_STATUS_HISTORY : registra
  TENANTS ||--o{ SUPPORT_CONVERSATIONS : abre
  SUPPORT_CONVERSATIONS ||--o{ SUPPORT_MESSAGES : contiene
  TENANTS ||--o{ PREMIUM_SERVICE_REQUESTS : solicita
```

`FAQs` y `KnowledgeArticles` son contenido de plataforma (global) por defecto, con campos opcionales `TenantId` solo si se aprueba contenido privado por negocio. `InvoicePayments` y `RolePermissions` se agregan como tablas puente necesarias aunque no estuvieran en la lista inicial.

## 3. Entidades y propiedades propuestas

Las propiedades siguientes son el contrato lógico inicial. Para todas las entidades tenant-scoped se asume `TenantId uniqueidentifier NOT NULL`; para toda entidad mutable se recomienda `CreatedAtUtc datetime2(3)`, `UpdatedAtUtc datetime2(3) NULL`, `IsDeleted bit` solo si se adopta borrado lógico de forma uniforme y `RowVersion rowversion` para concurrencia. No aplicar borrado lógico a historiales/eventos. `CreatedByUserId` y `UpdatedByUserId` son Guid nullable en registros administrativos relevantes.

### Identidad y negocios

| Entidad | Propiedades propias |
|---|---|
| **Users** (`ApplicationUser : IdentityUser<Guid>`) | `Id`; campos Identity (email normalizado, username normalizado, password hash, security/concurrency stamp, lockout, etc.); `DisplayName nvarchar(160)`; `IsPlatformAdmin bit`; timestamps. Identity incluye tablas de roles/login/tokens; el modelo de negocio no debe duplicar credenciales. |
| **Tenants** | `Id`; `Key nvarchar(80)` identificador público no secreto; `Status tinyint`; `CreatedAtUtc`; `DeactivatedAtUtc NULL`; `RowVersion`. |
| **Businesses** | `Id`; `TenantId`; `Name nvarchar(160)`; `Slug nvarchar(100)`; `Description nvarchar(2000) NULL`; `TimeZoneId nvarchar(100)`; `DefaultCurrency char(3)`; `Status tinyint`; `RowVersion`. |
| **TenantUsers** | `TenantId`; `UserId`; `RoleId`; `Status tinyint`; `JoinedAtUtc`; `InvitedByUserId NULL`; `RowVersion`. Asociación compuesta con PK `(TenantId, UserId)`. |
| **Roles** | `Id`; `TenantId NULL` (NULL = rol de plataforma/plantilla; tenant = rol personalizado); `Code nvarchar(80)`; `Name nvarchar(120)`; `Scope tinyint`; `IsSystem bit`. |
| **Permissions** | `Id`; `Code nvarchar(120)` único; `Description nvarchar(300)`; `ModuleCode nvarchar(80)`; `IsActive bit`. Catálogo global. |
| **RolePermissions** | `RoleId`; `PermissionId`; PK compuesta. Un rol tenant solo puede usar permisos definidos para el sistema. |

Se recomienda iniciar con roles globales predefinidos (`Owner`, `Manager`, `CatalogEditor`, `SupportAdmin`) asignados por `TenantUsers`; la columna opcional de tenant permite personalización posterior pero se puede omitir en el primer release si no se necesita. No crear roles por usuario.

### Catálogos

| Entidad | Propiedades propias |
|---|---|
| **Catalogs** | `Id`; `TenantId`; `Name nvarchar(160)`; `Slug nvarchar(100)`; `Description nvarchar(1000) NULL`; `Status tinyint` (Draft/Published/Archived); `PublishedAtUtc NULL`; `RowVersion`. |
| **Categories** | `Id`; `TenantId`; `CatalogId`; `Name nvarchar(100)`; `SortOrder int`; `IsActive bit`; `RowVersion`. |
| **Products** | `Id`; `TenantId`; `CatalogId`; `CategoryId NULL`; `Name nvarchar(160)`; `Description nvarchar(2000) NULL`; `SKU nvarchar(80) NULL`; `Price decimal(19,4)`; `Currency char(3)`; `Status tinyint`; `SortOrder int`; `RowVersion`. Precio positivo o cero; regla exacta se valida en dominio. |
| **ProductImages** | `Id`; `TenantId`; `ProductId`; `StorageKey nvarchar(500)` (referencia opaca, no URL firmada); `ContentType nvarchar(100)`; `SizeBytes bigint`; `AltText nvarchar(250) NULL`; `SortOrder int`; `IsPrimary bit`. No se guarda binario en esta tabla. |
| **QRConfigurations** | `Id`; `TenantId`; `CatalogId`; `PublicUrl nvarchar(500)` o se genera desde slug al servir; `WatermarkEnabled bit`; `WatermarkText nvarchar(100) NULL`; `ErrorCorrectionLevel tinyint`; `Format tinyint`; `IsActive bit`; `RowVersion`. Credenciales/secretos nunca en QR. |

El límite de catálogo/productos/categorías se aplica al crear y modificar en Application usando Entitlements, con transacción y concurrencia. No se recomienda un CHECK SQL con cantidad agregada: no puede garantizar límites entre filas sin triggers/serialización.

### Suscripciones

| Entidad | Propiedades propias |
|---|---|
| **SubscriptionPlans** | `Id`; `Code nvarchar(60)`; `Version int`; `Name nvarchar(120)`; `Description nvarchar(1000) NULL`; `Price decimal(19,4)`; `Currency char(3)`; `BillingPeriod tinyint` (None/Month/Year); `ActivationPrice decimal(19,4)`; `IsFree bit`; `EffectiveFromUtc`; `EffectiveToUtc NULL`; `IsPublished bit`; `RowVersion`. Cuotas/módulos se normalizan en PlanModules/PlanLimits, no JSON obligatorio. |
| **Subscriptions** | `Id`; `TenantId`; `SubscriptionPlanId`; snapshot `PlanCode`, `PlanVersion`, `Price`, `ActivationPrice`, `Currency`, `BillingPeriod`; `Status tinyint`; `StartedAtUtc NULL`; `CurrentPeriodStartUtc NULL`; `CurrentPeriodEndUtc NULL`; `TrialEndsAtUtc NULL`; `CanceledAtUtc NULL`; `EndedAtUtc NULL`; `Source tinyint` (Admin/Manual/Provider); `ExternalSubscriptionKey nvarchar(200) NULL`; `RowVersion`. |
| **SubscriptionHistory** | `Id`; `TenantId`; `SubscriptionId`; `EventType tinyint`; `FromStatus tinyint NULL`; `ToStatus tinyint NULL`; `EffectiveAtUtc`; `ActorUserId NULL`; `Reason nvarchar(500) NULL`; `MetadataJson nvarchar(max) NULL` solo para contexto no sensible y validado; `CorrelationId uniqueidentifier NULL`; `CreatedAtUtc`. Append-only. |

Los planes son globales; sus versiones publicadas no se sobrescriben. La activación de negocio crea snapshots. Resolver si puede haber más de una suscripción activa por tenant y si premium es plan o complemento antes de escribir reglas/índices definitivos.

### Pagos

| Entidad | Propiedades propias |
|---|---|
| **Payments** | `Id`; `TenantId`; `SubscriptionId NULL`; `Amount decimal(19,4)`; `Currency char(3)`; `PaymentMethod tinyint` (etapa 1 Transfer); `Status tinyint` (Submitted/UnderReview/Verified/Rejected/Refunded/PartiallyRefunded según alcance); `OccurredAtUtc NULL`; `SubmittedAtUtc`; `ValidatedAtUtc NULL`; `ValidatedByUserId NULL`; `ValidationNote nvarchar(500) NULL`; `Source tinyint` (Manual/Provider); `ProviderCode nvarchar(60) NULL`; `ExternalPaymentId nvarchar(200) NULL`; `IdempotencyKey nvarchar(100) NULL`; `RowVersion`. |
| **PaymentReferences** | `Id`; `TenantId`; `PaymentId`; `ReferenceType tinyint` (BankTransfer/Provider/Receipt); `ReferenceValue nvarchar(200)`; `ReferenceDateUtc NULL`; `PayerName nvarchar(160) NULL`; `EvidenceStorageKey nvarchar(500) NULL` opcional; `CreatedAtUtc`. Considerar cifrado/tokenización para referencias si se clasifican como dato sensible. |
| **PaymentEvents** | `Id`; `TenantId`; `PaymentId`; `EventType tinyint`; `FromStatus tinyint NULL`; `ToStatus tinyint NULL`; `OccurredAtUtc`; `ActorUserId NULL`; `Source tinyint`; `ExternalEventId nvarchar(200) NULL`; `Description nvarchar(500) NULL`; `PayloadHash binary(32) NULL`; `CreatedAtUtc`. No persistir payload completo del webhook sin política de minimización. |

Una transferencia manual se registra como `Payment` en estado enviado/en revisión y una referencia bancaria. Un operador verifica o rechaza; la transición agrega `PaymentEvents`. Verificar pago no activa por efecto lateral de base de datos: el caso de uso separado extiende/activa `Subscription` y añade `SubscriptionHistory` dentro de una transacción de aplicación coherente.

### Facturación

| Entidad | Propiedades propias |
|---|---|
| **BillingProfiles** | `Id`; `TenantId`; `LegalName nvarchar(200)`; `TaxId nvarchar(20)`; `TaxRegimeCode nvarchar(10) NULL`; `CfdiUseCode nvarchar(10) NULL`; `PostalCode nvarchar(10) NULL`; `Email nvarchar(254) NULL`; `IsDefault bit`; `IsActive bit`; `RowVersion`. Datos fiscales protegidos por autorización y política de retención. |
| **Invoices** | `Id`; `TenantId`; `BillingProfileId NULL`; `InvoiceNumber nvarchar(80) NULL`; `DocumentType tinyint` (Receipt/Invoice/CreditNote/Other según alcance); `Origin tinyint` (External/PlatformPac); `Status tinyint` (Captured/Issued/CancelRequested/Canceled/Failed); `Currency char(3)`; `Subtotal decimal(19,4) NULL`; `TaxTotal decimal(19,4) NULL`; `Total decimal(19,4)`; `IssuedAtUtc NULL`; `CfdiUuid nvarchar(36) NULL`; `ProviderCode nvarchar(60) NULL`; `ProviderDocumentId nvarchar(200) NULL`; `XmlStorageKey nvarchar(500) NULL`; `PdfStorageKey nvarchar(500) NULL`; `CancellationReasonCode nvarchar(10) NULL`; `ReplacedByInvoiceId NULL`; `RowVersion`. |
| **InvoiceEvents** | `Id`; `TenantId`; `InvoiceId`; `EventType tinyint`; `FromStatus tinyint NULL`; `ToStatus tinyint NULL`; `OccurredAtUtc`; `ActorUserId NULL`; `ProviderCode nvarchar(60) NULL`; `ExternalEventId nvarchar(200) NULL`; `Message nvarchar(1000) NULL`; `CorrelationId uniqueidentifier NULL`; `CreatedAtUtc`. |
| **InvoicePayments** | `TenantId`; `InvoiceId`; `PaymentId`; `AppliedAmount decimal(19,4)`; PK compuesta por `(InvoiceId, PaymentId)`. Vínculo N:M, permite una factura global asociada con varios pagos sin confundir la emisión con el cobro. |

En etapa 1 `Origin=External`: se captura manualmente el CFDI ya emitido por fuera. UUID/archivos son opcionales; aclarar si se guardan XML/PDF y su retención. En etapa PAC se completa el mismo agregado con proveedor, documento externo, correlación e historial; secretos y certificados van en un vault aprobado, nunca en tablas de negocio.

### Módulos y entitlements

| Entidad | Propiedades propias |
|---|---|
| **PlatformModules** | `Id`; `Code nvarchar(80)` único; `Name nvarchar(120)`; `Description nvarchar(500) NULL`; `IsActive bit`; `Version int`. Catálogo global. |
| **PlanModules** | `SubscriptionPlanId`; `PlatformModuleId`; `IsIncluded bit`; `Price decimal(19,4) NULL`; `Currency char(3) NULL`; `IsRequired bit`; PK compuesta. Puede ampliarse con `PlanLimits` (`PlanModuleId`, `FeatureCode`, `LimitValue decimal(19,4) NULL`, `IsUnlimited bit`) para límites configurables. |
| **TenantModuleSubscriptions** | `Id`; `TenantId`; `PlatformModuleId`; `SubscriptionId NULL`; `Status tinyint`; `StartedAtUtc`; `EndsAtUtc NULL`; `PriceSnapshot decimal(19,4) NULL`; `Currency char(3) NULL`; `DisabledAtUtc NULL`; `RowVersion`. Suspender acceso nunca borra datos. |
| **ModuleFeatures** | `Id`; `PlatformModuleId`; `Code nvarchar(100)`; `ValueType tinyint`; `Description nvarchar(300)`; `IsLimit bit`; `IsActive bit`; índice único `(PlatformModuleId, Code)`. Feature code estable y usado por políticas backend. |
| **Entitlements** | `Id`; `TenantId`; `ModuleFeatureId`; `Value nvarchar(500) NULL`; `LimitValue decimal(19,4) NULL`; `IsUnlimited bit`; `SourceType tinyint` (Plan/ModuleSubscription/AdminGrant); `SourceId uniqueidentifier NULL`; `ValidFromUtc`; `ValidToUtc NULL`; `IsRevoked bit`; `GrantedByUserId NULL`; `Reason nvarchar(300) NULL`; `RowVersion`. Proyección/materialización opcional derivada de plan + excepciones auditadas; especificar la fuente autoritativa. |

Recomendación: la fuente autoritativa es plan/version + suscripciones de módulo + concesiones administrativas; `Entitlements` puede ser proyección recalculable. Si se persiste como fuente efectiva, cada cambio debe quedar versionado/auditado y recalcularse transaccionalmente. Resolver esta decisión antes de construir.

### Inventario (módulo independiente)

| Entidad | Propiedades propias |
|---|---|
| **InventoryItems** | `Id`; `TenantId`; `ProductId NULL`; `SKU nvarchar(80) NULL`; `Name nvarchar(160)` (snapshot/alternativa si no hay producto); `QuantityOnHand decimal(19,4)`; `UnitCode nvarchar(20)`; `ReorderLevel decimal(19,4) NULL`; `IsActive bit`; `RowVersion`. |
| **InventoryMovements** | `Id`; `TenantId`; `InventoryItemId`; `MovementType tinyint`; `Quantity decimal(19,4)` con signo o positiva según convención única; `OccurredAtUtc`; `ReferenceType nvarchar(40) NULL`; `ReferenceId uniqueidentifier NULL`; `Note nvarchar(500) NULL`; `ActorUserId NULL`; `IdempotencyKey nvarchar(100) NULL`; `CreatedAtUtc`. Movimientos inmutables; la existencia es suma/stock mantenido en InventoryItems bajo transacción. |

### Pedidos (módulo independiente)

| Entidad | Propiedades propias |
|---|---|
| **Orders** | `Id`; `TenantId`; `OrderNumber nvarchar(40)`; `Status tinyint`; `Currency char(3)`; `Subtotal decimal(19,4)`; `DiscountTotal decimal(19,4)`; `TaxTotal decimal(19,4)`; `Total decimal(19,4)`; `CustomerName nvarchar(160) NULL`; `CustomerPhone nvarchar(40) NULL`; `CustomerEmail nvarchar(254) NULL`; `PlacedAtUtc`; `Notes nvarchar(1000) NULL`; `RowVersion`. Datos de cliente capturados como snapshot hasta que se apruebe módulo Clientes. |
| **OrderItems** | `Id`; `TenantId`; `OrderId`; `ProductId NULL`; `ProductNameSnapshot nvarchar(160)`; `SkuSnapshot nvarchar(80) NULL`; `UnitPrice decimal(19,4)`; `Quantity decimal(19,4)`; `DiscountAmount decimal(19,4)`; `TaxAmount decimal(19,4)`; `LineTotal decimal(19,4)`; `Currency char(3)`. ProductId nullable preserva el pedido aunque el producto se archive/elimine lógicamente; snapshots conservan precio y descripción al momento de compra. |
| **OrderStatusHistory** | `Id`; `TenantId`; `OrderId`; `FromStatus tinyint NULL`; `ToStatus tinyint`; `OccurredAtUtc`; `ActorUserId NULL`; `Note nvarchar(500) NULL`; `CreatedAtUtc`. Append-only. |

No se crea FK de pedido a inventario como obligación: pedidos y stock son módulos independientes. La integración futura se implementa mediante caso de uso que registra movimiento con referencia al pedido e idempotencia. La desactivación de pedidos impide nuevas operaciones según política, pero conserva pedidos e historial.

### Soporte

| Entidad | Propiedades propias |
|---|---|
| **KnowledgeArticles** | Global: `Id`; `Slug nvarchar(160)`; `Title nvarchar(200)`; `Body nvarchar(max)`; `Status tinyint`; `Locale nvarchar(10)`; `PublishedAtUtc NULL`; `UpdatedAtUtc`. Índice único `(Locale, Slug)`. |
| **FAQs** | Global: `Id`; `Question nvarchar(500)`; `Answer nvarchar(max)`; `Locale nvarchar(10)`; `SortOrder int`; `IsPublished bit`. |
| **SupportConversations** | `Id`; `TenantId`; `OpenedByUserId NULL`; `AssignedToUserId NULL`; `Subject nvarchar(200)`; `Status tinyint`; `Priority tinyint`; `CreatedAtUtc`; `ClosedAtUtc NULL`; `RowVersion`. |
| **SupportMessages** | `Id`; `TenantId`; `SupportConversationId`; `SenderUserId NULL`; `SenderType tinyint` (TenantUser/Staff/System/Assistant); `Body nvarchar(max)`; `CreatedAtUtc`; `IsInternal bit`; `ReplyToMessageId NULL`. No incluir secretos/credenciales; política para datos personales y borrado pendiente. |
| **PremiumServiceRequests** | `Id`; `TenantId`; `RequestedByUserId`; `RequestType tinyint`; `Status tinyint`; `Description nvarchar(2000)`; `SubmittedAtUtc`; `ResolvedAtUtc NULL`; `ResolvedByUserId NULL`; `ResolutionNote nvarchar(1000) NULL`; `RowVersion`. |

El soporte del usuario queda tenant-scoped. Las conversaciones internas de soporte pueden ser visibles a personal autorizado de plataforma; acceso cross-tenant auditado. Artículos/FAQs públicos no tienen TenantId porque son contenido de plataforma compartido.

## 4. Relaciones principales

- `Tenants 1:1 Businesses`; `Tenants 1:N TenantUsers`, `Catalogs`, `Subscriptions`, `Payments`, `Invoices`, conversaciones y datos de módulos.
- `Users N:M Tenants` vía `TenantUsers`, con rol por membresía. Identity almacena autenticación, no el tenant activo.
- `Catalogs 1:N Categories` y `Products`; `Categories 0..1:N Products`; una categoría debe pertenecer al mismo catálogo del producto.
- `Products 1:N ProductImages`; `Catalogs 1:N QRConfigurations` (permitir varias históricas; como máximo una activa si se aprueba).
- `SubscriptionPlans 1:N Subscriptions`; `Subscriptions 1:N SubscriptionHistory` y `0..N Payments`.
- `Payments 1:N PaymentReferences` y `PaymentEvents`; factura y pagos N:M vía `InvoicePayments`.
- `Plans N:M PlatformModules` vía `PlanModules`; tenants contratan módulos por `TenantModuleSubscriptions`; `ModuleFeatures` define permisos/límites y `Entitlements` consolida resolución efectiva.
- `InventoryItems 1:N InventoryMovements`; `Orders 1:N OrderItems` y `OrderStatusHistory`. Productos, pedidos e inventario cruzan solo dentro del mismo tenant.
- `SupportConversations 1:N SupportMessages`; solicitudes premium son entidad independiente y pueden enlazarse a conversación más adelante si el flujo lo requiere.

## 5. Índices y restricciones

### Índices mínimos

| Tabla | Índice |
|---|---|
| `Businesses` | único `(TenantId)`; único `(Slug)` filtrado por negocio activo si slug es global en URL. Si slug por tenant, diseñar ruta que incluya clave tenant y usar `(TenantId, Slug)`. |
| `TenantUsers` | PK `(TenantId, UserId)`; índice `(UserId, Status)` para resolver membresías. |
| `Roles` | único `(TenantId, Code)` con manejo consistente de `TenantId IS NULL` (índice filtrado global y otro tenant-scoped). |
| `RolePermissions` | PK `(RoleId, PermissionId)`; índice inverso `(PermissionId, RoleId)`. |
| `Catalogs` | único `(TenantId, Slug)`; `(TenantId, Status)`. |
| `Categories` | único `(TenantId, CatalogId, Name)` si no se permiten duplicados; `(TenantId, CatalogId, IsActive, SortOrder)`. |
| `Products` | `(TenantId, CatalogId, Status, SortOrder)`; único filtrado `(TenantId, SKU)` cuando SKU no nulo y la regla de SKU es tenant-wide; `(TenantId, CategoryId)`. |
| `ProductImages` | `(TenantId, ProductId, SortOrder)`; único filtrado `(TenantId, ProductId)` donde `IsPrimary=1` si solo se permite una imagen principal. |
| `QRConfigurations` | único filtrado `(TenantId, CatalogId)` donde `IsActive=1`; `(TenantId, CatalogId, CreatedAtUtc DESC)`. |
| `SubscriptionPlans` | único `(Code, Version)`; índice de planes publicables `(IsPublished, EffectiveFromUtc, EffectiveToUtc)`. |
| `Subscriptions` | `(TenantId, Status, CurrentPeriodEndUtc)`; FK compuesto a plan/version según representación. Índice único filtrado `(TenantId)` por estados activos solo si una sola suscripción activa es una regla aprobada. |
| `SubscriptionHistory` | `(TenantId, SubscriptionId, EffectiveAtUtc DESC)`; índice único opcional `(SubscriptionId, CorrelationId, EventType)` para idempotencia cuando CorrelationId no es nulo. |
| `Payments` | `(TenantId, Status, SubmittedAtUtc DESC)`; `(TenantId, SubscriptionId, SubmittedAtUtc DESC)`; único filtrado `(ProviderCode, ExternalPaymentId)`; único `(TenantId, IdempotencyKey)` filtrado donde no nulo. |
| `PaymentReferences` | `(TenantId, PaymentId)`; `(TenantId, ReferenceValue)` no único por defecto (referencias pueden repetirse entre bancos/fechas). |
| `PaymentEvents` | `(TenantId, PaymentId, OccurredAtUtc DESC)`; único filtrado `(ProviderCode, ExternalEventId)` si evento de proveedor. |
| `BillingProfiles` | `(TenantId, IsActive, IsDefault)`; único filtrado `(TenantId)` donde `IsDefault=1 AND IsActive=1`. |
| `Invoices` | `(TenantId, IssuedAtUtc DESC)`; `(TenantId, Status)`; único filtrado global `(CfdiUuid)` cuando no nulo; único `(TenantId, InvoiceNumber)` cuando no nulo. |
| `InvoiceEvents` | `(TenantId, InvoiceId, OccurredAtUtc DESC)`; único filtrado `(ProviderCode, ExternalEventId)`. |
| `InvoicePayments` | PK `(InvoiceId, PaymentId)`; `(TenantId, PaymentId)`. |
| `PlanModules` | PK `(SubscriptionPlanId, PlatformModuleId)`; `(PlatformModuleId, SubscriptionPlanId)`. |
| `TenantModuleSubscriptions` | `(TenantId, Status, EndsAtUtc)`; único filtrado `(TenantId, PlatformModuleId)` para una instancia vigente si esa regla se confirma. |
| `ModuleFeatures` | único `(PlatformModuleId, Code)`. |
| `Entitlements` | `(TenantId, ModuleFeatureId, ValidFromUtc, ValidToUtc)`; filtrado por vigencia y revocación según consultas dominantes. |
| `InventoryItems` | único filtrado `(TenantId, SKU)` cuando no nulo; `(TenantId, IsActive, Name)`. |
| `InventoryMovements` | `(TenantId, InventoryItemId, OccurredAtUtc DESC)`; único `(TenantId, IdempotencyKey)` filtrado donde no nulo. |
| `Orders` | único `(TenantId, OrderNumber)`; `(TenantId, Status, PlacedAtUtc DESC)`. |
| `OrderItems` | `(TenantId, OrderId)`; `(TenantId, ProductId)` filtrado no nulo. |
| `OrderStatusHistory` | `(TenantId, OrderId, OccurredAtUtc DESC)`. |
| `SupportConversations` | `(TenantId, Status, CreatedAtUtc DESC)`; `(AssignedToUserId, Status)` para bandeja de soporte. |
| `SupportMessages` | `(TenantId, SupportConversationId, CreatedAtUtc)`; evaluar índice full-text separado solo si la búsqueda lo requiere. |
| `PremiumServiceRequests` | `(TenantId, Status, SubmittedAtUtc DESC)`. |

### Restricciones de integridad

- Todas las FK entre entidades tenant-scoped deben incorporar `TenantId` en la clave candidata del principal (`UNIQUE(TenantId, Id)`) y en la FK hija. Esto impide que un `Product` de A apunte a `Category` de B incluso si la aplicación falla.
- PK puede ser `Id` global y mantener además `UNIQUE(TenantId, Id)` para FKs compuestas. Identity `Users` es global y TenantUsers referencia su `UserId` normal; no introducir TenantId en Users.
- `CHECK` para importes no negativos donde proceda; cantidades positivas para líneas y movimientos según convención acordada; `CurrentPeriodEndUtc >= CurrentPeriodStartUtc`; `ValidToUtc > ValidFromUtc`; códigos/estado dentro de rango o catálogo controlado.
- SQL Server no ofrece una restricción declarativa sencilla para “a lo sumo un default activo” o “una suscripción vigente”; usar índices filtrados para casos claros y política/serialización de dominio para ventanas de vigencia.
- Evitar cascade delete en datos de negocio. FK `Restrict/NoAction`; desactivar/archivar. Excepciones: tablas puente pueden eliminarse solo en mantenimiento controlado si aún no existe historia operacional.
- `RowVersion` como token de concurrencia en entidades actualizables; eventos/historial append-only no se actualizan.
- `TenantId` siempre NOT NULL salvo catálogos globales declarados. Consultas directas deben incluir filtro; los filtros EF Core son una capa adicional, no garantía única.
- Fechas UTC (`datetime2(3)`), moneda ISO 4217 `char(3)`, importes `decimal(19,4)` sin `float`; normalizar almacenamiento de teléfono/correo cuando se definan requisitos.

## 6. Configuración EF Core sugerida

### Convenciones comunes

- `UseIdentityColumns()` solo para tablas que se decida explícitamente que usan `bigint`; propuesta actual usa `Guid` para PK y `NEWSEQUENTIALID()` o Guid secuencial generado en aplicación. Elegir un solo mecanismo tras prueba de carga; no mezclar.
- `HasPrecision(19, 4)` para dinero/cantidades; `HasColumnType("datetime2(3)")` para timestamps; `IsUnicode()`/longitudes explícitas en textos.
- `IsRowVersion()` en `byte[] RowVersion` de entidades modificables.
- Configurar `DeleteBehavior.NoAction` o `Restrict` para entidades de dominio.
- Configuraciones por entidad vía `IEntityTypeConfiguration<T>` separadas por módulo. DbContext de Infrastructure aplica configuraciones y filtros tenant-scoped mediante interfaz común `ITenantOwned`.
- El `TenantId` de entidades nuevas se asigna desde el contexto confiable en servidor, no desde DTO. El interceptor de `SaveChanges` puede rechazar cambios de tenant, pero no reemplaza validación explícita de casos de uso.
- Identity con `IdentityUser<Guid>`, `IdentityRole<Guid>` y `AddEntityFrameworkStores`; definir nombres y longitudes de tablas Identity explícitamente. Users es global; no filtrar Identity por TenantId.

### Ejemplo de configuración lógica

```csharp
builder.Entity<Product>(b =>
{
    b.HasKey(x => x.Id);
    b.HasAlternateKey(x => new { x.TenantId, x.Id });
    b.Property(x => x.Price).HasPrecision(19, 4);
    b.Property(x => x.Name).HasMaxLength(160).IsRequired();
    b.Property(x => x.RowVersion).IsRowVersion();

    b.HasOne<Category>()
        .WithMany()
        .HasForeignKey(x => new { x.TenantId, x.CategoryId })
        .HasPrincipalKey<Category>(x => new { x.TenantId, x.Id })
        .OnDelete(DeleteBehavior.NoAction);

    b.HasIndex(x => new { x.TenantId, x.CatalogId, x.Status, x.SortOrder });
    b.HasQueryFilter(x => x.TenantId == _tenantContext.TenantId);
});
```

Para `CategoryId` nullable, mapear relación opcional compuesta y verificar generación SQL con provider SQL Server. En producción los filtros no deben ocultar el manejo de consultas administrativas; cualquier bypass debe estar encapsulado en servicios autorizados, auditados y explícitos. Añadir FK compuestas equivalentes para catalog-product, catalog-category, product-image, tenant-payment, tenant-subscription, order-item-order, e inventario.

Límites agregados (5 productos, 1 categoría) no se implementan como `HasCheckConstraint` porque son conteos. Application evalúa entitlement y crea dentro de una transacción con aislamiento/locking apropiado para evitar que dos peticiones concurrentes excedan el límite; registrar un contador materializado solo si mediciones justifican complejidad y existe estrategia de reconciliación.

## 7. Migraciones y despliegue

1. **Una historia de migraciones por contexto lógico de escritura**, inicialmente un único `CatalogosQrDbContext` para evitar transacciones distribuidas. Cada migración lleva nombre/fecha y se revisa como SQL, especialmente índices filtrados, FKs compuestas y operaciones de datos.
2. Organizar migraciones por etapa y módulo (Identity/tenancy, catálogo, suscripciones/pagos, billing externo, módulos, expansiones). Aunque sean un assembly/contexto, mantener commits y etiquetas de release que permitan identificar a qué etapa pertenece cada cambio.
3. Nunca aplicar migraciones automáticamente al arrancar producción. Generar script idempotente revisable o bundle de migración, respaldar, aplicar en ventana controlada y observar. Desarrollo puede usar `dotnet ef database update` contra bases locales.
4. Usar migraciones aditivas: agregar nullable/default seguro, desplegar código compatible, backfill por lotes, validar, luego hacer NOT NULL/eliminar estructuras antiguas en una migración posterior. Evitar renombres destructivos implícitos; emitir `RenameColumn` explícito y comprobar datos.
5. Seed de planes/módulos/permisos debe ser determinista por Code y versionado, sin precios/límites ocultos en lógica. Si cambia una oferta, insertar nueva `SubscriptionPlan` versionada, no reescribir contratos existentes.
6. Revisar compatibilidad de rollback. No borrar tablas/columnas con datos; usar backup y plan de restauración o migración compensatoria. Eventos/históricos no se purgan vía rollback.
7. Probar migraciones en SQL Server de versión objetivo, con base vacía y copia representativa; revisar bloqueo, duración, tamaño de índices y reglas de tenant. La prueba automatizada se realizará cuando se apruebe implementación.
8. Credenciales de conexión y secretos viven fuera del repositorio; el usuario de migración es distinto y más privilegiado que el runtime cuando el entorno lo permita.

## 8. Decisiones por cerrar antes de generar migraciones

1. Confirmar la cardinalidad Tenant–Business 1:1 y si usuarios pueden pertenecer a varios negocios.
2. Confirmar si Premium es plan separado o módulo adicional; vigencia, activación y regla de una suscripción activa.
3. Definir campos del catálogo/producto e imágenes: origen de archivos, máximo/tamaño y política de borrado.
4. Definir alcance exacto de inventario y pedidos (aún son expansiones): unidades, stock negativo, estados de pedido, impuestos, cancelación, moneda, datos de cliente y retención.
5. Definir datos/archivos del comprobante bancario y permisos/auditoría de revisión manual.
6. Definir si CFDI externo requiere UUID, XML/PDF, quién captura y retención. El documento externo puede representar cobro agregado; por eso no se fuerza una factura por cada Payment.
7. Elegir fuente autoritativa de Entitlements (cálculo al vuelo o proyección persistida) y política de precedencia/excepciones.
8. Confirmar si slugs públicos son globalmente únicos y estables, si los planes usan una moneda o múltiples monedas y estrategia de archivado/retención.
9. Decidir estrategia de ID (Guid generado por app frente a `NEWSEQUENTIALID`) y estado/soft delete en detalle.

**Criterio de avance:** tras revisión, convertir decisiones aceptadas en ADR y especificar primero las tablas de etapa 1. No generar migraciones ni funcionalidad hasta aprobación del diseño.

## 9. Agregado propuesto: personalización Premium por catálogo

La propuesta aditiva para colores, tipografía, logo, marca y temas está en [personalizacion-catalogo-propuesta.md](personalizacion-catalogo-propuesta.md). Añade conceptualmente `CatalogDesigns` (una configuración por catálogo) y `CatalogAssets` (logo independiente de `ProductImages`), con `TenantId`, claves foráneas compuestas, concurrencia optimista y conservación al vencer o desactivar Premium. El acceso dependerá del entitlement efectivo ya centralizado.

La propuesta comercial confirmada es: PDF impreso personalizado solo para Premium, con identidad del catálogo digital; compra inicial única de hasta 50 productos a $500 + IVA por catálogo; productos adicionales a $10 + IVA acumulativos después de aprobación administrativa. Se propone `CatalogPdfPurchases`, ligado a Payment y Catalog, para guardar snapshots de importe/IVA/capacidad y estado de validación. La capacidad pagada es independiente de Subscription. El PDF se genera bajo demanda sin almacenar el archivo. El catálogo digital Premium sigue mostrando todos los productos permitidos por su plan; Free conserva solo el nombre centrado y no descarga PDF impreso.

Extensión propuesta de `Payments`: `Purpose` distingue activación Premium, compra PDF inicial y compra de capacidad adicional; `SubscriptionId` solo se asigna al pago de suscripción. `CatalogPdfPurchases` guarda `CatalogId`, `TenantId`, `PaymentId`, tipo de compra, cantidad cotizada/concedida, subtotal, tasa/impuesto, total y estado de revisión. Índices/FK compuestos deben comprobar el mismo tenant para `Catalogs` y `Payments`; `PaymentId` es único, capacidad positiva, importes no negativos, `RowVersion` para cambios y `NoAction` para borrado. Solo una compra PDF aprobada incrementa capacidad; no se elimina al vencer Premium.

Esta extensión está **pendiente de revisión**: no se han creado tablas, migraciones ni relaciones en EF Core. Las rutas candidatas y los controles de validación se describen en el documento vinculado; no representan contratos implementados.

### Estado actualizado de la personalización digital

La configuración digital Premium ya se implementó en EF Core y la migración `CatalogDesignAndAssets`. El modelo en código usa `CatalogDesigns` con `ThemeCode`, `FontCode`, `PrimaryColor`, `AccentColor`, `BrandName` y `LogoAssetId`; `CatalogAssets` guarda por separado los metadatos y clave de almacenamiento del logo. La FK compuesta mantiene el logo en el mismo tenant y catálogo. La etapa PDF descrita arriba sigue pendiente y no tiene tablas ni migración.
## Límite de productos Free actualizado

La configuración inicial de `SubscriptionPlans.ProductLimit` para `FREE` es 5 y se actualiza con la migración `FreePlanFiveProducts`, sin editar migraciones históricas. No se copia el límite a `Subscription`; las validaciones y DTOs leen el plan asociado desde SQL Server. Por ello, un cambio posterior de 5 a 3 o de 5 a 10 es efectivo en la siguiente lectura/operación para todas las suscripciones vinculadas al registro de ese plan. Los productos existentes no se eliminan ni se ocultan al reducir la cuota.
## Fondos Premium del catálogo digital

`CatalogDesigns.BackgroundCode nvarchar(50) NOT NULL DEFAULT 'none'` guarda una clave de un catálogo cerrado de 30 fondos locales y un valor para quitar el fondo. La migración `CatalogBackgroundPresets` es aditiva y asigna `none` a registros actuales. El código se valida en el contrato del backend; nunca se persiste una URL enviada por el navegador. La referencia no requiere tabla de recursos ni relaciones adicionales porque los fondos son archivos estáticos versionados junto con el frontend. El mismo tenant y catálogo siguen protegidos por las relaciones y el servicio de diseño existentes.

## Modelo implementado: expansiones de inventario y pedidos

La migracion `InventoryOrdersModules` agrega `PlatformModules` y `TenantModuleSubscriptions` para otorgar `INVENTORY` y `ORDERS` de forma independiente. La suscripcion conserva estado, inicio, vencimiento, usuario que otorgo y motivo. Requiere Premium vigente. Suspender un modulo no elimina sus datos.

`InventorySettings` contiene una fila por tenant con `ControlStockEnabled`, falso por defecto. `InventoryItems` relaciona un producto del mismo tenant con saldo, unidad, minimo y estado. `InventoryMovements` conserva delta, tipo, fecha, usuario, pedido opcional, clave de idempotencia y nota. El saldo y su movimiento se guardan en una misma transaccion.

`Orders` guarda tenant, catalogo, folio, estado, cliente/contacto, modalidad, direccion o mesa, notas, moneda, subtotal, fechas y clave de idempotencia. `OrderItems` conserva snapshots de producto, SKU, precio, cantidad y total; `ProductId` puede quedar nulo para preservar el historial si el producto deja de existir. `OrderStatusHistory` conserva transiciones, fecha, actor y nota. `BusinessNotifications` es interna al tenant y apunta a miembro y pedido.

Se conservan las claves compuestas por tenant y los filtros globales de EF Core. Pedidos funciona sin Inventario. Con control activo, el descuento ocurre al aceptar; una cancelacion antes de entrega devuelve existencias; una cancelacion despues de entregar conserva el saldo y genera una notificacion interna para registrar manualmente la entrada cuando el producto vuelva a estar disponible. Los datos permanecen al suspender la expansion.

## Decision de modelo: Premium vencido

No se agrega una suscripcion Free duplicada ni se modifica la identidad del registro de suscripcion Premium al degradar. El plan efectivo Free se calcula contra `SubscriptionPlans` y el periodo de gracia configurable. Al terminar la gracia, un proceso hospedado marca la suscripcion Premium como `Expired` y registra la transicion en `SubscriptionHistory`. No se requiere migracion SQL para esta regla. Todos los productos persisten y siguen publicados; la API restringe modificaciones por la cuota Free vigente.

## Modelo aplicado: cuatro planes, cotización y extensión de gracia (noviembre de 2026)

> La política de compra de PDF de $500 + IVA por 50 productos y $10 + IVA por excedente descrita en una propuesta histórica queda **supersedida**. El PDF se incluye en los planes pagados; Free no tiene descarga PDF normal y conserva la excepción de impresión al degradarse, usando el catálogo existente.

La migración `PlansPricingAndExchangeRates` agrega `SubscriptionPlans.UserLimit`, `PlanModules` y `ExchangeRates`. Publica FREE, STANDARD, PROFESSIONAL y PREMIUM versión 2 con los límites y precios configurables aprobados. PREMIUM versión 1 se conserva como registro histórico, deja de publicarse para nuevas compras y no se reescribe, preservando contratos vigentes. `PlanModules` indica la disponibilidad por plan para ORDERS e INVENTORY; la decisión del tenant de activar cada módulo continúa en `TenantModuleSubscriptions`.

`ExchangeRates` guarda par de monedas, tasa decimal, fecha publicada, fecha de consulta y proveedor; el índice único protege una observación por par/fecha. La implementación consulta Frankfurter para USD/MXN, utiliza una tasa almacenada reciente y conserva la última tasa válida ante una falla externa. El importe de pago permanece en MXN, mientras `Payments` agrega `AmountUsdSnapshot`, `ExchangeRateSnapshot`, `ExchangeRateDateSnapshot`, `TargetPlanCode` y `SelectedModules`; estos datos fijan la cotización que se mostró, sin que un cambio posterior de tasa altere la solicitud.

`Subscriptions.GraceExtensionUsed` y `GraceReviewExtendedUntilUtc` registran la única extensión del vencimiento actual. La regla base es de 5 días configurables. Una transferencia enviada durante los días 4 o 5 concede 3 días calendario adicionales (hasta el día 8); en los días 1–3 no se concede. Un pago aprobado inicia/renueva el plan, reinicia la marca de extensión y activa solo módulos seleccionados y disponibles. Una transferencia pendiente no confirma el pago ni activa el plan solicitado.

Todos los miembros existentes permanecen en el tenant después de degradar a Free; el acceso a módulos se evalúa contra el plan efectivo y su vencimiento. `UserLimit` ya se expone con los planes para validar altas futuras. No borrar ni desactivar miembros existentes para hacer cumplir un límite nuevo.
