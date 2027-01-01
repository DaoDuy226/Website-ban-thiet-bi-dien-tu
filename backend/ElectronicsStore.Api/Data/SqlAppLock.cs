using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ElectronicsStore.Api.Data;

/// <summary>
/// Khóa theo tên trong SQL Server, tự nhả khi transaction kết thúc.
/// Dùng khi điều kiện cần kiểm tra trải trên nhiều dòng nên ràng buộc của DB không tự chặn được
/// (vòng lặp danh mục, biến thể cuối cùng).
/// </summary>
public static class SqlAppLock
{
    public const string CategoryTree = "CategoryTree";
    public const string LoyaltyWheel = "LoyaltyWheelConfiguration";
    /// <summary>Trùng với khóa AdminFlashSalesController đang dùng, để đổi giá biến thể và sửa flash sale không chen nhau.</summary>
    public const string FlashSales = "FlashSaleOverlap";

    public static string ProductVariants(int productId) => $"ProductVariants:{productId}";

    /// <summary>Phải gọi bên trong transaction. Trả false nếu chờ quá 15 giây hoặc bị chọn làm nạn nhân deadlock.</summary>
    public static async Task<bool> TryAcquireAsync(AppDbContext db, string resource, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("SqlAppLock cần một transaction đang mở.");
        }

        var result = new SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        var parameters = new object[] { result, new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = resource } };
        await db.Database.ExecuteSqlRawAsync(
            """
            EXEC @result = sys.sp_getapplock
                @Resource = @resource, @LockMode = N'Exclusive', @LockOwner = N'Transaction',
                @LockTimeout = 15000, @DbPrincipal = N'public';
            """, parameters, ct);
        return result.Value is int code && code >= 0;
    }
}
