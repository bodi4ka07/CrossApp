using Core;
using Core.Abstractions;
using Core.Configuration;
using Core.Domain;
using Core.Dto;
using Core.Events;
using Core.Import;
using Core.Reports;
using Core.Services;
using Core.Storage;
using Microsoft.Extensions.Configuration;

// Пошкоджений файл даних (StorageException) показується зрозумілим повідомленням, а не стектрейсом.
AppDomain.CurrentDomain.UnhandledException += (_, e) =>
{
    if (e.ExceptionObject is StorageException storageError)
    {
        Console.WriteLine($"Помилка даних: {storageError.Message}");
        Environment.Exit(1);
    }
};

// Лабораторна 9: конфігурація. Файл даних, строк видачі й рівень логу беруться з appsettings.json,
// user-secrets, змінних CROSSAPP_… та аргументів, а не з літералів у коді.
IConfiguration appConfig;
AppOptions appOptions;
try
{
    appConfig = AppSettings.Build(args);
    appOptions = AppSettings.Bind(appConfig);
}
catch (Exception ex) when (ex is FileNotFoundException or InvalidDataException or FormatException or InvalidOperationException)
{
    Console.WriteLine($"Не вдалося прочитати конфігурацію: {ex.Message}");
    return 2;
}

string dataFilePath = appOptions.Storage.ResolveFullPath(AppContext.BaseDirectory);
string samplesDir = Path.Combine(AppContext.BaseDirectory, "samples"); // приклади копіюються поруч із програмою

// Лабораторна 6: події сервісу, підписка з Cli (логи в консоль і в logs/app.log).
if (args.Contains("--events"))
{
    RunEventsDemo();
    return 0;
}

// Лабораторна 6, додаткове: INotificationSink через конструктор + Action<string> в імпорті.
if (args.Contains("--extra"))
{
    RunExtraDemo();
    return 0;
}

// Лабораторна 8: асинхронний імпорт зі скасуванням (Ctrl+C або --cancel-after <мс>).
if (args.Contains("--import-async"))
    return await RunImportAsync();

// Лабораторна 7: підкоманди звітів. Прапорці (--file, --cache) назвою звіту не вважаються.
string? reportCommand = args.FirstOrDefault(a => !a.StartsWith("--"));
if (reportCommand is not null && reportCommand.StartsWith("report-"))
    return RunReport(reportCommand);

// Лабораторна 9: експорт/імпорт усієї колекції в JSON і перегляд налаштувань.
if (reportCommand is "export" or "import" or "config")
    return RunDataCommand(reportCommand);

// Без аргументів або лише з --file: сервісний сценарій лабораторної 5.
// Старий імпорт (лаб. 3) тепер запускається з явним шляхом: -- data/sample.csv
if (args.Length == 0 || args.All(a => a is "--file" or "--cache" or "--lending"))
{
    RunLendingDemo(args.Contains("--file"));
    return 0;
}

if (args.Contains("--domain"))
{
    string domainArgPath = args.FirstOrDefault(a => a != "--domain") ?? Path.Combine(samplesDir, "sample.csv");
    RunDomainDemo(domainArgPath);
    return 0;
}

if (args.Contains("--mixed"))
{
    string mixedArgPath = args.FirstOrDefault(a => a != "--mixed") ?? Path.Combine(samplesDir, "sample-mixed.csv");
    RunMixedDemo(mixedArgPath);
    return 0;
}

string path = args.Length > 0 ? args[0] : Path.Combine(samplesDir, "sample.csv");

if (!File.Exists(path))
{
    Console.WriteLine($"Файл не знайдено: {Path.GetFullPath(path)}");
    return 1;
}

ImportResult<BookDto> result = Path.GetExtension(path).ToLowerInvariant() switch
{
    ".csv" => BookCsvImporter.Load(path),
    ".json" => BookJsonImporter.Load(path),
    var ext => throw new NotSupportedException($"Непідтримуване розширення файлу: {ext}")
};

