using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHandoverCashCount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "HandoverCashDifference",
                table: "CashRegisterCuts",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "HandoverCountedCash",
                table: "CashRegisterCuts",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "HandoverExpectedCash",
                table: "CashRegisterCuts",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HandoverCashDifference",
                table: "CashRegisterCuts");

            migrationBuilder.DropColumn(
                name: "HandoverCountedCash",
                table: "CashRegisterCuts");

            migrationBuilder.DropColumn(
                name: "HandoverExpectedCash",
                table: "CashRegisterCuts");
        }
    }
}
