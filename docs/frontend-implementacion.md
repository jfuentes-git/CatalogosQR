# CatÃ¡logosQR Web â€” primera entrega

## Estructura

La aplicaciÃ³n Angular 20 vive en `src/CatalogosQR.Web`. Usa componentes standalone, rutas, `HttpClient` y CSS plano. Cada componente mantiene TypeScript, template HTML y estilos CSS en archivos separados. El diseÃ±o es mobile first y los controles tienen foco de teclado visible.

## EjecuciÃ³n local

1. Ejecutar la API en Development en `http://localhost:5247`.
2. Desde `src/CatalogosQR.Web`, ejecutar `npm.cmd install` y `npm.cmd start` en PowerShell.
3. Abrir `http://localhost:4200`.

La URL de API se configura en `src/environments/environment.ts`. El API habilita el origen local `http://localhost:4200` en `appsettings.Development.json`. La misma configuraciÃ³n Development apunta los QR a `http://localhost:4200/{slug}`; en despliegue hay que configurar `PublicCatalogBaseUrl` con el dominio HTTPS real.

## Rutas implementadas

- Sitio pÃºblico: inicio, cÃ³mo funciona, demostraciÃ³n visual, resumen del plan gratuito, registro, inicio de sesiÃ³n, documentaciÃ³n, preguntas frecuentes y soporte.
- Negocio: resumen, creaciÃ³n y ediciÃ³n de catÃ¡logos, categorÃ­as y productos; carga de imÃ¡genes; publicaciÃ³n; visualizaciÃ³n y descarga del QR SVG; consulta pÃºblica por slug.
- Suscripciones: plan vigente, historial de suscripciones y registro de referencia de transferencia. El frontend deja claro que el envÃ­o no activa Premium.
- Superadministrador: cola de transferencias pendientes y consulta/cambio de estado de suscripciones.

Las llamadas usan Ãºnicamente rutas ya expuestas por la API. La autorizaciÃ³n y el aislamiento tenant siguen siendo responsabilidad del backend. La consola administrativa detecta el permiso consultando la ruta protegida de transferencias pendientes.

## LÃ­mites de integraciÃ³n actuales

La API no ofrece actualmente datos de tarifa ni instrucciones bancarias, historial del pago para el negocio, lectura de catÃ¡logo de planes, ediciÃ³n del perfil del negocio, listado administrativo de clientes/negocios/todos los pagos, cambio manual de vencimiento o reactivaciÃ³n manual. La interfaz informa estas limitaciones y no presenta dichas operaciones como disponibles. El backend valida las cuotas desde el plan en SQL Server; los textos de landing, FAQ, suscripciÃ³n y editor consultan la API y muestran los lÃ­mites vigentes.

La aplicaciÃ³n incluye `public/manifest.webmanifest` como preparaciÃ³n instalable. No tiene todavÃ­a service worker, cachÃ© offline ni sincronizaciÃ³n PWA.


## PersonalizaciÃ³n digital Premium

Implementada en el editor del catÃ¡logo: marca, tres estilos, tres tipografÃ­as locales, color principal, color de acento y logo JPEG/PNG/WebP hasta 5 MB. El panel se habilita cuando la API confirma Premium vigente y rol administrador. Free recibe la invitaciÃ³n a Premium y mantiene el nombre del negocio centrado en su catÃ¡logo pÃºblico. La vista pÃºblica usa Ãºnicamente el diseÃ±o que devuelve el backend mientras el entitlement siga activo. La landing destaca esta ventaja Premium. HTML, TypeScript y CSS permanecen separados.

El PDF impreso, compra inicial y capacidad acumulativa quedan pendientes del segundo prompt; no se presentan todavÃ­a como funcionalidad disponible.
## LÃ­mites del plan cargados desde la API

Landing y FAQ consultan `GET /api/plans/public`. SuscripciÃ³n y editor consultan el `productLimit` entregado por `GET /api/subscriptions/current`. Los textos usan esos valores, con singular/plural, y muestran una explicaciÃ³n neutral si el servicio no estÃ¡ disponible; el frontend no contiene lÃ­mites alternativos. El editor muestra el total guardado y el mÃ¡ximo vigente, conserva visibles productos existentes si baja la cuota y ofrece revisar Premium cuando ya no se pueden agregar productos.

La cuenta no se puede registrar sin SQL Server porque el alta completa se persiste de forma atÃ³mica en la base de datos. No se guarda una cuenta provisional en el navegador ni se confirma un registro que el servidor no haya podido guardar. Al restablecer la conexiÃ³n, las consultas vuelven a cargar el lÃ­mite vigente desde SQL Server.

