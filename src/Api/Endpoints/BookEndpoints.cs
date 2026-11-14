using System.Security.Cryptography;
using Api.Contracts;
using Core;
using Core.Abstractions;
using Core.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Endpoints;

/// <summary>
/// П'ять маршрутів каталогу книг. Сховище приходить параметром делегата з DI, а не зі статичного поля.
/// Варіанти відповідей перелічені в Results&lt;…&gt;: компілятор не дасть повернути щось інше, а OpenAPI
/// отримає з типів усі коди (200/201/204/400/404/409).
/// </summary>
public static class BookEndpoints
{
    public static void MapBooks(this WebApplication app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/books").WithTags("Books");

        // GET /api/books?author=... — необов'язковий фільтр за автором (без урахування регістру, за частиною імені).
        group.MapGet("/", (string? author, IBookStore store) =>
            {
                IEnumerable<Book> books = store.List();
                if (!string.IsNullOrWhiteSpace(author))
                    books = books.Where(b => b.Author.Contains(author.Trim(), StringComparison.OrdinalIgnoreCase));

                return TypedResults.Ok(books
                    .OrderBy(b => b.Title, StringComparer.OrdinalIgnoreCase)
                    .Select(b => b.ToDto())
                    .ToList());
            })
            .WithSummary("Список книг (необов'язковий фільтр ?author=)");

        group.MapGet("/{id}", Results<Ok<BookDto>, NotFound> (string id, IBookStore store) =>
                store.GetById(id) is { } found
                    ? TypedResults.Ok(found.ToDto())
                    : TypedResults.NotFound())
            .WithSummary("Книга за id");

        group.MapPost("/", Results<Created<BookDto>, ValidationProblem, ProblemHttpResult>
                (SaveBookRequest request, IBookStore store) =>
            {
                if (!request.TryValidate(out Dictionary<string, string[]> errors))
                    return TypedResults.ValidationProblem(errors);

                string id = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
                Book created = Book.Create(id, request.Isbn, request.Title, request.Author, request.Year, request.Copies);

                try
                {
                    store.Add(created);
                }
                catch (DomainException ex)
                {
                    return Conflict(ex);
                }

                return TypedResults.Created($"/api/books/{created.Id}", created.ToDto());
            })
            .WithSummary("Створити книгу (201 + Location; 409, якщо ISBN уже є)")
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{id}", Results<Ok<BookDto>, NotFound, ValidationProblem, ProblemHttpResult>
                (string id, SaveBookRequest request, IBookStore store) =>
            {
                if (!request.TryValidate(out Dictionary<string, string[]> errors))
                    return TypedResults.ValidationProblem(errors);

                // PUT повністю замінює стан: створюємо новий валідний Book з тим самим id.
                Book replacement = Book.Create(id, request.Isbn, request.Title, request.Author, request.Year, request.Copies);

                try
                {
                    return store.Update(replacement)
                        ? TypedResults.Ok(replacement.ToDto())
                        : TypedResults.NotFound();
                }
                catch (DomainException ex)
                {
                    return Conflict(ex);
                }
            })
            .WithSummary("Замінити книгу (409, якщо ISBN належить іншій книзі)")
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/{id}", Results<NoContent, NotFound> (string id, IBookStore store) =>
                store.Remove(id) ? TypedResults.NoContent() : TypedResults.NotFound())
            .WithSummary("Видалити книгу");
    }

    // Порушення бізнес-правила — це 409, а не 500: клієнт може виправити запит. Текст — наш, без деталей винятку.
    private static ProblemHttpResult Conflict(DomainException ex) =>
        TypedResults.Problem(
            title: "Конфлікт з наявними даними.",
            detail: ex.Message,
            statusCode: StatusCodes.Status409Conflict);
}
