namespace Core.Reports;

/// <summary>Результат вимірювання одного варіанта звіту.</summary>
public sealed record BenchResult(string Name, double Milliseconds, int Rows);