Console.WriteLine($"Завантажено записів: {result.Items.Count}");
foreach (BookDto b in result.Items.Take(5))
    Console.WriteLine($"  {b.Id,-6} {b.Isbn,-18} {b.Title,-30} {b.Year}");

if (result.Errors.Count > 0)
{
    Console.WriteLine($"Пропущено рядків: {result.Errors.Count}");
    foreach (string e in result.Errors)
        Console.WriteLine($"  ! {e}");
}

int total = result.Items.Count + result.Errors.Count;
double errorRate = total == 0 ? 0 : result.Errors.Count * 100.0 / total;
Console.WriteLine($"Статистика: усього {total} / прийнято {result.Items.Count} / пропущено {result.Errors.Count} / {errorRate:F1}% помилок");

return 0;

void RunMixedDemo(string mixedPath)
{
    if (!File.Exists(mixedPath))
    {
        Console.WriteLine($"Файл не знайдено: {Path.GetFullPath(mixedPath)}");
        return;
    }

    ImportResult<LibraryRecord> mixed = LibraryMixedImporter.Load(mixedPath);

    int bookCount = mixed.Items.Count(r => r is BookRecord);
    int readerCount = mixed.Items.Count(r => r is ReaderRecord);

    Console.WriteLine($"Змішаний імпорт: книг {bookCount}, читачів {readerCount}");
    foreach (LibraryRecord record in mixed.Items)
    {
        string line = record switch
        {
            BookRecord b => $"  [Книга] {b.Book.Id} {b.Book.Title}",
            ReaderRecord r => $"  [Читач] {r.Reader.Id} {r.Reader.FullName}",
            _ => "  [?]"
        };
        Console.WriteLine(line);
    }

    if (mixed.Errors.Count > 0)
    {
        Console.WriteLine($"Пропущено рядків: {mixed.Errors.Count}");
        foreach (string e in mixed.Errors)
            Console.WriteLine($"  ! {e}");
    }
}

