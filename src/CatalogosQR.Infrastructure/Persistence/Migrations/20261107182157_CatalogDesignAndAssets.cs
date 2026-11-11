using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CatalogDesignAndAssets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CatalogAssets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CatalogId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssetType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    ArchivedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogAssets", x => x.Id);
                    table.UniqueConstraint("AK_CatalogAssets_TenantId_CatalogId_Id", x => new { x.TenantId, x.CatalogId, x.Id });
                    table.UniqueConstraint("AK_CatalogAssets_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_CatalogAssets_Catalogs_TenantId_CatalogId",
                        columns: x => new { x.TenantId, x.CatalogId },
                        principalTable: "Catalogs",
                        principalColumns: new[] { "TenantId", "Id" });
                });

            migrationBuilder.CreateTable(
                name: "CatalogDesigns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CatalogId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ThemeCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    FontCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    PrimaryColor = table.Column<string>(type: "char(7)", nullable: false),
                    AccentColor = table.Column<string>(type: "char(7)", nullable: false),
                    BrandName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    LogoAssetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogDesigns", x => x.Id);
                    table.UniqueConstraint("AK_CatalogDesigns_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_CatalogDesigns_AccentColor", "[AccentColor] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'");
                    table.CheckConstraint("CK_CatalogDesigns_PrimaryColor", "[PrimaryColor] LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'");
                    table.ForeignKey(
                        name: "FK_CatalogDesigns_CatalogAssets_TenantId_CatalogId_LogoAssetId",
                        columns: x => new { x.TenantId, x.CatalogId, x.LogoAssetId },
                        principalTable: "CatalogAssets",
                        principalColumns: new[] { "TenantId", "CatalogId", "Id" });
                    table.ForeignKey(
                        name: "FK_CatalogDesigns_Catalogs_TenantId_CatalogId",
                        columns: x => new { x.TenantId, x.CatalogId },
                        principalTable: "Catalogs",
                        principalColumns: new[] { "TenantId", "Id" });
                });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogAssets_TenantId_CatalogId_AssetType_ArchivedAtUtc",
                table: "CatalogAssets",
                columns: new[] { "TenantId", "CatalogId", "AssetType", "ArchivedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CatalogDesigns_TenantId_CatalogId",
                table: "CatalogDesigns",
                columns: new[] { "TenantId", "CatalogId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogDesigns_TenantId_CatalogId_LogoAssetId",
                table: "CatalogDesigns",
                columns: new[] { "TenantId", "CatalogId", "LogoAssetId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CatalogDesigns");

            migrationBuilder.DropTable(
                name: "CatalogAssets");
        }
    }
}
