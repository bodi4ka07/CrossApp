using Core.Abstractions;
using Core.Domain;

namespace Core.Storage;

/// <summary>
/// Каталог книг у пам'яті. У DI він живе як Singleton, а HTTP-запити надходять паралельно, тому
/// кожна операція виконується під одним lock: перевірка унікальності ISBN і запис — єдина атомарна дія.
/// </summary>
public sealed class InMemoryBookStore : IBookStore
{
    private readonly Dictionary<string, Book> _books = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();

    public IReadOnlyList<Book> List()
    {
        lock (_gate)
            return _books.Values.ToList(); // копія: читач не бачить змін, що відбуваються після повернення
    }

    public Book? GetById(string id)
    {
        lock (_gate)
            return _books.GetValueOrDefault(id);
    }

    public void Add(Book book)
    {
        ArgumentNullException.ThrowIfNull(book);
        lock (_gate)
        {
            if (_books.ContainsKey(book.Id))
                throw new DomainException($"Книга з id={book.Id} уже існує.");
            if (IsbnTaken(book.Isbn, exceptId: null))
                throw new DomainException($"Книга з ISBN {book.Isbn} уже є в каталозі.");

            _books.Add(book.Id, book);
        }
    }

    public bool Update(Book book)
    {
        ArgumentNullException.ThrowIfNull(book);
        lock (_gate)
        {
            if (!_books.ContainsKey(book.Id))
                return false;
            if (IsbnTaken(book.Isbn, exceptId: book.Id))
                throw new DomainException($"ISBN {book.Isbn} уже належить іншій книзі.");

            _books[book.Id] = book;
            return true;
        }
    }

    public bool Remove(string id)
    {
        lock (_gate)
            return _books.Remove(id);
    }

    // Викликається лише під lock. Isbn у Book уже нормалізовано, тож порівняння точне.
    private bool IsbnTaken(string isbn, string? exceptId) =>
        _books.Values.Any(b => b.Isbn == isbn && !string.Equals(b.Id, exceptId, StringComparison.OrdinalIgnoreCase));
}