## Fondos Premium

La personalizaciÃ³n muestra 30 fondos SVG locales en una galerÃ­a de miniaturas y una opciÃ³n para quitar el fondo. La selecciÃ³n se guarda junto con la configuraciÃ³n de diseÃ±o existente y se previsualiza antes de guardar. El catÃ¡logo pÃºblico aplica el fondo solo cuando el backend devuelve un diseÃ±o Premium activo; una capa independiente lo atenÃºa al 50 % y preserva legibilidad. Los recursos se mantienen en `public/catalog-backgrounds` y no dependen de servicios externos.

## Modulos Premium de inventario y pedidos

Se agregaron las rutas `/app/modules`, `/app/inventory` y `/app/orders` para el negocio, y `/admin/modules` para superadministracion. Cada vista mantiene templates HTML, TypeScript y CSS separados. El backend conserva la autoridad de acceso; una ruta Angular no otorga permisos.

La pantalla Expansiones muestra Inventario y Pedidos de forma independiente, con el estado que entrega la API. La activacion es manual por superadministrador y requiere Premium vigente. La administracion permite activar o suspender cada modulo por negocio y guardar un motivo. No se presenta un flujo de pago de modulos porque no existe en esta fase.

El catalogo publico muestra carrito solo si la API devuelve `ordersEnabled`. El checkout captura nombre, telefono/WhatsApp, modalidad (domicilio, recoleccion o consumo en mesa), direccion o mesa y nota. Al confirmar, guarda primero el pedido como `PendingConfirmation` y abre WhatsApp con un mensaje preparado. El visitante debe pulsar Enviar. Si el navegador bloquea la ventana, aparece un enlace alternativo. El pedido queda guardado aunque el cliente no envie el mensaje. No se integra WhatsApp Business API.

La pantalla Pedidos muestra notificaciones internas y actualiza la bandeja periodicamente. Permite aceptar, rechazar, preparar, marcar listo, entregar y cancelar segun transiciones aceptadas por el backend. El telefono WhatsApp del negocio se configura desde esta pantalla y solo el propietario puede cambiarlo.

La pantalla Inventario permite habilitar control de stock, inicializar existencias con movimiento de entrada, consultar minimos, registrar entradas/salidas/ajustes y revisar el historial. El control empieza apagado. No hay alertas externas. Suspender un modulo bloquea su uso mediante la API y conserva datos e historial.
## Verificacion del frontend

`npm.cmd run build` compila correctamente. El bundle inicial queda en 579.38 kB, superando por 79.38 kB el presupuesto actual de 500 kB; Angular lo informa como advertencia. No se cambio el presupuesto ni se instalaron dependencias.

En `/admin/modules`, cada fila muestra plan actual, estado y vencimiento. Activar queda deshabilitado y en estilo neutro si el negocio es Free, no tiene suscripcion o Premium esta vencido; junto al boton se indica que debe tener Premium vigente. El frontend vuelve a comprobar `hasActivePremium` antes de enviar, y la API vuelve a validarlo para evitar confiar en el navegador.

## Vencimiento Premium

El acceso al panel continua permitido. La pantalla de suscripcion y el editor indican el periodo de gracia configurable de 5 dias y, al vencer, muestran la cuenta en modo Free. El editor mantiene visibles todos los productos; el backend marca como solo lectura los que exceden el limite Free vigente y la interfaz oculta sus acciones de edicion y archivo. Los productos dentro de cuota siguen editables y no se elimina informacion. La pantalla de suscripcion muestra el plan efectivo; la interfaz no concede permisos por si misma.

### Confirmación de pedidos en el catálogo público

En cada producto hay un control de carrito junto al botón «+»; su tooltip y etiqueta accesible indican «Enviar pedido». Antes de registrar la solicitud, se presenta un diálogo con cantidades, precios unitarios, importes por producto y total para que el visitante confirme. Tras registrar correctamente el pedido, se ocultan los controles para agregar productos y enviar otra solicitud, mientras la carta sigue visible. El encabezado muestra «Generar un nuevo pedido»; esa acción vuelve a consultar el catálogo y reinicia el formulario para una solicitud nueva, sin modificar el pedido anterior. El botón que abre WhatsApp utiliza el verde de la marca. El contrato de API, el estado inicial del pedido y el flujo de mensaje alternativo permanecen iguales.

