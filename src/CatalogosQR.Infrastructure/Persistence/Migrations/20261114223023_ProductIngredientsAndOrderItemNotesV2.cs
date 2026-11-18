using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProductIngredientsAndOrderItemNotesV2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Ingredients",
                table: "Products",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomerNote",
                table: "OrderItems",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Ingredients",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "CustomerNote",
                table: "OrderItems");
        }
    }
}
