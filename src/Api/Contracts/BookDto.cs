using Core.Domain;

namespace Api.Contracts;

/// <summary>
/// Вихідний DTO: усе, що клієнт бачить про книгу. Імена полів JSON (camelCase) — частина контракту,
/// на який спиратиметься Blazor-клієнт. Доменний Book у JSON не віддається.
/// </summary>
public sealed record BookDto(string Id, string Isbn, string Title, string Author, int Year, int Copies);

public static class BookMapping
{
    public static BookDto ToDto(this Book book) =>
        new(book.Id, book.Isbn, book.Title, book.Author, book.Year, book.Copies);
}
