using CatalogosQR.Application.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class RegistrationController(
    IRegistrationService registration,
    IPasswordRecoveryService passwordRecovery) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("register")]
    [ProducesResponseType<RegisterResult>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RegisterResult>> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var result = await registration.RegisterAsync(request, cancellationToken);
        return Created($"/api/businesses/{result.TenantId}", result);
    }

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    [ProducesResponseType<ForgotPasswordResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ForgotPasswordResult>> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        var origin = Request.Headers.Origin.FirstOrDefault();
        var result = await passwordRecovery.RequestResetAsync(request, origin, cancellationToken);
        return Ok(result);
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    [ProducesResponseType<ResetPasswordResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ResetPasswordResult>> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var result = await passwordRecovery.ResetPasswordAsync(request, cancellationToken);
        return Ok(result);
    }
}
