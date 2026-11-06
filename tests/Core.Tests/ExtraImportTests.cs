using Core.Abstractions;
using Core.Domain;
using Core.Services;
using Core.Storage;

namespace Core.Tests;

/// <summary>Додаткове завдання лаби 8: потокове читання, зв'язані токени, IProgress.</summary>
public class ExtraImportTests
{
    private const string FourBooks = """
        [
          { "id": "B-1", "isbn": "978-0-00-000001-0", "title": "Перша", "year": 2000 },
          { "id": "B-2", "isbn": "978-0-00-000002-0", "title": "Друга", "year": 2001 },
          { "id": "B-3", "isbn": "978-0-00-000003-0", "title": "Третя", "year": 2002 },
          { "id": "B-4", "isbn": "978-0-00-000004-0", "title": "Четверта", "year": 2003 }
        ]
        """;

    // ---------- IProgress<int> ----------

    [Fact] // 14) відсотки зростають і закінчуються на 100
    public async Task ImportAsync_ReportsProgress_IncreasingUpTo100()
    {
        using var file = new TempJson(FourBooks);
        var service = new LendingService(new InMemoryLibraryStore());
        var percents = new List<int>();

        await service.ImportAsync(new JsonBookImporter(), file.Path, default, new SyncProgress<int>(percents.Add));

        Assert.Equal(new[] { 25, 50, 75, 100 }, percents);
    }

    [Fact] // 15) порожній список теж завершується звітом 100%
    public async Task ImportAsync_WithEmptyList_Reports100()
    {
        using var file = new TempJson("[]");
        var service = new LendingService(new InMemoryLibraryStore());
        var percents = new List<int>();

        int added = await service.ImportAsync(new JsonBookImporter(), file.Path, default, new SyncProgress<int>(percents.Add));

        Assert.Equal(0, added);
        Assert.Equal(new[] { 100 }, percents);
    }

    // ---------- IAsyncEnumerable + [EnumeratorCancellation] ----------

    [Fact] // 16) потоковий імпорт: ті самі правила, що й у списковому
    public async Task ImportStreamAsync_AddsRecords_AndSkipsExisting()
    {
        using var file = new TempJson(FourBooks);
        var service = new LendingService(new InMemoryLibraryStore());
        int events = 0;
        service.Changed += (_, _) => events++;

        int first = await service.ImportStreamAsync(new JsonBookImporter(), file.Path);
        int second = await service.ImportStreamAsync(new JsonBookImporter(), file.Path);

        Assert.Equal(4, first);
        Assert.Equal(0, second);
        Assert.Equal(4, events);
    }

    [Fact] // 17) токен із WithCancellation доходить до ітератора саме завдяки [EnumeratorCancellation]
    public async Task StreamAsync_TokenFromWithCancellation_StopsIteration()
    {
        using var file = new TempJson(FourBooks);
        using var cts = new CancellationTokenSource();
        var importer = new JsonBookImporter();
        int received = 0;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (BookCopy _ in importer.StreamAsync(file.Path).WithCancellation(cts.Token))
            {
                received++;
                cts.Cancel(); // скасовуємо після першого запису
            }
        });

        Assert.Equal(1, received); // без [EnumeratorCancellation] ітерація дійшла б до кінця (4)
    }

    // ---------- зв'язані токени: користувач + таймаут ----------

    [Fact] // 18) спрацював саме таймаут → TimeoutException з inner OperationCanceledException
    public async Task ImportWithTimeoutAsync_WhenImporterHangs_ThrowsTimeoutException()
    {
        var service = new LendingService(new InMemoryLibraryStore());

        TimeoutException ex = await Assert.ThrowsAsync<TimeoutException>(
            () => service.ImportWithTimeoutAsync(new HangingImporter(), "any.json", TimeSpan.FromMilliseconds(50)));

        Assert.IsAssignableFrom<OperationCanceledException>(ex.InnerException);
    }

    [Fact] // 19) скасував користувач → OperationCanceledException, а не TimeoutException
    public async Task ImportWithTimeoutAsync_WhenUserCancels_ThrowsCancellation_NotTimeout()
    {
        using var userCts = new CancellationTokenSource();
        userCts.CancelAfter(TimeSpan.FromMilliseconds(50));
        var service = new LendingService(new InMemoryLibraryStore());

        Exception ex = await Record.ExceptionAsync(() => service.ImportWithTimeoutAsync(
            new HangingImporter(), "any.json", TimeSpan.FromMinutes(10), userCts.Token));

        Assert.IsAssignableFrom<OperationCanceledException>(ex);
        Assert.IsNotType<TimeoutException>(ex);
    }

    [Fact] // 20) швидкий імпорт у межах ліміту не кидає нічого
    public async Task ImportWithTimeoutAsync_WhenFast_ReturnsAddedCount()
    {
        using var file = new TempJson(FourBooks);
        var service = new LendingService(new InMemoryLibraryStore());

        int added = await service.ImportWithTimeoutAsync(new JsonBookImporter(), file.Path, TimeSpan.FromMinutes(1));

        Assert.Equal(4, added);
    }

    // ---------- допоміжні типи ----------

    /// <summary>Імпортер, який ніколи не завершується сам, лише за скасуванням токена.</summary>
    private sealed class HangingImporter : IBookImporter
    {
        public async Task<IReadOnlyList<BookCopy>> LoadAsync(string path, CancellationToken ct = default)
        {
            await Task.Delay(Timeout.Infinite, ct);
            return [];
        }
    }

    /// <summary>IProgress, що викликає обробник одразу (стандартний Progress&lt;T&gt; робить це асинхронно).</summary>
    private sealed class SyncProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }

    /// <summary>Тимчасовий JSON-файл, який видаляється при Dispose (тобто навіть коли тест упав).</summary>
    private sealed class TempJson : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), $"core-tests-{Guid.NewGuid():N}.json");

        public TempJson(string content) => File.WriteAllText(Path, content);

        public void Dispose() => File.Delete(Path);
    }
}
