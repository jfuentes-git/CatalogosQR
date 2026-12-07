using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBusinessDeliveryTariffsAndOrderDistance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DeliveryDistanceKm",
                table: "Orders",
                type: "decimal(9,2)",
                precision: 9,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AutoCalculateDeliveryFee",
                table: "Businesses",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "DeliveryBaseFee",
                table: "Businesses",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DeliveryFeePerKm",
                table: "Businesses",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IncludeDeliveryFeeInOrders",
                table: "Businesses",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "Latitude",
                table: "Businesses",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Longitude",
                table: "Businesses",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_DeliveryDistanceKm_NonNegative",
                table: "Orders",
                sql: "[DeliveryDistanceKm] IS NULL OR [DeliveryDistanceKm] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Businesses_DeliveryBaseFee_NonNegative",
                table: "Businesses",
                sql: "[DeliveryBaseFee] IS NULL OR [DeliveryBaseFee] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Businesses_DeliveryFeePerKm_NonNegative",
                table: "Businesses",
                sql: "[DeliveryFeePerKm] IS NULL OR [DeliveryFeePerKm] >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_DeliveryDistanceKm_NonNegative",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Businesses_DeliveryBaseFee_NonNegative",
                table: "Businesses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Businesses_DeliveryFeePerKm_NonNegative",
                table: "Businesses");

            migrationBuilder.DropColumn(
                name: "DeliveryDistanceKm",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "AutoCalculateDeliveryFee",
                table: "Businesses");

            migrationBuilder.DropColumn(
                name: "DeliveryBaseFee",
                table: "Businesses");

            migrationBuilder.DropColumn(
                name: "DeliveryFeePerKm",
                table: "Businesses");

            migrationBuilder.DropColumn(
                name: "IncludeDeliveryFeeInOrders",
                table: "Businesses");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "Businesses");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "Businesses");
        }
    }
}
