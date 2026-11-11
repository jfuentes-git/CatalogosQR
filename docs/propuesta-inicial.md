# CatálogosQR — propuesta inicial para revisión

**Estado:** arquitectura aprobada como base del backend inicial.  
**Alcance:** análisis y documentación inicial. El repositorio recibido no contiene solución, proyectos ni código de producto.

## 1. Visión del producto

CatálogosQR permitirá a pequeños negocios crear y publicar un catálogo digital sencillo, compartirlo por medio de un QR y administrar la mejora a un plan premium. El lanzamiento debe validar el interés comercial con un servicio operable manualmente: alta autoservicio, catálogo gratuito limitado, activación premium revisada por una persona, pagos registrados manualmente y facturación emitida fuera de la plataforma.

El diseño debe evitar que las operaciones manuales de la primera etapa bloqueen automatizaciones futuras. Suscripción, pago, facturación y habilitación de funcionalidades se modelan como responsabilidades separadas, relacionadas mediante identificadores y eventos/operaciones de aplicación explícitos. No se propone una arquitectura de microservicios: inicialmente un monolito modular reduce complejidad operativa y facilita transacciones consistentes.

### Alcance por etapa

| Etapa | Incluye | Fuera del alcance de esa etapa |
|---|---|---|
| 1 — Validación | Landing, registro, catálogo gratuito de hasta 5 productos y 1 categoría, QR funcional con marca de agua, activación premium por transferencia, administración manual de suscripciones y registro manual de pagos, CFDI emitido externamente, documentación y soporte | Cobro automático, emisión fiscal dentro de la plataforma |
| 2 — Cobros | Pasarela, renovaciones recurrentes, webhooks, activación/suspensión automática e historial de transacciones | PAC y emisión de CFDI, salvo aprobación como alcance separado |
| 3 — Fiscal | Integración PAC, emisión y cancelación de CFDI, factura global cuando corresponda, reportes de ingresos e IVA | La determinación fiscal automática sin reglas y revisión apropiadas |

Inventario, pedidos, gestión de pedidos, clientes, reportes y notificaciones son expansiones comerciales independientes. Se habilitarán mediante módulos/entitlements; no se incluyen por defecto en el primer lanzamiento. Pagos en línea pueden añadirse como expansión futura, sin acoplarlos al catálogo.

## 2. Arquitectura general propuesta

Monolito modular con API REST y frontend Angular desplegables independientemente si la operación lo requiere. Una base SQL Server inicial, con separación lógica por módulo y tenant. Los límites de módulo deben reflejarse en contratos de Application, namespaces y persistencia; no se recomienda separar servicios hasta que una necesidad operativa real lo justifique.

```mermaid
flowchart LR
  Browser[Cliente: navegador / futura PWA] --> FE[Frontend Angular 20]
  FE -->|HTTPS, API REST| API[ASP.NET Core API]
  API --> ID[Identity y autenticación]
  API --> APP[Casos de uso / Application]
  APP --> DOM[Domain]
  APP --> MOD[Suscripciones · Pagos · Facturación · Entitlements]
  INF[Infrastructure: EF Core, correo/archivos futuros] --> DB[(SQL Server)]
  API --> INF
  APP --> INF
  FUT[Pasarela / PAC futuros, adaptadores aprobados] -. integración futura .-> INF
  DOC[Centro de documentación] -. contenido .-> FE
```

### Componentes y responsabilidades

- **Domain:** entidades, objetos de valor, invariantes y políticas puras de negocio. Sin referencias a EF Core, ASP.NET Core, Angular ni proveedores.
- **Application:** casos de uso, autorización contextual, validación, puertos/interfaces y coordinación entre módulos. Define transacciones requeridas a través de abstracciones.
- **Infrastructure:** EF Core, SQL Server, Identity persistence, repositorios/adaptadores, migraciones y en el futuro conectores externos aprobados.
- **API:** endpoints REST, autenticación/autorización, resolución del tenant, contratos HTTP y composición de dependencias. No contiene reglas de negocio.
- **Frontend:** aplicación Angular 20, cliente API tipado, rutas y vistas adaptables. La seguridad de interfaz es solo experiencia de usuario; la API vuelve a autorizar cada operación.
- **Módulos comerciales:** Suscripciones, Pagos, Facturación y Control de funcionalidades/entitlements con contratos explícitos. El catálogo es un módulo de producto aparte.
- **Soporte futuro:** adaptar `IChatClient` desde un caso de uso o módulo de soporte, sin acoplar Domain a un modelo/proveedor. No se incorpora agente en etapa 1.

## 3. Estructura de proyectos propuesta

No se crean aún estos proyectos; es una estructura a validar antes de iniciar la etapa de implementación.

