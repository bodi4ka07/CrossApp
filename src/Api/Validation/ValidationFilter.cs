using FluentValidation;
using FluentValidation.Results;

namespace Api.Validation;

/// <summary>
/// Фільтр маршруту: перевіряє аргумент типу T валідатором із DI до виклику обробника. Помилки йдуть у
/// ValidationProblem (400, словник «поле → повідомлення»); обробник отримує лише коректні дані.
/// Підключається так: <c>.AddEndpointFilter&lt;ValidationFilter&lt;SaveBookRequest&gt;&gt;()</c>.
/// </summary>
public sealed class ValidationFilter<T>(IValidator<T> validator) : IEndpointFilter where T : class
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        T? argument = context.Arguments.OfType<T>().FirstOrDefault();
        if (argument is null)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [typeof(T).Name] = ["Тіло запиту обов'язкове."]
            });

        ValidationResult result = await validator.ValidateAsync(argument, context.HttpContext.RequestAborted);
        return result.IsValid
            ? await next(context)
            : TypedResults.ValidationProblem(result.ToDictionary());
    }
}