void RunDomainDemo(string booksPath)
{
    DateOnly issuedOn = new(2026, 10, 1);

    Console.WriteLine("=== Сценарій 1: успіх ===");

    Reader reader = Reader.Register("R-001", "Жегістовський Богдан", "bohdan@example.com");
    BookCopy copy = BookCopy.Create("C-001", "978-966-10-5555-1", "Чистий код");
    Console.WriteLine(reader);
    Console.WriteLine(copy);

    Loan loan = reader.TakeLoan("L-001", copy, issuedOn);
    Console.WriteLine(loan);
    Console.WriteLine(copy);
    Console.WriteLine($"Відкритих видач у читача: {reader.OpenLoansCount}");

    reader.ReturnLoan(loan, copy, issuedOn.AddDays(14));
    Console.WriteLine(loan);
    Console.WriteLine(copy);
    Console.WriteLine($"Тривалість видачі: {loan.DurationInDays(issuedOn.AddDays(14))} дн.");

    Console.WriteLine();
    Console.WriteLine("=== Стани видачі (enum + переходи) ===");
    BookCopy wrongCopy = BookCopy.Create("C-009", "978-966-10-5555-9", "Випадкова книга");
    Loan mistaken = reader.TakeLoan("L-009", wrongCopy, issuedOn);
    Console.WriteLine($"{mistaken.Status}: {mistaken}");
    mistaken.Cancel(wrongCopy);
    Console.WriteLine($"{mistaken.Status}: {mistaken}");
    Console.WriteLine(wrongCopy);

    Console.WriteLine();
    Console.WriteLine("=== Мапінг сутність ↔ DTO ===");
    LoanDto loanDto = loan.ToDto();
    Loan restored = Loan.FromDto(loanDto);
    Console.WriteLine($"ToDto:   {loanDto}");
    Console.WriteLine($"FromDto: {restored}");

    Console.WriteLine();
    Console.WriteLine("=== Сценарій 2: порушення інваріантів ===");

    BookCopy issuedCopy = BookCopy.Create("C-002", "978-966-10-5555-2", "Рефакторинг");
    issuedCopy.Issue();

    TryDo("порожній ISBN", () => BookCopy.Create("C-003", "   ", "Патерни"));
    TryDo("порожня назва книги", () => BookCopy.Create("C-008", "978-966-10-5555-8", " "));
    TryDo("некоректний email", () => Reader.Register("R-002", "Іван Петренко", "ivan-at-example"));
    TryDo("повторна видача примірника", () => issuedCopy.Issue());
    TryDo("повернення невиданого примірника", () => copy.Return());
    TryDo("дата повернення раніше дати видачі",
        () => Loan.FromDto(new LoanDto("L-002", "C-002", "R-001", issuedOn, issuedOn.AddDays(-3))));
    TryDo("повторне закриття видачі", () => loan.Close(copy, issuedOn.AddDays(20)));
    TryDo("закриття скасованої видачі", () => mistaken.Close(wrongCopy, issuedOn.AddDays(2)));
    TryDo("невідомий стан у DTO",
        () => Loan.FromDto(new LoanDto("L-003", "C-002", "R-001", issuedOn, null, "Lost")));
    TryDo("стан Returned без дати повернення",
        () => Loan.FromDto(new LoanDto("L-004", "C-002", "R-001", issuedOn, null, "Returned")));
    TryDo("перевищення ліміту відкритих видач", () =>
    {
        Reader greedy = Reader.Register("R-003", "Олена Коваль", "olena@example.com");
        for (int i = 1; i <= Reader.MaxOpenLoans + 1; i++)
            greedy.TakeLoan($"L-1{i:00}", BookCopy.Create($"C-1{i:00}", "978-000-00-0000-0", $"Книга {i}"), issuedOn);
    });
    TryDo("закриття видачі чужим примірником", () =>
    {
        BookCopy ownCopy = BookCopy.Create("C-004", "978-966-10-5555-4", "Чиста архітектура");
        BookCopy otherCopy = BookCopy.Create("C-005", "978-966-10-5555-5", "Предметно-орієнтоване проєктування");
        Loan active = Loan.Open("L-005", ownCopy, "R-001", issuedOn);
        active.Close(otherCopy, issuedOn.AddDays(3));
    });
    TryDo("повернення видачі іншого читача", () =>
    {
        Reader other = Reader.Register("R-004", "Марія Шевчук", "maria@example.com");
        BookCopy otherBook = BookCopy.Create("C-006", "978-966-10-5555-6", "Алгоритми");
        Loan foreign = other.TakeLoan("L-006", otherBook, issuedOn);
        reader.ReturnLoan(foreign, otherBook, issuedOn.AddDays(5));
    });
    TryDo("порожній ідентифікатор читача",
        () => Loan.Open("L-007", copy, "   ", issuedOn));

    Console.WriteLine();
    Console.WriteLine($"Стан після всіх відмов: {copy}; відкритих видач у читача: {reader.OpenLoansCount}");

    Console.WriteLine();
    Console.WriteLine("=== Додаткове завдання: ImportResult<BookDto> → сутності ===");
    if (!File.Exists(booksPath))
    {
        Console.WriteLine($"Файл не знайдено: {Path.GetFullPath(booksPath)}");
        return;
    }

    ImportResult<BookDto> imported = Path.GetExtension(booksPath).ToLowerInvariant() switch
    {
        ".json" => BookJsonImporter.Load(booksPath),
        _ => BookCsvImporter.Load(booksPath)
    };

    ImportResult<BookCopy> domain = BookCopyAssembler.ToDomain(imported);
    Console.WriteLine($"Створено примірників: {domain.Items.Count}, не пройшли перевірки: {domain.Errors.Count}");
    foreach (BookCopy c in domain.Items.Take(5))
        Console.WriteLine($"  {c}");
    foreach (string e in domain.Errors)
        Console.WriteLine($"  ! {e}");
}

