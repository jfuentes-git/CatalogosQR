using CatalogosQR.Api.Security;
using CatalogosQR.Application.Customers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Authorize(Policy = "TenantMember")]
[RequireModuleAccess("CUSTOMERS")]
[Route("api/customers")]
public sealed class CustomersController(ICustomerService customers) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CustomersOverviewResponse>> GetOverview(
        [FromQuery] string? search,
        [FromQuery] string? status,
        CancellationToken ct) => Ok(await customers.GetOverviewAsync(search, status, ct));

    [HttpPost]
    public async Task<ActionResult<CustomerSummary>> Create([FromBody] SaveCustomerRequest request, CancellationToken ct)
        => Ok(await customers.CreateAsync(request, ct));

    [HttpPut("{customerId:guid}")]
    public async Task<ActionResult<CustomerSummary>> Update(Guid customerId, [FromBody] SaveCustomerRequest request, CancellationToken ct)
        => Ok(await customers.UpdateAsync(customerId, request, ct));

    [HttpPut("{customerId:guid}/status")]
    public async Task<ActionResult<CustomerSummary>> SetStatus(Guid customerId, [FromBody] SetCustomerStatusRequest request, CancellationToken ct)
        => Ok(await customers.SetStatusAsync(customerId, request.IsActive, ct));
}
