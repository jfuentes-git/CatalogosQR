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
dotnet ef database update --project src/CatalogosQR.Infrastructure/CatalogosQR.Infrastructure.csproj --startup-project src/CatalogosQR.Api/CatalogosQR.Api.csproj
dotnet run --project src/CatalogosQR.Api/CatalogosQR.Api.csproj
dotnet test CatalogosQR.slnx
```

Swagger UI está disponible en `/swagger` en entorno Development. Las migraciones no se aplican automáticamente al iniciar la API; para producción, generar/revisar script o bundle y desplegar con respaldo.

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
- Los límites salen del plan guardado en SQL Server mediante `IEntitlementService`: el plan Free inicial se configura con 1 catálogo, 1 categoría y 3 productos; Premium se configura en filas del plan. Las altas de catálogo/categoría/producto verifican las cuotas en backend dentro de transacción serializable.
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

- Migraciones EF Core actuales: `InitialCore`, `PremiumPlanMonthlyPeriod` y `FixPlanSeedEffectiveDates`.
- La prueba SQL Server genera el DDL desde el provider para revisar tablas/índices/check constraints sin necesitar servidor local. Las pruebas HTTP usan EF InMemory y cubren alta, aislamiento entre tenants, cuotas, acceso público/QR y aprobación de transferencias.
- Para validar locking, FK/check constraints y comportamiento de migración en el motor real, correr el script contra una instancia SQL Server objetivo antes de publicar.

## Pendientes fuera de este alcance

No están implementados: Angular, despliegue productivo, correo de confirmación, administración web de planes, pasarela de pagos/webhooks, carga a blob storage, entidades de inventario/pedidos/soporte y emisión/cancelación PAC. Las tablas/funciones respectivas no deben considerarse incluidas por este backend inicial.
