using System.ComponentModel.DataAnnotations;

namespace ElectronicsStore.Api.Dtos.Catalog;

/// <summary>
/// Số đo thật của sản phẩm khi đặt nằm / nhìn chính diện, dùng cho so sánh kích thước 1:1 và mô hình 3D.
/// Rộng × dài (laptop: chiều sâu) × dày, đơn vị mm. Sản phẩm chưa đủ 3 số đo thì cả object là null.
/// </summary>
public sealed record ProductDimensionsDto(
    double WidthMm,
    double HeightMm,
    double ThicknessMm,
    double? WeightG,
    double? ScreenInch,
    // phone | laptop | tablet | watch | accessory
    string? FormFactor);

/// <summary>Số đo admin gửi lên. Bắt buộc đủ rộng, dài, dày; cân nặng, màn hình, kiểu dáng có thể bỏ trống.</summary>
public sealed class ProductDimensionsRequest
{
    // Phải dùng số thực trong Range: nếu dùng số nguyên, 0.5 sẽ bị làm tròn trước khi so
    [Required(ErrorMessage = "Vui lòng nhập chiều rộng.")]
    [Range(0d, 1000d, MinimumIsExclusive = true, ErrorMessage = "Chiều rộng phải lớn hơn 0 và tối đa 1000 mm.")]
    public double? WidthMm { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập chiều dài.")]
    [Range(0d, 1000d, MinimumIsExclusive = true, ErrorMessage = "Chiều dài phải lớn hơn 0 và tối đa 1000 mm.")]
    public double? HeightMm { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập độ dày.")]
    [Range(0d, 1000d, MinimumIsExclusive = true, ErrorMessage = "Độ dày phải lớn hơn 0 và tối đa 1000 mm.")]
    public double? ThicknessMm { get; set; }

    [Range(0d, 100000d, MinimumIsExclusive = true, ErrorMessage = "Trọng lượng phải lớn hơn 0 và tối đa 100000 g.")]
    public double? WeightG { get; set; }

    [Range(0d, 100d, MinimumIsExclusive = true, ErrorMessage = "Kích thước màn hình phải lớn hơn 0 và tối đa 100 inch.")]
    public double? ScreenInch { get; set; }

    [AllowedValues(null, "phone", "laptop", "tablet", "watch", "accessory",
        ErrorMessage = "Kiểu dáng phải là phone, laptop, tablet, watch hoặc accessory.")]
    public string? FormFactor { get; set; }

    /// <summary>Chỉ gọi sau khi dữ liệu đã qua kiểm tra ở trên.</summary>
    public ProductDimensionsDto ToDto() =>
        new(WidthMm!.Value, HeightMm!.Value, ThicknessMm!.Value, WeightG, ScreenInch, FormFactor);
}
