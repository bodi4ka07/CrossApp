using Core.Domain;

namespace Core.Abstractions;

/// <summary>
/// Потоковий контракт імпорту: записи віддаються по одному, а не списком. Атрибут
/// [EnumeratorCancellation] ставиться на параметр токена в реалізації-ітераторі.
/// </summary>
public interface IBookStreamImporter
{
    IAsyncEnumerable<BookCopy> StreamAsync(string path, CancellationToken ct = default);
}
