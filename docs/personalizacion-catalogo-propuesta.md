# Personalización de catálogos Premium — propuesta

**Estado:** personalización digital implementada y habilitada en **todos los planes desde `FREE`** (actualizado en noviembre de 2026; requiere autorización de propietario `OWNER` en backend). La impresión de catálogo en PDF se incluye en todos los planes pagados (`STANDARD`, `PROFESSIONAL` y `PREMIUM`), conservando la excepción de reimpresión al regresar a Free sin ampliar contenido.
**Alcance:** agregar personalización digital Premium y PDF impreso personalizado de pago, manteniendo intactos los flujos actuales de catálogos, productos, pagos y suscripciones.

## 1. Objetivo y límites

Solo clientes Premium podrán personalizar el catálogo digital con colores, tipografía, logo, temas y marca del negocio. En el plan gratuito se conserva la presentación actual: únicamente el nombre del negocio centrado en la carta digital. El catálogo digital muestra todos los productos permitidos por el plan vigente y no aplica el límite de 50 productos de impresión PDF.

No se ofrece PDF impreso al plan gratuito. Premium puede descargar un PDF impreso personalizado con la misma identidad visual guardada en el catálogo digital. El pago inicial es de $500 MXN + IVA por catálogo e incluye hasta 50 productos; es una compra única y permite volver a descargar. Cada producto adicional cuesta $10 MXN + IVA, se acumula por catálogo y solo se muestra en el PDF después de que el administrador apruebe el pago correspondiente. Los importes se calculan automáticamente en el backend.

La landing destacará “Personaliza el catálogo con la imagen de tu negocio” y “Descarga tu catálogo digital en PDF” como beneficios Premium, explicando el límite inicial de impresión y el precio de productos adicionales. Mostrar los importes desde configuración comercial, no mediante literales en Angular.

Esta propuesta no modifica el precio de suscripción Premium ni los límites de catálogo ya existentes. Agrega precios únicos configurables para PDF impreso, los cuales se registran como pagos independientes de la suscripción. La activación de Premium continúa únicamente por aprobación administrativa del pago correspondiente. Backend valida plan, tenant, compra y capacidad; Angular no es autoridad de acceso.

No se añaden pagos, fuentes remotas, proveedores de almacenamiento, CDN, editor avanzado, CSS libre, dominios personalizados ni otras capacidades no solicitadas. Se propone usar una lista permitida de fuentes locales/genéricas y temas configurados por la plataforma. Los detalles concretos de paleta, tipografías y presets se acordarán antes de implementar.

## 2. Decisiones de diseño propuestas

1. La personalización pertenece a `Catalog`, no a `Business`: un negocio podría tener catálogos con identidad visual distinta.
2. Se conserva una fila `CatalogDesigns` por catálogo, incluso al vencer Premium. Desactivar el entitlement bloquea la edición y hace que la vista pública use el estilo básico; no borra ni sobreescribe la personalización guardada.
3. La fuente de acceso es el entitlement efectivo, calculado desde una suscripción Premium activa y los módulos/features configurados en plataforma. No duplicar la condición en el frontend ni inferirla del estado de un pago.
4. El logo se registra como `CatalogAsset`, separado de `ProductImages`; ambos pueden reutilizar la abstracción de almacenamiento existente, pero no comparten relación ni permisos de producto.
5. Solo se aceptan valores de color con formato validado, claves de tema y tipografía permitidas, y archivos de imagen bajo límites configurables. No almacenar CSS/HTML proporcionado por el cliente.
6. Los cambios de diseño son tenant-scoped y mantienen concurrencia optimista. No se propone historial visual adicional en esta etapa; las marcas de creación/actualización y `RowVersion` bastan para la configuración actual.
7. El PDF impreso es una capacidad Premium, con identidad visual aplicada igual que el catálogo digital, y no está disponible para plan gratuito. La personalización digital no tiene techo de 50 productos; el PDF solo incluye los productos cubiertos por la capacidad pagada.
8. La compra inicial de PDF personalizado es única por catálogo, con capacidad inicial configurable de 50 productos y precio inicial configurable de $500 MXN + IVA. Cada compra adicional concede capacidad acumulativa para los productos aún no cubiertos a $10 MXN + IVA por producto. Re-descargar no vuelve a cobrar.
9. Antes de aprobar el excedente, el PDF descargable solo presenta los productos dentro de la capacidad ya pagada. Si hay productos no cubiertos, la interfaz los informa junto con el importe calculado y ofrece dos acciones: ir al registro/transferencia del pago adicional o descargar el PDF con los productos cubiertos actualmente. Tras la aprobación, la capacidad se incrementa; si luego se vuelve a exceder, solo se cotiza el nuevo excedente.
10. La exportación se genera bajo demanda, no se guarda el binario y conserva identidad visual, categorías, productos/precios/imágenes cubiertos, enlace público y QR del catálogo. La compra y su aprobación no activan ni extienden suscripciones.

