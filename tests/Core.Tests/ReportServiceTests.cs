using Core.Reports;

namespace Core.Tests;

public class ReportServiceTests
{
    // 5) звіт на кількох наборах: чим коротший строк видачі, тим більше прострочених
    // (відкриті видачі: 2026-10-01 і 2026-10-10 і 2026-10-18; сьогодні 2026-10-20)
    [Theory]
    [InlineData(14, 1)] // строки: 10-15, 10-24, 11-01 → прострочена лише перша
    [InlineData(7, 2)]  // строки: 10-08, 10-17, 10-25 → прострочені перші дві
    [InlineData(30, 0)]
    public void OverdueLoans_CountsOnlyPastDue(int loanPeriodDays, int expected) =>
        Assert.Equal(expected,
            ReportService.OverdueLoans(TestData.Readers(), TestData.Today, loanPeriodDays).Count);

    [Fact] // 6) детермінований топ-N: однакова кількість видач → порядок за Id
    public void TopReaders_IsDeterministic()
    {
        IEnumerable<string> ids = ReportService.TopReaders(TestData.Readers(), 3).Select(r => r.ReaderId);

        Assert.Equal(new[] { "R-A", "R-B", "R-C" }, ids);
    }

    [Fact] // 7) порядок не залежить від порядку джерела
    public void TopReaders_DoesNotDependOnSourceOrder()
    {
        var reversed = TestData.Readers().Reverse().ToList();

        IEnumerable<string> ids = ReportService.TopReaders(reversed, 3).Select(r => r.ReaderId);

        Assert.Equal(new[] { "R-A", "R-B", "R-C" }, ids);
    }

    [Fact] // 8) порожнє джерело не падає
    public void Totals_OnEmptySource_ReturnsZeros()
    {
        var totals = ReportService.Totals([]);

        Assert.Equal((0, 0, 0d, 0), totals);
    }
}