```text
CatalogosQR.sln
src/
  CatalogosQR.Domain/
  CatalogosQR.Application/
  CatalogosQR.Infrastructure/
  CatalogosQR.Api/
  CatalogosQR.Web/                 # Angular 20
  Modules/
    Catalog/
    Subscriptions/
    Payments/
    Billing/
    Entitlements/
tests/
  CatalogosQR.Domain.Tests/
  CatalogosQR.Application.Tests/
  CatalogosQR.Api.Tests/
docs/
  propuesta-inicial.md
  adr/
```

**Dependencias:** API → Application; Infrastructure → Application y Domain; Application → Domain; Domain → ninguna capa externa. Los módulos pueden comenzar dentro de los proyectos principales, con límites internos claros. Evitar proyectos por módulo demasiado pronto si solo generan complejidad de referencias; extraerlos cuando haya una frontera aprobada y estable.

## 4. Modelo conceptual inicial

Entidades conceptuales, no esquema físico aprobado:

| Concepto | Propósito / relaciones |
|---|---|
| Tenant (Negocio) | Raíz de aislamiento y propietario de catálogo, configuración y membresías. Estado e identificador interno estable. |
| User (Identity) | Identidad de acceso; puede pertenecer a uno o más negocios mediante TenantMembership si se aprueba ese escenario. No confundir usuario con negocio. |
| TenantMembership | Asociación usuario-negocio y rol. La creación inicial puede asignar propietario; roles adicionales requieren definir alcance. |
| Catalog | Catálogo publicado/configurado del negocio; pertenece a un Tenant. |
| Category | Categoría del catálogo; cada registro pertenece al Tenant y al Catalog. Etapa 1 limita la cantidad permitida según entitlement. |
| Product | Producto del catálogo, asociado a Tenant, Catalog y opcionalmente Category. Estado de publicación y datos descriptivos por definir. |
| Subscription | Acuerdo/periodo comercial de un Tenant con un plan; estado, vigencia y origen de activación. No representa una transacción. |
| Plan / PlanVersion | Define precio, periodicidad, límites y funcionalidades. Valores versionados o capturados al contratar para conservar el historial cuando cambie la oferta. |
| PaymentRecord | Registro de importe, fecha, método/referencia y estado de revisión. Etapa 1 admite captura manual; etapa 2 podrá asociar transacciones externas. No guardar credenciales ni datos de tarjeta. |
| Transaction | En etapa 2, intento/operación reportada por proveedor, con identificador externo idempotente y estado; separado de Subscription y del registro contable de pago. |
| Feature / Entitlement | Funcionalidad o límite asignado a tenant por plan, promoción o ajuste administrativo auditable. Backend consulta este componente. |
| ExternalInvoiceReference | Etapa 1: referencia y metadatos mínimos del CFDI emitido externamente, si se decide guardar evidencia. No almacenar XML/PDF sin definir política, acceso y retención. |
| Invoice | Etapa 3: documento fiscal administrado mediante el módulo de facturación y el adaptador PAC; UUID/estado/relaciones con tenant y pagos. |
| AuditEntry | Actor, tenant, acción, fecha y cambios pertinentes para activaciones y ajustes manuales; política de retención pendiente. |

Toda entidad de negocio tenant-scoped tendrá TenantId incluso si su pertenencia pudiera inferirse por una relación. Es una defensa adicional y facilita filtros/índices. Las entidades globales (por ejemplo catálogo de planes públicos) se distinguen explícitamente y no se aceptan como acceso a datos de negocio.

## 5. Estrategia multi-tenant

**Propuesta inicial: base compartida y esquema compartido con TenantId**, aislamiento lógico en todas las consultas. Es adecuada para el volumen y costo operativo esperados de la validación, si se implementan controles de forma central y verificable. No es una promesa de aislamiento por base de datos. Si requisitos contractuales/regulatorios demandan separación física, revisar antes de producción.

1. Resolver el usuario con ASP.NET Core Identity. Resolver tenant activo desde una membresía válida en el servidor (claim/contexto autenticado y validación de membresía); nunca aceptar TenantId del body/query como autorización.
2. Un servicio de contexto scoped expone el TenantId validado a Application e Infrastructure. Si hay selección de negocio, el backend valida membresía y permisos en cada petición.
3. Aplicar filtros globales EF Core para consultas tenant-scoped como defensa por defecto, más comprobación explícita en operaciones sensibles y actualizaciones. Las escrituras asignan TenantId desde contexto confiable.
4. En claves foráneas y relaciones, validar que padre e hijo pertenecen al mismo Tenant. Los filtros no sustituyen autorización ni protección en SQL directo, tareas batch o endpoints administrativos.
5. Aplicar autorización también a búsqueda, conteos, exportaciones, archivos, logs expuestos y tareas en segundo plano. Los trabajos almacenan tenant de forma explícita y crean contexto aislado por tenant.
6. Índices únicos e índices de consulta incluyen TenantId cuando corresponda. Usar concurrencia y transacciones para evitar carreras en límites de catálogo.
7. Operaciones de soporte/administración cross-tenant requieren rol especial, motivo registrado y auditoría; no son rutas normales de usuarios.
8. Agregar pruebas de aislamiento antes de abrir el registro público: tenant A no puede leer, modificar, asociar ni inferir registros de tenant B mediante ID directo o relaciones cruzadas.

