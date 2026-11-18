# Cat√°logosQR Web ‚Äî primera entrega

## Estructura

La aplicaci√≥n Angular 20 vive en `src/CatalogosQR.Web`. Usa componentes standalone, rutas, `HttpClient` y CSS plano. Cada componente mantiene TypeScript, template HTML y estilos CSS en archivos separados. El dise√±o es mobile first y los controles tienen foco de teclado visible.

## Ejecuci√≥n local

1. Ejecutar la API en Development en `http://localhost:5247`.
2. Desde `src/CatalogosQR.Web`, ejecutar `npm.cmd install` y `npm.cmd start` en PowerShell.
3. Abrir `http://localhost:4200`.

La URL de API se configura en `src/environments/environment.ts`. El API habilita el origen local `http://localhost:4200` en `appsettings.Development.json`. La misma configuraci√≥n Development apunta los QR a `http://localhost:4200/{slug}`; en despliegue hay que configurar `PublicCatalogBaseUrl` con el dominio HTTPS real.

## Rutas implementadas

- Sitio p√∫blico: inicio, c√≥mo funciona, demostraci√≥n visual, resumen del plan gratuito, registro, inicio de sesi√≥n, documentaci√≥n, preguntas frecuentes y soporte.
- Negocio: resumen, creaci√≥n y edici√≥n de cat√°logos, categor√≠as y productos; carga de im√°genes; publicaci√≥n; visualizaci√≥n y descarga del QR SVG; consulta p√∫blica por slug.
- Suscripciones: plan vigente, historial de suscripciones y registro de referencia de transferencia. El frontend deja claro que el env√≠o no activa Premium.
- Superadministrador: cola de transferencias pendientes y consulta/cambio de estado de suscripciones.

Las llamadas usan √∫nicamente rutas ya expuestas por la API. La autorizaci√≥n y el aislamiento tenant siguen siendo responsabilidad del backend. La consola administrativa detecta el permiso consultando la ruta protegida de transferencias pendientes.

## L√≠mites de integraci√≥n actuales

La API no ofrece actualmente datos de tarifa ni instrucciones bancarias, historial del pago para el negocio, lectura de cat√°logo de planes, edici√≥n del perfil del negocio, listado administrativo de clientes/negocios/todos los pagos, cambio manual de vencimiento o reactivaci√≥n manual. La interfaz informa estas limitaciones y no presenta dichas operaciones como disponibles. El backend valida las cuotas desde el plan en SQL Server; los textos de landing, FAQ, suscripci√≥n y editor consultan la API y muestran los l√≠mites vigentes.

La aplicaci√≥n incluye `public/manifest.webmanifest` como preparaci√≥n instalable. No tiene todav√≠a service worker, cach√© offline ni sincronizaci√≥n PWA.


## Personalizaci√≥n digital Premium

Implementada en el editor del cat√°logo: marca, tres estilos, tres tipograf√≠as locales, color principal, color de acento y logo JPEG/PNG/WebP hasta 5 MB. El panel se habilita cuando la API confirma Premium vigente y rol administrador. Free recibe la invitaci√≥n a Premium y mantiene el nombre del negocio centrado en su cat√°logo p√∫blico. La vista p√∫blica usa √∫nicamente el dise√±o que devuelve el backend mientras el entitlement siga activo. La landing destaca esta ventaja Premium. HTML, TypeScript y CSS permanecen separados.

El PDF impreso, compra inicial y capacidad acumulativa quedan pendientes del segundo prompt; no se presentan todav√≠a como funcionalidad disponible.
## L√≠mites del plan cargados desde la API

Landing y FAQ consultan `GET /api/plans/public`. Suscripci√≥n y editor consultan el `productLimit` entregado por `GET /api/subscriptions/current`. Los textos usan esos valores, con singular/plural, y muestran una explicaci√≥n neutral si el servicio no est√° disponible; el frontend no contiene l√≠mites alternativos. El editor muestra el total guardado y el m√°ximo vigente, conserva visibles productos existentes si baja la cuota y ofrece revisar Premium cuando ya no se pueden agregar productos.

La cuenta no se puede registrar sin SQL Server porque el alta completa se persiste de forma at√≥mica en la base de datos. No se guarda una cuenta provisional en el navegador ni se confirma un registro que el servidor no haya podido guardar. Al restablecer la conexi√≥n, las consultas vuelven a cargar el l√≠mite vigente desde SQL Server.

## Fondos Premium

La personalizaci√≥n muestra 30 fondos SVG locales en una galer√≠a de miniaturas y una opci√≥n para quitar el fondo. La selecci√≥n se guarda junto con la configuraci√≥n de dise√±o existente y se previsualiza antes de guardar. El cat√°logo p√∫blico aplica el fondo solo cuando el backend devuelve un dise√±o Premium activo; una capa independiente lo aten√∫a al 50 % y preserva legibilidad. Los recursos se mantienen en `public/catalog-backgrounds` y no dependen de servicios externos.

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

### ConfirmaciÛn de pedidos en el cat·logo p˙blico

En cada producto hay un control de carrito junto al botÛn ´+ª; su tooltip y etiqueta accesible indican ´Enviar pedidoª. Antes de registrar la solicitud, se presenta un di·logo con cantidades, precios unitarios, importes por producto y total para que el visitante confirme. Tras registrar correctamente el pedido, se ocultan los controles para agregar productos y enviar otra solicitud, mientras la carta sigue visible. El encabezado muestra ´Generar un nuevo pedidoª; esa acciÛn vuelve a consultar el cat·logo y reinicia el formulario para una solicitud nueva, sin modificar el pedido anterior. El botÛn que abre WhatsApp utiliza el verde de la marca. El contrato de API, el estado inicial del pedido y el flujo de mensaje alternativo permanecen iguales.

El encabezado de la carta p˙blica incluye ´Salir del cat·logoª, que navega al inicio p˙blico mediante Angular Router. Es independiente de las acciones del pedido: el botÛn para generar un nuevo pedido y el acceso al carrito conservan su comportamiento.

Al abrir ´Vista previaª desde el editor, la navegaciÛn incluye el ID del cat·logo como estado del Router. ´Salir del cat·logoª valida ese estado como GUID y regresa a `/app/catalogs/{id}`; si no hay estado v·lido (por ejemplo, al entrar desde QR o enlace compartido), vuelve al inicio p˙blico. Esta preferencia de navegaciÛn no concede acceso: el guard protege `/app` y el backend conserva su autorizaciÛn y aislamiento.

### Listado y detalle de pedidos

La bandeja del negocio presenta primero un listado resumido con folio, cliente, fecha, modalidad de entrega, total y estado. El estado combina texto y color para distinguir pedidos pendientes, aceptados, en preparaciÛn, listos, entregados, rechazados y cancelados. Seleccionar una fila abre el detalle del pedido con los datos y acciones existentes; desde ahÌ se puede volver al listado. Las notificaciones de pedidos nuevos abren directamente el detalle correspondiente y se marcan como leÌdas. Se mantienen la actualizaciÛn periÛdica, el refresco manual, la configuraciÛn de WhatsApp y las reglas actuales de cambios de estado e inventario.

### MÈtodos de pago automatizados
La pantalla de suscripciÛn muestra transferencia bancaria, tarjeta Mercado Pago y OXXO. Tarjeta y OXXO consumen /api/payments/mercadopago/checkout y redirigen al checkoutUrl; la activaciÛn depende exclusivamente del webhook validado y del estado aprobado.