## 3. Modelo conceptual

### Extensión ER

```mermaid
erDiagram
  TENANTS ||--o{ CATALOG_DESIGNS : posee
  CATALOGS ||--o| CATALOG_DESIGNS : personaliza
  CATALOGS ||--o{ CATALOG_ASSETS : contiene
  CATALOG_DESIGNS o|--o| CATALOG_ASSETS : usa_logo
  CATALOGS ||--o{ CATALOG_PDF_PURCHASES : compra_capacidad_pdf
  PAYMENTS ||--o| CATALOG_PDF_PURCHASES : liquida
  PLATFORM_MODULES ||--o{ MODULE_FEATURES : habilita
  TENANTS ||--o{ ENTITLEMENTS : obtiene
  SUBSCRIPTIONS ||--o{ TENANT_MODULE_SUBSCRIPTIONS : habilita
  PLATFORM_MODULES ||--o{ TENANT_MODULE_SUBSCRIPTIONS : contrata
```

Relaciones con `Catalogs`, `PlatformModules`, `ModuleFeatures`, `TenantModuleSubscriptions` y `Entitlements` extienden el modelo existente; no reemplazan sus tablas. `CatalogDesigns` y `CatalogAssets` siempre llevan `TenantId` y usan FK compuestas para evitar cruces de tenant.

### Entidades nuevas

| Entidad | Propiedades propuestas |
|---|---|
| **CatalogDesigns** | `Id`; `TenantId`; `CatalogId`; `ThemeCode nvarchar(60)`; `PrimaryColor char(7)`; `SecondaryColor char(7)`; `AccentColor char(7)`; `BackgroundColor char(7)`; `TextColor char(7)`; `FontCode nvarchar(60)`; `BrandName nvarchar(120) NULL`; `LogoAssetId uniqueidentifier NULL`; `UpdatedAtUtc`; `RowVersion`. Una fila como máximo por `(TenantId, CatalogId)`. Inicializar con un preset básico cuando se cree un catálogo, sin conceder por ello acceso a editar personalización Premium. |
| **CatalogAssets** | `Id`; `TenantId`; `CatalogId`; `AssetType tinyint` (por ahora `Logo`); `StorageKey nvarchar(500)`; `ContentType nvarchar(100)`; `SizeBytes bigint`; `AltText nvarchar(250) NULL`; `CreatedAtUtc`; `ArchivedAtUtc NULL`. El binario queda en almacenamiento configurado, no en SQL Server. Archivar conserva el registro y el archivo. |
| **CatalogPdfPurchases** | `Id`; `TenantId`; `CatalogId`; `PaymentId`; `PurchaseType tinyint` (`InitialPrintCapacity` / `AdditionalProductCapacity`); `ProductCountAtQuote int`; `ProductCapacityGranted int`; `UnitPriceSnapshot decimal(19,4)`; `Subtotal decimal(19,4)`; `TaxRateSnapshot decimal(9,6)`; `TaxAmount decimal(19,4)`; `Total decimal(19,4)`; `Currency char(3)`; `Status tinyint` (Pending/Approved/Rejected); `RequestedAtUtc`; `ApprovedAtUtc NULL`; `ApprovedByUserId NULL`; `RowVersion`. Cada compra aprobada conserva su snapshot; compra base concede capacidad inicial, compra adicional suma capacidad. `PaymentId` es único. No guarda el PDF binario. |

