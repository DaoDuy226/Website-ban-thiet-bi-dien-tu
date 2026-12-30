using System.Text.Json;
using ElectronicsStore.Api.Data;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ElectronicsStore.Api.Tests;

public sealed class UtcDateTimeTests
{
    private static AppDbContext CreateContext() => new(
        new DbContextOptionsBuilder<AppDbContext>()
            // Chỉ đọc cấu hình model, không mở kết nối tới SQL Server
            .UseSqlServer("Server=unused;Database=unused")
            .Options);

    [Fact]
    public void EveryDateTimeColumnUsesTheUtcConverter()
    {
        using var db = CreateContext();

        var columns = db.Model.GetEntityTypes()
            .SelectMany(entity => entity.GetProperties())
            .Where(property => property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
            .ToList();

        Assert.NotEmpty(columns);
        Assert.Contains(columns, property => property.ClrType == typeof(DateTime?));
        Assert.All(columns, property => Assert.IsType<UtcDateTimeConverter>(property.GetTypeMapping().Converter));
    }

    [Fact]
    public void ValuesReadFromDatabaseAreSerializedWithZ()
    {
        var stored = new DateTime(2026, 12, 29, 3, 0, 0, DateTimeKind.Unspecified);

        var read = (DateTime)new UtcDateTimeConverter().ConvertFromProvider(stored)!;

        Assert.Equal(DateTimeKind.Utc, read.Kind);
        Assert.Equal("\"2026-12-29T03:00:00Z\"", JsonSerializer.Serialize(read));
    }

    [Fact]
    public void UtcValuesAreStoredUnchangedAndLocalValuesAreConverted()
    {
        var converter = new UtcDateTimeConverter();
        var utc = new DateTime(2026, 12, 29, 3, 0, 0, DateTimeKind.Utc);

        Assert.Equal(utc, converter.ConvertToProvider(utc));
        Assert.Equal(utc, converter.ConvertToProvider(utc.ToLocalTime()));
    }
}
