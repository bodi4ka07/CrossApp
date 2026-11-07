using Core.Abstractions;
using Core.Domain;

namespace Core.Storage;

/// <summary>
/// Файлове сховище: кеш у пам'яті, дозавантаження при першому зверненні,
/// запис на диск після кожної зміни. На диск ідуть DTO, а не сутності;
/// при читанні FromDto проходить ті самі інваріанти, що й створення.
/// Шлях до файлу приходить ззовні (з конфігурації), сховище його не вигадує.
/// </summary>
public sealed class FileLibraryStore(string path) : ILibraryStore
{
    private readonly Dictionary<string, BookCopy> _copies = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Reader> _readers = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _path = Path.GetFullPath(path);
    private bool _loaded;

    private void EnsureLoaded()
    {
        if (_loaded) return;

        if (File.Exists(_path))
        {
            (List<BookCopy> copies, List<Reader> readers) = LibraryJson.Read(_path);
            foreach (BookCopy copy in copies)
                _copies[copy.Id] = copy;
            foreach (Reader reader in readers)
                _readers[reader.Id] = reader;
        }

        _loaded = true;
    }

    // Формат файлу, кирилиця й атомарний запис (.tmp + File.Move) — в одному місці, у LibraryJson.
    private void Flush() => LibraryJson.Write(_path, _copies.Values, _readers.Values);

    public IReadOnlyList<BookCopy> ListCopies()
    {
        EnsureLoaded();
        return _copies.Values.ToList();
    }

    public BookCopy? GetCopy(string id)
    {
        EnsureLoaded();
        return _copies.GetValueOrDefault(id);
    }

    public void AddCopy(BookCopy copy)
    {
        ArgumentNullException.ThrowIfNull(copy);
        EnsureLoaded();
        if (_copies.ContainsKey(copy.Id))
            throw new InvalidOperationException($"Примірник з id={copy.Id} уже існує.");
        _copies.Add(copy.Id, copy);
        Flush();
    }

    public void UpdateCopy(BookCopy copy)
    {
        ArgumentNullException.ThrowIfNull(copy);
        EnsureLoaded();
        if (!_copies.ContainsKey(copy.Id))
            throw new InvalidOperationException($"Немає примірника з id={copy.Id}.");
        _copies[copy.Id] = copy;
        Flush();
    }

    public IReadOnlyList<Reader> ListReaders()
    {
        EnsureLoaded();
        return _readers.Values.ToList();
    }

    public Reader? GetReader(string id)
    {
        EnsureLoaded();
        return _readers.GetValueOrDefault(id);
    }

    public void AddReader(Reader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        EnsureLoaded();
        if (_readers.ContainsKey(reader.Id))
            throw new InvalidOperationException($"Читач з id={reader.Id} уже існує.");
        _readers.Add(reader.Id, reader);
        Flush();
    }

    public void UpdateReader(Reader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        EnsureLoaded();
        if (!_readers.ContainsKey(reader.Id))
            throw new InvalidOperationException($"Немає читача з id={reader.Id}.");
        _readers[reader.Id] = reader;
        Flush();
    }
}