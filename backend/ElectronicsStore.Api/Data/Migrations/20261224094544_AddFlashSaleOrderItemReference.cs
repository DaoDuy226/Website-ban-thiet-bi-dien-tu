using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElectronicsStore.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddFlashSaleOrderItemReference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FlashSaleItemId",
                table: "OrderItems",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderItems_FlashSaleItemId",
                table: "OrderItems",
                column: "FlashSaleItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_OrderItems_FlashSaleItems_FlashSaleItemId",
                table: "OrderItems",
                column: "FlashSaleItemId",
                principalTable: "FlashSaleItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrderItems_FlashSaleItems_FlashSaleItemId",
                table: "OrderItems");

            migrationBuilder.DropIndex(
                name: "IX_OrderItems_FlashSaleItemId",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "FlashSaleItemId",
                table: "OrderItems");
        }
    }
}
