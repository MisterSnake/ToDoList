namespace TaskManager.Application.Common;

/// <summary>One page of a list. <paramref name="TotalCount"/> counts every matching item, on all pages.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
