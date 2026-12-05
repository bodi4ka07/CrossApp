using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace Api.Tests;

/// <summary>
/// Фабрика Api для тестів: кожен екземпляр працює з окремим тимчасовим файлом SQLite, а не з data/app.db
/// розробника. Середовище — Development, тож схему створює Database.Migrate(): тести проганяють і міграції.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath =
        Path.Combine(Path.GetTempPath(), "crossapp-tests", $"{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:AppDb", $"Data Source={_databasePath}");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing)
            return;

        SqliteConnection.ClearAllPools(); // інакше пул тримає файл відкритим і Windows не дасть його видалити
        foreach (string file in new[] { _databasePath, _databasePath + "-shm", _databasePath + "-wal" })
            File.Delete(file);
    }
}
