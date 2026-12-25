using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElectronicsStore.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCancelledOrderPaymentReconciliation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CancelledOrderPaymentReconciliations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    PaymentId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResolutionNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CancelledOrderPaymentReconciliations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CancelledOrderPaymentReconciliations_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CancelledOrderPaymentReconciliations_Payments_OrderId_PaymentId",
                        columns: x => new { x.OrderId, x.PaymentId },
                        principalTable: "Payments",
                        principalColumns: new[] { "OrderId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CancelledOrderPaymentReconciliations_OrderId_PaymentId",
                table: "CancelledOrderPaymentReconciliations",
                columns: new[] { "OrderId", "PaymentId" });

            migrationBuilder.CreateIndex(
                name: "IX_CancelledOrderPaymentReconciliations_PaymentId",
                table: "CancelledOrderPaymentReconciliations",
                column: "PaymentId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CancelledOrderPaymentReconciliations");
        }
    }
}
