using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace CatalogosQR.Api.Security;

public sealed class BearerOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var hasAuthorize = context.MethodInfo.GetCustomAttributes(true).OfType<AuthorizeAttribute>().Any()
            || (context.ApiDescription.ActionDescriptor.EndpointMetadata ?? []).OfType<AuthorizeAttribute>().Any();
        var hasAllowAnonymous = context.MethodInfo.GetCustomAttributes(true).OfType<AllowAnonymousAttribute>().Any()
            || (context.ApiDescription.ActionDescriptor.EndpointMetadata ?? []).OfType<AllowAnonymousAttribute>().Any();
        if (!hasAuthorize || hasAllowAnonymous)
        {
            // The document-level requirement secures authorized operations.
            // Explicitly clear inherited security for public operations.
            operation.Security = [];
        }
    }
}
