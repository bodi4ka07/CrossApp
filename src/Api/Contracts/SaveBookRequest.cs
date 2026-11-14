using Core.Domain;

namespace Api.Contracts;

/// <summary>
/// Вхідний DTO для POST і PUT. Id тут немає: його видає сервер (POST) або бере з маршруту (PUT).
/// Перевірка повертає словник «поле → повідомлення», який Minimal API перетворює на
/// ValidationProblemDetails (400); межі беруться з Book, щоб правила не розходилися з доменом.
/// </summary>
public sealed record SaveBookRequest(string Isbn, string Title, string Author, int Year, int Copies)
{
    public bool TryValidate(out Dictionary<string, string[]> errors)
    {
        var found = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(Isbn) || Isbn.Trim().Length > Book.MaxIsbnLength)
            found[nameof(Isbn)] = [$"ISBN обов'язковий, до {Book.MaxIsbnLength} символів."];

        if (string.IsNullOrWhiteSpace(Title) || Title.Trim().Length > Book.MaxTitleLength)
            found[nameof(Title)] = [$"Назва обов'язкова, до {Book.MaxTitleLength} символів."];

        if (string.IsNullOrWhiteSpace(Author) || Author.Trim().Length > Book.MaxAuthorLength)
            found[nameof(Author)] = [$"Автор обов'язковий, до {Book.MaxAuthorLength} символів."];

        if (Year < Book.MinYear || Year > Book.MaxYear)
            found[nameof(Year)] = [$"Рік має бути від {Book.MinYear} до {Book.MaxYear}."];

        if (Copies < 0)
            found[nameof(Copies)] = ["Кількість примірників не може бути від'ємною."];

        errors = found;
        return found.Count == 0;
    }
}
