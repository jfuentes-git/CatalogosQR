using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TenantInvitations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TenantInvitations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvitedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AcceptedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantInvitations", x => x.Id);
                    table.UniqueConstraint("AK_TenantInvitations_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_TenantInvitations_DomainRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "DomainRoles",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TenantInvitations_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id");
                });

            migrationBuilder.InsertData(
                table: "DomainRoles",
                columns: new[] { "Id", "Code", "IsSystem", "Name", "Scope", "TenantId" },
                values: new object[] { new Guid("20000000-0000-0000-0000-000000000002"), "MEMBER", true, "Miembro", (byte)1, null });

            migrationBuilder.CreateIndex(
                name: "IX_TenantInvitations_RoleId",
                table: "TenantInvitations",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantInvitations_TenantId_Email_AcceptedAtUtc_RevokedAtUtc",
                table: "TenantInvitations",
                columns: new[] { "TenantId", "Email", "AcceptedAtUtc", "RevokedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantInvitations_TokenHash",
                table: "TenantInvitations",
                column: "TokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TenantInvitations");

            migrationBuilder.DeleteData(
                table: "DomainRoles",
                keyColumn: "Id",
                keyValue: new Guid("20000000-0000-0000-0000-000000000002"));
        }
    }
}
