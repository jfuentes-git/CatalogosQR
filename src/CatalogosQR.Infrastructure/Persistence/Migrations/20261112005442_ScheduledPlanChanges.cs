using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ScheduledPlanChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte>(
                name: "PendingBillingPeriod",
                table: "Subscriptions",
                type: "tinyint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PendingCurrency",
                table: "Subscriptions",
                type: "char(3)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PendingEndsAtUtc",
                table: "Subscriptions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PendingModules",
                table: "Subscriptions",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PendingPlanCode",
                table: "Subscriptions",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PendingPlanId",
                table: "Subscriptions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PendingPlanVersion",
                table: "Subscriptions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PendingPriceSnapshot",
                table: "Subscriptions",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PendingStartsAtUtc",
                table: "Subscriptions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Subscriptions_PendingPlanId",
                table: "Subscriptions",
                column: "PendingPlanId");

            migrationBuilder.AddForeignKey(
                name: "FK_Subscriptions_SubscriptionPlans_PendingPlanId",
                table: "Subscriptions",
                column: "PendingPlanId",
                principalTable: "SubscriptionPlans",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Subscriptions_SubscriptionPlans_PendingPlanId",
                table: "Subscriptions");

            migrationBuilder.DropIndex(
                name: "IX_Subscriptions_PendingPlanId",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "PendingBillingPeriod",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "PendingCurrency",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "PendingEndsAtUtc",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "PendingModules",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "PendingPlanCode",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "PendingPlanId",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "PendingPlanVersion",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "PendingPriceSnapshot",
                table: "Subscriptions");

            migrationBuilder.DropColumn(
                name: "PendingStartsAtUtc",
                table: "Subscriptions");
        }
    }
}
