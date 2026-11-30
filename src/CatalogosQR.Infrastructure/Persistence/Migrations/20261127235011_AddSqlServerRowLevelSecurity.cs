using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSqlServerRowLevelSecurity : Migration
    {
        private static readonly string[] TenantTables =
        [
            "Businesses",
            "TenantInvitations",
            "Catalogs",
            "Categories",
            "Products",
            "ProductImages",
            "QRConfigurations",
            "CatalogDesigns",
            "CatalogAssets",
            "Subscriptions",
            "SubscriptionHistory",
            "Payments",
            "PaymentReferences",
            "PaymentEvents",
            "BillingProfiles",
            "Invoices",
            "InvoiceEvents",
            "TenantModuleSubscriptions",
            "InventorySettings",
            "InventoryItems",
            "InventoryMovements",
            "Orders",
            "OrderItems",
            "OrderStatusHistory",
            "OrderCashPayments",
            "CashRegisterCuts",
            "CashRegisters",
            "Customers",
            "BusinessOperatingHours",
            "BusinessScheduleOverrides",
            "BusinessNotifications"
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (!migrationBuilder.IsSqlServer())
                return;

            migrationBuilder.Sql("""
                IF SCHEMA_ID(N'security') IS NULL
                    EXEC(N'CREATE SCHEMA [security];');
                """);

            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'TenantIsolationPolicy' AND schema_id = SCHEMA_ID(N'security'))
                    DROP SECURITY POLICY [security].[TenantIsolationPolicy];
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER FUNCTION [security].[fn_tenant_access_predicate](@TenantId uniqueidentifier)
                RETURNS TABLE
                WITH SCHEMABINDING
                AS
                RETURN
                    SELECT 1 AS [fn_result]
                    WHERE CAST(SESSION_CONTEXT(N'BypassRls') AS bit) = 1
                       OR @TenantId = TRY_CAST(SESSION_CONTEXT(N'TenantId') AS uniqueidentifier);
                """);

            var predicates = string.Join(",\n    ",
                TenantTables.SelectMany(t => new[]
                {
                    $"ADD FILTER PREDICATE [security].[fn_tenant_access_predicate]([TenantId]) ON [dbo].[{t}]",
                    $"ADD BLOCK PREDICATE [security].[fn_tenant_access_predicate]([TenantId]) ON [dbo].[{t}]"
                }));

            migrationBuilder.Sql($"""
                CREATE SECURITY POLICY [security].[TenantIsolationPolicy]
                    {predicates}
                WITH (STATE = ON, SCHEMABINDING = ON);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            if (!migrationBuilder.IsSqlServer())
                return;

            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'TenantIsolationPolicy' AND schema_id = SCHEMA_ID(N'security'))
                    DROP SECURITY POLICY [security].[TenantIsolationPolicy];

                IF OBJECT_ID(N'[security].[fn_tenant_access_predicate]', N'IF') IS NOT NULL
                    DROP FUNCTION [security].[fn_tenant_access_predicate];
                """);
        }
    }
}
