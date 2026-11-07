using System.Reflection;
using Core.Configuration;
using Microsoft.Extensions.Configuration;

/// <summary>
/// Збирання конфігурації (єдине місце, де Cli знає про джерела налаштувань). Порядок джерел: наступне
/// перекриває попередні: appsettings.json → appsettings.{профіль}.json → user-secrets →
/// змінні CROSSAPP_… → аргументи командного рядка.
/// </summary>
internal static class AppSettings
{
    public const string EnvironmentVariable = "CROSSAPP_ENVIRONMENT";
    public const string DataPathVariable = "CROSSAPP_DATA_PATH";

    public static IConfiguration Build(string[] args)
    {
        string profile = Environment.GetEnvironmentVariable(EnvironmentVariable) ?? "Development";

        return new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .AddJsonFile($"appsettings.{profile}.json", optional: true)
            .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
            .AddEnvironmentVariables(prefix: "CROSSAPP_")
            .AddCommandLine(args)
            .Build();
    }

    public static AppOptions Bind(IConfiguration config)
    {
        AppOptions options = config.Get<AppOptions>() ?? new AppOptions();

        // Проста змінна CROSSAPP_DATA_PATH перекриває розділ Storage:DataPath (FileName лишається з файлу).
        string? simple = Environment.GetEnvironmentVariable(DataPathVariable);
        if (string.IsNullOrWhiteSpace(simple))
            return options;

        return new AppOptions
        {
            EnvironmentName = options.EnvironmentName,
            Logging = options.Logging,
            Library = options.Library,
            Storage = new StorageOptions { DataPath = simple, FileName = options.Storage.FileName }
        };
    }
}
