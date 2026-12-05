using Core;
using Core.Abstractions;
using Core.Domain;
using Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

/// <summary>
/// Каталог книг у SQLite через EF Core за незміненим контрактом IBookStore. Читання — AsNoTracking
/// (рядки лише перетворюються на Book, відстежувати їх нема чого), запис — через SaveChanges.
/// Рядок БД стає доменним об'єктом тільки через Book.Create, тож інваріанти перевіряються і тут.
/// Синхронні виклики — навчальне спрощення для сумісності з контрактом тижня 5.
/// </summary>
public sealed class EfBookStore(AppDbContext db) : IBookStore
{
    private const int SqliteConstraintError = 19; // SQLITE_CONSTRAINT (зокрема UNIQUE)

    public IReadOnlyList<Book> List() =>
        db.Books.AsNoTracking()
            .OrderBy(b => b.Isbn)
            .AsEnumerable() // далі — LINQ to Objects: Book.Create у SQL не перекладається
            .Select(ToDomain)
            .ToList();

    public Book? GetById(string id) =>
        db.Books.AsNoTracking().SingleOrDefault(b => b.Id == id) is { } row
            ? ToDomain(row)
            : null;

    public void Add(Book book)
    {
        ArgumentNullException.ThrowIfNull(book);

        // Перевірка до вставки дає зрозуміле повідомлення; catch нижче страхує від гонки двох запитів.
        if (db.Books.Any(b => b.Id == book.Id))
            throw new DomainException($"Книга з id={book.Id} уже існує.");
        if (db.Books.Any(b => b.Isbn == book.Isbn))
            throw new DomainException($"Книга з ISBN {book.Isbn} уже є в каталозі.");

        db.Books.Add(ToRow(book));
        SaveOrConflict($"Книга з ISBN {book.Isbn} уже є в каталозі.");
    }

    public bool Update(Book book)
    {
        ArgumentNullException.ThrowIfNull(book);

        BookRow? row = db.Books.SingleOrDefault(b => b.Id == book.Id);
        if (row is null)
            return false;
        if (db.Books.Any(b => b.Isbn == book.Isbn && b.Id != book.Id))
            throw new DomainException($"ISBN {book.Isbn} уже належить іншій книзі.");

        // Змінюємо лише поля каталогу; інвентарні примірники (Inventory) PUT не чіпає.
        row.Isbn = book.Isbn;
        row.Title = book.Title;
        row.Author = book.Author;
        row.Year = book.Year;
        row.Copies = book.Copies;
        SaveOrConflict($"ISBN {book.Isbn} уже належить іншій книзі.");
        return true;
    }

    public bool Remove(string id)
    {
        BookRow? row = db.Books.SingleOrDefault(b => b.Id == id);
        if (row is null)
            return false;

        db.Books.Remove(row); // примірники видаляє каскад (DeleteBehavior.Cascade)
        db.SaveChanges();
        return true;
    }

    private static Book ToDomain(BookRow row) =>
        Book.Create(row.Id, row.Isbn, row.Title, row.Author, row.Year, row.Copies);

    private static BookRow ToRow(Book book) => new()
    {
        Id = book.Id,
        Isbn = book.Isbn,
        Title = book.Title,
        Author = book.Author,
        Year = book.Year,
        Copies = book.Copies
    };

    // UNIQUE constraint failed → DomainException (а її DomainExceptionHandler перетворює на 409, не 500).
    private void SaveOrConflict(string conflictMessage)
    {
        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: SqliteConstraintError })
        {
            db.ChangeTracker.Clear(); // невдалий запис не має «висіти» в контексті
            throw new DomainException(conflictMessage, ex);
        }
    }
}
