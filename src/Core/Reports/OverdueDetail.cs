namespace Core.Reports;

/// <summary>Зведений DTO: прострочена видача разом із назвою книги (результат Join видач і примірників).</summary>
public sealed record OverdueDetail(
    string ReaderName, string CopyId, string Title, DateOnly DueDate, int DaysOverdue);
