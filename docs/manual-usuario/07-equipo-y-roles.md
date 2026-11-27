# 07. Equipo, invitaciones y roles

- **Audiencia:** Exclusivo Propietario / Administrador (`OWNER`).
- **Planes donde aplica:** Gestión visible para `OWNER`; múltiples asientos en `PROFESSIONAL` (hasta 5 usuarios) y `PREMIUM` (hasta 10 usuarios). `FREE` y `STANDARD` incluyen 1 usuario.
- **Ubicación:** **Menú → Equipo y roles**.

## Reglas de negocio clave
- Solo el propietario (`OWNER`) puede invitar miembros, cambiar roles, desactivar usuarios, crear roles personalizados o transferir la propiedad.
- **Límite de asientos:** suma usuarios activos + invitaciones pendientes vigentes. Al bajar a `FREE` no se expulsan miembros existentes, pero se bloquean nuevas invitaciones o reactivaciones que excedan el cupo.
- **Roles de sistema (inmutables):** `Administrador` (`OWNER`) y `General` (`MEMBER`).
- **Roles personalizados:** el propietario puede crear roles a la medida (o generar los sugeridos: *Cajero*, *Cocinero*, *Mesero*, *Control*, *Almacén*) asignando permisos granulares sobre `CATALOGS`, `ORDERS`, `INVENTORY`, `CASHIER` y `DASHBOARD`.
- No se puede eliminar un rol que tenga usuarios o invitaciones asignadas.
- **Desactivación y transferencia:** no se puede desactivar al `OWNER` actual. Para hacerlo, primero debe **transferir la propiedad** a otro miembro activo (intercambio atómico `OWNER` ↔ `General`).
- Las invitaciones se generan como enlace de **un solo uso** (vigencia de 7 días; no se envía correo externo automáticamente, el propietario comparte el enlace).

## Paso a paso

### Cómo invitar a un colaborador
1. Ve a **Menú → Equipo y roles → Miembros**.
2. Pulsa **Invitar miembro**, captura su correo y elige el rol que tendrá.
3. Copia el enlace generado y compártelo directamente con esa persona.

### Cómo crear roles personalizados con permisos por módulo
1. Ve a **Menú → Equipo y roles → Roles y permisos**.
2. Pulsa **Crear rol** (o **Cargar roles sugeridos**), define el nombre y marca únicamente los módulos a los que podrá acceder (por ejemplo, solo `Pedidos` para cocina).

### Cómo desactivar a un miembro o transferir la propiedad
1. En la tabla de miembros, usa el botón de estado para activar o desactivar el acceso de un colaborador.
2. Para cambiar de propietario, usa **Transferir propiedad** sobre un miembro activo y confirma el cambio.
