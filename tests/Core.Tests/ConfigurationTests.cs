using Core.Configuration;

namespace Core.Tests;

public class ConfigurationTests
{
    [Fact] // 21) відносний шлях відлічується від базового каталогу, а не від поточного
    public void ResolveFullPath_RelativePath_IsCombinedWithBaseDirectory()
    {
        string baseDir = Path.Combine(Path.GetTempPath(), "crossapp-base");
        var options = new StorageOptions { DataPath = "data", FileName = "library.json" };

        string result = options.ResolveFullPath(baseDir);

        Assert.Equal(Path.GetFullPath(Path.Combine(baseDir, "data", "library.json")), result);
    }

    [Fact] // 22) абсолютний шлях береться як є і не залежить від базового каталогу
    public void ResolveFullPath_AbsolutePath_IgnoresBaseDirectory()
    {
        string absolute = Path.Combine(Path.GetTempPath(), "crossapp-absolute");
        var options = new StorageOptions { DataPath = absolute, FileName = "items.json" };

        string result = options.ResolveFullPath(Path.Combine(Path.GetTempPath(), "somewhere-else"));

        Assert.Equal(Path.GetFullPath(Path.Combine(absolute, "items.json")), result);
    }

    [Fact] // 23) визначення шляху не має побічних ефектів: каталог не створюється
    public void ResolveFullPath_DoesNotCreateDirectory()
    {
        string baseDir = Path.Combine(Path.GetTempPath(), $"crossapp-{Guid.NewGuid():N}");
        var options = new StorageOptions();

        string result = options.ResolveFullPath(baseDir);

        Assert.False(Directory.Exists(Path.GetDirectoryName(result)));
    }

    [Theory] // 24) детальний лог лише для Debug і Trace (без урахування регістру)
    [InlineData("Debug", true)]
    [InlineData("debug", true)]
    [InlineData("Trace", true)]
    [InlineData("Information", false)]
    [InlineData("Warning", false)]
    public void LoggingOptions_IsDetailed_OnlyForDebugAndTrace(string level, bool expected) =>
        Assert.Equal(expected, new LoggingOptions { MinimumLevel = level }.IsDetailed);

    [Fact] // 25) значення за замовчуванням: без конфігурації застосунок має робочі налаштування
    public void AppOptions_Defaults_AreUsable()
    {
        var options = new AppOptions();

        Assert.Equal("data", options.Storage.DataPath);
        Assert.Equal("library.json", options.Storage.FileName);
        Assert.Equal(14, options.Library.LoanDays);
    }
}
