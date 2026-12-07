# CatálogosQR - Plataforma SaaS Multi-Tenant (Angular 20 y .NET 10)

## Descripción

**CatálogosQR** es una plataforma SaaS multi-tenant para la gestión de catálogos digitales, cartas QR, maestro de productos, materia prima, inventario, pedidos con tarifas de entrega, caja (POS), clientes, horarios de atención, analítica BI y asistente de soporte con RAG.

El repositorio está organizado bajo **Clean Architecture** y se compone de:

- **CatalogosQR.Web**: Cliente web responsivo desarrollado con **Angular 20** (standalone components, signals y CSS plano).
- **CatalogosQR.Api**: Backend API REST en **ASP.NET Core (.NET 10)** con documentación OpenAPI/Swagger.
- **CatalogosQR.Application**: Casos de uso, contratos, DTOs y abstracciones de aplicación.
- **CatalogosQR.Domain**: Entidades de dominio, reglas de negocio y enumeraciones (sin dependencias de infraestructura).
- **CatalogosQR.Infrastructure**: Persistencia con **Entity Framework Core + SQL Server** (incluyendo **Row-Level Security (RLS)** nativo), ASP.NET Core Identity, generación de códigos QR, correo SMTP y servicio de soporte RAG.
- **tests/**: Pruebas unitarias de dominio (`CatalogosQR.Domain.Tests`) e integración (`CatalogosQR.IntegrationTests`) con **xUnit**.

---

## Requisitos Previos

### Frontend (`CatalogosQR.Web`)
- **Node.js** (LTS recomendado, ej. `22.x`) y **npm**
- **Angular CLI**: `20.3.x`
- **Angular**: `20.3.x`

### Backend (`CatalogosQR.Api` / `CatalogosQR.slnx`)
- **.NET SDK**: `10.0`
- **SQL Server** o **SQL Server LocalDB** (`(localdb)\MSSQLLocalDB`)
- **Git**

---

## Estructura de la carpeta

```text
CatalogosQR/
│
├── CatalogosQR.slnx
├── AGENTS.md
├── docs/
│   ├── manual-usuario/                  # Guías operativas y base de conocimiento RAG
│   ├── backend-implementacion.md
│   ├── frontend-implementacion.md
│   └── modelo-datos-propuesta.md
│
├── src/
│   ├── CatalogosQR.Domain/              # Entidades y reglas de dominio
│   ├── CatalogosQR.Application/         # Contratos, DTOs e interfaces de servicios
│   ├── CatalogosQR.Infrastructure/      # EF Core, SQL Server RLS, migraciones, RAG, SMTP, QR
│   ├── CatalogosQR.Api/                 # API REST, controladores, políticas de autorización, Swagger
│   └── CatalogosQR.Web/                 # Cliente web Angular 20
│       ├── public/catalog-backgrounds/  # Fondos y marcos editoriales SVG
│       └── src/
│
└── tests/
    ├── CatalogosQR.Domain.Tests/        # Pruebas unitarias de dominio (xUnit)
    └── CatalogosQR.IntegrationTests/    # Pruebas de integración end-to-end (xUnit)
```

---

## Ejecución Local

### 1. Frontend (`CatalogosQR.Web`)

1. Abrir una terminal en la carpeta del cliente web:
   ```bash
   cd src/CatalogosQR.Web
   ```
2. Instalar dependencias:
   ```bash
   npm install
   ```
3. Ejecutar en modo desarrollo:
   ```bash
   npx ng serve --open
   ```
   La aplicación por defecto se expone en `http://localhost:4200`.

### 2. Backend (`CatalogosQR.Api`)

1. Abrir una terminal en la raíz del repositorio (donde se encuentra `CatalogosQR.slnx`) y restaurar dependencias:
   ```bash
   dotnet restore CatalogosQR.slnx
   ```
2. Aplicar migraciones a la base de datos local de desarrollo (verificar la cadena `DefaultConnection` en `appsettings.json` o `User Secrets`):
   ```bash
   dotnet ef database update --project src/CatalogosQR.Infrastructure --startup-project src/CatalogosQR.Api
   ```
3. Ejecutar la API:
   ```bash
   dotnet run --project src/CatalogosQR.Api --launch-profile http
   ```
   La API se expone por defecto en `http://localhost:5247` (según `src/CatalogosQR.Api/Properties/launchSettings.json`) y la documentación Swagger en `http://localhost:5247/swagger`.

### 3. Pruebas Unitarias y de Integración (`tests/`)

Desde la raíz del repositorio:

```bash
# Pruebas unitarias de dominio
dotnet test tests/CatalogosQR.Domain.Tests/CatalogosQR.Domain.Tests.csproj

# Pruebas de integración (requiere SQL Server / LocalDB disponible)
dotnet test tests/CatalogosQR.IntegrationTests/CatalogosQR.IntegrationTests.csproj
```

---

## Variables de Entorno y Configuración (Frontend y Backend)

### Backend (`src/CatalogosQR.Api/appsettings.json` y `.NET User Secrets`)
- **`ConnectionStrings:DefaultConnection`**: Cadena de conexión a SQL Server (`Server=(localdb)\\MSSQLLocalDB;Database=CatalogosQR;...`).
- **`Cors:AllowedOrigins`**: Orígenes permitidos para Angular (agregar `http://localhost:4200` en desarrollo local).
- **`PublicCatalogBaseUrl`**: URL base usada para generar enlaces públicos y códigos QR.
- **Secretos y credenciales sensibles**: **Nunca** guardar contraseñas SMTP, llaves de IA (`SupportAi`) ni credenciales de pago en el repositorio; configurarlos mediante `.NET User Secrets` o variables de entorno.

### Frontend (`src/CatalogosQR.Web/src/environments/environment.ts`)
- **`apiBaseUrl`**: URL de la API backend (por ejemplo `http://localhost:5247` en desarrollo local).
- **`publicCatalogBaseUrl`**: Dominio público para enlaces y QR (si se deja vacío `''`, usa `window.location.origin`).
- **`supportWhatsAppNumber`**: Número de WhatsApp de soporte técnico para escalamiento desde el Centro de Ayuda.

---

## Tecnologías

### Backend (`CatalogosQR.Api` / `Application` / `Domain` / `Infrastructure`)
- **.NET 10 / ASP.NET Core Web API**
- **Entity Framework Core** + **SQL Server**
- **SQL Server Row-Level Security (RLS)** (`[security].[TenantIsolationPolicy]` + `SESSION_CONTEXT`)
- **ASP.NET Core Identity** y **JWT Bearer** (autenticación, recuperación SMTP y políticas `TenantMember`, `RequireTenantOwner`, `RequireModuleAccess`, `PlatformAdmin`)
- **Swashbuckle / OpenAPI** (Swagger)
- **QRCoder** (generación de códigos QR vectoriales SVG / póster)
- **IChatClient** (asistente de soporte RAG sobre `docs/manual-usuario/`)
- **xUnit** (pruebas unitarias y de integración)

### Frontend (`CatalogosQR.Web`)
- **Angular 20** (Standalone Components, Signals, `@defer` lazy-loading)
- **CSS plano** responsivo (sin dependencias de preprocesadores)
- **HttpClient** con interceptor HTTP para token JWT y manejo de sesión
- **FormsModule** y **RouterModule** con guards por rol y módulo (`ownerGuard`, `moduleGuard`)
- **RxJS**
- **Leaflet / OpenStreetMap** (selección de ubicación y cálculo de distancia en entregas a domicilio)

---

## Notas de Seguridad y Arquitectura Multi-Tenant

- **Aislamiento multi-tenant en 3 capas**:
  1. Filtros globales por `TenantId` y guarda de escritura `EnforceTenantWriteIsolation` en `CatalogosQrDbContext`.
  2. Políticas de autorización en API (`TenantMember`, `RequireTenantOwner`, `RequireModuleAccess`, `PlatformAdmin`).
  3. **Row-Level Security (RLS)** nativo en SQL Server inyectado en cada apertura de conexión mediante `TenantSessionContextInterceptor`.
- El primer usuario que registra un negocio queda asignado como propietario (`OWNER`), pudiendo invitar colaboradores con roles y permisos granulares por módulo (`CATALOGS`, `ORDERS`, `INVENTORY`, `CASHIER`, `DASHBOARD`, `CUSTOMERS`).
- El frontend envía el token JWT en el encabezado `Authorization: Bearer <token>` mediante el interceptor HTTP y nunca concede permisos por cuenta propia; toda autorización y cuota de plan se valida en el servidor.

---

## Autor

**José Luis Fuentes Albarez**