Extender **Payments** con `Purpose tinyint` (`PremiumActivation`, `CatalogPdfInitial`, `CatalogPdfAdditionalProducts`). `SubscriptionId` se establece solo para activación Premium; el registro `CatalogPdfPurchases` referencia el pago PDF por `PaymentId` único. Ambos conservan `TenantId` y tienen FK tenant-scoped. `Payment.Amount` registra el total incluido IVA y los eventos registran envío/revisión/aprobación/rechazo. No se reutiliza `SubscriptionHistory` para compras PDF.

Integridad propuesta: FK compuesta de `(TenantId, CatalogId)` a `Catalogs`, y `(TenantId, PaymentId)` a `Payments`; unique `(PaymentId)` en compras, unique filtrado que impida más de una compra inicial aprobada por catálogo, `CHECK(ProductCapacityGranted > 0)`, subtotales/impuestos/totales no negativos y `NoAction` en delete. Crear/rechazar/aprobar compra en la misma transacción que estado y evento del Payment. La cotización se registra como snapshot para que una modificación futura del precio o IVA no reescriba acuerdos pendientes/aprobados.

Los temas globales se expresan mediante claves estables versionables en código/configuración de plataforma (por ejemplo, un catálogo cerrado `ThemeCode`) durante la primera implementación. Crear una tabla de temas solo si administración necesita gestionarlos sin despliegue; esa necesidad no está confirmada. La paleta por tema se mantiene en código del servidor y CSS controlado, y los campos de color son overrides validados. Si se aprueba una tabla administrable, su diseño será una decisión separada.

`CatalogDesigns.LogoAssetId` debe referenciar un recurso del mismo `TenantId` y `CatalogId`, mediante FK compuesta o validación equivalente respaldada por índices/FK. Índices mínimos: unique `(TenantId, CatalogId)`; `(TenantId, CatalogId, AssetType, ArchivedAtUtc)` para recursos activos; unique `(TenantId, Id)` en ambas tablas para relaciones compuestas. `Catalogs` debe ofrecer clave candidata `(TenantId, Id)`. No cascade-delete.

### Módulo y permisos

- `PlatformModules.Code`: `catalog-customization` (clave propuesta).
- `ModuleFeatures.Code`: `catalog-design.edit`, `catalog-design.logo`, `catalog-design.themes` (claves propuestas). La granularidad final se alinea con el esquema de entitlements existente; no se debe crear un bypass paralelo.
- El entitlement deriva del plan Premium y su vigencia. El plan y los features se configuran en datos de plataforma; los precios y límites permanecen configurables.
- Premium habilita la personalización del catálogo digital y la capacidad de solicitar PDF impreso; el derecho a incluir productos impresos se deriva de las compras `CatalogPdfPurchases` aprobadas, no del pago de suscripción.
- El precio base de $500 + IVA, la capacidad inicial de 50, la tarifa de $10 + IVA por producto adicional, tasa de IVA y moneda son configuraciones comerciales con snapshots al cotizar/aprobar; no se codifican como reglas.
- Permiso propuesto: `CatalogDesign.Manage`, concedido al propietario/administrador autorizado. El tenant se toma del contexto autenticado en servidor.

## 4. Validaciones y restricciones

- `CatalogId`, `TenantId` y `LogoAssetId` deben corresponder al mismo tenant y catálogo.
- Colores aceptan solo `#RRGGBB` normalizado a mayúsculas. Se valida contraste mínimo entre texto/fondo en Application; el umbral y si se impide guardar o solo se muestra advertencia requieren decisión de producto/accesibilidad.
- `ThemeCode` y `FontCode` deben pertenecer a listas permitidas del servidor. Sin URL de fuentes externas ni CSS libre.
- `BrandName` se recorta, limita a 120 caracteres y se codifica como texto en HTML.
- Logo: JPEG, PNG o WebP verificados por firma del contenido; tamaño máximo configurable y dimensión máxima configurable. No confiar en extensión ni `Content-Type` declarado. Los valores exactos deben compartir configuración con el backend y mostrarse en UI.
- Las consultas y escrituras incluyen `TenantId` en backend y se respaldan con filtros EF, claves compuestas y autorización. No aceptar `TenantId` en DTO de diseño.
- Cambios simultáneos usan `RowVersion`; responder conflicto recuperable (HTTP 409) si hay edición concurrente.
- La capacidad de impresión se calcula en backend a partir de compras PDF aprobadas vinculadas al catálogo. No confiar en conteos, importes ni cantidades enviados por Angular.
- La primera compra concede una sola vez la capacidad base configurable (inicialmente 50). Las compras adicionales conceden únicamente productos aún no cubiertos; la capacidad se acumula y las re-descargas no generan un nuevo cargo.
- Para cotizar, el backend compara el número de productos que entrarían al PDF con la capacidad aprobada. Si hay 70 productos y capacidad para 50, el PDF ofrece 50 y cotiza 20 adicionales ($200 + IVA con la tarifa inicial). Tras aprobación, quedan cubiertos hasta 70; al llegar a 80 se cotizan solo 10 más.
- Importe, IVA y productos sin cubrir se resuelven desde configuración y estado persistido. La transferencia solo concede capacidad después de validación administrativa.

