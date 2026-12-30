using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElectronicsStore.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReconciliationResolvedBy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ResolvedByUserId",
                table: "PaymentReconciliationCases",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResolvedByUserId",
                table: "CancelledOrderPaymentReconciliations",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentReconciliationCases_ResolvedByUserId",
                table: "PaymentReconciliationCases",
                column: "ResolvedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_CancelledOrderPaymentReconciliations_ResolvedByUserId",
                table: "CancelledOrderPaymentReconciliations",
                column: "ResolvedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_CancelledOrderPaymentReconciliations_AspNetUsers_ResolvedByUserId",
                table: "CancelledOrderPaymentReconciliations",
                column: "ResolvedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentReconciliationCases_AspNetUsers_ResolvedByUserId",
                table: "PaymentReconciliationCases",
                column: "ResolvedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CancelledOrderPaymentReconciliations_AspNetUsers_ResolvedByUserId",
                table: "CancelledOrderPaymentReconciliations");

            migrationBuilder.DropForeignKey(
                name: "FK_PaymentReconciliationCases_AspNetUsers_ResolvedByUserId",
                table: "PaymentReconciliationCases");

            migrationBuilder.DropIndex(
                name: "IX_PaymentReconciliationCases_ResolvedByUserId",
                table: "PaymentReconciliationCases");

            migrationBuilder.DropIndex(
                name: "IX_CancelledOrderPaymentReconciliations_ResolvedByUserId",
                table: "CancelledOrderPaymentReconciliations");

            migrationBuilder.DropColumn(
                name: "ResolvedByUserId",
                table: "PaymentReconciliationCases");

            migrationBuilder.DropColumn(
                name: "ResolvedByUserId",
                table: "CancelledOrderPaymentReconciliations");
        }
    }
}
