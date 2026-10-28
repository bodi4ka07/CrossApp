namespace Core.Reports;

/// <summary>Зведений DTO: книга (за ISBN), скільки в неї примірників і скільки всього було видач.</summary>
public sealed record BookLoansLine(string Isbn, string Title, int Copies, int LoansCount);