## 5. Backend propuesto

### Dominio y Application

- Agregar agregado/configuración de diseño y entidad de recurso en Domain, sin dependencias de EF, ASP.NET ni almacenamiento concreto.
- Definir casos de uso para consultar, actualizar, previsualizar/validar diseño y registrar/archivar logo; puertos de almacenamiento e entitlement quedan en Application.
- Application valida valores, autoridad de tenant, cuota/permisos del módulo y consistencia de logo. El bloqueo del entitlement solo afecta operaciones Premium de edición/recursos; no elimina filas.
- Implementar casos separados para cotizar/registrar compra inicial, cotizar/registrar capacidad adicional y generar PDF con productos cubiertos. Una compra adicional no se registra hasta que backend determine el excedente real.
- Si no existe una compra inicial aprobada, no se puede descargar PDF impreso: mostrar la cotización base de $500 + IVA para obtener cobertura de hasta 50 productos y enviar al registro de transferencia.
- En el portal de pagos, un selector identifica el concepto: activación Premium, PDF impreso personalizado inicial o productos adicionales para PDF. El catálogo se asocia a los conceptos PDF; backend calcula subtotal, IVA y total, no el cliente.
- Al aprobar un pago, el superadministrador enruta por tipo: activar suscripción para Premium; aprobar capacidad inicial/adicional para PDF. La actualización de pago, evento e historial/capacidad PDF es atómica. Aprobar PDF no modifica Premium.
- Mantener intactos los casos de uso actuales de catálogos, pagos y suscripciones. No activar Premium desde cambios de diseño o pagos declarados.

### Persistencia e Infrastructure

- Añadir configuraciones `IEntityTypeConfiguration<CatalogDesign>` y `CatalogAsset` con precision/longitudes, índices, FKs compuestas, `NoAction` y `RowVersion`.
- Guardar metadatos en SQL Server y binario mediante `IImageStorage` o un puerto de medios equivalente. Las claves de logo deben estar bajo un prefijo separado por tenant/catálogo y no exponerse como ruta física.
- No mover ni renombrar las imágenes existentes de productos. Cualquier refactor de almacenamiento compartido debe conservar compatibilidad con sus `StorageKey` actuales.
- Migración aditiva: tablas/índices nuevos; crear preset básico solo donde sea necesario sin sustituir datos de catálogos; revisar script SQL y rollback compensatorio antes de despliegue. No aplicar automáticamente en producción.

### API REST candidata (contrato pendiente de aprobación)

Las rutas siguientes son una propuesta para una implementación posterior, no endpoints disponibles ahora:

| Método y ruta candidata | Uso |
|---|---|
| `GET /api/catalogs/{catalogId}/design` | Obtener diseño actual y capacidades editables del tenant autenticado. |
| `PUT /api/catalogs/{catalogId}/design` | Guardar tema, paleta, tipografía y nombre de marca; soportar `RowVersion`/ETag. |
| `POST /api/catalogs/{catalogId}/design/logo` | Cargar logo multipart validado, asociándolo al tenant/catálogo autenticado. |
| `DELETE /api/catalogs/{catalogId}/design/logo` | Archivar/reemplazar asociación del logo sin borrar historial ni archivo. |
| `GET /api/catalogs/{catalogId}/pdf/quote` | Consultar productos cubiertos/no cubiertos e importe calculado por backend. |
| `GET /api/catalogs/{catalogId}/export/pdf` | Descargar PDF personalizado con identidad del catálogo Premium y solo productos dentro de capacidad aprobada. No disponible a Free. |
| `POST /api/payments/bank-transfers` (ampliar DTO de concepto y catálogo) | Registrar referencia para Premium, compra inicial PDF o productos adicionales. Importe/cantidad se calculan y validan en backend. |
| `GET /api/public/catalogs/{slug}` (ampliar respuesta existente) | Incluir un DTO de presentación segura; aplicar diseño solo cuando el entitlement Premium esté vigente, en otro caso devolver preset básico. |
| `GET /api/public/catalogs/{slug}/assets/{assetId}` o ruta equivalente | Servir logo solo si pertenece al catálogo publicado; validar asociación y estado archivado. Preferir endpoint controlado por API antes que exponer carpeta física. |

