namespace Core.Configuration;

/// <summary>
/// Налаштування застосунку. Це прості класи без залежності від пакетів конфігурації:
/// заповнює їх Cli (appsettings.json → user-secrets → змінні середовища → аргументи), домен про
/// JSON-файли й user-secrets нічого не знає.
/// </summary>
public sealed class AppOptions
{
    public StorageOptions Storage { get; init; } = new();
    public LoggingOptions Logging { get; init; } = new();
    public LibraryOptions Library { get; init; } = new();
    public string EnvironmentName { get; init; } = "Development";
}

public sealed class StorageOptions
{
    public string DataPath { get; init; } = "data";
    public string FileName { get; init; } = "library.json";

    /// <summary>
    /// Повний шлях до файлу даних. Відносний DataPath відлічується від baseDir (Cli передає
    /// AppContext.BaseDirectory), а не від поточного робочого каталогу, тому запуск з будь-якого
    /// каталогу дає той самий файл. Абсолютний DataPath береться як є. Каталог тут не створюється:
    /// це робить запис у сховище.
    /// </summary>
    public string ResolveFullPath(string baseDir)
    {
        string root = Path.IsPathRooted(DataPath) ? DataPath : Path.Combine(baseDir, DataPath);
        return Path.GetFullPath(Path.Combine(root, FileName));
    }
}

public sealed class LoggingOptions
{
    /// <summary>Trace, Debug, Information, Warning, Error. У профілі Development зазвичай Debug.</summary>
    public string MinimumLevel { get; init; } = "Information";

    public bool IsDetailed =>
        MinimumLevel.Equals("Debug", StringComparison.OrdinalIgnoreCase) ||
        MinimumLevel.Equals("Trace", StringComparison.OrdinalIgnoreCase);
}

public sealed class LibraryOptions
{
    /// <summary>На скільки днів видається примірник (ключ Library:LoanDays).</summary>
    public int LoanDays { get; init; } = 14;
}
