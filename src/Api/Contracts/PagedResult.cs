namespace Api.Contracts;

/// <summary>Сторінка результатів: елементи поточної сторінки й загальна кількість знайдених записів.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total);
