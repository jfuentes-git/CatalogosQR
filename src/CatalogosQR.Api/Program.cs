using CatalogosQR.Api.Middleware;
using CatalogosQR.Infrastructure;
using CatalogosQR.Infrastructure.Identity;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using CatalogosQR.Api.Security;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddOpenApi();


Console.WriteLine($"Entorno: {builder.Environment.EnvironmentName}");
Console.WriteLine($"SuccessUrl: {builder.Configuration["MercadoPago:SuccessUrl"]}");

builder.Services.AddSwaggerGen
    (
       options =>
       {
       options.CustomSchemaIds(type => type.FullName?.Replace('+', '.') ?? type.Name);
       options.OperationFilter<BearerOperationFilter>();
       options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
       {
           Name = "Authorization",
           Type = SecuritySchemeType.Http,
           Scheme = "bearer",
           BearerFormat = "JWT",
           In = ParameterLocation.Header,
           Description = "Pega únicamente el accessToken de /api/identity/login (sin el prefijo 'Bearer '). Swagger lo agrega automáticamente."
       });
       options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
       {
           [new OpenApiSecuritySchemeReference("Bearer", document)] = new List<string>()
       });
       }
    );

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

if (allowedOrigins.Length > 0)
    builder.Services.AddCors(options => options.AddDefaultPolicy
    (
        policy => policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()
    ));


builder.Services.AddCatalogosInfrastructure(builder.Configuration);

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("PlatformAdmin", policy => policy.RequireAuthenticatedUser().RequireClaim("platform_admin", "true"));
    options.AddPolicy("TenantMember", policy => policy.RequireAuthenticatedUser());

});

var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    await using var scope = app.Services.CreateAsyncScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<CatalogosQrDbContext>();

    dbContext.Database.SetCommandTimeout(TimeSpan.FromMinutes(5));
    await dbContext.Database.MigrateAsync();
}

// CORS debe ejecutarse antes del middleware de errores para que las respuestas
// de autenticación y excepciones también incluyan Access-Control-Allow-Origin.
if (allowedOrigins.Length > 0)
    app.UseCors();

app.UseMiddleware<ApiExceptionMiddleware>();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "CatálogosQR API v1"));
}

//app.UseHttpsRedirection();
app.UseAuthentication();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseAuthorization();
app.MapControllers();

var identityApi = app.MapGroup("/api/identity");

identityApi.AddEndpointFilter( async (invocation , next) =>
{
    HttpContext http = invocation.HttpContext;

    if (HttpMethods.IsPost(http.Request.Method) && http.Request.Path.Equals("/api/identity/register" , StringComparison.OrdinalIgnoreCase))
        return Results.NotFound();

    if (HttpMethods.IsPost(http.Request.Method) && http.Request.Path.Equals("/api/identity/login", StringComparison.OrdinalIgnoreCase))
    {
        var login = invocation.Arguments.OfType<LoginRequest>().FirstOrDefault();
        if (login is not null && !string.IsNullOrWhiteSpace(login.Email) && !string.IsNullOrWhiteSpace(login.Password))
        {
            var userManager = http.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await userManager.FindByEmailAsync(login.Email.Trim());
            if (user is not null && !user.IsPlatformAdmin && await userManager.CheckPasswordAsync(user, login.Password))
            {
                var db = http.RequestServices.GetRequiredService<CatalogosQrDbContext>();
                var hasActive = await db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
                    .AnyAsync(x => x.UserId == user.Id && x.Status == 1, http.RequestAborted);
                if (!hasActive)
                {
                    var hasDeactivated = await db.TenantUsers.IgnoreQueryFilters().AsNoTracking()
                        .AnyAsync(x => x.UserId == user.Id && x.Status == 0, http.RequestAborted);
                    var now = DateTime.UtcNow;
                    var hasPendingInvite = !string.IsNullOrWhiteSpace(user.NormalizedEmail) &&
                        await db.TenantInvitations.IgnoreQueryFilters().AsNoTracking()
                            .AnyAsync(x => x.Email.ToUpper() == user.NormalizedEmail && x.AcceptedAtUtc == null && x.RevokedAtUtc == null && x.RejectedAtUtc == null && x.ExpiresAtUtc > now, http.RequestAborted);
                    if (hasDeactivated && !hasPendingInvite)
                    {
                        return Results.Problem(
                            statusCode: StatusCodes.Status403Forbidden,
                            title: "Cuenta desactivada",
                            detail: "Tu cuenta ha sido desactivada. Contacta al administrador del negocio para que reactive tu acceso.");
                    }
                }
            }
        }
    }

    return await next(invocation);

});

identityApi.MapIdentityApi<ApplicationUser>();


app.Run();


public partial class Program;
