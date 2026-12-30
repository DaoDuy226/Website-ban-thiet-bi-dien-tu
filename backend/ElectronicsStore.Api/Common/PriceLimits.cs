namespace ElectronicsStore.Api.Common;

public static class PriceLimits
{
    /// <summary>Giá tối đa của một sản phẩm: 100 tỷ đồng. Chặn số quá lớn làm tràn khi nhân số lượng.</summary>
    public const long Max = 100_000_000_000;
}
