namespace Core;

/// <summary>
/// Технічна помилка сховища: пошкоджений або нечитабельний файл даних. Це не порушення бізнес-правила
/// (DomainException): початковий виняток (JsonException, IOException) зберігається в InnerException.
/// </summary>
public sealed class StorageException : Exception
{
    public StorageException(string message) : base(message) { }

    public StorageException(string message, Exception inner) : base(message, inner) { }
}
