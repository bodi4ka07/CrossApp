using Core.Domain;

namespace Core.Abstractions;

/// <summary>Асинхронний контракт імпорту каталогу видань: джерело даних сервіс не знає.</summary>
public interface IBookImporter
{
    Task<IReadOnlyList<BookCopy>> LoadAsync(string path, CancellationToken ct = default);
}
