namespace ElectronicsStore.Api.Common;

public static class AdminPaginationOffset
{
    public static bool TryGetSkipOffset(int page, int pageSize, out int offset)
    {
        offset = 0;
        if (page < 1 || pageSize < 1)
            return false;

        var longOffset = ((long)page - 1L) * pageSize;
        if (longOffset < 0 || longOffset > int.MaxValue)
            return false;

        offset = (int)longOffset;
        return true;
    }
}