El encabezado de la carta pública incluye «Salir del catálogo», que navega al inicio público mediante Angular Router. Es independiente de las acciones del pedido: el botón para generar un nuevo pedido y el acceso al carrito conservan su comportamiento.

Al abrir «Vista previa» desde el editor, la navegación incluye el ID del catálogo como estado del Router. «Salir del catálogo» valida ese estado como GUID y regresa a `/app/catalogs/{id}`; si no hay estado válido (por ejemplo, al entrar desde QR o enlace compartido), vuelve al inicio público. Esta preferencia de navegación no concede acceso: el guard protege `/app` y el backend conserva su autorización y aislamiento.

### Listado y detalle de pedidos

La bandeja del negocio presenta primero un listado resumido con folio, cliente, fecha, modalidad de entrega, total y estado. El estado combina texto y color para distinguir pedidos pendientes, aceptados, en preparación, listos, entregados, rechazados y cancelados. Seleccionar una fila abre el detalle del pedido con los datos y acciones existentes; desde ahí se puede volver al listado. Las notificaciones de pedidos nuevos abren directamente el detalle correspondiente y se marcan como leídas. Se mantienen la actualización periódica, el refresco manual, la configuración de WhatsApp y las reglas actuales de cambios de estado e inventario.

### Métodos de pago automatizados
La pantalla de suscripción muestra transferencia bancaria, tarjeta Mercado Pago y OXXO. Tarjeta y OXXO consumen /api/payments/mercadopago/checkout y redirigen al checkoutUrl; la activación depende exclusivamente del webhook validado y del estado aprobado.


## Comprobante de Venta y Comanda Digital de Alta Fidelidad (noviembre de 2026)

Se modernizó la emisión e impresión de comprobantes en `src/app/core/thermal-printer.ts`:

- **Formato digital de tarjeta a página completa**: Se reemplazó el formato angosto de rollo térmico continuo (76 mm / 80 mm) por una plantilla de alta resolución y diseño tipo tarjeta completa (`width: 100%`, `@page { margin: 8mm; size: auto; }`), con bordes suaves, tipografía nítida y compatibilidad nativa con impresoras estándar, PDF y térmicas de página ancha.
- **Comprobante de Venta (Ticket)**:
  - Disponible tanto en el modal de confirmación del catálogo público como en la vista de detalle de pedidos en el panel.
  - Encabezado con el color primario del negocio (`primaryColor`), badge «COMPROBANTE DE VENTA», logotipo institucional y URL del catálogo.
  - Tarjeta de folio con fecha, hora y badge de estado (e.g. `• PAGADO`, `• PENDIENTE DE CONFIRMACIÓN`).
  - Banner destacado para modalidad de entrega (`*** MESA: X ***` o `MODALIDAD: ENVÍO A DOMICILIO`).
  - Lista de productos con insignias de cantidad (`5x`), importes unitarios e importes de línea.
  - Resumen financiero con desglose explícito de IVA al 16 % (base imponible, monto de IVA incluido en el precio, costo de envío y total en tipografía destacada de 30 px).
  - Pie con mensaje de agradecimiento personalizado y leyenda de comprobante simple no fiscal.
- **Comanda de Preparación (Orden de Trabajo)**:
  - Exclusiva de la vista de detalle del pedido en el panel administrativo (`orders-page.ts`).
  - Encabezado temático con badge «ORDEN DE TRABAJO · COMANDA DE PREPARACIÓN».
  - Omite precios y montos comerciales; se enfoca en la preparación operativa.
  - Cuadros de cantidad de cocina de alto contraste (`[ X ]`), descripción del producto y notas específicas de preparación por artículo.
  - Resumen operativo con total de piezas a preparar (`X pza(s)`) y bloque de indicaciones generales del cliente.
- **Precarga y resiliencia de logotipos**:
  - `ApiService.fetchLogoDataUrl` descarga el archivo de imagen mediante `HttpClient` y lo convierte a Data URL Base64, enviando el encabezado `ngrok-skip-browser-warning: true`.
  - Esta estrategia previene que la ventana emergente de impresión bloquee la imagen por CORS o advertencias de proxies/túneles.
  - En caso de falla o ausencia de imagen, el manejador `onerror` inyecta un avatar monograma vectorial SVG con las iniciales del negocio, evitando iconos rotos en la impresión.
