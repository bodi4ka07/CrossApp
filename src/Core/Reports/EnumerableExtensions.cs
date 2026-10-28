namespace Core.Reports;

public static class EnumerableExtensions
{
    /// <summary>
    /// Перші n елементів за спаданням числового ключа. Другий ключ (унікальний рядок) обов'язковий:
    /// без нього порядок елементів з однаковим ключем залежав би від порядку джерела.
    /// Результат відкладений, як у всіх потокових операторів LINQ.
    /// </summary>
    public static IEnumerable<T> TopBy<T>(
        this IEnumerable<T> source, Func<T, int> keySelector, int n, Func<T, string> tieBreaker)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(keySelector);
        ArgumentNullException.ThrowIfNull(tieBreaker);

        return source
            .OrderByDescending(keySelector)
            .ThenBy(tieBreaker, StringComparer.Ordinal)
            .Take(n);
    }
}
