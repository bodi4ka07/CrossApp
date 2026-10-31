using Core.Domain;
using Core.Events;
using Core.Services;
using Core.Storage;

namespace Core.Tests;

public class LendingServiceTests
{
    [Fact] // 1) інваріант: відмова DomainException і незмінний стан
    public void IssueCopy_WhenAlreadyIssued_Throws_AndKeepsState()
    {
        var store = new InMemoryLibraryStore();
        var service = new LendingService(store);
        Reader first = service.RegisterReader("Перший", "first@example.com");
        Reader second = service.RegisterReader("Другий", "second@example.com");
        BookCopy copy = service.AddBook("978-0-00-000000-0", "Книга");
        service.IssueCopy(first.Id, copy.Id, TestData.Today);

        Assert.Throws<DomainException>(() => service.IssueCopy(second.Id, copy.Id, TestData.Today));

        Assert.True(store.GetCopy(copy.Id)!.IsIssued);
        Assert.Empty(store.GetReader(second.Id)!.Loans);
        Assert.Single(store.GetReader(first.Id)!.Loans);
    }

    [Fact] // 2) повернення невиданого примірника
    public void Return_WhenNotIssued_ThrowsDomainException()
    {
        BookCopy copy = BookCopy.Create("C-1", "978-0-00-000000-0", "Книга");

        Assert.Throws<DomainException>(() => copy.Return());
        Assert.False(copy.IsIssued);
    }

    [Fact] // 3) подія як спосіб перевірки: рівно одна після успіху
    public void AddBook_RaisesChangedExactlyOnce()
    {
        var service = new LendingService(new InMemoryLibraryStore());
        var events = new List<LibraryChangedEventArgs>();
        service.Changed += (_, e) => events.Add(e);

        BookCopy copy = service.AddBook("978-0-00-000000-0", "Книга");

        LibraryChangedEventArgs only = Assert.Single(events);
        Assert.Equal(LibraryChangeKind.BookAdded, only.Kind);
        Assert.Equal(copy.Id, only.CopyId);
    }

    [Fact] // 4) відмова не піднімає подію
    public void IssueCopy_WhenFails_RaisesNoEvent()
    {
        var service = new LendingService(new InMemoryLibraryStore());
        int count = 0;
        service.Changed += (_, _) => count++;

        Assert.Throws<DomainException>(() => service.IssueCopy("R-999", "C-999", TestData.Today));

        Assert.Equal(0, count);
    }
}