- **Integración con WhatsApp y Desglose de IVA en Modal**:
  - El modal de confirmación del pedido público calcula e informa el desglose del IVA al 16 % integrado en el total.
  - El botón de confirmación de WhatsApp incorpora el color oficial `#25D366` y el logotipo vectorial de la marca.
  - El modal ofrece la acción directa «Imprimir ticket», mientras que la comanda permanece reservada al flujo operativo interno del negocio.


## Módulo de Caja, Expansiones por Plan y Menú Lateral Reactivo (noviembre de 2026)

- **Menú lateral dinámico (`AppShell`)**:
  - `ApiService` mantiene la señal reactiva `activeModules` y expone `hasModule(code)`.
  - El menú izquierdo muestra dinámicamente **Pedidos**, **Inventario** y **Caja** únicamente cuando cada módulo está habilitado para el negocio; al guardar cambios en Configuración del Plan o Expansiones, el menú se actualiza en tiempo real sin recargar la página.
- **Configuración del Plan (`subscription-page`) y Expansiones (`modules-page`)**:
  - En *Configuración del Plan* -> *Módulos incluidos que deseas activar*, se muestran `Inventario`, `Pedidos` y `Caja` (deshabilitados en solo lectura si el plan no los incluye, activos por defecto al contratar un plan y guardables con el botón «Guardar módulos» en el plan activo).
  - En *Expansiones* (`/app/modules`), se añade la tarjeta de **Caja** junto con el botón «Guardar cambios». Los módulos no cubiertos por el plan muestran en negritas **`No incluido en tu plan actual`**, y los incluidos pero apagados muestran en negritas **`Deshabilitado actualmente`**.
- **Módulo de Caja (`/app/cashier`) y migración de impresión de tickets**:
  - Bandeja operativa dividida en pestañas **Por cobrar** y **Cobrados** con buscador por folio, cliente, mesa o teléfono.
  - Flujo de cobro independiente en 2 pasos (Efectivo con botones rápidos y cálculo automático de cambio, Terminal/Tarjeta, Transferencia u Otro con referencia opcional), más desglose de Subtotal base e IVA 16 % incluido.
  - Resumen de **Corte del día** con totales por método de pago y cálculo de **Efectivo esperado en gaveta** a partir de un fondo inicial opcional.
  - Cuando `CASHIER` está habilitado, la emisión del **Ticket de venta** se centraliza en **Caja** y **Pedidos** conserva exclusivamente la **Comanda de preparación** (con enlace directo a Caja). Si el negocio no tiene Caja (ej. plan Estándar), **Pedidos** conserva ambos botones.

## Actualizaciones de operación, RBAC, Perfil, Galería e Inventario (noviembre de 2026)

- **Filtros, búsqueda y ordenamiento en Pedidos (`/app/orders`)**:
  - Barra de filtros por texto (folio, cliente, teléfono o mesa), tipo de entrega, estado y fecha, más botón Limpiar.
  - Encabezados de tabla ordenables (`▲`/`▼`/`⇅`) por folio, cliente, fecha, entrega, total y estado; fecha con hora (`d MMM y, HH:mm`).
  - Detalle del pedido enriquecido con **miniaturas de productos** cargadas vía `api.imageBlob(...)` (agnóstico a producción y sin bloqueos de proxy), **anotaciones por producto** (`Nota del producto: ...`) y **anotaciones generales del pedido** (también verificadas presentes en Comanda y Ticket en `thermal-printer.ts`).
  - **Visor ampliado (lightbox) con galería** al dar clic en una miniatura del pedido (con badge `+N`), flechas izquierda/derecha (`‹` / `›`), contador (`1 / N`) y navegación con teclado (`←`, `→`, `Esc`).
- **Visor ampliado con galería en Catálogo público (`/:slug`)**:
  - Al ampliar cualquier imagen de un producto en `PublicCatalogPage`, se navega entre todas las fotos del producto con flechas `‹` / `›`, contador y atajos de teclado.
  - Soporte de vista previa en modo solo lectura (`?readonly=1`) que oculta botones de agregar/quitar productos, carrito y creación de pedido.
- **Topbar, Perfil de usuario (`/app/profile`) y Menú Lateral dinámico**:
  - Topbar muestra junto al avatar el **punto verde de sesión activa**, **nombre del usuario** y **etiqueta de rol** (`Owner · Administrador` o `Member · <Rol>`), con acceso directo a `/app/profile`.
  - Página `/app/profile` con edición de Nombre completo, Puesto operativo y Teléfono, correo electrónico solo lectura y sección de Cambio de contraseña.
  - Menú lateral (`AppShell`) y guards (`ownerGuard`, `moduleGuard`) filtran los módulos operativos por rol y restringen a `OWNER` las vistas de Suscripción y pagos, Historial de pagos, Equipo y roles, Expansiones y Datos del negocio.