static void TryDo(string title, Action action)
{
    try
    {
        action();
        Console.WriteLine($"  {title}: виняток НЕ спрацював — інваріант відсутній!");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"  {title}: {ex.GetType().Name} — {ex.Message}");
    }
}


void RunLendingDemo(bool useFile)
{
    // Composition root: вибір сховища делеговано StoreFactory (він теж у Cli).
    ILibraryStore store = StoreFactory.Create(args, dataFilePath);
    var service = new LendingService(store, loanDays: appOptions.Library.LoanDays);
    DateOnly lendToday = DateOnly.FromDateTime(DateTime.Today);

    Console.WriteLine($"Сховище: {store.GetType().Name}");
    if (useFile)
        Console.WriteLine($"Файл: {dataFilePath}");

    Console.WriteLine();
    Console.WriteLine("=== Сценарій 1: успіх ===");
    BookCopy lendBook = service.AddBook("978-0-00-000000-0", "Нова книга");
    Reader lendReader = service.RegisterReader("Тестовий Читач", "reader@example.com");
    Console.WriteLine($"Додано: {lendBook}");
    Console.WriteLine($"Зареєстровано: {lendReader}");

    Loan lendLoan = service.IssueCopy(lendReader.Id, lendBook.Id, lendToday);
    Console.WriteLine($"Видано: {lendLoan}");
    Console.WriteLine($"Знайдено за id: {service.Find(lendBook.Id)}");

    service.ReturnCopy(lendReader.Id, lendBook.Id, lendToday.AddDays(7));
    Console.WriteLine($"Повернено: {service.Find(lendBook.Id)}");

    IReadOnlyList<BookCopy> allCopies = service.All();
    Console.WriteLine($"Усього примірників у сховищі: {allCopies.Count}; останні 3:");
    foreach (BookCopy copyItem in allCopies.TakeLast(3))
        Console.WriteLine($"  {copyItem}");

    Console.WriteLine($"Пошук (Func): виданих зараз — {service.Search(c => c.IsIssued).Count}; " +
        $"з «код» у назві — {service.Search(c => c.Title.Contains("код", StringComparison.OrdinalIgnoreCase)).Count}");

    if (store is CachingLibraryStore caching)
        Console.WriteLine($"Кеш: влучань {caching.Hits}, промахів {caching.Misses}");

    Console.WriteLine();
    Console.WriteLine("=== Сценарій 2: відмови ===");
    TryDo("неіснуючий читач", () => service.IssueCopy("R-999", lendBook.Id, lendToday));
    TryDo("неіснуючий примірник", () => service.IssueCopy(lendReader.Id, "C-999", lendToday));
    TryDo("повернення без відкритої видачі", () => service.ReturnCopy(lendReader.Id, lendBook.Id, lendToday));
    TryDo("дубль id примірника", () => store.AddCopy(lendBook));
}