## 6. Suscripciones y control de funcionalidades

Separar **Plan** (oferta configurable), **Subscription** (contrato/periodo), **Payment** (dinero recibido o cobro intentado) y **Entitlement** (qué puede usar el tenant). Así, el estado de pago no concede acceso por accidente ni obliga a duplicar reglas en el frontend.

- Administrar precios y límites en configuración persistida con acceso administrativo restringido y auditoría. Precio de activación inicial ($500 MXN) y mensualidad ($100 MXN) son valores de referencia del negocio, nunca literales de reglas. Moneda, impuestos y vigencia deben quedar explícitos.
- Definir planes/versiones y capturar importe/condiciones aplicables al contratar; cambios de precio afectan nuevas contrataciones salvo decisión explícita.
- Máquina de estados sugerida para revisión: `PendingActivation`, `Active`, `PastDue`, `Suspended`, `Canceled`, `Expired`. Acordar transiciones, periodo de gracia, fecha de corte, renovaciones y reactivación antes del código.
- Etapa 1: usuario solicita premium; operador revisa transferencia y registra pago; operador activa o extiende suscripción. Cambios auditados y con actor/motivo. No asumir conciliación bancaria automática.
- Evaluar límites/funcionalidades en backend mediante políticas de entitlements. Etapa 1: catálogo gratuito admite cinco productos y una categoría; QR está disponible con marca de agua. Premium habilita capacidades que el negocio defina antes de implementar.
- Entitlements pueden derivarse del plan activo y aceptar ajustes administrativos temporales auditados. Evitar almacenar permisos distintos en varios módulos.
- La expiración/suspensión requiere una política acordada y un mecanismo de ejecución (proceso programado en la etapa correspondiente); no presumir comportamiento por retraso de pago.

## 7. Pagos manuales y automatización futura

**Etapa 1:** guardar una anotación de pago que incluya tenant, suscripción asociada, importe y moneda, fecha declarada/recibida, método (transferencia), referencia suministrada, estado de revisión, operador y timestamps. La referencia no prueba por sí sola que se recibió el dinero. Distinguir `Submitted`/`Verified`/`Rejected` o estados acordados. No almacenar números de cuenta sensibles ni credenciales bancarias.

La activación es una decisión administrativa separada y auditable: quién aprobó, cuándo, qué suscripción/periodo modificó y por qué. Definir idempotencia de la operación administrativa para evitar extender dos veces una misma referencia.

**Etapa 2:** interfaz de proveedor detrás de adaptadores en Infrastructure. Los webhooks deben validar firma/autenticidad, persistirse antes de procesar, aceptar reintentos de forma idempotente mediante identificador del proveedor y registrar eventos repetidos o fuera de orden. La aplicación transforma eventos de proveedor a casos de uso internos; no dejar que el payload cambie directamente el estado del tenant. Mantener historial de intento, resultado, moneda, importe, IDs externos y tiempos. Definir conciliación, reembolsos, contracargos y manejo de fallos antes de seleccionar proveedor. No elegir/integrar pasarela en esta fase.

## 8. Facturación externa y evolución a PAC

**Etapa 1:** CFDI se emite fuera del sistema desde SAT/herramienta del contribuyente. CatálogosQR no calcula ni garantiza obligaciones fiscales. Si se requiere registrar evidencia, guardar referencia (UUID fiscal cuando aplique), fecha, tenant, importe relacionado y estado de captura, con permisos y retención definidos. Evitar manejar certificados, llaves privadas o credenciales SAT/PAC en esta etapa. Acordar si se guardarán archivos del CFDI y quién los sube.

**Etapa 3:** módulo Billing separado, con puertos internos para emisión, consulta y cancelación y adaptador PAC sustituible. Persistir solicitudes y respuestas con correlación/idempotencia; estados de documento, UUID, relaciones con pagos y auditoría. Webhooks/notificaciones de proveedor no se consideran verdad sin validación y reconciliación. Definir manejo de errores, cancelación, sustitución, facturación global, catálogo fiscal y relación con ingresos antes de construir. Reportes de IVA/ingresos deben derivarse de documentos y pagos reconciliados y revisarse con especialista fiscal. No integrar PAC ni emitir CFDI sin aprobación explícita y requisitos fiscales validados.

