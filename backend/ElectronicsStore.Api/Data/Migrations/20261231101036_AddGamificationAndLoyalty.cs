using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ElectronicsStore.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddGamificationAndLoyalty : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SpinWheelPrizes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Label = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Weight = table.Column<int>(type: "int", nullable: false),
                    CouponId = table.Column<int>(type: "int", nullable: true),
                    ColorHex = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpinWheelPrizes", x => x.Id);
                    table.CheckConstraint("CK_SpinWheelPrizes_Weight", "[Weight] > 0");
                    table.ForeignKey(
                        name: "FK_SpinWheelPrizes_Coupons_CouponId",
                        column: x => x.CouponId,
                        principalTable: "Coupons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "UserClaimedCoupons",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    CouponId = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    IsUsed = table.Column<bool>(type: "bit", nullable: false),
                    ClaimedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserClaimedCoupons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserClaimedCoupons_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserClaimedCoupons_Coupons_CouponId",
                        column: x => x.CouponId,
                        principalTable: "Coupons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserSpinLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    SpinDateVn = table.Column<DateOnly>(type: "date", nullable: false),
                    PrizeId = table.Column<int>(type: "int", nullable: false),
                    CouponId = table.Column<int>(type: "int", nullable: true),
                    CouponCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SpunAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSpinLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserSpinLogs_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserSpinLogs_SpinWheelPrizes_PrizeId",
                        column: x => x.PrizeId,
                        principalTable: "SpinWheelPrizes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "SpinWheelPrizes",
                columns: new[] { "Id", "ColorHex", "CouponId", "IsActive", "Label", "SortOrder", "Weight" },
                values: new object[,]
                {
                    { 1, "#2563EB", null, true, "Chúc bạn may mắn lần sau", 0, 1 },
                    { 2, "#0F766E", null, true, "Chúc bạn may mắn lần sau", 1, 1 },
                    { 3, "#7C3AED", null, true, "Chúc bạn may mắn lần sau", 2, 1 },
                    { 4, "#B45309", null, true, "Chúc bạn may mắn lần sau", 3, 1 },
                    { 5, "#BE185D", null, true, "Chúc bạn may mắn lần sau", 4, 1 },
                    { 6, "#4338CA", null, true, "Chúc bạn may mắn lần sau", 5, 1 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_SpinWheelPrizes_CouponId",
                table: "SpinWheelPrizes",
                column: "CouponId");

            migrationBuilder.CreateIndex(
                name: "IX_UserClaimedCoupons_CouponId",
                table: "UserClaimedCoupons",
                column: "CouponId");

            migrationBuilder.CreateIndex(
                name: "IX_UserClaimedCoupons_UserId_ClaimedAt",
                table: "UserClaimedCoupons",
                columns: new[] { "UserId", "ClaimedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_UserSpinLogs_PrizeId",
                table: "UserSpinLogs",
                column: "PrizeId");

            migrationBuilder.CreateIndex(
                name: "IX_UserSpinLogs_UserId_SpinDateVn",
                table: "UserSpinLogs",
                columns: new[] { "UserId", "SpinDateVn" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserClaimedCoupons");

            migrationBuilder.DropTable(
                name: "UserSpinLogs");

            migrationBuilder.DropTable(
                name: "SpinWheelPrizes");
        }
    }
}
