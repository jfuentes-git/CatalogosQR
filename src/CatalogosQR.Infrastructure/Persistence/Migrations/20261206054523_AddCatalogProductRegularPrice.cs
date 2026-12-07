using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogProductRegularPrice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "RegularPrice",
                table: "CatalogProducts",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_CatalogProducts_RegularPriceNonNegative",
                table: "CatalogProducts",
                sql: "[RegularPrice] IS NULL OR [RegularPrice] >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_CatalogProducts_RegularPriceNonNegative",
                table: "CatalogProducts");

            migrationBuilder.DropColumn(
                name: "RegularPrice",
                table: "CatalogProducts");
        }
    }
}
