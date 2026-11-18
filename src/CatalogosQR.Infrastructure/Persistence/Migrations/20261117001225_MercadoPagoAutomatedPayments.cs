using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MercadoPagoAutomatedPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAtUtc",
                table: "Payments",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalPaymentId",
                table: "Payments",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalPreferenceId",
                table: "Payments",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalReference",
                table: "Payments",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FailureReason",
                table: "Payments",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PaidAtUtc",
                table: "Payments",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Provider",
                table: "Payments",
                type: "nvarchar(450)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_Provider_ExternalPaymentId",
                table: "Payments",
                columns: new[] { "Provider", "ExternalPaymentId" },
                unique: true,
                filter: "[ExternalPaymentId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Payments_Provider_ExternalPaymentId",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ExpiresAtUtc",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ExternalPaymentId",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ExternalPreferenceId",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ExternalReference",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "FailureReason",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "PaidAtUtc",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "Provider",
                table: "Payments");
        }
    }
}
