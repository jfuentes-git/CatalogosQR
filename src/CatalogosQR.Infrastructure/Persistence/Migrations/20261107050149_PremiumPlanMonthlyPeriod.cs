using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PremiumPlanMonthlyPeriod : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "DomainRoles",
                columns: new[] { "Id", "Code", "IsSystem", "Name", "Scope", "TenantId" },
                values: new object[] { new Guid("20000000-0000-0000-0000-000000000001"), "OWNER", true, "Propietario", (byte)1, null });

            migrationBuilder.UpdateData(
                table: "SubscriptionPlans",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000001"),
                column: "EffectiveFromUtc",
                value: new DateTime(2026, 11, 7, 5, 1, 47, 483, DateTimeKind.Utc).AddTicks(7025));

            migrationBuilder.UpdateData(
                table: "SubscriptionPlans",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000002"),
                columns: new[] { "BillingPeriod", "EffectiveFromUtc" },
                values: new object[] { (byte)1, new DateTime(2026, 11, 7, 5, 1, 47, 484, DateTimeKind.Utc).AddTicks(7881) });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "DomainRoles",
                keyColumn: "Id",
                keyValue: new Guid("20000000-0000-0000-0000-000000000001"));

            migrationBuilder.UpdateData(
                table: "SubscriptionPlans",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000001"),
                column: "EffectiveFromUtc",
                value: new DateTime(2026, 11, 7, 4, 20, 43, 573, DateTimeKind.Utc).AddTicks(9453));

            migrationBuilder.UpdateData(
                table: "SubscriptionPlans",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000002"),
                columns: new[] { "BillingPeriod", "EffectiveFromUtc" },
                values: new object[] { (byte)0, new DateTime(2026, 11, 7, 4, 20, 43, 575, DateTimeKind.Utc).AddTicks(3322) });
        }
    }
}