void RunEventsDemo()
{
    ILibraryStore store = StoreFactory.Create(args, dataFilePath);
    var service = new LendingService(store, loanDays: appOptions.Library.LoanDays);
    DateOnly today = DateOnly.FromDateTime(DateTime.Today);

    // Лог-файл живе в Cli: Core про файлову систему для логів нічого не знає.
    string logPath = Path.Combine(AppContext.BaseDirectory, "logs", "app.log");
    Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);

    // Підписник 1: локальний метод (щоб потім можна було відписатися).
    void OnLibraryChanged(object? sender, LibraryChangedEventArgs e)
    {
        string line = ChangeFormat.Line(e);
        Console.WriteLine(line);
        File.AppendAllText(logPath, line + Environment.NewLine);
    }

    service.Changed += OnLibraryChanged;

    // Підписник 2: лямбда із замиканням над локальною змінною. Викликається після першого, в порядку підписки.
    int changes = 0;
    service.Changed += (_, _) => changes++;

    Console.WriteLine($"Сховище: {store.GetType().Name}");
    Console.WriteLine($"Лог: {logPath}");
    Console.WriteLine();
    Console.WriteLine("=== Події ===");
    Reader reader = service.RegisterReader("Читач для подій", "events@example.com"); // події немає: це не зміна книжкового фонду
    BookCopy book = service.AddBook("978-0-00-000000-1", "Книга для подій");
    service.IssueCopy(reader.Id, book.Id, today);
    Console.WriteLine($"Подій отримано: {changes}");

    Console.WriteLine();
    Console.WriteLine("=== Відмова: події немає ===");
    TryDo("повторна видача виданого примірника", () => service.IssueCopy(reader.Id, book.Id, today));
    TryDo("неіснуючий читач", () => service.IssueCopy("R-999", book.Id, today));
    Console.WriteLine($"Подій отримано: {changes} (відмови не додали жодної)");

    Console.WriteLine();
    Console.WriteLine("=== Func замість події ===");
    foreach (BookCopy issued in service.FindAll(c => c.IsIssued))
        Console.WriteLine($"  видано: {issued}");

    Console.WriteLine();
    Console.WriteLine("=== Після відписки ===");
    service.Changed -= OnLibraryChanged;
    service.ReturnCopy(reader.Id, book.Id, today.AddDays(7)); // тиха операція: підписка керована
    Console.WriteLine($"Подій отримано: {changes} (+1 лише від лямбди-лічильника; у консолі й логу рядка немає)");
    Console.WriteLine($"Стан примірника: {service.Find(book.Id)}");
}

void RunExtraDemo()
{
    // --- Додаткове 1: приймачі сповіщень передаються сервісу через конструктор (ручний DI) ---
    string sinkLogPath = Path.Combine(AppContext.BaseDirectory, "logs", "sinks.log");
    INotificationSink[] sinks = [new ConsoleSink(), new FileSink(sinkLogPath)];
    ILibraryStore sinkStore = StoreFactory.Create(args, dataFilePath);
    var sinkService = new LendingService(sinkStore, sinks, appOptions.Library.LoanDays);
    DateOnly sinkToday = DateOnly.FromDateTime(DateTime.Today);

    Console.WriteLine("=== Додаткове 1: INotificationSink (ConsoleSink + FileSink) ===");
    Console.WriteLine($"Файл приймача: {sinkLogPath}");
    Reader sinkReader = sinkService.RegisterReader("Читач для приймачів", "sinks@example.com");
    BookCopy sinkBook = sinkService.AddBook("978-0-00-000000-2", "Книга для приймачів");
    sinkService.IssueCopy(sinkReader.Id, sinkBook.Id, sinkToday);
    sinkService.ReturnCopy(sinkReader.Id, sinkBook.Id, sinkToday.AddDays(3));

    // --- Додаткове 2: Action<string> як параметр методу імпорту ---
    Console.WriteLine();
    Console.WriteLine("=== Додаткове 2: Action<string> у BookCsvImporter.Load ===");
    string csvFile = Path.Combine(samplesDir, "sample.csv");
    if (!File.Exists(csvFile))
    {
        Console.WriteLine($"Файл не знайдено: {Path.GetFullPath(csvFile)}");
        return;
    }

    int skippedCount = 0;
    ImportResult<BookDto> importReport = BookCsvImporter.Load(csvFile, message =>
    {
        skippedCount++; // замикання над локальною змінною
        Console.WriteLine($"  пропущено: {message}");
    });
    Console.WriteLine($"Прийнято {importReport.Items.Count}, звітів через Action: {skippedCount}");
}

