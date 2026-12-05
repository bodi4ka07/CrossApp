namespace Api.Contracts;

/// <summary>
/// Вхідний DTO для POST і PUT. Id тут немає: його видає сервер (POST) або бере з маршруту (PUT).
/// Правила перевірки лежать окремо, у SaveBookRequestValidator (FluentValidation), і викликаються
/// фільтром маршруту ValidationFilter, а не самим обробником.
/// </summary>
public sealed record SaveBookRequest(string Isbn, string Title, string Author, int Year, int Copies);
