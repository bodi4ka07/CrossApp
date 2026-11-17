using Api.Contracts;
using Api.Validation;
using Core.Domain;
using FluentValidation.Results;

namespace Api.Tests;

/// <summary>Правила FluentValidation без HTTP: швидкі модульні тести окремих меж.</summary>
public class SaveBookRequestValidatorTests
{
    private readonly SaveBookRequestValidator _validator = new();

    private static SaveBookRequest Valid() => new("978-966-10-5555-1", "Чистий код", "Роберт Мартін", 2008, 3);

    [Fact]
    public void ValidRequest_HasNoErrors() =>
        Assert.True(_validator.Validate(Valid()).IsValid);

    [Fact]
    public void ErrorKeys_MatchContractFieldNames()
    {
        ValidationResult result = _validator.Validate(new SaveBookRequest("", "", "", 0, -1));

        IDictionary<string, string[]> errors = result.ToDictionary();
        Assert.Equal(new[] { "Author", "Copies", "Isbn", "Title", "Year" }, errors.Keys.Order().ToArray());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankIsbn_IsRejected(string isbn) =>
        Assert.False(_validator.Validate(Valid() with { Isbn = isbn }).IsValid);

    [Fact]
    public void Title_AtLimit_IsAccepted_OneOver_IsRejected()
    {
        Assert.True(_validator.Validate(Valid() with { Title = new string('x', Book.MaxTitleLength) }).IsValid);
        Assert.False(_validator.Validate(Valid() with { Title = new string('x', Book.MaxTitleLength + 1) }).IsValid);
    }

    [Theory]
    [InlineData(1449, false)]
    [InlineData(1450, true)]
    public void Year_LowerBound(int year, bool valid) =>
        Assert.Equal(valid, _validator.Validate(Valid() with { Year = year }).IsValid);

    [Fact]
    public void Year_UpperBound_IsCurrentYear()
    {
        Assert.True(_validator.Validate(Valid() with { Year = Book.MaxYear }).IsValid);
        Assert.False(_validator.Validate(Valid() with { Year = Book.MaxYear + 1 }).IsValid);
    }

    [Fact]
    public void Copies_Zero_IsAccepted_Negative_IsRejected()
    {
        Assert.True(_validator.Validate(Valid() with { Copies = 0 }).IsValid);
        Assert.False(_validator.Validate(Valid() with { Copies = -1 }).IsValid);
    }

    [Fact]
    public void NullStrings_DoNotThrow_AndAreRejected()
    {
        var request = new SaveBookRequest(null!, null!, null!, 2000, 1);

        Assert.False(_validator.Validate(request).IsValid);
    }
}