Usar DTOs específicos; no exponer entidades EF, claves de almacenamiento ni TenantId editable. El endpoint de lectura pública devuelve únicamente campos necesarios para renderizar. Errores consistentes con Problem Details: 401/403 para falta de autorización/módulo, 404 para recurso ajeno/no visible, 409 para concurrencia, 422 o 400 para validación según convención existente.

La exportación debe implementarse detrás de un puerto de Application (por ejemplo, `ICatalogPdfGenerator`) para aislar la biblioteca de renderizado. El adaptador se elegirá al aprobar la implementación; no instalar paquetes ni llamar servicios SaaS sin justificar y recibir aprobación. La respuesta se transmite como `application/pdf` con nombre de descarga seguro. El generador usa datos consultados con TenantId en servidor, aplica los mismos valores de diseño que la vista pública y evita fuentes, HTML o CSS arbitrarios. No persiste PDF ni expone rutas internas.

La revisión administrativa debe aprobar los pagos PDF sin ejecutar la lógica de activación de suscripción. La aprobación inicial concede una sola vez la capacidad base; la aprobación adicional suma los productos cotizados en `CatalogPdfPurchases`. El PDF contiene los productos ordenados por la presentación del catálogo hasta el límite pagado. Si existe excedente sin cubrir, el cliente puede ir a registrar/consultar la transferencia o descargar el PDF con los productos ya cubiertos. El `Payment.Purpose` determina el efecto de la decisión; aprobar PDF nunca activa Premium.

## 6. Frontend Angular propuesto

- Añadir una sección sencilla de personalización dentro del editor del catálogo, vinculada al catálogo elegido. La opción se muestra como capacidad Premium; backend sigue siendo autoridad.
- Evitar un editor avanzado: ofrecer unas pocas tarjetas de temas predefinidos, selección simple de color de marca y acento, fuente desde lista corta permitida, nombre de marca y carga/quita de logo. Incluir una vista previa compacta con controles para alternar vista móvil/escritorio; no permitir CSS libre ni formularios extensos de tokens.
- Presentar cambios con guardado explícito y estado visible. Mostrar errores de validación junto al control afectado, y estados de conflicto y entitlement inactivo. La previsualización puede actualizarse localmente antes de guardar sin alterar el catálogo persistido.
- Separar `.ts`, `.html` y `.css` por la regla del proyecto. Reutilizar controles accesibles, etiquetas, navegación por teclado y foco visible. No permitir pegar CSS ni cargar tipografías desde servicios externos.
- La vista previa reproduce el catálogo público con tokens CSS controlados. La vista pública usa la presentación entregada por API; no calcular permisos con datos manipulables del navegador.
- Si el usuario es Free, mostrar personalización y PDF bloqueados, y la ruta existente de suscripción/solicitud Premium. En su catálogo digital se conserva únicamente el nombre del negocio centrado. Premium muestra su identidad personalizada y todos los productos permitidos por su plan.
- Mantener en UI la configuración persistida aunque el tenant pierda entitlement, en modo no editable solo si el contrato de consulta lo permite; el rendering público vuelve al preset básico y la reactivación restaura la configuración guardada.
- Usar URL blob temporal para previsualización local, revocarla al sustituir/destruir componente y no persistir binarios en `localStorage`/`sessionStorage`.
- En el editor Premium, ofrecer el PDF impreso personalizado con el mismo logo, marca, colores y tipografía del catálogo digital. La compra inicial única cubre hasta 50 productos. Si existen productos no cubiertos, informar cuántos son y el importe calculado; ofrecer dos botones: `Pagar productos adicionales` (portal de transferencias) y `Descargar con productos cubiertos`. Tras aprobación administrativa, actualizar capacidad; las descargas repetidas no se cobran de nuevo.
- Antes de la primera compra aprobada, mostrar el precio de activación del PDF impreso personalizado (hasta 50 productos) y el CTA a transferencias; no presentar un PDF vacío ni generar descarga. Cuando exista capacidad pagada, si hay excedentes, mostrar monto pendiente y las dos opciones indicadas.
- No ofrecer PDF impreso a Free. En portal de pagos, el selector de concepto incluye activación Premium, compra inicial de PDF personalizado y productos adicionales del catálogo impreso. El backend calcula monto, IVA y cantidad faltante; el frontend presenta la cotización e informa que los productos se habilitan tras aprobación administrativa.
- En la landing, destacar `Personaliza el catálogo con la imagen de tu negocio` y `Descarga tu catálogo digital en PDF` como beneficios Premium; explicar la compra inicial hasta 50 productos y el cargo por producto adicional. Obtener precios desde configuración y no anunciar funciones antes de implementarlas.

