using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductSkuAutoGenerationAndBackfill : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
;WITH ExistingMax AS (
    SELECT TenantId,
           ISNULL(MAX(CASE
               WHEN Sku LIKE 'PROD-[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]'
               THEN TRY_CAST(SUBSTRING(Sku, 6, 8) AS INT)
               ELSE 0
           END), 0) AS MaxNum
    FROM Products
    GROUP BY TenantId
),
ToAssign AS (
    SELECT p.Id,
           p.TenantId,
           ROW_NUMBER() OVER (PARTITION BY p.TenantId ORDER BY p.CreatedAtUtc, p.Id) AS Rn
    FROM Products p
    WHERE p.Sku IS NULL OR LTRIM(RTRIM(p.Sku)) = ''
)
UPDATE p
SET p.Sku = 'PROD-' + RIGHT('00000000' + CAST(em.MaxNum + ta.Rn AS VARCHAR(20)), 8),
    p.UpdatedAtUtc = SYSUTCDATETIME()
FROM Products p
INNER JOIN ToAssign ta ON p.Id = ta.Id
INNER JOIN ExistingMax em ON p.TenantId = em.TenantId;
");

            migrationBuilder.CreateIndex(
                name: "IX_Products_TenantId_Sku",
                table: "Products",
                columns: new[] { "TenantId", "Sku" },
                unique: true,
                filter: "[Sku] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Products_TenantId_Sku",
                table: "Products");
        }
    }
}
