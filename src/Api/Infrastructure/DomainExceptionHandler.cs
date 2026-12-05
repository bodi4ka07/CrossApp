using Core;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Api.Infrastructure;

/// <summary>
/// Окремий обробник винятків: порушення бізнес-правила (DomainException) → 409 Conflict із ProblemDetails.
/// Усе інше він пропускає (повертає false), і далі діє стандартна обробка: 500 без стектрейсу.
/// Завдяки йому обробники маршрутів не містять try/catch.
/// </summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DomainException)
            return false;

        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;

        // Текст винятку — наш власний, доменний (без стектрейсу й назви типу).
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Конфлікт з наявними даними.",
                Detail = exception.Message,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.10"
            }
        });
    }
}
