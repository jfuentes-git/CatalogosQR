# Manual de Usuario y Reglas de Negocio — CatálogosQR

Esta documentación es la fuente oficial ordenada por módulos para usuarios finales y sirve además como base de conocimiento estructurada para el Centro de Ayuda (`/docs`, `/faq`, `/support`) y una futura integración de agente con RAG (`IChatClient`).

## Segmentación por perfil y permisos

El Centro de Ayuda muestra únicamente los módulos correspondientes al rol y permisos de quien consulta:

| # | Módulo / Guía | Audiencia / Permiso requerido | Planes donde aplica | Ubicación en el menú |
| :--- | :--- | :--- | :--- | :--- |
| 01 | [Cuenta, acceso y perfil](01-cuenta-y-acceso.md) | Todos los usuarios (público, miembro y propietario) | Todos | Inicio → Iniciar sesión / Menú → Mi perfil |
| 02 | [Catálogos, productos y diseño](02-catalogos-y-productos.md) | Permiso Catálogos (y lectura pública) | Todos (`Gratis` en adelante) | Menú → Catálogos |
| 03 | [Pedidos y catálogo público](03-pedidos-y-catalogo-publico.md) | Permiso Pedidos (y compradores) | Estándar, Profesional, Premium | Menú → Pedidos |
| 04 | [Inventario y control de stock](04-inventario.md) | Permiso Inventario | Profesional, Premium | Menú → Inventario |
| 05 | [Caja, cobros y corte del día](05-caja-y-tickets.md) | Permiso Caja | Profesional, Premium | Menú → Caja |
| 06 | [Dashboard BI](06-dashboard-bi.md) | Permiso Dashboard BI | Profesional, Premium | Menú → Dashboard BI |
| 07 | [Equipo, invitaciones y roles](07-equipo-y-roles.md) | Exclusivo Administrador (Propietario) | Profesional (5), Premium (10) | Menú → Equipo y roles |
| 08 | [Planes, pagos y periodo de gracia](08-planes-pagos-y-gracia.md) | Exclusivo Administrador (Propietario) / Visitantes | Todos | Menú → Suscripción y pagos / Historial de pagos |
| 09 | [Datos del negocio y expansiones](09-datos-del-negocio-y-expansiones.md) | Exclusivo Administrador (Propietario) | Todos | Menú → Datos del negocio / Expansiones |
| 10 | [Clientes del negocio](10-clientes.md) | Permiso Clientes (`Administrador`, `General`, `Ventas`) | Todos (10 / 200 / 400 / ilim.) | Menú → Clientes |

> **Regla de visibilidad:** Un usuario operativo (por ejemplo, personal de cocina con permiso solo de `ORDERS` o un cajero con permiso solo de `CASHIER`) no verá documentación administrativa de invitaciones, pagos ni módulos que no tenga habilitados.
