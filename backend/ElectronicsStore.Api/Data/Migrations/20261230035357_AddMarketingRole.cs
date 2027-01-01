using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ElectronicsStore.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMarketingRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Không dùng InsertData: các database đang chạy thường đã có role Marketing
            // do IdentitySeeder tạo lúc khởi động (Id ngẫu nhiên). Chèn thêm sẽ trùng
            // index RoleNameIndex và làm hỏng lệnh cập nhật database.
            migrationBuilder.Sql("""
                IF NOT EXISTS (SELECT 1 FROM [AspNetRoles] WHERE [NormalizedName] = N'MARKETING')
                    INSERT INTO [AspNetRoles] ([Id], [ConcurrencyStamp], [Name], [NormalizedName])
                    VALUES (N'a1b2c3d4-0003-0000-0000-000000000003', N'role-marketing', N'Marketing', N'MARKETING');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "AspNetRoles",
                keyColumn: "Id",
                keyValue: "a1b2c3d4-0003-0000-0000-000000000003");
        }
    }
}
