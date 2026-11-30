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

### Cómo deshabilitar (desactivar) o reactivar un usuario
1. Ve a **Menú → Equipo y roles → Miembros** y localiza al colaborador en la tabla.
2. Desmarca la casilla **Activo** (pasará a **Inactivo**). Por auditoría de pedidos, cobros, cortes e inventario, la cuenta no se elimina físicamente: se bloquea de inmediato su inicio de sesión y se libera su asiento.
3. Para reactivarlo más adelante, vuelve a marcar **Activo** (requiere un asiento libre en tu plan).
4. **Propietario actual:** no puedes desactivarte a ti mismo mientras seas `Administrador`; primero usa **Transferir admin** sobre otro miembro activo.

### Cómo cancelar una invitación, cambiar un rol o eliminar un rol personalizado
1. **Cancelar invitación:** en la sección **Invitaciones pendientes**, pulsa **Cancelar invitación** para revocar el enlace y liberar el asiento.
2. **Cambiar rol:** usa el selector desplegable de rol en la fila del miembro (se guarda al instante).
3. **Eliminar rol personalizado:** en **Roles y permisos**, pulsa **Eliminar** (solo disponible si el rol no tiene usuarios ni invitaciones asignadas; `Administrador` y `General` son inmutables).
4. **Transferir administración:** pulsa **Transferir admin** sobre un miembro activo y confirma el cambio.

## Preguntas frecuentes
- **¿Cómo deshabilito, doy de baja o elimino un usuario?** En **Menú → Equipo y roles → Miembros**, desmarca la casilla **Activo**. El usuario pasa a **Inactivo**, ya no puede iniciar sesión ni acceder al panel, y libera su asiento conservando el historial operativo.
