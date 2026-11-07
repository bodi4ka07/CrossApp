using Core;
using Core.Abstractions;
using Core.Storage;

/// <summary>
/// Фабрика сховищ: вибір реалізації за аргументами командного рядка.
/// Лежить у Cli, а не в Core, бо знає конкретні класи (це частина composition root).
/// </summary>
internal static class StoreFactory
{
    /// <param name="dataFilePath">Повний шлях до файлу даних; його визначає конфігурація, а не фабрика.</param>
    public static ILibraryStore Create(string[] args, string dataFilePath)
    {
        ILibraryStore store;
        if (args.Contains("--file"))
        {
            store = new FileLibraryStore(dataFilePath);
        }
        else
        {
            var (copies, readers) = SampleData.Library();
            store = new InMemoryLibraryStore(copies, readers);
        }

        return args.Contains("--cache") ? new CachingLibraryStore(store) : store;
    }
}
