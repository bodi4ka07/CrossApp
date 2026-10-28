using System.Diagnostics;
using Core.Domain;

namespace Core.Reports;

/// <summary>
/// Вимірювання часу звіту «примірники за видавцем» на згенерованих даних: де саме ставити ToList.
/// Нічого не друкує: повертає результати, а виводить їх Cli.
/// </summary>
public static class ReportBenchmark
{
    /// <summary>Детерміновані (seed) примірники: 50 видавців, приблизно чверть виданих.</summary>
    public static IReadOnlyList<BookCopy> Generate(int count, int seed = 42)
    {
        var random = new Random(seed);
        var copies = new List<BookCopy>(count);
        for (int i = 1; i <= count; i++)
        {
            int publisher = random.Next(1, 51);
            string isbn = $"978-966-{publisher:00}-{random.Next(0, 10)}"; // префікс видавця: «978-966-NN»
            copies.Add(BookCopy.Create($"G-{i:000000}", isbn, $"Книга {i}", isIssued: random.Next(4) == 0));
        }

        return copies;
    }

    public static IReadOnlyList<BenchResult> Run(IReadOnlyList<BookCopy> copies, int repeats = 5) =>
    [
        Measure("A: один ToList наприкінці", () => ReportService.ByPublisher(copies).Count, repeats),
        Measure("B: ToList після кожного кроку", () => ByPublisherEager(copies).Count, repeats),
        Measure("C: запит перебрано двічі (Count() + ToList())", () => TwiceEnumerated(copies), repeats),
        Measure("D: ToList один раз, Count по списку", () => MaterializedOnce(copies), repeats),
    ];

    private static BenchResult Measure(string name, Func<int> run, int repeats)
    {
        run(); // прогрів: перший виклик включає JIT-компіляцію
        var stopwatch = Stopwatch.StartNew();
        int rows = 0;
        for (int i = 0; i < repeats; i++)
            rows = run();
        stopwatch.Stop();
        return new BenchResult(name, stopwatch.Elapsed.TotalMilliseconds / repeats, rows);
    }

    // B: проміжні ToList() створюють зайві колекції в пам'яті на кожному кроці
    private static IReadOnlyList<GroupSummary> ByPublisherEager(IEnumerable<BookCopy> copies)
    {
        var groups = copies.GroupBy(c => ReportService.Publisher(c.Isbn), StringComparer.OrdinalIgnoreCase).ToList();
        var summaries = groups.Select(g => new GroupSummary(g.Key, g.Count(), g.Count(c => c.IsIssued))).ToList();
        return summaries.OrderByDescending(s => s.Count).ThenBy(s => s.Key, StringComparer.Ordinal).ToList();
    }

    private static IEnumerable<GroupSummary> BuildQuery(IEnumerable<BookCopy> copies) =>
        copies
            .GroupBy(c => ReportService.Publisher(c.Isbn), StringComparer.OrdinalIgnoreCase)
            .Select(g => new GroupSummary(g.Key, g.Count(), g.Count(c => c.IsIssued)));

    // C: незавершений запит використано двічі — весь ланцюжок виконується двічі
    private static int TwiceEnumerated(IEnumerable<BookCopy> copies)
    {
        IEnumerable<GroupSummary> query = BuildQuery(copies);
        int rows = query.Count();
        query.OrderByDescending(s => s.Count).ToList();
        return rows;
    }

    // D: результат матеріалізовано один раз і використано повторно
    private static int MaterializedOnce(IEnumerable<BookCopy> copies)
    {
        List<GroupSummary> list = BuildQuery(copies).ToList();
        int rows = list.Count;
        list.OrderByDescending(s => s.Count).ToList();
        return rows;
    }
}
