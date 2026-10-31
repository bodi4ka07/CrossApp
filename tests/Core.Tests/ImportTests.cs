using Core.Services;
using Core.Storage;

namespace Core.Tests;

public class ImportTests
{
    [Fact] // 9) скасування: уже скасований токен → OperationCanceledException (навіть для неіснуючого файлу)
    public async Task ImportAsync_WhenAlreadyCancelled_Throws()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var service = new LendingService(new InMemoryLibraryStore());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.ImportAsync(new JsonBookImporter(), "any.json", cts.Token));
    }

    [Fact] // 10) поганий запис → DomainException з номером запису; тимчасовий файл видаляється
    public async Task ImportAsync_WithBadRecord_ThrowsDomainException_WithRecordNumber()
    {
        string path = WriteTempJson("""
            [
              { "id": "B-1", "isbn": "978-0-00-000001-0", "title": "Добра", "year": 2000 },
              { "id": "B-2", "isbn": "", "title": "Без ISBN", "year": 2000 }
            ]
            """);
        try
        {
            var store = new InMemoryLibraryStore();
            var service = new LendingService(store);

            DomainException ex = await Assert.ThrowsAsync<DomainException>(
                () => service.ImportAsync(new JsonBookImporter(), path));

            Assert.Contains("Запис 2", ex.Message);
            Assert.IsType<ArgumentException>(ex.InnerException, exactMatch: false);
            Assert.Empty(store.ListCopies()); // жодного запису не додано: помилка до зміни стану
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact] // 11) імпорт ідемпотентний, а подія піднімається для кожного доданого запису
    public async Task ImportAsync_SkipsExistingIds_AndRaisesEventPerAddedRecord()
    {
        string path = WriteTempJson("""
            [
              { "id": "B-1", "isbn": "978-0-00-000001-0", "title": "Перша", "year": 2000 },
              { "Id": "B-2", "Isbn": "978-0-00-000002-0", "Title": "Друга", "Year": 2001 }
            ]
            """);
        try
        {
            var service = new LendingService(new InMemoryLibraryStore());
            int events = 0;
            service.Changed += (_, _) => events++;

            int first = await service.ImportAsync(new JsonBookImporter(), path);
            int second = await service.ImportAsync(new JsonBookImporter(), path);

            Assert.Equal(2, first);
            Assert.Equal(0, second);
            Assert.Equal(2, events);
            Assert.Equal(2, service.All().Count);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string WriteTempJson(string content)
    {
        string path = Path.Combine(Path.GetTempPath(), $"core-tests-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, content);
        return path;
    }
}
