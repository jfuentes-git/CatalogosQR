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
