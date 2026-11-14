namespace Core.Domain;

/// <summary>
/// Книга в каталозі бібліотеки (ISBN, назва, автор, рік, кількість примірників). Це не те саме, що
/// BookCopy: примірник — фізичний екземпляр на полиці з видачами, а книга — запис каталогу, який
/// віддає HTTP API. Усі перевірки в Create, тож некоректну книгу створити неможливо.
/// </summary>
public sealed class Book
{
    public const int MaxIsbnLength = 20;
    public const int MaxTitleLength = 200;
    public const int MaxAuthorLength = 100;
    public const int MinYear = 1450; // початок книгодрукування в Європі

    /// <summary>Найпізніший допустимий рік видання — поточний.</summary>
    public static int MaxYear => DateTime.UtcNow.Year;

    public string Id { get; }
    public string Isbn { get; }
    public string Title { get; }
    public string Author { get; }
    public int Year { get; }
    public int Copies { get; }

    private Book(string id, string isbn, string title, string author, int year, int copies)
    {
        Id = id;
        Isbn = isbn;
        Title = title;
        Author = author;
        Year = year;
        Copies = copies;
    }

    public static Book Create(string id, string isbn, string title, string author, int year, int copies)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Ідентифікатор книги обов'язковий", nameof(id));
        if (string.IsNullOrWhiteSpace(isbn) || isbn.Trim().Length > MaxIsbnLength)
            throw new ArgumentException($"ISBN обов'язковий, до {MaxIsbnLength} символів", nameof(isbn));
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > MaxTitleLength)
            throw new ArgumentException($"Назва обов'язкова, до {MaxTitleLength} символів", nameof(title));
        if (string.IsNullOrWhiteSpace(author) || author.Trim().Length > MaxAuthorLength)
            throw new ArgumentException($"Автор обов'язковий, до {MaxAuthorLength} символів", nameof(author));
        if (year < MinYear || year > MaxYear)
            throw new ArgumentOutOfRangeException(nameof(year), year, $"Рік має бути від {MinYear} до {MaxYear}");
        if (copies < 0)
            throw new ArgumentOutOfRangeException(nameof(copies), copies, "Кількість примірників не може бути від'ємною");

        // ISBN нормалізуємо до верхнього регістру (як у BookCopy): унікальність не залежить від регістру.
        return new Book(id.Trim(), isbn.Trim().ToUpperInvariant(), title.Trim(), author.Trim(), year, copies);
    }

    public override string ToString() => $"{Isbn} «{Title}», {Author}, {Year} ({Copies} прим.)";
}
