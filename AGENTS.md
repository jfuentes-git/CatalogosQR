# Reglas permanentes del proyecto CatálogosQR

## Alcance y forma de trabajo
- Desarrollar la plataforma por módulos y etapas aprobadas; no generar la plataforma completa de una vez.
- Antes de iniciar una etapa posterior, presentar el resultado de la etapa actual y solicitar revisión.
- No inventar funcionalidades fuera de los requisitos acordados. Documentar supuestos y decisiones pendientes.
- Mantener separadas las capas Domain, Application, Infrastructure, API y Frontend, y los módulos comerciales acordados.
- Aplicar Clean Architecture: el dominio no depende de infraestructura ni de frameworks externos; las dependencias apuntan hacia el núcleo.

## Stack y calidad
- Stack objetivo: C#, ASP.NET Core .NET 10, Angular 20, SQL Server, Entity Framework Core, ASP.NET Core Identity y API REST.
- Diseñar la aplicación web responsiva y dejar preparada su evolución a PWA sin adelantar funcionalidades no aprobadas.
- Reservar `IChatClient` para una futura integración del agente de soporte; no incorporar proveedores externos sin aprobación.
- Ejecutar compilaciones y pruebas pertinentes para cada cambio de código. No instalar paquetes sin explicar su necesidad y alcance.

## Seguridad y SaaS
- Todo acceso a datos de negocio debe estar limitado por tenant en backend; nunca confiar en el tenant enviado por el cliente.
- No exponer ni consultar datos de un negocio desde el contexto de otro. Aplicar autorización también a lecturas, escrituras, exportaciones y procesos en segundo plano.
- No guardar secretos, credenciales ni datos de pago sensibles en el repositorio.
- Los precios, límites y parámetros comerciales deben ser configurables; no codificar importes como reglas de negocio.

## Documentación y cambios
- Actualizar la documentación de arquitectura y este archivo cuando cambien decisiones permanentes.
- Registrar decisiones relevantes, alternativas y consecuencias en documentos de arquitectura (ADR) cuando el proyecto tenga decisiones aprobadas.
- Implementar únicamente lo solicitado y aprobado por el usuario. El usuario puede aprobar expresamente varias etapas en una misma instrucción; respetar el orden y validar cada etapa antes de continuar.
- No aplicar migraciones automáticamente al iniciar producción; revisar scripts o bundles y desplegar con respaldo y ventana controlada.
