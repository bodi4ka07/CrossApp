using System.Security.Cryptography;
using Api.Contracts;
using Api.Validation;
using Core.Abstractions;
using Core.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Endpoints;

/// <summary>
/// П'ять маршрутів каталогу книг. Сховище приходить параметром делегата з DI, а не зі статичного поля.
/// Варіанти відповідей перелічені в Results&lt;…&gt;: компілятор не дасть повернути щось інше, а OpenAPI
/// отримає з типів коди 200/201/204/404. 400 дає ValidationFilter, 409 — DomainExceptionHandler.
/// </summary>
public static class BookEndpoints
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public static void MapBooks(this WebApplication app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/books").WithTags("Books");

        // GET /api/books?page=1&pageSize=20&search=...&author=... → { items, total }.
        group.MapGet("/", Results<Ok<PagedResult<BookDto>>, ValidationProblem>
                (string? search, string? author, int? page, int? pageSize, IBookStore store) =>
            {
                int pageNumber = page ?? 1;
                int size = pageSize ?? DefaultPageSize;

                var errors = new Dictionary<string, string[]>();
                if (pageNumber < 1)
                    errors["page"] = ["Номер сторінки має бути не меншим за 1."];
                if (size < 1 || size > MaxPageSize)
                    errors["pageSize"] = [$"Розмір сторінки має бути від 1 до {MaxPageSize}."];
                if (errors.Count > 0)
                    return TypedResults.ValidationProblem(errors);

                return TypedResults.Ok(Query(store.List(), search, author, pageNumber, size));
            })
            .WithSummary("Список книг: сторінки (?page=&pageSize=), пошук (?search=), фільтр за автором (?author=)");

        group.MapGet("/{id}", Results<Ok<BookDto>, NotFound> (string id, IBookStore store) =>
                store.GetById(id) is { } found
                    ? TypedResults.Ok(found.ToDto())
                    : TypedResults.NotFound())
            .WithSummary("Книга за id");

        group.MapPost("/", (SaveBookRequest request, IBookStore store) =>
            {
                string id = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
                Book created = Book.Create(id, request.Isbn, request.Title, request.Author, request.Year, request.Copies);

                store.Add(created); // повторний ISBN → DomainException → 409 (DomainExceptionHandler)

                return TypedResults.Created($"/api/books/{created.Id}", created.ToDto());
            })
            .AddEndpointFilter<ValidationFilter<SaveBookRequest>>()
            .WithSummary("Створити книгу (201 + Location; 400 — валідація; 409 — ISBN уже є)")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{id}", Results<Ok<BookDto>, NotFound> (string id, SaveBookRequest request, IBookStore store) =>
            {
                // PUT повністю замінює стан: створюємо новий валідний Book з тим самим id.
                Book replacement = Book.Create(id, request.Isbn, request.Title, request.Author, request.Year, request.Copies);

                return store.Update(replacement) // ISBN іншої книги → DomainException → 409
                    ? TypedResults.Ok(replacement.ToDto())
                    : TypedResults.NotFound();
            })
            .AddEndpointFilter<ValidationFilter<SaveBookRequest>>()
            .WithSummary("Замінити книгу (400 — валідація; 404; 409 — ISBN належить іншій книзі)")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapDelete("/{id}", Results<NoContent, NotFound> (string id, IBookStore store) =>
                store.Remove(id) ? TypedResults.NoContent() : TypedResults.NotFound())
            .WithSummary("Видалити книгу");
    }

    // Пошук і сторінка. Порядок стабільний (назва, потім id), інакше сторінки «перестрибували» б між запитами.
    private static PagedResult<BookDto> Query(IEnumerable<Book> books, string? search, string? author, int page, int pageSize)
    {
        if (!string.IsNullOrWhiteSpace(author))
            books = books.Where(b => b.Author.Contains(author.Trim(), StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            books = books.Where(b =>
                b.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                b.Author.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                b.Isbn.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        List<Book> found = books
            .OrderBy(b => b.Title, StringComparer.OrdinalIgnoreCase)
            .ThenBy(b => b.Id, StringComparer.Ordinal)
            .ToList();

        List<BookDto> items = found
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(b => b.ToDto())
            .ToList();

        return new PagedResult<BookDto>(items, found.Count);
    }
}
