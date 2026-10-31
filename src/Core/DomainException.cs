namespace Core;

/// <summary>
/// Порушення бізнес-правила предметної області (наприклад, повторна видача виданого примірника).
/// Некоректні аргументи методу лишаються ArgumentException, а технічні помилки файлу чи JSON
/// (IOException, JsonException) не маскуються під доменні.
/// </summary>
public sealed class DomainException : Exception
{
    public DomainException(string message) : base(message) { }

    public DomainException(string message, Exception inner) : base(message, inner) { }
}
