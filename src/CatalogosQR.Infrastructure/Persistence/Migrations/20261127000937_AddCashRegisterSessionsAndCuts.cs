using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogosQR.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCashRegisterSessionsAndCuts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CashRegisterCutId",
                table: "OrderCashPayments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CashRegisterCuts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RegisterCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false, defaultValue: "CAJA-1"),
                    CutNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CutDateLocal = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    PreviousCutId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OpenedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OpenedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OpenedByName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    ActiveCashierUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActiveCashierName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    HandoverAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    HandoverFromName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    HandoverNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PaidOrdersCount = table.Column<int>(type: "int", nullable: false),
                    TotalPaidAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    SubtotalWithoutTax = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Tax16Included = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    CashTotal = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    CardTotal = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    TransferTotal = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    OtherTotal = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    InitialFloat = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    ExpectedCash = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    CountedCash = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    CashDifference = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Currency = table.Column<string>(type: "char(3)", nullable: false),
                    ClosedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ClosedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ClosedByName = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashRegisterCuts", x => x.Id);
                    table.UniqueConstraint("AK_CashRegisterCuts_TenantId_Id", x => new { x.TenantId, x.Id });
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderCashPayments_TenantId_CashRegisterCutId",
                table: "OrderCashPayments",
                columns: new[] { "TenantId", "CashRegisterCutId" });

            migrationBuilder.CreateIndex(
                name: "IX_CashRegisterCuts_TenantId_CutDateLocal_OpenedAtUtc",
                table: "CashRegisterCuts",
                columns: new[] { "TenantId", "CutDateLocal", "OpenedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CashRegisterCuts_TenantId_CutNumber",
                table: "CashRegisterCuts",
                columns: new[] { "TenantId", "CutNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CashRegisterCuts_TenantId_RegisterCode",
                table: "CashRegisterCuts",
                columns: new[] { "TenantId", "RegisterCode" },
                unique: true,
                filter: "[Status] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CashRegisterCuts");

            migrationBuilder.DropIndex(
                name: "IX_OrderCashPayments_TenantId_CashRegisterCutId",
                table: "OrderCashPayments");

            migrationBuilder.DropColumn(
                name: "CashRegisterCutId",
                table: "OrderCashPayments");
        }
    }
}
