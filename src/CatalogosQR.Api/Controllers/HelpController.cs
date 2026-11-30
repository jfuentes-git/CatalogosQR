using CatalogosQR.Application.Entitlements;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Route("api/help")]
public sealed class HelpController(
    ITenantContext tenant,
    IEntitlementService entitlements) : ControllerBase
{
    private static readonly string[] PublicArticleIds =
    [
        "cuenta-y-acceso",
        "catalogos-y-productos",
        "productos-y-categorias",
        "pedidos-y-catalogo-publico",
        "planes-pagos-y-gracia"
    ];

    private static readonly (string ArticleId, string ModuleCode)[] ModuleArticles =
    [
        ("catalogos-y-productos", "CATALOGS"),
        ("productos-y-categorias", "CATALOGS"),
        ("pedidos-y-catalogo-publico", "ORDERS"),
        ("inventario", "INVENTORY"),
        ("caja-y-tickets", "CASHIER"),
        ("dashboard-bi", "DASHBOARD"),
        ("clientes", "CUSTOMERS")
    ];

    private static readonly string[] OwnerArticleIds =
    [
        "equipo-y-roles",
        "planes-pagos-y-gracia",
        "datos-del-negocio-y-expansiones"
    ];

    private static readonly HelpAdminArticleDto[] RestrictedAdminArticles =
    [
        new(
            Id: "administracion-plataforma",
            Order: "10",
            ModuleLabel: "Administración de plataforma",
            Title: "Consola de Superadministrador: transferencias, suscripciones y soporte interno",
            Summary: "Procedimientos internos para validar transferencias bancarias, gestionar suscripciones de negocios y habilitar expansiones premium.",
            PlanBadge: "Solo Superadministrador",
            Visibility: "admin",
            Route: "/admin/payments",
            RouteLabel: "Ir a Consola administrativa",
            Keywords: ["superadmin", "transferencias", "aprobar", "rechazar", "suscripciones", "suspender", "habilitar", "reactivar", "quitar suspension", "cancelar", "marcar vencida", "vencida", "expansiones", "soporte", "diagnostico"],
            Rules:
            [
                "El acceso a la consola /admin y a esta guía está protegido en backend por la política PlatformAdmin (claim platform_admin = true).",
                "La activación de planes pagados nuevos o vencidos mediante transferencia bancaria siempre requiere validación y aprobación administrativa; nunca se activa por el solo envío de la referencia.",
                "Suspender es temporal y reversible: mientras la fecha de vencimiento (CurrentPeriodEndUtc) siga vigente, el botón cambia a «Habilitar» para restaurar el plan y fechas originales sin nuevo pago.",
                "Cancelar y Marcar vencida son cierres definitivos e irreversibles: el negocio regresa a funciones Gratis sin borrar datos ni usuarios (productos excedentes en solo lectura y módulos avanzados bloqueados) y requerirá un nuevo pago verificado para volver a un plan pagado. Marcar vencida conserva la excepción de PDF del catálogo existente; Cancelar no.",
                "Todos los cambios quedan registrados en SubscriptionHistory con usuario actor, motivo y fecha UTC. Nunca se borran datos ni se expone información entre tenants (reforzado con SQL Server RLS y guarda de escritura en DbContext)."
            ],
            Steps:
            [
                new(
                    "Revisión y aprobación de transferencias bancarias",
                    [
                        "Ingresa a «Consola administrativa → Transferencias» (/admin/payments).",
                        "Verifica el monto en MXN, la referencia de rastreo y el plan/módulos solicitados contra el comprobante bancario.",
                        "Captura una nota interna opcional y pulsa «Aprobar» para activar o renovar el plan, o «Rechazar» indicando el motivo."
                    ]),
                new(
                    "Gestión de suscripciones, clientes y expansiones premium",
                    [
                        "En «Consola administrativa → Suscripciones» (/admin/subscriptions) consulta el plan y vigencia de cada negocio: usa «Suspender» para pausar temporalmente, «Habilitar» para quitar la suspensión de un plan vigente, o «Cancelar» / «Marcar vencida» para cerrar definitivamente la suscripción.",
                        "En «Consola administrativa → Clientes» (/admin/customers) consulta el listado de administradores (OWNER) por negocio y haz clic en cualquier fila para expandir o contraer sus usuarios adjuntos.",
                        "En «Consola administrativa → Expansiones premium» (/admin/modules) verifica el plan vigente del negocio antes de activar o suspender un módulo."
                    ])
            ],
            Faqs:
            [
                new(
                    "¿Qué pasa si cancelo una suscripción?",
                    "La suscripción se cierra definitivamente (estado Cancelada, irreversible) sin borrar cuentas ni datos. El negocio regresa de inmediato a funciones Gratis sin periodo de gracia: se bloquean módulos avanzados, los productos que superen la cuota Gratis pasan a solo lectura y no aplica la excepción de PDF. Para volver a un plan pagado, el propietario deberá realizar un nuevo pago verificado."),
                new(
                    "¿Cuál es la diferencia entre Suspender, Cancelar y Marcar vencida?",
                    "Suspender es temporal y reversible con el botón «Habilitar» mientras el periodo siga vigente. Cancelar y Marcar vencida son cierres definitivos que requieren un nuevo pago para reactivar un plan pagado; además, Marcar vencida conserva la excepción de imprimir el catálogo existente en PDF en Gratis, mientras que Cancelar no."),
                new(
                    "¿Cómo quito la suspensión de un plan vigente?",
                    "Ve a «Consola administrativa → Suscripciones» (/admin/subscriptions). En las suscripciones con estado Suspendida el botón Suspender cambia automáticamente a «Habilitar»; al confirmar, la suscripción vuelve a Activa conservando su plan y fecha de vencimiento originales (si el periodo ya venció, el sistema solicita un nuevo pago verificado)."),
                new(
                    "¿Por qué no aparece habilitado el botón Activar en Expansiones premium?",
                    "La consola deshabilita la activación cuando el negocio está en plan Gratis o tiene un plan vencido; el backend valida adicionalmente que el plan vigente incluya ese módulo."),
                new(
                    "¿Qué ocurre si un negocio vencido envía una referencia de transferencia en el día 4 o 5 de gracia?",
                    "El sistema concede automáticamente una única extensión de 3 días adicionales para permitir la validación administrativa sin interrumpir la operación del negocio.")
            ])
    ];

    [HttpGet("access")]
    [AllowAnonymous]
    public async Task<ActionResult<HelpAccessProfileDto>> GetAccessProfile(CancellationToken ct)
    {
        var isAuthenticated = User.Identity?.IsAuthenticated == true && tenant.UserId.HasValue;
        var isPlatformAdmin = isAuthenticated && tenant.IsPlatformAdmin;
        var isOwner = isAuthenticated && (tenant.IsTenantOwner || isPlatformAdmin);

        var allowed = await ComputeAllowedArticleIdsAsync(isAuthenticated, isOwner, isPlatformAdmin, ct);

        return Ok(new HelpAccessProfileDto(
            IsAuthenticated: isAuthenticated,
            IsOwner: isOwner,
            IsPlatformAdmin: isPlatformAdmin,
            AllowedArticleIds: allowed.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            AdminArticles: isPlatformAdmin ? RestrictedAdminArticles : []));
    }

    [HttpGet("admin-articles")]
    [Authorize(Policy = "PlatformAdmin")]
    public ActionResult<IReadOnlyList<HelpAdminArticleDto>> GetAdminArticles()
    {
        return Ok(RestrictedAdminArticles);
    }

    [HttpGet("articles/{articleId}/access")]
    [AllowAnonymous]
    public async Task<IActionResult> CheckArticleAccess(string articleId, CancellationToken ct)
    {
        var normalized = (articleId ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalized))
            return NotFound();

        var isAuthenticated = User.Identity?.IsAuthenticated == true && tenant.UserId.HasValue;
        var isPlatformAdmin = isAuthenticated && tenant.IsPlatformAdmin;
        var isOwner = isAuthenticated && (tenant.IsTenantOwner || isPlatformAdmin);

        var allowed = await ComputeAllowedArticleIdsAsync(isAuthenticated, isOwner, isPlatformAdmin, ct);
        if (allowed.Contains(normalized))
            return Ok(new { articleId = normalized, allowed = true });

        var knownIds = PublicArticleIds
            .Concat(ModuleArticles.Select(x => x.ArticleId))
            .Concat(OwnerArticleIds)
            .Concat(RestrictedAdminArticles.Select(x => x.Id))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (!knownIds.Contains(normalized))
            return NotFound(new { title = "Artículo no encontrado", detail = "La guía solicitada no existe." });

        if (!isAuthenticated)
            return Unauthorized(new { title = "Autenticación requerida", detail = "Inicia sesión para consultar esta documentación." });

        return StatusCode(StatusCodes.Status403Forbidden, new
        {
            title = "Acceso restringido",
            detail = "Tu rol o plan actual no tiene permiso para consultar esta guía."
        });
    }

    private async Task<HashSet<string>> ComputeAllowedArticleIdsAsync(
        bool isAuthenticated,
        bool isOwner,
        bool isPlatformAdmin,
        CancellationToken ct)
    {
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!isAuthenticated)
        {
            foreach (var id in PublicArticleIds) allowed.Add(id);
            return allowed;
        }

        allowed.Add("cuenta-y-acceso");

        if (isOwner)
        {
            foreach (var id in PublicArticleIds) allowed.Add(id);
            foreach (var (articleId, _) in ModuleArticles) allowed.Add(articleId);
            foreach (var id in OwnerArticleIds) allowed.Add(id);
        }
        else if (tenant.TenantId.HasValue)
        {
            foreach (var (articleId, moduleCode) in ModuleArticles)
            {
                if (!tenant.HasModuleAccess(moduleCode)) continue;
                if (moduleCode == "CATALOGS" || await entitlements.HasActiveModuleAsync(tenant.TenantId.Value, moduleCode, ct))
                    allowed.Add(articleId);
            }
        }

        if (isPlatformAdmin)
        {
            foreach (var adminArticle in RestrictedAdminArticles)
                allowed.Add(adminArticle.Id);
        }

        return allowed;
    }
}

public sealed record HelpStepGroupDto(string Heading, string[] Items);
public sealed record HelpFaqDto(string Question, string Answer);

public sealed record HelpAdminArticleDto(
    string Id,
    string Order,
    string ModuleLabel,
    string Title,
    string Summary,
    string PlanBadge,
    string Visibility,
    string? Route,
    string? RouteLabel,
    string[] Keywords,
    string[] Rules,
    HelpStepGroupDto[] Steps,
    HelpFaqDto[] Faqs);

public sealed record HelpAccessProfileDto(
    bool IsAuthenticated,
    bool IsOwner,
    bool IsPlatformAdmin,
    string[] AllowedArticleIds,
    HelpAdminArticleDto[] AdminArticles);
