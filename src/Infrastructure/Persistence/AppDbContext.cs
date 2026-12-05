using Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

/// <summary>
/// Одиниця роботи EF Core: відстежує зміни рядків і формує SQL під час SaveChanges.
/// Не потокобезпечний, тому в Api зареєстрований як Scoped — окремий екземпляр на HTTP-запит.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public const int MaxIdLength = 32;
    public const int MaxInventoryNumberLength = 32;
    public const int MaxConditionLength = 30;

    public DbSet<BookRow> Books => Set<BookRow>();
    public DbSet<CopyRow> Copies => Set<CopyRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BookRow>(book =>
        {
            book.ToTable("Books");
            book.HasKey(b => b.Id);
            // NOCASE: як і в InMemoryBookStore, /api/books/ABC і /api/books/abc — та сама книга.
            book.Property(b => b.Id).HasMaxLength(MaxIdLength).UseCollation("NOCASE");
            // Довжини беремо з доменних констант, щоб схема БД і Book.Create не розійшлися.
            book.Property(b => b.Isbn).IsRequired().HasMaxLength(Book.MaxIsbnLength);
            book.Property(b => b.Title).IsRequired().HasMaxLength(Book.MaxTitleLength);
            book.Property(b => b.Author).IsRequired().HasMaxLength(Book.MaxAuthorLength);
            book.Property(b => b.Year).IsRequired();
            book.Property(b => b.Copies).IsRequired();
            book.HasIndex(b => b.Isbn).IsUnique();

            // 1:N: книга має багато примірників; видалення книги видаляє і її примірники.
            book.HasMany(b => b.Inventory)
                .WithOne(c => c.Book)
                .HasForeignKey(c => c.BookId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CopyRow>(copy =>
        {
            copy.ToTable("Copies");
            copy.HasKey(c => c.Id);
            copy.Property(c => c.BookId).IsRequired().HasMaxLength(MaxIdLength).UseCollation("NOCASE");
            copy.Property(c => c.InventoryNumber).IsRequired().HasMaxLength(MaxInventoryNumberLength);
            copy.Property(c => c.Condition).IsRequired().HasMaxLength(MaxConditionLength);
            copy.Property(c => c.IsIssued).IsRequired();
            copy.HasIndex(c => c.InventoryNumber).IsUnique();
        });
    }
}
