using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Api.Tests;

/// <summary>
/// Інтеграційні тести над справжнім конвеєром ASP.NET Core (WebApplicationFactory): запит іде через
/// маршрутизацію, біндинг, фільтр валідації й обробники винятків, лише без мережі. Одна фабрика на клас,
/// тож сховище спільне; кожен тест бере унікальний ISBN.
/// </summary>
public class BookApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    private static object Body(string? isbn = null, string title = "Чистий код", string author = "Роберт Мартін",
        int year = 2008, int copies = 3) =>
        new { isbn = isbn ?? Guid.NewGuid().ToString("N")[..12], title, author, year, copies };

    private async Task<JsonElement> CreateAsync(object body)
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync("/api/books", body);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    // ---- Обов'язкове з методички ----

    [Fact]
    public async Task Post_ReturnsCreated_AndLocationLeadsToTheBook()
    {
        HttpResponseMessage created = await _client.PostAsJsonAsync("/api/books", Body(title: "Рефакторинг"));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Uri location = created.Headers.Location!;
        Assert.StartsWith("/api/books/", location.OriginalString);

        HttpResponseMessage fetched = await _client.GetAsync(location);
        Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
        JsonElement book = await fetched.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Рефакторинг", book.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Get_UnknownId_Returns404()
    {
        HttpResponseMessage response = await _client.GetAsync("/api/books/no-such-id");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CrudCycle_ThenGetAfterDelete_Returns404()
    {
        JsonElement created = await CreateAsync(Body(title: "Паттерни"));
        string id = created.GetProperty("id").GetString()!;
        string isbn = created.GetProperty("isbn").GetString()!;

        HttpResponseMessage updated = await _client.PutAsJsonAsync($"/api/books/{id}", Body(isbn, title: "Паттерни 2"));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal("Паттерни 2",
            (await updated.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/books/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/books/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/api/books/{id}")).StatusCode);
    }

    [Fact]
    public async Task Put_UnknownId_Returns404()
    {
        HttpResponseMessage response = await _client.PutAsJsonAsync("/api/books/no-such-id", Body());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---- Додаткове 2: валідація (FluentValidation через фільтр) ----

    [Fact]
    public async Task Post_InvalidBody_Returns400_WithFieldErrors()
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync("/api/books",
            new { isbn = "", title = "X", author = "", year = 1000, copies = -1 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        JsonElement errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("Isbn", out _));
        Assert.True(errors.TryGetProperty("Author", out _));
        Assert.True(errors.TryGetProperty("Year", out _));
        Assert.True(errors.TryGetProperty("Copies", out _));
        Assert.False(errors.TryGetProperty("Title", out _));
    }

    [Fact]
    public async Task Put_EmptyTitle_Returns400()
    {
        JsonElement created = await CreateAsync(Body());
        string id = created.GetProperty("id").GetString()!;

        HttpResponseMessage response = await _client.PutAsJsonAsync($"/api/books/{id}",
            Body(created.GetProperty("isbn").GetString(), title: ""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Post_Validation_RunsBeforeAnythingIsStored()
    {
        string isbn = "VALID-" + Guid.NewGuid().ToString("N")[..8];

        await _client.PostAsJsonAsync("/api/books", Body(isbn, title: ""));

        PagedResultShape page = await ListAsync($"search={isbn}");
        Assert.Equal(0, page.Total);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("")]
    [InlineData("{\"isbn\":\"1\",\"title\":\"X\",\"author\":\"Y\",\"year\":2000,\"copies\":\"abc\"}")]
    public async Task Post_UnreadableBody_Returns400_NotServerError(string json)
    {
        var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        HttpResponseMessage response = await _client.PostAsync("/api/books", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- Додаткове 3: DomainException → 409 ----

    [Fact]
    public async Task Post_DuplicateIsbn_Returns409_ProblemDetails_WithoutExceptionDetails()
    {
        string isbn = "DUP-" + Guid.NewGuid().ToString("N")[..8];
        await CreateAsync(Body(isbn));

        HttpResponseMessage response = await _client.PostAsJsonAsync("/api/books", Body(isbn, title: "Дубль"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        string text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Exception", text);
        Assert.DoesNotContain("StackTrace", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("уже є", text);
    }

    [Fact]
    public async Task Put_IsbnOfAnotherBook_Returns409()
    {
        string takenIsbn = "TAKEN-" + Guid.NewGuid().ToString("N")[..8];
        await CreateAsync(Body(takenIsbn));
        JsonElement other = await CreateAsync(Body());

        HttpResponseMessage response = await _client.PutAsJsonAsync(
            $"/api/books/{other.GetProperty("id").GetString()}", Body(takenIsbn));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // ---- Додаткове 1: пагінація й пошук ----

    private sealed record PagedResultShape(List<JsonElement> Items, int Total);

    private async Task<PagedResultShape> ListAsync(string query)
    {
        HttpResponseMessage response = await _client.GetAsync("/api/books?" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return new PagedResultShape(
            body.GetProperty("items").EnumerateArray().ToList(),
            body.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task List_ReturnsItemsAndTotal_AndSplitsIntoPages()
    {
        string author = "Автор-" + Guid.NewGuid().ToString("N")[..8];
        for (int i = 1; i <= 5; i++)
            await CreateAsync(Body(title: $"Том {i}", author: author));

        PagedResultShape first = await ListAsync($"author={author}&page=1&pageSize=2");
        PagedResultShape last = await ListAsync($"author={author}&page=3&pageSize=2");
        PagedResultShape beyond = await ListAsync($"author={author}&page=4&pageSize=2");

        Assert.Equal(5, first.Total);
        Assert.Equal(2, first.Items.Count);
        Assert.Equal("Том 1", first.Items[0].GetProperty("title").GetString());
        Assert.Single(last.Items);
        Assert.Equal("Том 5", last.Items[0].GetProperty("title").GetString());
        Assert.Empty(beyond.Items);
        Assert.Equal(5, beyond.Total);
    }

    [Fact]
    public async Task List_Search_MatchesTitleAuthorOrIsbn_IgnoringCase()
    {
        string marker = "Унікум" + Guid.NewGuid().ToString("N")[..6];
        await CreateAsync(Body(title: $"Книга {marker}"));
        await CreateAsync(Body(title: "Інша", author: $"Пан {marker}"));
        await CreateAsync(Body(title: "Без збігу"));

        PagedResultShape found = await ListAsync($"search={marker.ToUpperInvariant()}");

        Assert.Equal(2, found.Total);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=-1")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    public async Task List_InvalidPaging_Returns400(string query)
    {
        HttpResponseMessage response = await _client.GetAsync("/api/books?" + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_NonNumericPage_Returns400()
    {
        HttpResponseMessage response = await _client.GetAsync("/api/books?page=abc");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- Службове ----

    [Fact]
    public async Task Health_ReturnsOk() =>
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health")).StatusCode);

    [Fact]
    public async Task OpenApiDocument_DescribesBookRoutes_InDevelopment()
    {
        string json = await _client.GetStringAsync("/openapi/v1.json");

        Assert.Contains("/api/books", json);
        Assert.Contains("/api/books/{id}", json);
    }
}
