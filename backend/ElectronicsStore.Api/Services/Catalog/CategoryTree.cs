namespace ElectronicsStore.Api.Services.Catalog;

public static class CategoryTree
{
    /// <summary>
    /// Đặt parentId làm cha của categoryId có tạo thành vòng lặp không.
    /// Dữ liệu cũ lỡ có sẵn vòng lặp thì vẫn dừng lại và trả true, không chạy mãi.
    /// </summary>
    public static bool WouldCreateCycle(IReadOnlyDictionary<int, int?> parents, int categoryId, int parentId)
    {
        var visited = new HashSet<int>();
        int? cursor = parentId;
        while (cursor is int current)
        {
            if (current == categoryId || !visited.Add(current))
            {
                return true;
            }
            cursor = parents.GetValueOrDefault(current);
        }
        return false;
    }
}