## 7. Seguridad, tenant y conservación

El servidor determina el tenant desde la membresía autenticada. Toda lectura y escritura de diseño/logo verifica simultáneamente catálogo, tenant y entitlement/permisos. Para rutas públicas, solo se sirve un logo activo referenciado por un catálogo publicado; no se permite enumeración de rutas físicas ni de `StorageKey`.

Vencer, suspender o cancelar Premium cambia la capacidad efectiva y la representación pública al tema básico, pero preserva `CatalogDesigns`, `CatalogAssets` y archivos. El borrado de negocio, retención y eliminación física son políticas separadas y fuera de este agregado.

## 8. Plan de implementación cuando se apruebe

1. Confirmar detalles UI pendientes: temas iniciales, colores editables, fuentes permitidas, contraste, límites de logo, roles autorizados, comportamiento público al vencer Premium, composición/paginación del PDF y soporte de imágenes/QR.
2. Validar la configuración de entitlement Premium para personalización y PDF. Mantener el precio de suscripción; registrar por separado precio inicial PDF y productos adicionales como conceptos configurables de pago.
3. Implementar Domain y Application, validadores y políticas de entitlement; agregar pruebas unitarias de reglas/tenant/estado.
4. Añadir persistencia, migración aditiva y servicio de archivos compatible con claves existentes; probar aislamiento e integridad.
5. Exponer y documentar API, autorizar endpoints y ampliar DTO público de forma compatible; pruebas de integración para tenant, Free/Premium y logo.
6. Agregar la sección Angular sencilla, editor responsive, vista previa, botón PDF y anuncio de la landing; mantener HTML/CSS/TS separados y probar escenarios Free/Premium.
7. Presentar revisión de seguridad, migración, API, UX, licencia/alcance de la biblioteca PDF seleccionada y estado de build/pruebas antes de desplegar.

El trabajo se realizará módulo a módulo. Completar una etapa y solicitar revisión antes de iniciar la siguiente, salvo que el usuario apruebe expresamente varias etapas en una sola instrucción.

## 9. Decisiones pendientes

1. ¿El administrador autorizado es únicamente `Owner` o también `Manager`/rol con permiso `CatalogDesign.Manage`?
2. ¿La personalización aplica por catálogo (propuesta) o una identidad común por negocio?
3. Definir themes iniciales, nombres de fonts y campos de paleta editables.
4. Aprobar umbral de contraste y si se rechaza el guardado o se muestra recomendación accesible.
5. Definir tamaño/dimensiones máximas de logo y si se acepta SVG (propuesta inicial: raster JPEG/PNG/WebP; SVG no aceptado por riesgo de contenido activo).
6. Confirmar el comportamiento público acordado: Free muestra solo el nombre centrado; Premium muestra diseño personalizado. Al expirar/suspender Premium, volver a presentación Free y conservar diseño y capacidad de impresión comprada. Sin Premium no se puede descargar PDF impreso.
7. Confirmar si los temas se administran mediante catálogo cerrado en código o requieren CRUD de administración/plataforma.
8. Aprobar las rutas REST candidatas o sustituirlas según convención de API.
9. Validar paginación, orden, visibilidad de imágenes/QR y el texto final de excedente. Reglas de negocio ya acordadas: PDF solo para Premium, identidad personalizada, capacidad inicial 50, compra base de $500 + IVA una vez por catálogo, adicionales de $10 + IVA por producto no pagado, capacidad acumulativa y habilitación tras aprobación administrativa.

