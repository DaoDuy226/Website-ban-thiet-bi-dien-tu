namespace ElectronicsStore.Api.Services.Catalog;

/// <summary>
/// Đổi tên màu biến thể sang mã Hex để vẽ chấm màu và tô mô hình 3D. Hãng không công bố mã Hex,
/// nên đây là mã gần đúng với màu nhìn thấy, không phải mã chính thức.
/// </summary>
public static class VariantColors
{
    // Tên đã bỏ dấu, chữ thường
    private static readonly Dictionary<string, string> HexByName = new(StringComparer.Ordinal)
    {
        ["den"] = "#1F2020",
        ["trang"] = "#F5F5F0",
        ["bac"] = "#D9DADB",
        ["xam"] = "#8E8E93",
        ["xam khong gian"] = "#5B5D61",
        ["xanh"] = "#5B7FA6",
        ["xanh duong"] = "#3B6EA5",
        ["xanh la"] = "#4C8C5A",
        ["xanh ngoc"] = "#3AA6A0",
        ["xanh navy"] = "#1F2A44",
        ["xanh bac"] = "#8FA3AD",
        ["tim"] = "#B9A7D6",
        ["hong"] = "#F0B8C4",
        ["do"] = "#C8102E",
        ["vang"] = "#F1D27A",
        ["cam"] = "#F28C38",
        ["nau"] = "#7B5B45",
        ["kem"] = "#F3EBDD",
        ["be"] = "#E3D5C1",
        ["midnight"] = "#232A31",
        ["starlight"] = "#F0E4D3",
        ["titan tu nhien"] = "#C2BCB2",
        ["titan den"] = "#3C3C3D",
        ["titan trang"] = "#F2F1ED",
        ["trang titan"] = "#F2F1ED",
        ["titan xam"] = "#8A8A8D",
        ["xam titan"] = "#8A8A8D",
        ["titan sa mac"] = "#BFA48F",
        ["titan bac xanh"] = "#A9B4BD"
    };

    private static readonly List<KeyValuePair<string, string>> LongestFirst =
        HexByName.OrderByDescending(c => c.Key.Length).ToList();

    /// <summary>Tên lạ thì lấy màu dài nhất có trong tên ("Đen nhám" → đen). Không nhận ra thì trả null.</summary>
    public static string? HexFor(string? colorName)
    {
        var name = string.Join(' ', TextNormalizer.Normalize(colorName)
            .Split(new[] { ' ', '-', '/', ',', '(', ')' }, StringSplitOptions.RemoveEmptyEntries));
        if (name.Length == 0)
        {
            return null;
        }
        if (HexByName.TryGetValue(name, out var exact))
        {
            return exact;
        }

        var padded = $" {name} ";
        return LongestFirst.FirstOrDefault(c => padded.Contains($" {c.Key} ", StringComparison.Ordinal)).Value;
    }
}
