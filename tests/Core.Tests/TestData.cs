using Core.Domain;

namespace Core.Tests;

/// <summary>Невеличкий фіксований набір даних для тестів (не залежить від SampleData і від диска).</summary>
internal static class TestData
{
    /// <summary>Умовне «сьогодні» для звітів: тести не залежать від годинника.</summary>
    public static readonly DateOnly Today = new(2026, 10, 20);

    /// <summary>
    /// R-A: 2 видачі (відкрита 2026-10-01, повернена); R-B: 2 видачі (відкрита 2026-10-10, повернена);
    /// R-C: 1 видача (відкрита 2026-10-18); R-D: без видач.
    /// </summary>
    public static IReadOnlyList<Reader> Readers()
    {
        Reader a = Reader.Register("R-A", "Андрій", "a@example.com");
        Reader b = Reader.Register("R-B", "Богдана", "b@example.com");
        Reader c = Reader.Register("R-C", "Сергій", "c@example.com");
        Reader d = Reader.Register("R-D", "Дарина", "d@example.com");

        BookCopy c1 = BookCopy.Create("C-1", "978-0-00-000001-0", "Книга 1");
        BookCopy c2 = BookCopy.Create("C-2", "978-0-00-000002-0", "Книга 2");
        BookCopy c3 = BookCopy.Create("C-3", "978-0-00-000003-0", "Книга 3");
        BookCopy c4 = BookCopy.Create("C-4", "978-0-00-000004-0", "Книга 4");
        BookCopy c5 = BookCopy.Create("C-5", "978-0-00-000005-0", "Книга 5");

        a.TakeLoan("L-A1", c1, new DateOnly(2026, 10, 1));
        Loan returnedA = a.TakeLoan("L-A2", c2, new DateOnly(2026, 9, 1));
        a.ReturnLoan(returnedA, c2, new DateOnly(2026, 9, 5));

        b.TakeLoan("L-B1", c3, new DateOnly(2026, 10, 10));
        Loan returnedB = b.TakeLoan("L-B2", c4, new DateOnly(2026, 9, 1));
        b.ReturnLoan(returnedB, c4, new DateOnly(2026, 9, 5));

        c.TakeLoan("L-C1", c5, new DateOnly(2026, 10, 18));

        return [a, b, c, d];
    }
}
