using Microsoft.Data.Sqlite;

namespace Infrastructure;

/// <summary>
/// Готує рядок підключення SQLite: відносний Data Source стає абсолютним від кореня застосунку
/// (ContentRootPath), а не від поточного каталогу терміналу, і каталог для файлу БД створюється.
/// Так dotnet run, dotnet ef і тести завжди працюють з тим самим файлом на будь-якій ОС.
/// </summary>
public static class SqliteConnectionStrings
{
    public const string Default = "Data Source=data/app.db";

    public static string Resolve(string? configured, string contentRootPath)
    {
        var builder = new SqliteConnectionStringBuilder(string.IsNullOrWhiteSpace(configured) ? Default : configured);

        // ":memory:" і порожній шлях — не файли, їх не чіпаємо.
        if (string.IsNullOrEmpty(builder.DataSource) || builder.DataSource == ":memory:")
            return builder.ConnectionString;

        if (!Path.IsPathRooted(builder.DataSource))
            builder.DataSource = Path.GetFullPath(Path.Combine(contentRootPath, builder.DataSource));

        Directory.CreateDirectory(Path.GetDirectoryName(builder.DataSource)!);
        return builder.ConnectionString;
    }
}