## 10. Prompt para retomar e implementar

```text
Implementa la personalización digital Premium y el PDF impreso personalizado de CatálogosQR conforme a `docs/personalizacion-catalogo-propuesta.md` y a la arquitectura vigente.

Antes de programar, lee AGENTS.md, la documentación actual de modelo de datos, backend y frontend, y revisa el código real para confirmar las entidades, contratos y permisos existentes. Considera aprobadas únicamente las decisiones pendientes que yo confirme expresamente; no asumas las decisiones marcadas como pendientes.

Alcance: en Free conservar solo el nombre del negocio centrado en el catálogo digital. Premium personaliza por catálogo colores, tipografía permitida, logo, marca y tema; el catálogo digital muestra todos los productos permitidos por el plan. El PDF impreso está disponible únicamente para Premium, incluye identidad personalizada, cubre 50 productos por una compra única de $500 MXN + IVA por catálogo; cada producto adicional cuesta $10 MXN + IVA y la capacidad se acumula tras aprobación administrativa. Agrega a la landing mensajes destacados de personalización Premium y descarga PDF, con precios desde configuración.

Reglas:
- Conserva íntegra la lógica existente de registro, catálogos, pagos manuales, aprobación administrativa y suscripciones. No alteres el precio de suscripción ni los límites actuales del catálogo; agrega únicamente los cargos PDF descritos, configurables y separados de Subscription.
- No actives Premium por una referencia declarada; consulta el entitlement/suscripción vigente del backend.
- Toda autorización y aislamiento se valida en backend con TenantId obtenido del contexto autenticado; no confíes en TenantId enviado por Angular.
- Conserva las configuraciones y logos al vencer/suspender el módulo. Aplica el comportamiento de presentación pública acordado y no borres datos de expansiones.
- No guardes CSS arbitrario ni cargues fuentes desde terceros. Valida colores, tipografías, tema y contenido/tamaño del logo en servidor.
- Mantén la UX deliberadamente sencilla: pocas tarjetas de temas, pocos selectores de color, una lista corta de fuentes aprobadas, nombre de marca, carga de logo y vista previa; evita construir un editor avanzado.
- El PDF se genera desde backend mediante una abstracción de Application, con datos tenant-scoped, entitlement Premium comprobado en servidor y respuesta descargable sin persistencia en la primera versión. Antes de elegir o instalar biblioteca PDF, justifica necesidad, licencia y alcance, y solicita aprobación. No integres un servicio externo.
- No generes ni ofrezcas PDF impreso para Free. Premium descarga el PDF con los mismos logo, colores, tipografía y marca configurados para el catálogo digital.
- La compra inicial personalizada es una sola vez por catálogo, cubre hasta 50 productos y permite re-descargas. Cada producto sobre la capacidad ya aprobada se cobra a $10 + IVA y se acumula. No habilites productos adicionales hasta la aprobación administrativa del pago.
- Si la compra inicial no está aprobada, solicita primero $500 + IVA por hasta 50 productos y no permitas descarga impresa. Después de esa aprobación, permite descargar los productos cubiertos y ofrece pago adicional para excedentes.
- Si el PDF solicitado tiene productos no pagados, el servidor devuelve una cotización con productos cubiertos, cantidad faltante y monto calculado. La UI ofrece `Pagar productos adicionales` (portal de transferencias) o `Descargar con productos cubiertos`. Tras aprobar pago, aumenta capacidad; si luego se supera de nuevo, cotiza solo el excedente nuevo.
- El selector de pago distingue activación Premium, PDF impreso personalizado inicial y productos adicionales de PDF. La cantidad e importe son calculados en backend; el usuario no puede enviar importes confiables. Aprobar pagos PDF no activa/renueva suscripciones y aprobar Premium no concede productos PDF pagados.
- La revisión superadmin debe aplicar la acción según el concepto de pago sin cambiar la aprobación actual de transferencias Premium. Mantén Payment, Subscription y compra/capacidad de PDF como registros independientes, con evento e historial y operación transaccional.
- Incluye controles de descarga en el panel Premium. Para Free muestra CTA a Premium, no una descarga. En landing destaca `Personaliza el catálogo con la imagen de tu negocio` y `Descarga tu catálogo digital en PDF`; informa el límite de 50 y los productos adicionales, usando configuración comercial. Publica estos mensajes solo cuando la funcionalidad esté disponible.
- Evalúa el requisito de restringir capturas de pantalla en la vista del catálogo. Una Responsive Web App no puede impedir de forma fiable capturas realizadas por el sistema operativo, el navegador, herramientas de desarrollo o una cámara externa; no afirmes que existe protección total. Antes de implementar, documenta qué medidas preventivas son realmente viables en navegador y cuáles solo son disuasorias. Implementa únicamente las medidas aprobadas, sin degradar accesibilidad ni ocultar contenido a usuarios legítimos.
- Mantén Domain, Application, Infrastructure, API y Frontend separados; HTML, CSS plano y TypeScript en archivos distintos.
- No agregues proveedores externos ni dependencias sin justificar y obtener aprobación.
- Implementa por etapas, con DTOs, validaciones, autorización, logging/errores según las convenciones existentes, migración aditiva y pruebas unitarias/de integración.
- Revisa la compatibilidad con el almacenamiento actual de ProductImages; no cambies sus claves ni interrumpas su lectura.
- Actualiza documentación del modelo, backend y frontend. No apliques migraciones automáticamente en producción.

Empieza presentando un breve análisis de compatibilidad y el plan del primer módulo. Implementa solo la primera etapa aprobada; ejecuta build y pruebas pertinentes, informa resultados y solicita revisión antes de continuar con la siguiente etapa.
```