int RunReport(string command)
{
    ILibraryStore reportStore = StoreFactory.Create(args, dataFilePath);
    var reportService = new LendingService(reportStore, loanDays: appOptions.Library.LoanDays);

    switch (command)
    {
        case "report-top":
            PrintReaders(ReportService.TopReaders(reportService.AllReaders(), 5));
            break;
        case "report-overdue":
            PrintOverdue(ReportService.OverdueLoans(reportService.AllReaders(), DateOnly.FromDateTime(DateTime.Today), appOptions.Library.LoanDays));
            break;
        case "report-groups":
            IReadOnlyList<GroupSummary> groups = ReportService.ByPublisher(reportService.All());
            if (groups.Count == 0)
                Console.WriteLine("  (порожньо)");
            foreach (GroupSummary g in groups)
                Console.WriteLine($"  {g.Key,-18} примірників: {g.Count,3}  виданих: {g.IssuedCount,3}");
            break;
        case "report-sum":
            var totals = ReportService.Totals(reportService.All());
            Console.WriteLine($"  примірників {totals.Copies}, виданих {totals.Issued}, " +
                $"середня кількість примірників на книгу {totals.AvgCopiesPerTitle:F2}, макс {totals.MaxCopiesPerTitle}");
            break;
        case "report-lazy":
            RunLazyDemo(reportService);
            break;
        case "report-join":
            IReadOnlyList<OverdueDetail> details = ReportService.OverdueWithTitles(
                reportService.AllReaders(), reportService.All(), DateOnly.FromDateTime(DateTime.Today), appOptions.Library.LoanDays);
            if (details.Count == 0)
                Console.WriteLine("  (прострочених немає)");
            foreach (OverdueDetail d in details)
                Console.WriteLine($"  {d.ReaderName,-24} {d.CopyId,-8} {d.Title,-36} до {d.DueDate:yyyy-MM-dd}  {d.DaysOverdue,3} дн.");
            break;
        case "report-popular":
            IReadOnlyList<BookLoansLine> popular = ReportService.PopularBooks(
                reportService.AllReaders(), reportService.All(), 5);
            if (popular.Count == 0)
                Console.WriteLine("  (порожньо)");
            foreach (BookLoansLine b in popular)
                Console.WriteLine($"  {b.Title,-36} {b.Isbn,-18} примірників: {b.Copies,2}  видач: {b.LoansCount,2}");
            break;
        case "report-query":
            IReadOnlyList<GroupSummary> byMethod = ReportService.ByPublisher(reportService.All());
            IReadOnlyList<GroupSummary> bySyntax = ReportService.ByPublisherQuery(reportService.All());
            foreach (GroupSummary g in bySyntax)
                Console.WriteLine($"  {g.Key,-18} примірників: {g.Count,3}  виданих: {g.IssuedCount,3}");
            Console.WriteLine($"  Методний і запитний синтаксис дали однаковий результат: {byMethod.SequenceEqual(bySyntax)}");
            break;
        case "report-bench":
            const int benchCount = 100_000;
            Console.WriteLine($"  Генерація {benchCount:N0} примірників...");
            IReadOnlyList<BookCopy> generated = ReportBenchmark.Generate(benchCount);
            foreach (BenchResult r in ReportBenchmark.Run(generated))
                Console.WriteLine($"  {r.Name,-48} {r.Milliseconds,8:F1} мс  (груп: {r.Rows})");
            break;
        default:
            Console.WriteLine("report-top | report-overdue | report-groups | report-sum | report-lazy | " +
                "report-join | report-popular | report-query | report-bench");
            return 1;
    }

    return 0;
}

static void PrintReaders(IReadOnlyList<ReaderLine> lines)
{
    if (lines.Count == 0)
        Console.WriteLine("  (порожньо)");
    foreach (ReaderLine l in lines)
        Console.WriteLine($"  {l.FullName,-24} {l.ReaderId,-6} видач: {l.LoansCount,3}  відкритих: {l.OpenLoans,2}");
}

static void PrintOverdue(IReadOnlyList<OverdueLine> lines)
{
    if (lines.Count == 0)
        Console.WriteLine("  (прострочених немає)");
    foreach (OverdueLine l in lines)
        Console.WriteLine($"  {l.ReaderName,-24} {l.CopyId,-8} видано {l.IssuedOn:yyyy-MM-dd}  " +
            $"до {l.DueDate:yyyy-MM-dd}  прострочено {l.DaysOverdue,3} дн.");
}

