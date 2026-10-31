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
public sealed class JsonBookImporter : IBookImporter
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

            BookDto? dto = dtos[i];
            if (dto is null)
                throw new DomainException($"Запис {i + 1}: порожній елемент списку.");

            try
            {
                result.Add(BookCopy.FromBookDto(dto));
            }
            catch (ArgumentException ex)
            {
                throw new DomainException($"Запис {i + 1}: {ex.Message}", ex);
            }
        }

        return result;
    }
}
