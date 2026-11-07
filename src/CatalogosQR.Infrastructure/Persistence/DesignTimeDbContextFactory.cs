using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CatalogosQR.Infrastructure.Persistence;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<CatalogosQrDbContext>
{
    public CatalogosQrDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CatalogosQrDbContext>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=CatalogosQR_DesignTime;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        return new CatalogosQrDbContext(options, new TenantContext());
    }
}
