# Planes, pagos en MXN y periodos de gracia

**Estado:** implementación generada; migraciones pendientes de aplicación controlada en cada ambiente.

## Planes y límites

Los valores comerciales residen en `SubscriptionPlans`, no en las reglas de negocio. La semilla actual publica:

| Plan | Precio mensual | Catálogos | Categorías por catálogo | Productos por catálogo | Usuarios | Módulos disponibles |
|---|---:|---:|---:|---:|---:|---|
| Free | $0 | 1 | 1 | 5 | 1 | — |
| Estándar | $10 USD, IVA incluido | 1 | 10 | 100 | 1 | Pedidos |
| Profesional | $15 USD, IVA incluido | 3 | 20 | 300 | 5 | Pedidos, Inventario |
| Premium v2 | $25 USD, IVA incluido | Ilimitado | Ilimitado | Ilimitado | 10 | Pedidos, Inventario |

Los límites negativos representan ilimitado. `PlanModules` define disponibilidad comercial; `TenantModuleSubscriptions` conserva la selección habilitada por negocio. El cliente puede dejar apagado un módulo aunque esté disponible en el plan.

La fila Premium v1 anterior se conserva y deja de publicarse para nuevas compras. Así no se reescriben los términos históricos de suscripciones existentes.

## Tipo de cambio y cobro manual

Los precios se muestran en USD en la landing y en la pantalla de suscripción. La transferencia se cotiza en MXN; la pantalla destaca el total MXN y muestra debajo el equivalente USD y la tasa/fecha usada. El cliente registra referencia y fecha. El pago sigue sujeto a revisión manual y no activa un plan automáticamente.

