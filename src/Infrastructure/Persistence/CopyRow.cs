namespace Infrastructure.Persistence;

/// <summary>
/// Фізичний примірник книги на полиці (таблиця Copies): інвентарний номер, стан, чи виданий.
/// Дочірня сторона зв'язку BookRow 1:N CopyRow; зовнішній ключ — BookId.
/// </summary>
public sealed class CopyRow
{
    public int Id { get; set; }
    public string BookId { get; set; } = "";
    public string InventoryNumber { get; set; } = "";

    /// <summary>Стан примірника: «новий», «добрий», «зношений» тощо.</summary>
    public string Condition { get; set; } = "";

    public bool IsIssued { get; set; }

    public BookRow Book { get; set; } = null!;
}
