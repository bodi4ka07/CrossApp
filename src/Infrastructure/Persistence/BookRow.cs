namespace Infrastructure.Persistence;

/// <summary>
/// Модель зберігання книги каталогу (таблиця Books). Це не доменна сутність: публічні сетери й навігація
/// потрібні лише EF Core. У домен рядок перетворюється тільки через Book.Create, щоб не обходити інваріанти.
/// </summary>
public sealed class BookRow
{
    public string Id { get; set; } = "";
    public string Isbn { get; set; } = "";
    public string Title { get; set; } = "";
    public string Author { get; set; } = "";
    public int Year { get; set; }

    /// <summary>Кількість примірників у каталозі — те саме поле, що Book.Copies.</summary>
    public int Copies { get; set; }

    /// <summary>
    /// Інвентарні примірники книги (зв'язок 1:N). У Book навігації немає: це persistence-деталь,
    /// яку пише окрема операція інвентаризації, а не звичайний PUT каталогу.
    /// </summary>
    public List<CopyRow> Inventory { get; set; } = [];
}
