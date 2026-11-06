using System.Runtime.CompilerServices;
using System.Text.Json;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;

namespace Core.Storage;

/// <summary>
/// Асинхронний імпорт каталогу видань із JSON (список BookDto). Справжній асинхронний ввід-вивід
/// (FileStream з useAsync), без Task.Run. Поганий запис → DomainException з номером запису;
/// технічні помилки (IOException, JsonException) не маскуються.
/// </summary>
public sealed class JsonBookImporter : IBookImporter, IBookStreamImporter
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public async Task<IReadOnlyList<BookCopy>> LoadAsync(string path, CancellationToken ct = default)
    {
        // Перевірка до відкриття файлу: уже скасований токен не повинен давати «файл не знайдено».
        ct.ThrowIfCancellationRequested();

        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.Read, 4096, useAsync: true);

        List<BookDto> dtos = await JsonSerializer.DeserializeAsync<List<BookDto>>(stream, Options, ct)
            ?? throw new DomainException($"Файл {Path.GetFileName(path)} не містить списку.");

        var result = new List<BookCopy>(dtos.Count);
        for (int i = 0; i < dtos.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            result.Add(ToCopy(dtos[i], i + 1));
        }

        return result;
    }

    /// <summary>
    /// Потоковий варіант: DeserializeAsyncEnumerable віддає елементи по одному, без списку в пам'яті.
    /// [EnumeratorCancellation] змушує токен із WithCancellation потрапити в параметр ct.
    /// </summary>
    public async IAsyncEnumerable<BookCopy> StreamAsync(
        string path, [EnumeratorCancellation] CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.Read, 4096, useAsync: true);

        int number = 0;
        await foreach (BookDto? dto in JsonSerializer.DeserializeAsyncEnumerable<BookDto>(stream, Options, ct))
        {
            ct.ThrowIfCancellationRequested();
            number++;
            yield return ToCopy(dto, number); // yield не може стояти в try/catch, тому мапінг винесено окремо
        }
    }

    // Один шлях перетворення запису для обох варіантів: однакові правила й повідомлення про помилку.
    private static BookCopy ToCopy(BookDto? dto, int number)
    {
        if (dto is null)
            throw new DomainException($"Запис {number}: порожній елемент списку.");

        try
        {
            return BookCopy.FromBookDto(dto);
        }
        catch (ArgumentException ex)
        {
            throw new DomainException($"Запис {number}: {ex.Message}", ex);
        }
    }
}
