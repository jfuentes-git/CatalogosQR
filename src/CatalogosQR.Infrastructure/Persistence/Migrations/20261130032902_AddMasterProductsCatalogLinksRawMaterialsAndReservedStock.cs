using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMasterProductsCatalogLinksRawMaterialsAndReservedStock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RawMaterialLimit",
                table: "SubscriptionPlans",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "StockReservedAtUtc",
                table: "Orders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "QuantityReserved",
                table: "InventoryItems",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "CatalogProducts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CatalogId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PriceOverride = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsVisible = table.Column<bool>(type: "bit", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogProducts", x => x.Id);
                    table.UniqueConstraint("AK_CatalogProducts_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_CatalogProducts_PriceOverrideNonNegative", "[PriceOverride] IS NULL OR [PriceOverride] >= 0");
                    table.ForeignKey(
                        name: "FK_CatalogProducts_Catalogs_TenantId_CatalogId",
                        columns: x => new { x.TenantId, x.CatalogId },
                        principalTable: "Catalogs",
                        principalColumns: new[] { "TenantId", "Id" });
                    table.ForeignKey(
                        name: "FK_CatalogProducts_Categories_TenantId_CategoryId",
                        columns: x => new { x.TenantId, x.CategoryId },
                        principalTable: "Categories",
                        principalColumns: new[] { "TenantId", "Id" });
                    table.ForeignKey(
                        name: "FK_CatalogProducts_Products_TenantId_ProductId",
                        columns: x => new { x.TenantId, x.ProductId },
                        principalTable: "Products",
                        principalColumns: new[] { "TenantId", "Id" });
                });

            migrationBuilder.CreateTable(
                name: "RawMaterials",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Sku = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    UnitCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    QuantityOnHand = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    ReorderLevel = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    UnitCost = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    Currency = table.Column<string>(type: "char(3)", nullable: false),
                    SupplierName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RawMaterials", x => x.Id);
                    table.UniqueConstraint("AK_RawMaterials_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_RawMaterials_QuantityNonNegative", "[QuantityOnHand] >= 0");
                    table.CheckConstraint("CK_RawMaterials_ReorderLevelNonNegative", "[ReorderLevel] IS NULL OR [ReorderLevel] >= 0");
                    table.CheckConstraint("CK_RawMaterials_UnitCostNonNegative", "[UnitCost] IS NULL OR [UnitCost] >= 0");
                });

            migrationBuilder.CreateTable(
                name: "RawMaterialMovements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RawMaterialId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MovementType = table.Column<byte>(type: "tinyint", nullable: false),
                    QuantityChange = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    UnitCostSnapshot = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RawMaterialMovements", x => x.Id);
                    table.UniqueConstraint("AK_RawMaterialMovements_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_RawMaterialMovements_QuantityNonZero", "[QuantityChange] <> 0");
                    table.ForeignKey(
                        name: "FK_RawMaterialMovements_RawMaterials_TenantId_RawMaterialId",
                        columns: x => new { x.TenantId, x.RawMaterialId },
                        principalTable: "RawMaterials",
                        principalColumns: new[] { "TenantId", "Id" });
                });

            migrationBuilder.UpdateData(
                table: "SubscriptionPlans",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000001"),
                column: "RawMaterialLimit",
                value: 5);

            migrationBuilder.UpdateData(
                table: "SubscriptionPlans",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000002"),
                column: "RawMaterialLimit",
                value: -1);

            migrationBuilder.UpdateData(
                table: "SubscriptionPlans",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000003"),
                column: "RawMaterialLimit",
                value: 100);

            migrationBuilder.UpdateData(
                table: "SubscriptionPlans",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000004"),
                column: "RawMaterialLimit",
                value: 500);

            migrationBuilder.UpdateData(
                table: "SubscriptionPlans",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000005"),
                column: "RawMaterialLimit",
                value: -1);

            migrationBuilder.AddCheckConstraint(
                name: "CK_InventoryItems_QuantityReservedNonNegative",
                table: "InventoryItems",
                sql: "[QuantityReserved] >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogProducts_TenantId_CatalogId_ProductId",
                table: "CatalogProducts",
                columns: new[] { "TenantId", "CatalogId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogProducts_TenantId_CatalogId_SortOrder",
                table: "CatalogProducts",
                columns: new[] { "TenantId", "CatalogId", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogProducts_TenantId_CategoryId",
                table: "CatalogProducts",
                columns: new[] { "TenantId", "CategoryId" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogProducts_TenantId_ProductId",
                table: "CatalogProducts",
                columns: new[] { "TenantId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_RawMaterialMovements_TenantId_RawMaterialId_OccurredAtUtc",
                table: "RawMaterialMovements",
                columns: new[] { "TenantId", "RawMaterialId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_RawMaterials_TenantId_Name",
                table: "RawMaterials",
                columns: new[] { "TenantId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_RawMaterials_TenantId_Sku",
                table: "RawMaterials",
                columns: new[] { "TenantId", "Sku" },
                unique: true,
                filter: "[Sku] IS NOT NULL");

            if (migrationBuilder.IsSqlServer())
            {
                // Backfill de CatalogProducts desde Products existentes (BypassRls = 1 para leer todos los tenants)
                migrationBuilder.Sql("""
                    EXEC sys.sp_set_session_context @key = N'BypassRls', @value = 1;

                    INSERT INTO [dbo].[CatalogProducts]
                        ([Id], [TenantId], [CatalogId], [ProductId], [CategoryId], [PriceOverride], [SortOrder], [IsVisible], [CreatedAtUtc], [UpdatedAtUtc])
                    SELECT
                        NEWID(),
                        p.[TenantId],
                        p.[CatalogId],
                        p.[Id],
                        p.[CategoryId],
                        NULL,
                        p.[SortOrder],
                        1,
                        p.[CreatedAtUtc],
                        p.[UpdatedAtUtc]
                    FROM [dbo].[Products] p
                    WHERE NOT EXISTS (
                        SELECT 1
                        FROM [dbo].[CatalogProducts] cp
                        WHERE cp.[TenantId] = p.[TenantId]
                          AND cp.[CatalogId] = p.[CatalogId]
                          AND cp.[ProductId] = p.[Id]
                    );
                    """);

                // Extender la política nativa de Row-Level Security (RLS) a las 3 nuevas tablas multi-tenant
                migrationBuilder.Sql("""
                    IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'TenantIsolationPolicy' AND schema_id = SCHEMA_ID(N'security'))
                    BEGIN
                        ALTER SECURITY POLICY [security].[TenantIsolationPolicy]
                            ADD FILTER PREDICATE [security].[fn_tenant_access_predicate]([TenantId]) ON [dbo].[CatalogProducts],
                            ADD BLOCK PREDICATE [security].[fn_tenant_access_predicate]([TenantId]) ON [dbo].[CatalogProducts],
                            ADD FILTER PREDICATE [security].[fn_tenant_access_predicate]([TenantId]) ON [dbo].[RawMaterials],
                            ADD BLOCK PREDICATE [security].[fn_tenant_access_predicate]([TenantId]) ON [dbo].[RawMaterials],
                            ADD FILTER PREDICATE [security].[fn_tenant_access_predicate]([TenantId]) ON [dbo].[RawMaterialMovements],
                            ADD BLOCK PREDICATE [security].[fn_tenant_access_predicate]([TenantId]) ON [dbo].[RawMaterialMovements];
                    END
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            if (migrationBuilder.IsSqlServer())
            {
                migrationBuilder.Sql("""
                    IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'TenantIsolationPolicy' AND schema_id = SCHEMA_ID(N'security'))
                    BEGIN
                        ALTER SECURITY POLICY [security].[TenantIsolationPolicy]
                            DROP FILTER PREDICATE ON [dbo].[CatalogProducts],
                            DROP BLOCK PREDICATE ON [dbo].[CatalogProducts],
                            DROP FILTER PREDICATE ON [dbo].[RawMaterials],
                            DROP BLOCK PREDICATE ON [dbo].[RawMaterials],
                            DROP FILTER PREDICATE ON [dbo].[RawMaterialMovements],
                            DROP BLOCK PREDICATE ON [dbo].[RawMaterialMovements];
                    END
                    """);
            }

            migrationBuilder.DropTable(
                name: "CatalogProducts");

            migrationBuilder.DropTable(
                name: "RawMaterialMovements");

            migrationBuilder.DropTable(
                name: "RawMaterials");

            migrationBuilder.DropCheckConstraint(
                name: "CK_InventoryItems_QuantityReservedNonNegative",
                table: "InventoryItems");

            migrationBuilder.DropColumn(
                name: "RawMaterialLimit",
                table: "SubscriptionPlans");

            migrationBuilder.DropColumn(
                name: "StockReservedAtUtc",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "QuantityReserved",
                table: "InventoryItems");
        }
    }
}