## Estado de implementación: fase digital

Actualización 2026-11-07: la personalización digital Premium se implementó y se verificó en backend y Angular. Modelo activo: `CatalogDesigns` y `CatalogAssets` tenant-scoped, con logo referenciado por FK compuesta al mismo tenant y catálogo. Se usan los campos de color principal y acento; colores de superficie y texto los define el tema de la plataforma. Los temas permitidos son `classic`, `botanical`, `modern`; las tipografías locales son `sans`, `serif`, `rounded`. La edición es exclusiva del propietario administrador actual del tenant, requiere una suscripción Premium activa con periodo vigente y se valida en backend. La interfaz pública solo incorpora diseño si ese entitlement se mantiene vigente; al vencer Premium se conserva la configuración almacenada y se muestra la presentación Free. Los logos previos se conservan como activos no asociados para evitar pérdida de archivos.

La migración es `CatalogDesignAndAssets`. La fase digital no modifica precios ni cobros y no incluye PDF, transferencia por compras de PDF, límite de 50 productos ni excedentes; esos puntos pertenecen al segundo prompt y quedan pendientes de aprobación e implementación.

La solicitud previa de restricción de capturas de pantalla se debe interpretar con el límite técnico de una Responsive Web App: el navegador no puede impedir de forma confiable capturas realizadas por el sistema operativo u otra cámara. Esta entrega no simula esa protección ni presenta el contenido como protegido contra captura; cualquier disuasión visual debe describirse como marca de agua, no como bloqueo.
### Fondos visuales del catálogo Premium (2026-11-09)

Agregado acotado a la personalización existente: `CatalogDesigns.BackgroundCode`, 30 SVG originales locales, selección en el editor y aplicación pública con opacidad visual de 50 %. Se reutiliza el endpoint de diseño y su validación de Premium/propietario. La migración `CatalogBackgroundPresets` da a configuraciones existentes el código `none`. No se alteran temas, tipografías, colores, logos, productos ni plan gratuito; no incluye paginación ni impresión PDF.


### Diez fondos con dibujos de alimentos (2026-11-09)

Se agregaron diez fondos SVG originales con ilustraciones repetidas y tenues: platos, tazas de café, pastel, hamburguesas, tacos, hot dogs, pizza, cupcakes, donas y papas con bebida. El selector suma 30 fondos; los nuevos códigos usan la misma persistencia, opacidad, autorización y presentación pública. No requieren cambios adicionales al esquema de datos ni una migración.
