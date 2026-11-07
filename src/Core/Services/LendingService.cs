using Core.Abstractions;
using Core.Domain;
using Core.Events;

namespace Core.Services;

/// <summary>
/// Бізнес-операції бібліотеки. Залежить лише від інтерфейсу ILibraryStore,
/// слів «File» чи «Dictionary» тут немає. Інваріанти перевіряють сутності.
/// </summary>
public sealed class LendingService(
    ILibraryStore store, IEnumerable<INotificationSink>? sinks = null, int loanDays = LendingService.LoanPeriodDays)
{
    /// <summary>Строк видачі за замовчуванням, дн. У застосунку його задає конфігурація (Library:LoanDays).</summary>
    public const int LoanPeriodDays = 14;

    private readonly ILibraryStore _store = store ?? throw new ArgumentNullException(nameof(store));

    /// <summary>Стан бібліотеки змінився. Core лише повідомляє, що сталося; реакцію визначає підписник.</summary>
    public event EventHandler<LibraryChangedEventArgs>? Changed;

    // Додатково: приймачі, передані через конструктор (альтернатива події, див. README).
    private readonly List<INotificationSink> _sinks = sinks?.ToList() ?? [];

    private readonly int _loanDays = loanDays > 0
        ? loanDays
        : throw new ArgumentOutOfRangeException(nameof(loanDays), loanDays, "Строк видачі має бути додатним.");

    private void OnChanged(string copyId, LibraryChangeKind kind, string? readerId = null, DateOnly? dueDate = null)
    {
        var args = new LibraryChangedEventArgs(copyId, kind, readerId, dueDate);
        Changed?.Invoke(this, args);
        foreach (INotificationSink sink in _sinks)
            sink.Notify(args);
    }

    public BookCopy AddBook(string isbn, string title)
    {
        BookCopy copy = BookCopy.Create(NewId("C"), isbn, title);
        _store.AddCopy(copy);
        OnChanged(copy.Id, LibraryChangeKind.BookAdded); // після зміни, не до
        return copy;
    }

    public Reader RegisterReader(string fullName, string email)
    {
        Reader reader = Reader.Register(NewId("R"), fullName, email);
        _store.AddReader(reader);
        return reader;
    }

    public Loan IssueCopy(string readerId, string copyId, DateOnly issuedOn)
    {
        Reader reader = _store.GetReader(readerId)
            ?? throw new DomainException($"Немає читача з id={readerId}.");
        BookCopy copy = _store.GetCopy(copyId)
            ?? throw new DomainException($"Немає примірника з id={copyId}.");

        Loan loan = reader.TakeLoan(NewId("L"), copy, issuedOn); // перевірки лімітів і стану — в домені
        _store.UpdateCopy(copy);
        _store.UpdateReader(reader);
        OnChanged(copy.Id, LibraryChangeKind.CopyIssued, reader.Id, issuedOn.AddDays(_loanDays));
        return loan;
    }

    public void ReturnCopy(string readerId, string copyId, DateOnly returnedOn)
    {
        Reader reader = _store.GetReader(readerId)
            ?? throw new DomainException($"Немає читача з id={readerId}.");
        BookCopy copy = _store.GetCopy(copyId)
            ?? throw new DomainException($"Немає примірника з id={copyId}.");
        Loan loan = reader.FindOpenLoan(copyId)
            ?? throw new DomainException(
                $"У читача {readerId} немає відкритої видачі примірника {copyId}.");

        reader.ReturnLoan(loan, copy, returnedOn);
        _store.UpdateCopy(copy);
        _store.UpdateReader(reader);
        OnChanged(copy.Id, LibraryChangeKind.CopyReturned, reader.Id);
    }

    /// <summary>
    /// Асинхронний імпорт каталогу: імпортер приходить параметром (ручний DI), кожен доданий запис
    /// піднімає подію BookAdded. Уже наявні id пропускаються, тож повторний імпорт нічого не дублює.
    /// </summary>
    /// <param name="progress">Необов'язковий звіт про хід: відсотки 0–100, лише коли відсоток змінився.</param>
    public async Task<int> ImportAsync(
        IBookImporter importer, string path, CancellationToken ct = default, IProgress<int>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(importer);
        ct.ThrowIfCancellationRequested();

        IReadOnlyList<BookCopy> items = await importer.LoadAsync(path, ct);
        int total = items.Count;
        int processed = 0;
        int lastPercent = -1;
        int added = 0;
        foreach (BookCopy item in items)
        {
            ct.ThrowIfCancellationRequested();
            processed++;
            if (_store.GetCopy(item.Id) is null) // ідемпотентність імпорту: наявні id пропускаємо
            {
                _store.AddCopy(item);
                OnChanged(item.Id, LibraryChangeKind.BookAdded);
                added++;
            }

            ReportProgress(progress, processed, total, ref lastPercent);
        }

        if (total == 0)
            progress?.Report(100);

        return added;
    }

    /// <summary>
    /// Імпорт з тайм-аутом. Токен користувача (Ctrl+C) і таймер об'єднуються в один зв'язаний токен;
    /// якщо спрацював саме таймер, кидається TimeoutException, а скасування користувачем лишається
    /// OperationCanceledException — так їх можна відрізнити.
    /// </summary>
    public async Task<int> ImportWithTimeoutAsync(
        IBookImporter importer, string path, TimeSpan timeout,
        CancellationToken ct = default, IProgress<int>? progress = null)
    {
        using var timeoutCts = new CancellationTokenSource(timeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);
        try
        {
            return await ImportAsync(importer, path, linked.Token, progress);
        }
        catch (OperationCanceledException ex) when (timeoutCts.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            throw new TimeoutException($"Імпорт перевищив ліміт часу {timeout.TotalMilliseconds:N0} мс.", ex);
        }
    }

    /// <summary>
    /// Потоковий імпорт: записи обробляються по одному (await foreach), весь файл не тримається в пам'яті.
    /// Токен проходить у ітератор через WithCancellation завдяки [EnumeratorCancellation] в імпортері.
    /// </summary>
    public async Task<int> ImportStreamAsync(IBookStreamImporter importer, string path, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(importer);
        ct.ThrowIfCancellationRequested();

        int added = 0;
        await foreach (BookCopy item in importer.StreamAsync(path).WithCancellation(ct))
        {
            ct.ThrowIfCancellationRequested();
            if (_store.GetCopy(item.Id) is not null) continue;
            _store.AddCopy(item);
            OnChanged(item.Id, LibraryChangeKind.BookAdded);
            added++;
        }

        return added;
    }

    private static void ReportProgress(IProgress<int>? progress, int processed, int total, ref int lastPercent)
    {
        if (progress is null) return;
        int percent = processed * 100 / total;
        if (percent == lastPercent) return; // не засмічуємо підписника однаковими значеннями
        lastPercent = percent;
        progress.Report(percent);
    }

    public IReadOnlyList<BookCopy> All() => _store.ListCopies();

    public IReadOnlyList<Reader> AllReaders() => _store.ListReaders();

    public BookCopy? Find(string id) => _store.GetCopy(id);

    /// <summary>
    /// Пошук примірників за довільною умовою, наприклад <c>c => c.IsIssued</c>.
    /// Критерій задає той, хто викликає, а результат повертається значенням — тому тут Func, а не подія.
    /// </summary>
    public IReadOnlyList<BookCopy> FindAll(Func<BookCopy, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return _store.ListCopies().Where(predicate).ToList();
    }

    public IReadOnlyList<BookCopy> Search(Func<BookCopy, bool> predicate) => FindAll(predicate);

    private static string NewId(string prefix) => $"{prefix}-{Guid.NewGuid().ToString("N")[..8]}";
}