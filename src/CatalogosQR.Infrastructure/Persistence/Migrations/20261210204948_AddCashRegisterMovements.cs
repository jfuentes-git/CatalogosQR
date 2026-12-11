using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCashRegisterMovements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CashInTotal",
                table: "CashRegisterCuts",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CashOutTotal",
                table: "CashRegisterCuts",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "CashRegisterMovements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CashRegisterCutId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RegisterCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false, defaultValue: "CAJA-1"),
                    MovementType = table.Column<byte>(type: "tinyint", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Currency = table.Column<string>(type: "char(3)", nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActorName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashRegisterMovements", x => x.Id);
                    table.UniqueConstraint("AK_CashRegisterMovements_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_CashRegisterMovements_Amount_Positive", "[Amount] > 0");
                });

            migrationBuilder.CreateIndex(
                name: "IX_CashRegisterMovements_TenantId_CashRegisterCutId_OccurredAtUtc",
                table: "CashRegisterMovements",
                columns: new[] { "TenantId", "CashRegisterCutId", "OccurredAtUtc" });

            if (migrationBuilder.IsSqlServer())
            {
                migrationBuilder.Sql("""
                    IF OBJECT_ID(N'[security].[TenantIsolationPolicy]', N'SO') IS NOT NULL
                    BEGIN
                        ALTER SECURITY POLICY [security].[TenantIsolationPolicy]
                            ADD FILTER PREDICATE [security].[fn_tenant_access_predicate]([TenantId]) ON [dbo].[CashRegisterMovements],
                            ADD BLOCK PREDICATE [security].[fn_tenant_access_predicate]([TenantId]) ON [dbo].[CashRegisterMovements];
                    END
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            if (migrationBuilder.IsSqlServer())
            {
                migrationBuilder.Sql("""
                    IF OBJECT_ID(N'[security].[TenantIsolationPolicy]', N'SO') IS NOT NULL
                    BEGIN
                        ALTER SECURITY POLICY [security].[TenantIsolationPolicy]
                            DROP FILTER PREDICATE ON [dbo].[CashRegisterMovements],
                            DROP BLOCK PREDICATE ON [dbo].[CashRegisterMovements];
                    END
                    """);
            }

            migrationBuilder.DropTable(
                name: "CashRegisterMovements");

            migrationBuilder.DropColumn(
                name: "CashInTotal",
                table: "CashRegisterCuts");

            migrationBuilder.DropColumn(
                name: "CashOutTotal",
                table: "CashRegisterCuts");
        }
    }
}
