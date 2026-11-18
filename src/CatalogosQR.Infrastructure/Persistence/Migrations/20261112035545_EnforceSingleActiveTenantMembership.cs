using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EnforceSingleActiveTenantMembership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "IF EXISTS (SELECT [UserId] FROM [TenantUsers] WHERE [Status] = 1 GROUP BY [UserId] HAVING COUNT_BIG(*) > 1) BEGIN " +
                ";THROW 51001, 'Migration blocked: resolve users with multiple active tenant memberships before applying this migration.', 1; END;");

            migrationBuilder.DropIndex(
                name: "IX_TenantInvitations_TenantId_Email_AcceptedAtUtc_RevokedAtUtc",
                table: "TenantInvitations");

            migrationBuilder.AddColumn<DateTime>(
                name: "RejectedAtUtc",
                table: "TenantInvitations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantUsers_UserId",
                table: "TenantUsers",
                column: "UserId",
                unique: true,
                filter: "[Status] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_TenantInvitations_TenantId_Email_AcceptedAtUtc_RevokedAtUtc_RejectedAtUtc",
                table: "TenantInvitations",
                columns: new[] { "TenantId", "Email", "AcceptedAtUtc", "RevokedAtUtc", "RejectedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TenantUsers_UserId",
                table: "TenantUsers");

            migrationBuilder.DropIndex(
                name: "IX_TenantInvitations_TenantId_Email_AcceptedAtUtc_RevokedAtUtc_RejectedAtUtc",
                table: "TenantInvitations");

            migrationBuilder.DropColumn(
                name: "RejectedAtUtc",
                table: "TenantInvitations");

            migrationBuilder.CreateIndex(
                name: "IX_TenantInvitations_TenantId_Email_AcceptedAtUtc_RevokedAtUtc",
                table: "TenantInvitations",
                columns: new[] { "TenantId", "Email", "AcceptedAtUtc", "RevokedAtUtc" });
        }
    }
}
