using Core.Domain;

namespace Core.Abstractions;

/// <summary>
/// Контракт сховища каталогу книг, який використовує HTTP API. Нічого не знає про HTTP: на тижні 11
/// його реалізує EF Core + SQLite, а маршрути й формат відповідей лишаються без змін.
/// Сховище синхронне (як ILibraryStore): дані в пам'яті, і await не мав би що чекати.
/// </summary>
public interface IBookStore
{
    IReadOnlyList<Book> List();

    Book? GetById(string id);

    /// <exception cref="DomainException">Книга з таким ISBN уже є.</exception>
    void Add(Book book);

    /// <summary>Замінює книгу з тим самим Id. false, якщо такої книги немає.</summary>
    /// <exception cref="DomainException">ISBN уже належить іншій книзі.</exception>
    bool Update(Book book);

    /// <summary>true, якщо книгу видалено; false, якщо її не було.</summary>
    bool Remove(string id);
}
