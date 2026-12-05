using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace Api.Tests;

/// <summary>
/// Перевірка постійного зберігання: книгу створює один екземпляр Api, а читає інший, запущений
/// пізніше над тим самим файлом SQLite (аналог «POST, Ctrl+C, повторний запуск, GET»).
/// </summary>
public class PersistenceTests : IDisposable
{
    private readonly string _databasePath =
        Path.Combine(Path.GetTempPath(), "crossapp-tests", $"{Guid.NewGuid():N}.db");

    private WebApplicationFactory<Program> StartApi() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.UseSetting("ConnectionStrings:AppDb", $"Data Source={_databasePath}");
        });

    [Fact]
    public async Task BookCreatedBeforeRestart_IsReturnedAfterRestart()
    {
        string id;
        using (WebApplicationFactory<Program> first = StartApi())
        {
            HttpResponseMessage created = await first.CreateClient().PostAsJsonAsync("/api/books",
                new { isbn = "978-617-0000-01", title = "Кобзар", author = "Тарас Шевченко", year = 1840, copies = 2 });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
        }

        using WebApplicationFactory<Program> second = StartApi();
        JsonElement book = await second.CreateClient().GetFromJsonAsync<JsonElement>($"/api/books/{id}");

        Assert.Equal("Кобзар", book.GetProperty("title").GetString());
        Assert.Equal(2, book.GetProperty("copies").GetInt32());
    }

    [Fact]
    public async Task DuplicateIsbn_AfterRestart_Returns409_Not500()
    {
        object body = new { isbn = "978-617-0000-02", title = "Лісова пісня", author = "Леся Українка", year = 1911, copies = 1 };
        using (WebApplicationFactory<Program> first = StartApi())
            Assert.Equal(HttpStatusCode.Created, (await first.CreateClient().PostAsJsonAsync("/api/books", body)).StatusCode);

        using WebApplicationFactory<Program> second = StartApi();
        HttpResponseMessage duplicate = await second.CreateClient().PostAsJsonAsync("/api/books", body);

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (string file in new[] { _databasePath, _databasePath + "-shm", _databasePath + "-wal" })
            File.Delete(file);
        GC.SuppressFinalize(this);
    }
}