// Крок 3 методички: відкладене виконання. Джерело — локальний список, бо All() щоразу дає новий знімок.
void RunLazyDemo(LendingService lazyService)
{
    List<BookCopy> source = lazyService.All().ToList();
    IEnumerable<BookCopy> query = ReportService.IssuedQuery(source); // запит побудовано, не виконано

    Console.WriteLine($"Виданих до змін: {query.Count()}");
    source.Add(BookCopy.Create("C-TMP1", "978-000-00-0000-1", "Тимчасовий примірник", isIssued: true));
    Console.WriteLine($"Виданих після змін: {query.Count()}"); // число інше: запит виконується заново

    List<BookCopy> snapshot = query.ToList(); // результат зафіксовано
    source.Clear();
    Console.WriteLine($"У знімку лишилось: {snapshot.Count}"); // не змінюється
}

// Лабораторна 8: асинхронний імпорт каталогу видань зі скасуванням.
// -- --import-async [шлях.json] [--cancel-after <мс>] [--timeout <мс>] [--generate <кількість>]
//                    [--stream] [--progress] [--file]
async Task<int> RunImportAsync()
{
    ILibraryStore importStore = StoreFactory.Create(args, dataFilePath);
    var importService = new LendingService(importStore, loanDays: appOptions.Library.LoanDays);

    using var cts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

    int cancelAt = Array.IndexOf(args, "--cancel-after");
    if (cancelAt >= 0 && cancelAt + 1 < args.Length && int.TryParse(args[cancelAt + 1], out int cancelMs))
        cts.CancelAfter(TimeSpan.FromMilliseconds(cancelMs));

    // --timeout: окремий таймер (зв'язаний токен у сервісі), щоб відрізнити його від Ctrl+C.
    int timeoutAt = Array.IndexOf(args, "--timeout");
    int timeoutMs = timeoutAt >= 0 && timeoutAt + 1 < args.Length && int.TryParse(args[timeoutAt + 1], out int t) ? t : 0;

    bool useStream = args.Contains("--stream");
    IProgress<int>? progress = args.Contains("--progress")
        ? new SyncProgress<int>(percent => Console.Write($"\r  Імпорт: {percent,3}%"))
        : null;

    int pathAt = Array.IndexOf(args, "--import-async") + 1;
    string importPath = pathAt < args.Length && !args[pathAt].StartsWith("--")
        ? args[pathAt]
        : Path.Combine(samplesDir, "sample.json");

    // Для демо скасування: згенерувати великий тимчасовий файл (видаляється у finally).
    string? generatedPath = null;
    int generateAt = Array.IndexOf(args, "--generate");
    int generateCount = generateAt >= 0 && generateAt + 1 < args.Length && int.TryParse(args[generateAt + 1], out int n) ? n : 0;

    try
    {
        if (generateCount > 0)
        {
            generatedPath = Path.Combine(Path.GetTempPath(), $"books-{Guid.NewGuid():N}.json");
            await using (var output = new FileStream(generatedPath, FileMode.Create, FileAccess.Write,
                FileShare.None, 4096, useAsync: true))
            {
                IEnumerable<BookDto> generated = Enumerable.Range(1, generateCount).Select(i =>
                    new BookDto($"G-{i:000000}", $"978-966-{i % 50:00}-{i % 10}", $"Книга {i}", 2000 + i % 25));
                await System.Text.Json.JsonSerializer.SerializeAsync(output, generated, cancellationToken: cts.Token);
            }

            importPath = generatedPath;
            Console.WriteLine($"Згенеровано {generateCount:N0} записів у тимчасовому файлі.");
        }

        var importer = new JsonBookImporter();
        int added;
        if (useStream)
            added = await importService.ImportStreamAsync(importer, importPath, cts.Token);
        else if (timeoutMs > 0)
            added = await importService.ImportWithTimeoutAsync(
                importer, importPath, TimeSpan.FromMilliseconds(timeoutMs), cts.Token, progress);
        else
            added = await importService.ImportAsync(importer, importPath, cts.Token, progress);

        if (progress is not null)
            Console.WriteLine(); // завершити рядок із відсотками
        Console.WriteLine($"Сховище: {importStore.GetType().Name}");
        Console.WriteLine($"Імпортовано записів: {added}" + (useStream ? " (потоково)" : ""));
        return 0;
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine();
        Console.WriteLine("Імпорт скасовано.");
        return 2;
    }
    catch (TimeoutException ex)
    {
        Console.WriteLine();
        Console.WriteLine($"Імпорт перервано за таймаутом: {ex.Message}");
        return 3;
    }
    catch (DomainException ex)
    {
        Console.WriteLine($"Дані відхилено: {ex.Message}");
        return 1;
    }
    catch (FileNotFoundException)
    {
        Console.WriteLine($"Файл не знайдено: {Path.GetFullPath(importPath)}");
        return 1;
    }
    catch (System.Text.Json.JsonException ex)
    {
        Console.WriteLine($"Файл пошкоджено (не JSON): {ex.Message}");
        return 1;
    }
    finally
    {
        if (generatedPath is not null && File.Exists(generatedPath))
            File.Delete(generatedPath);
    }
}