El backend utiliza [Frankfurter](https://frankfurter.dev/) para USD/MXN. La API es gratuita y no requiere clave; publica tasas de referencia mid-market, no una cotización bancaria en tiempo real. La tasa se revisa al cargar la landing, la pantalla de suscripción y, como actualización no bloqueante, al entrar al panel después del login. Se renueva si la observación guardada supera 24 horas. Se conserva en `ExchangeRates`; ante falla del proveedor, se usa la última tasa y se marca como desactualizada. Sin observación previa válida no se crea una cotización. Un fallo del proveedor no impide iniciar sesión ni usar el panel.

Cada `Payment` conserva el importe MXN, `AmountUsdSnapshot`, `ExchangeRateSnapshot`, `ExchangeRateDateSnapshot`, `TargetPlanCode` y `SelectedModules`. La API vuelve a calcular el monto con la tasa guardada y rechaza una diferencia mayor a $0.01 MXN. Una tasa posterior no modifica un pago ya reportado.

Rutas principales:

- `GET /api/plans/public`: planes y límites públicos.
- `GET /api/plans/public/exchange-rate/usd-mxn`: tasa guardada/actualizada.
- `POST /api/payments/bank-transfers`: selección de plan, módulos, monto cotizado, referencia y fecha.
- `GET /api/payments/admin/pending` y `POST /api/payments/admin/{paymentId}/review`: revisión y aprobación manual.

Una sola transferencia puede estar pendiente por tenant. La aprobación activa o renueva el plan y aplica únicamente los módulos seleccionados y permitidos. No se instaló un proveedor de pagos ni una dependencia externa de conversión.

## Gracia y degradación

La gracia base (`Subscriptions:GracePeriodDays`) es de 5 días calendario después del vencimiento. Una única extensión de 3 días por vencimiento se concede solo cuando la referencia se envía durante el día 4 o 5. Referencias de los días 1–3 no añaden tiempo. Con extensión, el límite pasa al final del día 8. El proceso hospedado y el servicio de entitlements utilizan la misma fecha.

Al acabar el plazo sin aprobación, el tenant vuelve a Free y se bloquean módulos y personalización avanzada. Todos los usuarios actuales siguen autenticándose y acceden a lo permitido por Free. Se conservan cuentas, productos, pedidos, inventario e historial. El límite de asientos Free se aplica a nuevas invitaciones/altas, no desactiva a miembros preexistentes.

## Invitaciones de usuarios

`POST /api/tenant/invitations` crea un enlace de un uso, con vencimiento de 7 días. Solo el propietario puede generarlo. Se guarda el hash del token, no el token en texto claro, y no se envía correo: el dueño comparte el enlace.

- `POST /api/tenant/invitations/accept`: crea una cuenta nueva y une la cuenta al tenant.
- `POST /api/tenant/invitations/accept-existing`: une una cuenta autenticada si el correo coincide con el destinatario.

La creación reserva cupos con miembros e invitaciones vigentes. La aceptación vuelve a validar límite, correo, expiración y uso del token. Las invitaciones no permiten elegir `TenantId` desde el cliente; el tenant sale del token de invitación guardado.

## PDF

Estándar, Profesional y Premium tienen la opción «Imprimir o guardar PDF». Usa el catálogo público, estilos de impresión Carta y los productos/identidad que la API devuelve. El navegador abre su diálogo nativo para imprimir o guardar como PDF; no se incorpora una biblioteca generadora de PDF en servidor. Free no muestra esta opción normalmente. Al degradar una suscripción pagada a Free, se conserva la opción de imprimir el catálogo existente; no se permite ampliar contenido en Free.

## Cambios de esquema

Migraciones generadas (pendientes de aplicación en la base local y productiva):

- `20261112001042_PlansPricingAndExchangeRates`: `UserLimit`, `PlanModules`, `ExchangeRates`, snapshots de conversión en `Payments` y marcas de extensión de gracia.
- `20261112003803_TenantInvitations`: `TenantInvitations` y rol de miembro.
- `20261112005442_ScheduledPlanChanges`: datos del plan y módulos aprobados para aplicar al inicio del próximo periodo.
- `20261112015554_LegacyPremiumModuleEntitlements`: disponibilidad de Pedidos e Inventario para el plan Premium v1 heredado, respetando si el negocio ya los tenía activados.

Si un pago de renovación o cambio de plan se aprueba antes de que termine el periodo vigente, se conserva ese plan hasta su fecha de vencimiento. El nuevo plan y los módulos seleccionados quedan programados y `SubscriptionExpiryHostedService` los aplica en el siguiente ciclo, sin acortar beneficios ya pagados. La revisión del servicio ocurre cada 15 minutos; los entitlements usan las fechas del plan programado para decidir acceso en su frontera temporal.

No se deben aplicar automáticamente en producción. Revisar SQL/bundle, respaldar y aplicar en una ventana controlada.

## Frontend

- La landing muestra los planes consultados a la API en USD y límites vigentes.
- La pantalla de suscripción permite elegir plan/módulos y muestra cotización MXN/USD, referencia bancaria y estado de revisión.
- El shell del negocio anuncia la gracia y los días restantes a todos los miembros.
- `/app/team` permite generar/copiar invitaciones; `/accept-invitation` permite aceptarlas.
- El catálogo presenta impresión PDF solo cuando `canPrintPdf` lo entrega la API y aplica CSS de impresión.
- La impresión abre una pestaña independiente con una copia del catálogo ya cargado, evitando volver a solicitar sus datos a la API. Las imágenes se fuerzan a carga inmediata y se espera su carga/decodificación, con un reintento para imágenes que fallen temporalmente, antes de abrir el diálogo de impresión. Si alguna no responde, la pestaña informa cuántas faltaron y permite imprimir el resto.
- Las tarjetas de planes muestran sus límites y beneficios en una columna vertical, con altura natural según la cantidad de características y detalle adicional de PDF, módulos y personalización Premium.
- La migración `LegacyPremiumModuleEntitlements` incluye disponibilidad de `ORDERS` e `INVENTORY` para Premium v1 heredado. Esto conserva los módulos que cada negocio ya tenía activados; Free sigue sin acceso y Estándar/Profesional conservan su matriz de módulos.

Templates, TypeScript y CSS se mantienen separados.

## Validación ejecutada

- `dotnet build CatalogosQR.slnx --no-restore`: correcto, 0 advertencias y 0 errores.
- `dotnet test CatalogosQR.slnx --no-restore`: correcto; 2 pruebas de dominio y 17 de integración.
- `npm.cmd exec -- tsc --noEmit -p tsconfig.app.json`: correcto.
- `npm.cmd exec -- ngc -p tsconfig.app.json --noEmit`: correcto.
- `npm.cmd run build`: bloqueado por el sandbox al intentar leer `../../../../..` fuera del workspace, por lo que esbuild tampoco pudo resolver CSS, `main.ts`, `zone.js` ni `styles.css`. Ejecutar en un entorno donde el workspace padre sea accesible. TypeScript y el compilador de templates sí pasaron.
