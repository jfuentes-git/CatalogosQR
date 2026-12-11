using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBusinessFulfillmentMethods : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowDelivery",
                table: "Businesses",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "AllowDineIn",
                table: "Businesses",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "AllowPickup",
                table: "Businesses",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Businesses_AtLeastOneFulfillmentMethod",
                table: "Businesses",
                sql: "[AllowDelivery] = 1 OR [AllowPickup] = 1 OR [AllowDineIn] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Businesses_AtLeastOneFulfillmentMethod",
                table: "Businesses");

            migrationBuilder.DropColumn(
                name: "AllowDelivery",
                table: "Businesses");

            migrationBuilder.DropColumn(
                name: "AllowDineIn",
                table: "Businesses");

            migrationBuilder.DropColumn(
                name: "AllowPickup",
                table: "Businesses");
        }
    }
}