// Лабораторна 9: export (поточне сховище → JSON-файл із конфігурації), import (JSON → пам'ять), config.
int RunDataCommand(string command)
{
    Console.WriteLine($"Профіль    : {appOptions.EnvironmentName} (рівень логу {appOptions.Logging.MinimumLevel})");
    Console.WriteLine($"Файл даних : {dataFilePath}");

    // Секрет ніколи не друкуємо: лише факт наявності й довжина.
    string? apiKey = appConfig["Integration:ApiKey"];
    Console.WriteLine(apiKey is null ? "ApiKey     : не заданий" : $"ApiKey     : присутній, довжина {apiKey.Length}");

    if (appOptions.Logging.IsDetailed)
        Console.WriteLine($"[debug] базовий каталог: {AppContext.BaseDirectory}; поточний каталог: {Environment.CurrentDirectory}");

    try
    {
        switch (command)
        {
            case "export":
                ILibraryStore source = StoreFactory.Create(args, dataFilePath);
                IReadOnlyList<BookCopy> exportCopies = source.ListCopies();
                IReadOnlyList<Reader> exportReaders = source.ListReaders();
                LibraryJson.Write(dataFilePath, exportCopies, exportReaders);
                if (appOptions.Logging.IsDetailed)
                    Console.WriteLine($"[debug] записано в {dataFilePath}.tmp, потім File.Move з заміною");
                Console.WriteLine($"Експортовано: примірників {exportCopies.Count}, читачів {exportReaders.Count}, " +
                    $"видач {CountLoans(exportReaders)}.");
                break;

            case "import":
                if (!File.Exists(dataFilePath))
                {
                    Console.WriteLine("Файл даних не знайдено. Спершу виконайте: export");
                    return 1;
                }

                (List<BookCopy> importedCopies, List<Reader> importedReaders) = LibraryJson.Read(dataFilePath);
                var imported = new InMemoryLibraryStore(importedCopies, importedReaders);
                Console.WriteLine($"Імпортовано: примірників {importedCopies.Count}, читачів {importedReaders.Count}, " +
                    $"видач {CountLoans(importedReaders)}.");
                foreach (BookCopy c in imported.ListCopies().Take(5))
                    Console.WriteLine($"  {c}");
                break;
        }

        return 0;
    }
    catch (StorageException ex)
    {
        Console.WriteLine($"Помилка даних: {ex.Message}");
        return 1;
    }
    catch (ArgumentException ex) when (command == "import")
    {
        Console.WriteLine($"Помилка даних: файл містить повторювані id ({ex.Message})");
        return 1;
    }
}

static int CountLoans(IReadOnlyList<Reader> readers)
{
    int loans = 0;
    foreach (Reader reader in readers)
        loans += reader.Loans.Count;
    return loans;
}