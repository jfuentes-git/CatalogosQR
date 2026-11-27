# Invitaciones de equipo y membresía única

## Regla de negocio

Una cuenta de Identity solo puede tener una membresía activa en `TenantUsers`. Las membresías históricas inactivas se conservan.

Al crear una invitación, el backend normaliza el correo y consulta sus membresías activas:

- Si pertenece a otro negocio, la operación se rechaza de inmediato.
- Si ya pertenece al negocio actual, se informa que ya es miembro.
- Si está registrado pero no tiene membresía activa, la invitación aparece en su panel.
- Si no está registrado, se comparte el enlace de un solo uso para crear la cuenta.

La aceptación y el rechazo vuelven a validar correo, vigencia, cupo, estado y tenant en backend. No se envían correos externos.

## API

- `POST /api/tenant/invitations`
- `GET /api/tenant/invitations/pending`
- `POST /api/tenant/invitations/pending/{invitationId}/accept`
- `POST /api/tenant/invitations/pending/{invitationId}/reject`
- `POST /api/tenant/invitations/accept` para enlaces de cuentas nuevas.

## Persistencia y migración

`EnforceSingleActiveTenantMembership` agrega `RejectedAtUtc` y un índice único filtrado en `TenantUsers(UserId) WHERE Status = 1`. Antes de crear el índice verifica duplicados activos y detiene la migración sin mover, borrar ni reasignar información.

La migración debe revisarse y aplicarse mediante el proceso controlado de despliegue; no se ejecuta automáticamente en producción.

## Gestión de equipo, roles por módulo (RBAC) y perfil (noviembre de 2026)

- **Roles de sistema inmutables (`DomainRoles`)**: `OWNER` (**Administrador**, acceso total + pantallas administrativas) y `MEMBER` (**General**, acceso a los 4 módulos operativos activos del negocio sin acceso administrativo).
- **Roles personalizados por tenant**: El `OWNER` puede crear, editar, eliminar o generar roles sugeridos (*Cajero*, *Cocinero*, *Mesero*, *Control*, *Almacén*) asignando checkboxes por módulo (`CATALOGS`, `ORDERS`, `INVENTORY`, `CASHIER`) en `RolePermissions`. No se permite eliminar un rol con usuarios o invitaciones pendientes asociadas.
- **Autorización efectiva**: Un miembro accede a un módulo solo si el negocio lo tiene activo en su plan **y** su rol tiene el permiso correspondiente; el backend lo exige mediante `[RequireModuleAccess(...)]` y restringe facturación, suscripciones, expansiones, equipo, roles y edición de datos del negocio con `[RequireTenantOwner]`.
- **Desactivación y transferencia de administración**: No se puede desactivar al `OWNER` actual sin transferir primero la administración a otro miembro activo (`POST /api/team/transfer-ownership`, intercambio atómico `OWNER` ↔ `General`). Un usuario desactivado (`Status = 0` sin membresía activa ni invitación pendiente) recibe `403 Forbidden` al intentar iniciar sesión.
- **Invitación con rol y cupo**: `POST /api/tenant/invitations` acepta `roleId` opcional (por defecto `General`). Reactivar o invitar valida el cupo (`activos + pendientes < UserLimit`).
- **Perfil (`/api/profile`)**: Permite a cada usuario actualizar `DisplayName`, `PhoneNumber`, `JobTitle` y cambiar contraseña (`POST /api/profile/change-password`), manteniendo el correo de inicio de sesión como solo lectura.
- **Migración**: `20261125040539_AddUserJobTitleAndRoleModulePermissions` (revisión y despliegue controlado).
