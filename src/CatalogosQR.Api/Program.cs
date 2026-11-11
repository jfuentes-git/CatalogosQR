using CatalogosQR.Api.Middleware;
using CatalogosQR.Infrastructure;
using CatalogosQR.Infrastructure.Identity;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddSwaggerGen(options =>
    options.CustomSchemaIds(type => type.FullName?.Replace('+', '.') ?? type.Name));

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
    await dbContext.Database.MigrateAsync();
}

app.UseMiddleware<ApiExceptionMiddleware>();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI();
}

//app.UseHttpsRedirection();
if (allowedOrigins.Length > 0)
    app.UseCors();

app.UseAuthentication();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseAuthorization();
app.MapControllers();

var identityApi = app.MapGroup("/api/identity");

identityApi.AddEndpointFilter( async (invocation , next) =>
{
    var http = invocation.HttpContext;

    if (HttpMethods.IsPost(http.Request.Method) && http.Request.Path.Equals("/api/identity/register" , StringComparison.OrdinalIgnoreCase))
        return Results.NotFound();

    return await next(invocation);

});

identityApi.MapIdentityApi<ApplicationUser>();
app.Run();


public partial class Program;
