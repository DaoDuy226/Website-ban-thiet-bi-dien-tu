using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ElectronicsStore.Api.Data;

/// <summary>
/// Mọi mốc thời gian trong database là giờ UTC, nhưng cột datetime2 của SQL Server không lưu múi giờ
/// nên EF Core đọc ra DateTimeKind.Unspecified và JSON trả về thiếu chữ "Z". Trình duyệt khi đó hiểu nhầm
/// là giờ địa phương và hiển thị lệch 7 tiếng ở Việt Nam. Converter này đánh dấu lại là UTC lúc đọc.
/// Lúc ghi, giá trị giờ máy (Local) được đổi sang UTC trước khi lưu.
/// </summary>
public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value,
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
