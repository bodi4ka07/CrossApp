using Core.Domain;
using Core.Services;
using Core.Storage;

namespace Core.Tests;

public class LibraryJsonTests
{
    [Fact] // 26) експорт → імпорт відновлює колекцію разом із видачами
    public void WriteThenRead_RoundTripsCollection_WithLoans()
    {
        using var dir = new TempDir();
        var store = new InMemoryLibraryStore();
        var service = new LendingService(store);
        Reader reader = service.RegisterReader("Читач", "reader@example.com");
        BookCopy copy = service.AddBook("978-0-00-000000-0", "Чистий код");
        service.IssueCopy(reader.Id, copy.Id, TestData.Today);
        string path = dir.File("library.json");

        LibraryJson.Write(path, store.ListCopies(), store.ListReaders());
        (List<BookCopy> copies, List<Reader> readers) = LibraryJson.Read(path);

        BookCopy restoredCopy = Assert.Single(copies);
        Assert.Equal("Чистий код", restoredCopy.Title);
        Assert.True(restoredCopy.IsIssued);
        Reader restoredReader = Assert.Single(readers);
        Assert.Single(restoredReader.Loans);
    }

    [Fact] // 27) кирилиця у файлі читабельна, а тимчасового файлу після запису немає
    public void Write_KeepsCyrillicReadable_AndLeavesNoTempFile()
    {
        using var dir = new TempDir();
        string path = dir.File("library.json");

        LibraryJson.Write(path, [BookCopy.Create("C-1", "978-0-00-000000-0", "Чистий код")], []);

        string text = File.ReadAllText(path);
        Assert.Contains("Чистий код", text);
        Assert.DoesNotContain("\\u0427", text); // «Ч» не екранується як Ч
        Assert.Contains("\"title\"", text);     // імена властивостей у camelCase
        Assert.Empty(Directory.GetFiles(dir.Path, "*.tmp"));
    }

    [Fact] // 28) відсутній каталог створюється, а не кидає DirectoryNotFoundException
    public void Write_CreatesMissingDirectory()
    {
        using var dir = new TempDir();
        string path = System.IO.Path.Combine(dir.Path, "nested", "deeper", "library.json");

        LibraryJson.Write(path, [], []);

        Assert.True(File.Exists(path));
    }

    [Fact] // 29) пошкоджений JSON → StorageException зі збереженим inner, а не «голий» JsonException
    public void Read_CorruptedJson_ThrowsStorageException_WithInner()
    {
        using var dir = new TempDir();
        string path = dir.File("library.json");
        File.WriteAllText(path, "{ \"copies\": [ {");

        StorageException ex = Assert.Throws<StorageException>(() => LibraryJson.Read(path));

        Assert.Contains("пошкоджено", ex.Message);
        Assert.IsAssignableFrom<System.Text.Json.JsonException>(ex.InnerException);
    }

    [Fact] // 30) дані, що порушують інваріанти (порожній ISBN), теж дають StorageException
    public void Read_RecordViolatingInvariants_ThrowsStorageException()
    {
        using var dir = new TempDir();
        string path = dir.File("library.json");
        File.WriteAllText(path, """{ "copies": [ { "id": "C-1", "isbn": "", "title": "X", "isIssued": false } ], "readers": [] }""");

        StorageException ex = Assert.Throws<StorageException>(() => LibraryJson.Read(path));

        Assert.IsAssignableFrom<ArgumentException>(ex.InnerException);
    }

    [Fact] // 31) файл старого формату (PascalCase і \uXXXX) і далі читається
    public void Read_OldPascalCaseEscapedFormat_StillWorks()
    {
        using var dir = new TempDir();
        string path = dir.File("library.json");
        File.WriteAllText(path,
            """{ "Copies": [ { "Id": "C-9", "Isbn": "978-1", "Title": "Центр", "IsIssued": false } ], "Readers": [] }""");

        (List<BookCopy> copies, _) = LibraryJson.Read(path);

        Assert.Equal("Центр", Assert.Single(copies).Title);
    }

    /// <summary>Тимчасовий каталог, який видаляється разом із вмістом (навіть коли тест упав).</summary>
    private sealed class TempDir : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), $"core-tests-{Guid.NewGuid():N}");

        public TempDir() => Directory.CreateDirectory(Path);

        public string File(string name) => System.IO.Path.Combine(Path, name);

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
