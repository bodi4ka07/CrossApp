using System.Text.Encodings.Web;
using System.Text.Json;
using Core.Domain;
using Core.Dto;

namespace Core.Storage;

/// <summary>
/// Читання й запис усієї колекції (примірники, читачі з видачами) у JSON. Один формат для
/// FileLibraryStore і для команд export/import: на диск ідуть DTO, а при читанні FromDto знову
/// перевіряє інваріанти. Запис атомарний: спершу тимчасовий файл, потім File.Move з заміною.
/// </summary>
public static class LibraryJson
{
    // camelCase у файлі; кирилиця читабельна, а не \uXXXX; PropertyNameCaseInsensitive лишає
    // читабельними й старі файли, записані з іменами в PascalCase.
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static void Write(string path, IEnumerable<BookCopy> copies, IEnumerable<Reader> readers)
    {
        string fullPath = Path.GetFullPath(path);

        var data = new LibraryFileDto(
            copies.Select(c => c.ToDto()).ToList(),
            readers
                .Select(r => new ReaderFileDto(r.ToDto(), r.Loans.Select(l => l.ToDto()).ToList()))
                .ToList());

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        // Атомарність: якщо процес впаде під час запису, основний файл лишається цілим.
        string tempPath = fullPath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(data, Options));
        File.Move(tempPath, fullPath, overwrite: true);
    }

    /// <summary>Прочитати колекцію. Пошкоджений JSON чи дані, що порушують інваріанти, → StorageException.</summary>
    public static (List<BookCopy> Copies, List<Reader> Readers) Read(string path)
    {
        string fullPath = Path.GetFullPath(path);
        string fileName = Path.GetFileName(fullPath);

        LibraryFileDto? data;
        try
        {
            data = JsonSerializer.Deserialize<LibraryFileDto>(File.ReadAllText(fullPath), Options);
        }
        catch (JsonException ex)
        {
            throw new StorageException($"Файл даних пошкоджено ({fileName}): {ex.Message}", ex);
        }

        var copies = new List<BookCopy>();
        var readers = new List<Reader>();
        if (data is null)
            return (copies, readers);

        try
        {
            foreach (BookCopyDto dto in data.Copies ?? [])
                copies.Add(BookCopy.FromDto(dto));

            foreach (ReaderFileDto item in data.Readers ?? [])
                readers.Add(Reader.FromDto(item.Reader, item.Loans ?? []));
        }
        catch (Exception ex) when (ex is ArgumentException or DomainException)
        {
            // Дані прочитано, але вони не проходять доменні перевірки: файл вважаємо зіпсованим.
            throw new StorageException($"Файл даних містить некоректні записи ({fileName}): {ex.Message}", ex);
        }

        return (copies, readers);
    }
}