## 9. Seguridad, identidad y experiencia

- ASP.NET Core Identity gestionará cuentas y autenticación; definir confirmación de correo, recuperación, MFA y políticas de contraseña antes del registro abierto.
- API REST autenticada, autorización por recurso y tenant en backend, validación de entrada, protección contra enumeración de IDs, límites de tasa donde sean necesarios y CORS explícito.
- No devolver datos internos de pagos o del negocio en endpoints públicos del catálogo. La vista pública solo expone datos publicados intencionalmente.
- QR contiene una URL pública estable del catálogo, no identificadores secretos ni datos privados. Acordar dominio, política de cambio de slug y formato de marca de agua.
- Angular responsive; preparar manifest/service worker en una fase posterior aprobada. La interfaz oculta acciones no autorizadas, pero servidor decide siempre.
- Secretos solo en mecanismos de configuración de entorno/secret manager fuera del repositorio; configuración de ejemplo lleva valores ficticios.
- `IChatClient` se considera un punto de integración futuro de soporte. No enviar datos entre tenants a un agente; definir minimización, autorización, proveedor y retención antes de activarlo.

## 10. Plan de trabajo por etapas

### Etapa 0 — Revisión y decisiones
Revisar esta propuesta, confirmar supuestos y alcance de premium, definir operaciones de usuario/administración, dominio público, despliegue, correo y retención. Registrar decisiones aprobadas. **No crear todavía funciones de producto.**

### Etapa 1 — Base y lanzamiento comercial
Crear solución y límites de capas/módulos; configuración segura; Identity y alta de negocio; tenant context y pruebas de aislamiento; catálogo/producto/categoría con límites configurables; publicación y QR con marca de agua; suscripción, administración manual y registro de transferencias; landing/documentación/soporte; despliegue operativo básico y observabilidad. Completar compilación y pruebas de los cambios de esta etapa y revisión antes de etapa 2.

### Etapa 2 — Pagos automatizados
Tras aprobación: seleccionar proveedor y condiciones; diseñar conciliación; construir adaptador, transacciones, webhooks idempotentes, estados de recurrencia, reintentos y suspensión/activación bajo políticas acordadas; auditar y probar eventos repetidos/tardíos. Revisión antes de etapa 3.

### Etapa 3 — Automatización fiscal
Tras aprobación y asesoría fiscal: seleccionar PAC, validar casos fiscales y certificados, implementar emisión/consulta/cancelación, facturación global cuando proceda, reconciliación e informes de ingresos e IVA; controles de acceso, auditoría, retención y revisión experta.

### Expansiones
Inventario, pedidos, clientes, reportes, notificaciones y pagos en línea se priorizan y estiman individualmente. Cada módulo debe declarar datos tenant-scoped, permisos, entitlements y dependencias; no se asume que entra en las etapas principales.

## 11. Decisiones que requieren revisión

1. ¿Un usuario puede pertenecer a varios negocios, o inicialmente uno solo?
2. ¿Qué incluye exactamente Premium y qué ocurre al vencer la suscripción con el catálogo público y sus datos?
3. ¿La activación de $500 es única por negocio o puede repetirse? ¿La mensualidad inicia al activar y cuál es el periodo de gracia?
4. ¿Quién captura el comprobante de transferencia y qué datos/archivo se conservarán?
5. ¿Se registrará UUID y archivo del CFDI externo? ¿Por cuánto tiempo y quién tendrá acceso?
6. ¿Se requiere confirmación de correo, dominio propio, correo transaccional o carga de imágenes en el primer lanzamiento?
7. ¿Qué rol administrativo tendrá acceso a la operación y qué auditoría/retención se requiere?
8. ¿Confirmamos base compartida con `TenantId` para el lanzamiento, sujeto a revisión de requisitos de aislamiento?
9. ¿Se acepta monolito modular con Angular y API como despliegues potencialmente independientes?

## 12. Criterio para iniciar implementación

**Actualización:** el usuario aprobó este diseño como base del backend y autorizó la implementación principal por etapas. El estado y cobertura actuales están en [backend-implementacion.md](backend-implementacion.md).

La siguiente actividad propuesta, una vez revisada esta arquitectura, es aprobar alcance de etapa 1 y resolver o aceptar explícitamente los supuestos del apartado 11. Después se puede preparar la estructura vacía de solución y una primera decisión arquitectónica, sin saltar a las funciones completas. Este documento y `AGENTS.md` constituyen la entrega de análisis; no se han generado código, dependencias ni funcionalidades.
