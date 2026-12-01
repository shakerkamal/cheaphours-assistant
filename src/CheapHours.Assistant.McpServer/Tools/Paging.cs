using CheapHours.Assistant.Api;

namespace CheapHours.Assistant.McpServer.Tools;

/// <summary>Follows <c>nextCursor</c> inside a tool, with a cap so a broken cursor cannot loop.</summary>
internal static class Paging
{
    /// <summary>The page size tools ask for.</summary>
    public const int PageSize = 200;

    /// <summary>
    /// Reads pages until <c>nextCursor</c> is null or <paramref name="maxPages"/> pages were read. The first failed
    /// page ends the reading with its problem.
    /// </summary>
    public static async Task<ApiResult<AllPages<T>>> ReadAllAsync<T>(Func<string?, Task<ApiResult<Page<T>>>> readPage, int maxPages)
    {
        ArgumentNullException.ThrowIfNull(readPage);
        var items = new List<T>();
        string? cursor = null;
        for (var page = 0; page < maxPages; page++)
        {
            switch (await readPage(cursor).ConfigureAwait(false))
            {
                case ApiResult<Page<T>>.Failed failed:
                    return new ApiResult<AllPages<T>>.Failed(failed.Problem);

                case ApiResult<Page<T>>.Ok ok:
                    items.AddRange(ok.Value.Data);
                    cursor = ok.Value.NextCursor;
                    if (cursor is null)
                    {
                        return new ApiResult<AllPages<T>>.Ok(new AllPages<T>(items, Cut: false));
                    }

                    break;
            }
        }

        return new ApiResult<AllPages<T>>.Ok(new AllPages<T>(items, Cut: true));
    }
}