- **Gestión de Equipo y Roles (`/app/team`)**:
  - Tarjeta superior de **asientos del plan** (plan actual, ocupados activos + pendientes, libres y barra de uso).
  - Pestaña **Miembros**: invitación con selector de rol inicial, búsqueda y filtros (texto, rol, estado), columna **Puesto** editable en línea, etiqueta **Administrador** / selector de rol, checkbox Activo/Inactivo, modal de alerta si se intenta desactivar al administrador o se alcanza el límite de usuarios (con enlace a `/app/subscription`), modal de confirmación para **Transferir administración** y cancelación de invitaciones pendientes.
  - Pestaña **Roles y permisos**: roles de sistema fijos (**Administrador** y **General**), botón **Crear roles sugeridos** y CRUD de roles propios con checkboxes para `Catálogos`, `Pedidos`, `Inventario` y `Caja`.
- **Resumen en modo solo lectura (`/app`)**:
  - Para miembros sin permiso en `Catálogos`, oculta botones de creación/edición y muestra tarjetas de los catálogos activos con acciones únicamente de **Ver catálogo** (`?readonly=1`), **Compartir enlace** y **Ver QR** (modal descargable).
- **Catálogos (`/app/catalogs` y editor `/app/catalogs/:id`)**:
  - Tarjeta superior de **uso y límites del plan**: muestra plan actual, **Catálogos**, **Categorías guardadas** y **Productos totales** (incluyendo archivados con desglose de activos y archivados), cuántos restan según el plan y barra de progreso.
  - Eliminación individual de imágenes de producto mediante botón **`×`** en la esquina superior derecha de cada foto con **modal de confirmación** y reasignación automática de imagen principal.
- **Rediseño de Inventario (`/app/inventory`)**:
  - Tabla de **Existencias** a todo lo ancho (alineada con **Movimientos**), columna **Estado** (`Activo`, `Archivado`, `Inactivo`), búsqueda por nombre/SKU, filtros por categoría y estado (incluyendo `Bajo mínimo`) y ordenamiento por clic en encabezados.
  - Formulario **Agregar producto** migrado a **modal centrado** desde el botón `+ Agregar producto`.
  - Controles de **Movimientos** alineados en una misma línea base (`42px`), etiqueta `Nota (Opcional)` sin salto de línea y texto de ayuda debajo de la fila.
- **Interceptor HTTP limpio para producción (`auth.interceptor.ts`)**:
  - El encabezado `ngrok-skip-browser-warning` se envía únicamente si `apiOrigin` contiene `ngrok`, evitando cabeceras innecesarias en despliegues de producción.

## Pedidos con mapa y costo de envío, Dashboard BI, Dirección del negocio, Caja anticipada y Landing Page (noviembre de 2026)

- **Modal "Confirma tu pedido" (`public-catalog-page`) y Ticket térmico (`thermal-printer.ts`)**:
  - Recuadro fiscal con desglose de **Subtotal (base sin IVA)**, **IVA (16% incluido)** y **TOTAL**.
  - Campo numérico decimal **"Monto o Costo de Entrega a Domicilio"** (visible únicamente en `Delivery`), con reflejo en vivo en el listado de conceptos y en el total.
  - Botón de búsqueda junto a **Dirección de entrega** que abre un modal con mapa interactivo (Leaflet/OpenStreetMap + Nominatim) y geolocalización automática cuando el campo está vacío; el campo sigue siendo editable manualmente.
  - En el ticket térmico, el concepto `🛵 Entrega a domicilio` se muestra al final de la sección de artículos y se eliminó su duplicado del recuadro verde de totales.
- **Módulo Dashboard BI (`bi-dashboard-page` — `/app/dashboard`)**:
  - Ruta protegida con `moduleGuard('DASHBOARD')`, acceso en el menú lateral, tarjeta en **Expansiones** (`/app/modules`), activación/desactivación en **Suscripción y pagos** (`/app/subscription`) y permiso configurable en **Equipo y roles** (`/app/team`).
- **Dirección del negocio (`/app/business`)**:
  - Nueva sección **Dirección del negocio** en `business-page` para capturar calle y número, colonia, código postal, ciudad/municipio, estado y referencias.
