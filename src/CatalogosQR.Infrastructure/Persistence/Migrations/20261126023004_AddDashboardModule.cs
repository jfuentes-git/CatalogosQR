using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDashboardModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Permissions",
                columns: new[] { "Id", "Code", "Description", "IsActive", "ModuleCode" },
                values: new object[] { new Guid("40000000-0000-0000-0000-000000000005"), "module.dashboard", "Acceso al módulo de Dashboard BI", true, "DASHBOARD" });

            migrationBuilder.InsertData(
                table: "PlatformModules",
                columns: new[] { "Id", "Code", "IsActive", "Name" },
                values: new object[] { new Guid("30000000-0000-0000-0000-000000000004"), "DASHBOARD", true, "Dashboard BI" });

            migrationBuilder.InsertData(
                table: "PlanModules",
                columns: new[] { "PlatformModuleId", "SubscriptionPlanId", "IsAvailable" },
                values: new object[,]
                {
                    { new Guid("30000000-0000-0000-0000-000000000004"), new Guid("10000000-0000-0000-0000-000000000002"), true },
                    { new Guid("30000000-0000-0000-0000-000000000004"), new Guid("10000000-0000-0000-0000-000000000004"), true },
                    { new Guid("30000000-0000-0000-0000-000000000004"), new Guid("10000000-0000-0000-0000-000000000005"), true }
                });

            migrationBuilder.InsertData(
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { new Guid("40000000-0000-0000-0000-000000000005"), new Guid("20000000-0000-0000-0000-000000000001") },
                    { new Guid("40000000-0000-0000-0000-000000000005"), new Guid("20000000-0000-0000-0000-000000000002") }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "PlanModules",
                keyColumns: new[] { "PlatformModuleId", "SubscriptionPlanId" },
                keyValues: new object[] { new Guid("30000000-0000-0000-0000-000000000004"), new Guid("10000000-0000-0000-0000-000000000002") });

            migrationBuilder.DeleteData(
                table: "PlanModules",
                keyColumns: new[] { "PlatformModuleId", "SubscriptionPlanId" },
                keyValues: new object[] { new Guid("30000000-0000-0000-0000-000000000004"), new Guid("10000000-0000-0000-0000-000000000004") });

            migrationBuilder.DeleteData(
                table: "PlanModules",
                keyColumns: new[] { "PlatformModuleId", "SubscriptionPlanId" },
                keyValues: new object[] { new Guid("30000000-0000-0000-0000-000000000004"), new Guid("10000000-0000-0000-0000-000000000005") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("40000000-0000-0000-0000-000000000005"), new Guid("20000000-0000-0000-0000-000000000001") });

            migrationBuilder.DeleteData(
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { new Guid("40000000-0000-0000-0000-000000000005"), new Guid("20000000-0000-0000-0000-000000000002") });

            migrationBuilder.DeleteData(
                table: "Permissions",
                keyColumn: "Id",
                keyValue: new Guid("40000000-0000-0000-0000-000000000005"));

            migrationBuilder.DeleteData(
                table: "PlatformModules",
                keyColumn: "Id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000004"));
        }
    }
}
