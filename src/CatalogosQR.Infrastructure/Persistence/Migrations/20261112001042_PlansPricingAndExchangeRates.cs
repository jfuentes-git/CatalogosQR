using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlansPricingAndExchangeRates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "GraceExtensionUsed",
                table: "Subscriptions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "GraceReviewExtendedUntilUtc",
                table: "Subscriptions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UserLimit",
                table: "SubscriptionPlans",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "AmountUsdSnapshot",
                table: "Payments",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExchangeRateDateSnapshot",
                table: "Payments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRateSnapshot",
                table: "Payments",
                type: "decimal(19,8)",
                precision: 19,
                scale: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SelectedModules",
                table: "Payments",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TargetPlanCode",
                table: "Payments",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ExchangeRates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BaseCurrency = table.Column<string>(type: "char(3)", nullable: false),
                    QuoteCurrency = table.Column<string>(type: "char(3)", nullable: false),
                    Rate = table.Column<decimal>(type: "decimal(19,8)", precision: 19, scale: 8, nullable: false),
                    RateDate = table.Column<DateOnly>(type: "date", nullable: false),
                    FetchedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExchangeRates", x => x.Id);
                    table.CheckConstraint("CK_ExchangeRates_Rate_Positive", "[Rate] > 0");
                });

            migrationBuilder.CreateTable(
                name: "PlanModules",
                columns: table => new
                {
                    SubscriptionPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlatformModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsAvailable = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanModules", x => new { x.SubscriptionPlanId, x.PlatformModuleId });
                    table.ForeignKey(
                        name: "FK_PlanModules_PlatformModules_PlatformModuleId",
                        column: x => x.PlatformModuleId,
                        principalTable: "PlatformModules",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PlanModules_SubscriptionPlans_SubscriptionPlanId",
                        column: x => x.SubscriptionPlanId,
                        principalTable: "SubscriptionPlans",
                        principalColumn: "Id");
                });

            migrationBuilder.UpdateData(
                table: "SubscriptionPlans",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000001"),
                column: "UserLimit",
                value: 1);

            migrationBuilder.UpdateData(
                table: "SubscriptionPlans",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000002"),
                columns: new[] { "IsPublished", "UserLimit" },
                values: new object[] { false, 1 });

            migrationBuilder.InsertData(
                table: "SubscriptionPlans",
                columns: new[] { "Id", "ActivationPrice", "BillingPeriod", "CatalogLimit", "CategoryLimit", "Code", "Currency", "EffectiveFromUtc", "EffectiveToUtc", "IsFree", "IsPublished", "Name", "Price", "ProductLimit", "UserLimit", "Version" },
                values: new object[,]
                {
                    { new Guid("10000000-0000-0000-0000-000000000003"), 0m, (byte)1, 1, 10, "STANDARD", "USD", new DateTime(2026, 11, 11, 0, 0, 0, 0, DateTimeKind.Utc), null, false, true, "Estándar", 10m, 100, 1, 1 },
                    { new Guid("10000000-0000-0000-0000-000000000004"), 0m, (byte)1, 3, 20, "PROFESSIONAL", "USD", new DateTime(2026, 11, 11, 0, 0, 0, 0, DateTimeKind.Utc), null, false, true, "Profesional", 15m, 300, 5, 1 },
                    { new Guid("10000000-0000-0000-0000-000000000005"), 0m, (byte)1, -1, -1, "PREMIUM", "USD", new DateTime(2026, 11, 11, 0, 0, 0, 0, DateTimeKind.Utc), null, false, true, "Premium", 25m, -1, 10, 2 }
                });

            migrationBuilder.InsertData(
                table: "PlanModules",
                columns: new[] { "PlatformModuleId", "SubscriptionPlanId", "IsAvailable" },
                values: new object[,]
                {
                    { new Guid("30000000-0000-0000-0000-000000000002"), new Guid("10000000-0000-0000-0000-000000000003"), true },
                    { new Guid("30000000-0000-0000-0000-000000000001"), new Guid("10000000-0000-0000-0000-000000000004"), true },
                    { new Guid("30000000-0000-0000-0000-000000000002"), new Guid("10000000-0000-0000-0000-000000000004"), true },
                    { new Guid("30000000-0000-0000-0000-000000000001"), new Guid("10000000-0000-0000-0000-000000000005"), true },
                    { new Guid("30000000-0000-0000-0000-000000000002"), new Guid("10000000-0000-0000-0000-000000000005"), true }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExchangeRates_BaseCurrency_QuoteCurrency_RateDate",
                table: "ExchangeRates",
                columns: new[] { "BaseCurrency", "QuoteCurrency", "RateDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlanModules_PlatformModuleId",
                table: "PlanModules",
                column: "PlatformModuleId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExchangeRates");

            migrationBuilder.DropTable(
                name: "PlanModules");

            migrationBuilder.DeleteData(
                table: "SubscriptionPlans",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000003"));

            migrationBuilder.DeleteData(
                table: "SubscriptionPlans",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000004"));

            migrationBuilder.DeleteData(
                table: "SubscriptionPlans",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000005"));

            migrationBuilder.DropColumn(
                name: "GraceExtensionUsed",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "GraceReviewExtendedUntilUtc",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "UserLimit",
                table: "SubscriptionPlans");

            migrationBuilder.DropColumn(
                name: "AmountUsdSnapshot",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ExchangeRateDateSnapshot",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ExchangeRateSnapshot",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "SelectedModules",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "TargetPlanCode",
                table: "Payments");

            migrationBuilder.UpdateData(
                table: "SubscriptionPlans",
                keyColumn: "Id",
                keyValue: new Guid("10000000-0000-0000-0000-000000000002"),
                column: "IsPublished",
                value: true);
        }
    }
}