- **Cobro anticipado en Caja y preselección desde Pedidos (`orders-page`, `cashier-page`)**:
  - En Pedidos, pulsar **Cobrar / Ticket en Caja** en un pedido `Listo` de domicilio o recolección muestra un modal avisando que el pedido quedará abierto hasta marcarse como `Entregado` (diferenciando el mensaje si el pedido aún no está pagado o si ya fue pagado).
  - Navega a `/app/cashier?orderId=...&tab=paid|unpaid` preseleccionando el pedido en **Por cobrar** o **Cobrados** (con respaldo automático a la pestaña opuesta).
  - En Caja, los pedidos `Delivery` y `Pickup` pueden cobrarse desde `Listo`, mientras que `DineIn` solo desde `Entregado`.
- **Aceptar invitación (`accept-invitation-page`)**:
  - Agregado botón secundario **"¿Ya tienes cuenta? Iniciar sesión →"** hacia `/login` para usuarios ya registrados.
- **Landing Page (`home-page`)**:
  - Nueva sección **Módulos** (`#modulos`) presentando **Pedidos**, **Inventario**, **Caja**, **Dashboard BI** y **Equipo y roles** con los planes donde aplica cada uno.
  - Corregido el mapeo de `availableModules` en las tarjetas de planes (eliminando duplicados) y actualizada la inclusión de **Personalización del catálogo** en todos los planes desde **Gratis**.
- **Centro de Ayuda segmentado y Asistente Flotante con RAG (`help-page`, `support-assistant-widget`)**:
  - Centro de Ayuda (`/docs`, `/faq`, `/support`, carga diferida) filtrado por rol/módulos del usuario, buscador por pregunta o palabra clave con coincidencias aproximadas, navegación con nombres de menú reales (`Menú → ...`) y soporte técnico por WhatsApp configurable (`supportWhatsAppNumber`).
  - Widget flotante **"💬 ¿Ayuda?"** (`@defer`) en `AppShell` con escalamiento en 3 niveles: Menú/Tópicos → Consulta IA RAG (`POST /api/support/ask`) con botones horizontales (`✓ Sí, me ayudó` / `✕ No, necesito más ayuda`) → despedida cordial o redirección a WhatsApp con Agente de Soporte.
- **Caja POS completa (`cashier-page`, `thermal-printer.ts`)**:
  - Recuadro superior de cuota de cajas físicas según plan (**Profesional: máx. 2**, **Premium: máx. 10**) y modal **"⚙ Administrar cajas"** (exclusivo `OWNER`) para crear, renombrar y activar/desactivar cajas.
  - Cierre de corte (Corte Z), modal **"Abrir nueva sesión de caja"** mostrando cortes previos del día y fondo inicial, modal de **Entrega de responsabilidad** con **arqueo rápido de efectivo** (esperado, contado y diferencia en vivo), historial de cortes del día e impresión compacta en una sola hoja del comprobante de corte (`printCashCut`, incluyendo auditoría del arqueo en relevo).


