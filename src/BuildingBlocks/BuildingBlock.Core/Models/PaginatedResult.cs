namespace BuildingBlock.Core.Models;

public sealed record PaginatedResult<T>(
    int PageNumber,
    int PageSize,
    int TotalCount,
    IReadOnlyList<T> Items,
    string OrderBy,
    OrderDirection OrderDirection);
