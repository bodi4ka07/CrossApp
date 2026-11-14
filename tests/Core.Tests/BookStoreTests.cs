using Core.Domain;
using Core.Storage;

namespace Core.Tests;

public class BookStoreTests
{
    private static Book NewBook(string id = "b1", string isbn = "978-966-10-5555-1", string title = "Чистий код",
        string author = "Роберт Мартін", int year = 2008, int copies = 3) =>
        Book.Create(id, isbn, title, author, year, copies);

    // ---- Book: інваріанти ----

    [Fact]
    public void Create_TrimsFields_AndNormalizesIsbnToUpperCase()
    {
        Book book = Book.Create(" b1 ", " 978-abc ", "  Назва ", " Автор  ", 2000, 1);

        Assert.Equal("b1", book.Id);
        Assert.Equal("978-ABC", book.Isbn);
        Assert.Equal("Назва", book.Title);
        Assert.Equal("Автор", book.Author);
    }

    [Theory]
    [InlineData("", "i", "t", "a")]
    [InlineData("b", " ", "t", "a")]
    [InlineData("b", "i", "", "a")]
    [InlineData("b", "i", "t", "   ")]
    public void Create_EmptyRequiredText_ThrowsArgumentException(string id, string isbn, string title, string author) =>
        Assert.Throws<ArgumentException>(() => Book.Create(id, isbn, title, author, 2000, 1));

    [Fact]
    public void Create_TooLongTitle_Throws() =>
        Assert.Throws<ArgumentException>(() =>
            Book.Create("b", "i", new string('x', Book.MaxTitleLength + 1), "a", 2000, 1));

    [Theory]
    [InlineData(1449)]
    [InlineData(0)]
    public void Create_YearTooEarly_Throws(int year) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Book.Create("b", "i", "t", "a", year, 1));

    [Fact]
    public void Create_YearInTheFuture_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Book.Create("b", "i", "t", "a", Book.MaxYear + 1, 1));

    [Fact]
    public void Create_NegativeCopies_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Book.Create("b", "i", "t", "a", 2000, -1));

    [Fact]
    public void Create_ZeroCopies_IsAllowed() =>
        Assert.Equal(0, Book.Create("b", "i", "t", "a", 2000, 0).Copies);

    // ---- InMemoryBookStore ----

    [Fact]
    public void AddThenGetById_ReturnsSameBook()
    {
        var store = new InMemoryBookStore();
        Book book = NewBook();

        store.Add(book);

        Assert.Same(book, store.GetById("b1"));
        Assert.Single(store.List());
    }

    [Fact]
    public void GetById_Missing_ReturnsNull() =>
        Assert.Null(new InMemoryBookStore().GetById("nope"));

    [Fact]
    public void Add_DuplicateIsbn_ThrowsDomainException_EvenWithDifferentCase()
    {
        var store = new InMemoryBookStore();
        store.Add(NewBook("b1", "978-abc"));

        Assert.Throws<DomainException>(() => store.Add(NewBook("b2", "978-ABC")));
        Assert.Single(store.List());
    }

    [Fact]
    public void Add_DuplicateId_ThrowsDomainException()
    {
        var store = new InMemoryBookStore();
        store.Add(NewBook("b1", "isbn-1"));

        Assert.Throws<DomainException>(() => store.Add(NewBook("b1", "isbn-2")));
    }

    [Fact]
    public void Update_ReplacesBook_AndKeepsId()
    {
        var store = new InMemoryBookStore();
        store.Add(NewBook());

        bool updated = store.Update(NewBook(title: "Інша назва", copies: 9));

        Assert.True(updated);
        Assert.Equal("Інша назва", store.GetById("b1")!.Title);
        Assert.Equal(9, store.GetById("b1")!.Copies);
    }

    [Fact]
    public void Update_Missing_ReturnsFalse() =>
        Assert.False(new InMemoryBookStore().Update(NewBook()));

    [Fact]
    public void Update_IsbnBelongsToAnotherBook_ThrowsDomainException_AndKeepsOldState()
    {
        var store = new InMemoryBookStore();
        store.Add(NewBook("b1", "isbn-1", title: "Перша"));
        store.Add(NewBook("b2", "isbn-2", title: "Друга"));

        Assert.Throws<DomainException>(() => store.Update(NewBook("b2", "isbn-1", title: "Підміна")));

        Assert.Equal("Друга", store.GetById("b2")!.Title);
    }

    [Fact]
    public void Remove_ReturnsTrueOnce_ThenFalse()
    {
        var store = new InMemoryBookStore();
        store.Add(NewBook());

        Assert.True(store.Remove("b1"));
        Assert.False(store.Remove("b1"));
        Assert.Null(store.GetById("b1"));
    }

    [Fact]
    public void List_ReturnsSnapshot_NotLiveView()
    {
        var store = new InMemoryBookStore();
        store.Add(NewBook("b1", "isbn-1"));
        var snapshot = store.List();

        store.Add(NewBook("b2", "isbn-2"));

        Assert.Single(snapshot);
        Assert.Equal(2, store.List().Count);
    }

    [Fact] // Singleton у DI: паралельні запити з тим самим ISBN → успішний рівно один
    public void ConcurrentAdds_WithSameIsbn_ExactlyOneSucceeds()
    {
        var store = new InMemoryBookStore();
        int succeeded = 0;

        Parallel.For(0, 50, i =>
        {
            try
            {
                store.Add(NewBook($"id-{i}", "same-isbn"));
                Interlocked.Increment(ref succeeded);
            }
            catch (DomainException)
            {
            }
        });

        Assert.Equal(1, succeeded);
        Assert.Single(store.List());
    }
}