## Actualización reciente (Centro de Ayuda público/contextual, Recuperación SMTP, Superadmin, Clientes y Horarios)
- **Centro de Ayuda y Ayuda contextual:** rutas públicas `/docs`, `/docs/:articleId`, `/faq` y `/support` con SEO dinámico (`Title`/`Meta`/`robots`), FAQs agrupadas por categoría, motor de búsqueda con sinónimos (`help-catalog.ts`) y panel lateral lazy-loaded `ContextualHelpPanel` en `AppShell`.
- **Recuperación de contraseña:** rutas `/forgot-password` y `/reset-password` reutilizando `AuthPage` y enlace «¿Olvidaste tu contraseña?» en `/login`.
- **Panel Superadministrador:** `AdminPlatformDirectoryPage` (lazy-loaded) para `/admin/customers` (tabla de propietarios expandible/colapsable con usuarios adjuntos), `/admin/businesses` y `/admin/payments-history`.
- **Módulo Clientes (`/app/customers`):** `CustomersPage` (lazy-loaded) con cuota por plan, teléfono obligatorio, correo para promociones, antigüedad, estado Activo/Inactivo, `Público en General`, integración en Expansiones/Suscripción/Roles (`Ventas`) y tarjetas de clientes en `BiDashboardPage`.
- **Horarios de atención y selector de catálogo público:** subpestaña `Horarios de atención` en `BusinessPage` (plantilla semanal L–D + calendario mensual con excepciones por fecha), modal selector de catálogos publicados en «Ver catálogo público» y bloqueo visual/funcional de carrito fuera de horario en `PublicCatalogPage`.
- **Consola Superadministrador → Suscripciones (`admin-subscriptions-page`):** cuando una suscripción está en estado `Suspendida`, el botón **Suspender** cambia automáticamente a **Habilitar** (estilo positivo verde) para reactivar el plan vigente con confirmación explícita.
- **Contención responsiva global de controles y modales (`styles.css`, `business-page.css`, `customers-page.css`):** reglas globales `max-width: 100%; min-width: 0;` en `input`/`textarea`/`select`, truncado `text-overflow: ellipsis` en `select`, `max-width: calc(100vw - 32px)` en diálogos y pistas `minmax(0, 1fr)` en grids de modales para evitar desbordamientos visuales.
- **Asistente de soporte minimizable y persistente en sesión (`support-assistant-widget`, `app-shell`, `auth.service.ts`):** botón **`−` (Minimizar chat)** en el encabezado, persistencia automática en `sessionStorage` (`catalogosqr.support-chat`, asociada al usuario activo), indicador flotante **«Continuar chat»** con punto verde cuando está minimizado y limpieza automática al ejecutar **Cerrar sesión**.
- **Dashboard BI — Ingresos cobrados y desglose por estatus (`bi-dashboard-page`):** KPIs actualizados a **Ingresos cobrados** y **Pedidos cobrados** (solo pedidos cobrados vinculados a `Customers`) y 3 bloques independientes de seguimiento por estatus (*Pedidos NO cobrados / Saldos por cobrar*, *Pedidos cobrados por estatus* y *Cancelados y rechazados*) sin mezclar montos cobrados con no cobrados.
- **Maestro de Productos, Editor híbrido e Inventario en 2 pestañas (Camino B):** nueva ruta lazy-loaded `/app/products` (`ProductsPage`, 2 pestañas: Producto terminado y Materia prima con cuotas independientes), botón `+ Agregar existente` con `PriceOverride` en `CatalogEditorPage`, `InventoryPage` en 2 pestañas (Producto terminado con columnas **Físico / Reservado / Disponible** + Materia prima con movimientos propios) y avisos de stock reservado en `OrdersPage` y `CashierPage`.
- **Flujo móvil de pedidos públicos (`public-catalog-page`):** tras guardar el pedido, en dispositivos móviles se muestra el modal «¡Pedido registrado!» con enlace directo `target="_blank"` a WhatsApp para evitar bloqueos de pop-up y el bucle de redirección al volver al catálogo.
- **Edición en borrador de imágenes y validaciones en `products-page`, `catalog-editor-page` e `inventory-page`:** categoría obligatoria y mínimo 1 imagen (hasta 3) al crear, editar o vincular productos; gestor de imágenes integrado dentro del formulario de edición (sin autoguardado al eliminar o cambiar la imagen principal, sincronizando todo en 4 fases al pulsar «Guardar producto»); alertas centradas en modal para evitar scroll; selector de inventario alimentado desde el maestro con SKU; ayuda contextual mapeada para `/app/products` en `help-catalog.ts`.
- **Tarifas de entrega a domicilio (`business-page` lazy-loaded y `public-catalog-page`):** nueva pestaña `🛵 Configurar tarifas` en **Datos del negocio** con switches de inclusión y cálculo automático, tarifa base, tarifa/km, aviso previo para tomar la dirección de *Información general → Dirección* en el mapa Leaflet/OSM, ejemplo a 3 km y confirmaciones de guardado en modal centrado; en `public-catalog-page` se eliminó el input manual de envío para mostrar tarifa fija o cálculo por distancia al marcar el mapa (dirección siempre obligatoria en `Delivery`) y se rediseñaron las tarjetas con relación de aspecto uniforme `4/3`, miniaturas superpuestas, badge `✓`, stepper flotante `− cantidad +` y botón `📝` con modal ligero para nota del producto.
- **Categorías de fondos, 10 marcos editoriales, precio habitual (oferta) y sincronización de precios en Maestro (`catalog-backgrounds.ts`, `catalog-editor-page`, `public-catalog-page`, `products-page`):**
  - Selector de categoría en **Fondo del catálogo** (4 temporadas con 3 fondos nuevos cada una, **Marcos editoriales** con 15 marcos incluidos los 10 nuevos de gastronomía, Texturas, Gastronomía y Belleza).
  - En `catalog-editor-page` (crear/editar y `+ Agregar existente`), checkbox **Mostrar como oferta (precio de comparación en este catálogo)** + **Precio habitual** con validación `> Precio de venta` y vista previa en vivo (`-X%` y ahorro); en `public-catalog-page`, renderizado semántico con `<s>` accesible (`aria-label`) y píldora `-X%`.
  - En `products-page`, cada catálogo vinculado se apila en su propia fila mostrando nombre arriba y precio + etiqueta **`Precio maestro`** o **`Precio propio`** debajo; en el modal de producto terminado, el check **Aplicar este precio de venta a todos los catálogos vinculados al guardar** inicia desmarcado (`false`), conserva por producto la preferencia guardada en `localStorage` y al desmarcarse despliega el desglose por catálogo con enlace directo.
