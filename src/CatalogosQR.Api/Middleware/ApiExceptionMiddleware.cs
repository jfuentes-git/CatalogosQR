using CatalogosQR.Infrastructure.Identity;
using CatalogosQR.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace CatalogosQR.Api.Middleware;

public sealed class ApiExceptionMiddleware(RequestDelegate next, ILogger<ApiExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try 
        {    
            await next(context); 
        }
        catch (IdentityValidationException ex)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(new ValidationProblemDetails(
                new Dictionary<string, string[]> { ["identity"] = ex.Errors.ToArray() })
            { Status = StatusCodes.Status400BadRequest, Title = "No se pudo crear la cuenta." });
        }
        catch (KeyNotFoundException ex)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = 404, Title = "Recurso no encontrado", Detail = ex.Message });
        }
        catch (UnauthorizedAccessException)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = 403, Title = "Acceso denegado" });
        }
        catch (BusinessRuleException ex)
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = 409, Title = "Operación no permitida", Detail = ex.Message });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error no controlado procesando {Method} {Path}", context.Request.Method, context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = 500, Title = "Error interno" });
        }
    }
}
