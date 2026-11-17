using Api.Contracts;
using Core.Domain;
using FluentValidation;

namespace Api.Validation;

/// <summary>
/// Правила для SaveBookRequest. Межі беруться з Book, щоб API і домен не розходилися. Імена полів у
/// відповіді (Isbn, Title, …) збігаються з тими, що були до переходу на FluentValidation: контракт не змінився.
/// </summary>
public sealed class SaveBookRequestValidator : AbstractValidator<SaveBookRequest>
{
    public SaveBookRequestValidator()
    {
        RuleFor(x => x.Isbn)
            .Must(value => RequiredUpTo(value, Book.MaxIsbnLength))
            .WithMessage($"ISBN обов'язковий, до {Book.MaxIsbnLength} символів.");

        RuleFor(x => x.Title)
            .Must(value => RequiredUpTo(value, Book.MaxTitleLength))
            .WithMessage($"Назва обов'язкова, до {Book.MaxTitleLength} символів.");

        RuleFor(x => x.Author)
            .Must(value => RequiredUpTo(value, Book.MaxAuthorLength))
            .WithMessage($"Автор обов'язковий, до {Book.MaxAuthorLength} символів.");

        // Верхня межа — поточний рік: обчислюється під час перевірки, а не під час створення валідатора.
        RuleFor(x => x.Year)
            .Must(year => year >= Book.MinYear && year <= Book.MaxYear)
            .WithMessage(_ => $"Рік має бути від {Book.MinYear} до {Book.MaxYear}.");

        RuleFor(x => x.Copies)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Кількість примірників не може бути від'ємною.");
    }

    private static bool RequiredUpTo(string? value, int maxLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= maxLength;
}