- **Autocompletado, tabla paginada de productos y desplazamiento automático (`searchable-select`, `catalog-editor-page`, `products-page`):**
  - Nuevo componente reutilizable `SearchableSelectComponent` (`app-searchable-select`, lista acotada `max-height: 220px` con filtrado insensible a acentos/mayúsculas y navegación por teclado) integrado en `CatalogEditorPage` para **Categoría \*** y **Producto terminado** (`+ Agregar existente`, filtrando por nombre o SKU).
  - En `CatalogEditorPage`, al pulsar **Editar** (o `+ Crear producto nuevo`), `beginProduct` desplaza suavemente la vista al inicio de `#catalog-products-section`; la lista vertical se reemplazó por una tabla compacta (columnas **Imagen**, **Nombre**, **SKU**, **Descripción**, **Precio** y **Acciones**) con búsqueda, filtro por categoría y paginación de **10 productos por página**.
  - En `ProductsPage` (`Producto terminado`), agregada paginación de **10 productos por página** sincronizada con el buscador.
- **Configuración del Negocio y Métodos de entrega (`app-shell`, `business-page`, `public-catalog-page`, `help-catalog`):**
  - Renombrado **Datos del negocio** → **Configuración del Negocio** en menú lateral, encabezados, mensajes y Centro de Ayuda.
  - Nueva pestaña **📦 Métodos de entrega** en `BusinessPage` con 3 checks activos por defecto (`Entrega a domicilio`, `Recoger en el negocio`, `Consumo en el local`), validación de mínimo 1 habilitado y aviso informativo en `Configurar tarifas` cuando `Entrega a domicilio` está desactivado.
  - En `PublicCatalogPage` (Opción B), **Forma de entrega** muestra solo las opciones habilitadas: si solo hay 1 activa la preselecciona automáticamente; si hay 2 o 3 activas exige seleccionar una (`Selecciona una forma de entrega`) evitando mostrar dirección/mapa/envío si `Entrega a domicilio` está deshabilitado.
- **Cobro anticipado universal en Caja y Pedidos (`cashier-page`, `orders-page`):**
  - En `CashierPage`, `isOrderPayable` habilita el cobro en cualquier estado distinto de `Rejected` y `Canceled` para las 3 modalidades, mostrando el aviso contextual de inventario (*Cobro anticipado* vs *Inventario reservado*) indicando que el artículo se descontará del inventario hasta marcarse como `Entregado`.
  - En `OrdersPage`, el modal de aviso («permanecerá abierto hasta que se marque como Entregado») aparece para cualquier estado previo a `Entregado` en las 3 modalidades, y los pedidos ya cobrados en `PendingConfirmation` ocultan la acción `Rechazar` mostrando `Cancelar`.
  - Se reemplazaron alertas nativas y banners superiores de error en `OrdersPage` por modales centrados (`cancelConfirmModal` y `errorModal` mostrando el `detail` exacto del backend), y se migró `OrdersPage` a carga diferida (`loadComponent`) en `app.routes.ts`.
- **Entradas/retiros de efectivo y Arqueo ciego en Caja (`cashier-page`, `thermal-printer.ts`):**
  - Botones `+ Entrada` y `− Retiro` en sesión abierta con modal de captura (`Amount`, motivos predefinidos y nota obligatoria en `Otro`), tarjeta de **Movimientos de efectivo del turno** y fórmula en vivo (`Fondo + Cobros en efectivo + Entradas − Retiros`).
  - Modal de cierre en modo **Arqueo ciego** (oculta el esperado y la diferencia hasta confirmar el cierre, revelando después el desglose completo en un modal de resultado con acceso directo a **Imprimir Corte Z**, incluyendo entradas, retiros y movimientos en `printCashCut`).
