using System.ComponentModel.DataAnnotations;
using CatalogosQR.Application.Entitlements;
using CatalogosQR.Application.Support;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Route("api/support")]
[Authorize]
public sealed class SupportController(
    ISupportAssistantService assistant,
    ITenantContext tenant,
    IEntitlementService entitlements) : ControllerBase
{
    private static readonly string[] ExpansionModules = ["ORDERS", "INVENTORY", "CASHIER", "DASHBOARD", "CUSTOMERS"];

    [HttpPost("ask")]
    public async Task<ActionResult<SupportAssistantResponse>> Ask([FromBody] AskSupportRequest request, CancellationToken ct)
    {
        var isOwner = tenant.IsTenantOwner || tenant.IsPlatformAdmin;
        var allowedModules = new List<string>();

        if (isOwner)
        {
            allowedModules.AddRange(["CATALOGS", "ORDERS", "INVENTORY", "CASHIER", "DASHBOARD", "CUSTOMERS"]);
        }
        else if (tenant.TenantId.HasValue)
        {
            if (tenant.HasModuleAccess("CATALOGS"))
                allowedModules.Add("CATALOGS");

            foreach (var code in ExpansionModules)
            {
                if (tenant.HasModuleAccess(code) && await entitlements.HasActiveModuleAsync(tenant.TenantId.Value, code, ct))
                    allowedModules.Add(code);
            }
        }

        var response = await assistant.AskAsync(request.Question, allowedModules, isOwner, ct, tenant.IsPlatformAdmin);
        return Ok(response);
    }
}

public sealed class AskSupportRequest
{
    [Required, MaxLength(600)]
    public string Question { get; init; } = string.Empty;
}
