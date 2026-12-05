# CrossApp

Наскрізний проєкт з крос-платформного програмування.

Предметна область: Бібліотека. Сутності: Book, BookCopy, Reader, Loan.
Призначення: облік видач примірників книг читачам і повернень.

## Структура solution

    CrossApp/
    ├── CrossApp.slnx
    ├── README.md
    ├── .gitignore
    ├── data/                          # вхідні файли (sample.csv, sample.json, ...)
    └── src/
        ├── Core/                      # бібліотека класів (без точки входу)
        │   ├── Core.csproj
        │   ├── EnvironmentInfo.cs
        │   ├── SampleData.cs          # початкові дані для демо і звітів (20 примірників, 6 читачів)
        │   ├── StorageException.cs    # технічна помилка файлу даних (лаб. 9)
        │   ├── Configuration/         # AppOptions: налаштування без залежності від пакетів (лаб. 9)
        │   ├── Abstractions/          # ILibraryStore — контракт сховища
        │   ├── Domain/                # сутності з поведінкою
        │   ├── Dto/                   # record-DTO
        │   ├── Import/                # імпорт CSV/JSON
        │   ├── Services/              # LendingService — бізнес-операції
        │   └── Storage/               # InMemoryLibraryStore, FileLibraryStore, LibraryJson
        └── Cli/                       # консольний застосунок, залежить від Core
            ├── Cli.csproj
            ├── AppSettings.cs         # збирання конфігурації (лаб. 9)
            ├── appsettings.json       # у git, без секретів; + .Development.json, .Production.json
            └── Program.cs             # composition root + сценарії

## Запуск

    dotnet build
    dotnet run --project src/Cli                      # лаб. 5: сховище в пам'яті
    dotnet run --project src/Cli -- --file            # лаб. 5: файлове сховище
    dotnet run --project src/Cli -- data/sample.csv   # лаб. 3: імпорт CSV/JSON
    dotnet run --project src/Cli -- --domain          # лаб. 4: демонстрація доменної моделі
    dotnet run --project src/Cli -- --mixed           # лаб. 3: змішаний імпорт

## Публікація

    dotnet publish src/Cli -c Release -r win-x64 --self-contained true -f net10.0 -o publish-sc
    dotnet publish src/Cli -c Release -r win-x64 --self-contained false -f net10.0 -o publish-fd

## Порівняння режимів публікації

| RID     | Режим               | Розмір publish | Потрібен встановлений runtime |
|---------|---------------------|----------------|--------------------------------|
| win-x64 | self-contained      | 76,68 МБ       | ні                              |
| win-x64 | framework-dependent | 0,19 МБ        | так (.NET 10)                   |

Self-contained публікація містить копію .NET runtime, тому працює на машині
без попередньо встановленого .NET, але займає значно більше місця.
Framework-dependent публікація містить лише код застосунку та залежності —
каталог маленький, але на цільовій машині обов'язково має бути встановлений
сумісний .NET 10 runtime.

## Multi-targeting

Core.csproj зібрано під `<TargetFrameworks>net8.0;net10.0</TargetFrameworks>` —
бібліотека компілюється окремо для кожного TFM (у bin/ з'являються підкаталоги
net8.0 і net10.0).

## Середовище

.NET SDK 10.0.400, Windows, автор: Жегістовський Богдан, ФЕІ-33

## Додаткове завдання (лабораторна 1)

Розмір self-contained публікації (папка publish):
- win-x64: 76,66 МБ
- linux-x64: 78,79 МБ

## Формат вхідного файлу (CSV)

Роздільник колонок — `;` (крапка з комою), кодування — UTF-8.
Колонки: `id;isbn;title;year`. Перший рядок-заголовок (`id;isbn;...`)
і порожні рядки пропускаються автоматично.

## Доменна модель (лабораторна 4)

Каталог `src/Core/Domain/` — сутності з поведінкою. Records з тижня 3
(`BookDto`, `ReaderDto`, `BookCopyDto`, `LoanDto`) лишаються DTO: вони переносять
дані, а сутність захищає правила. Зв'язок між ними — `ToDto()` / `FromDto(dto)`.

    src/Core/Domain/
    ├── BookCopy.cs            # примірник книги (виданий / на полиці)
    ├── Loan.cs                # видача примірника читачеві
    ├── LoanStatus.cs          # enum: Active / Returned / Cancelled
    ├── Reader.cs              # читач зі своїми видачами (захищена колекція)
    └── BookCopyAssembler.cs   # ImportResult<BookDto> → ImportResult<BookCopy>

Стан інкапсульовано: публічних сетерів немає, конструктори приватні,
створення — лише через фабричні методи `BookCopy.Create`, `Reader.Register`,
`Loan.Open`. Назовні список видач віддається як `IReadOnlyList<Loan>`
(`_loans.AsReadOnly()`).

### Інваріанти

| # | Правило | Тип винятку | Де перевіряється |
|---|---------|-------------|------------------|
| 1 | Ідентифікатор примірника / читача / видачі не порожній | `ArgumentException` | `BookCopy.Create`, `Reader.Register`, `Loan.Restore` |
| 2 | ISBN не може бути порожнім | `ArgumentException` | `BookCopy.Create` |
| 3 | Назва книги не може бути порожньою | `ArgumentException` | `BookCopy.Create` |
| 4 | Електронна адреса читача містить `@` | `ArgumentException` | `Reader.Register` |
| 5 | Виданий примірник не можна видати повторно | `DomainException` | `BookCopy.Issue` |
| 6 | Невиданий примірник не можна повернути | `DomainException` | `BookCopy.Return` |
| 7 | Дата повернення не раніше дати видачі | `ArgumentOutOfRangeException` | `Loan.Close`, `Loan.Restore` |
| 8 | Дозволені лише переходи `Active → Returned` і `Active → Cancelled` | `DomainException` | `Loan.EnsureTransition` |
| 9 | Повертати можна лише той примірник, на який оформлено видачу | `DomainException` | `Loan.EnsureSameCopy` |
| 10 | Стан видачі узгоджений із датою повернення | `ArgumentException` | `Loan.Restore` |
| 11 | Стан у DTO має бути відомим значенням `LoanStatus` | `ArgumentException` | `Loan.FromDto` |
| 12 | Читач не може мати більше 5 відкритих видач | `DomainException` | `Reader.TakeLoan` |
| 13 | Закрити чужу видачу неможливо | `DomainException` | `Reader.ReturnLoan` |

`Argument*` — некоректний вхідний аргумент сам по собі;
`DomainException` — аргументи коректні, але операція заборонена
в поточному стані об'єкта.

### Демонстрація

    dotnet run --project src/Cli -- --domain

Виводить сценарій «успіх» (реєстрація читача, видача, повернення, мапінг
`ToDto`/`FromDto`) і сценарій «порушення інваріантів»: кожна спроба обгорнута
в `try/catch`, на екран іде лише `Message`, без stack trace. Після всіх відмов
стан об'єктів незмінний.

### Додаткове завдання (лабораторна 4)

`BookCopyAssembler.ToDomain(ImportResult<BookDto>)` перетворює результат імпорту
тижня 3 на сутності: повертає `ImportResult<BookCopy>` зі списком створених
примірників і переліком рядків, які не пройшли інваріанти (до помилок парсингу
додаються помилки доменних перевірок).

Інваріант «читач не може мати більше 5 відкритих видач» охоплює дві сутності
(`Reader` і `BookCopy`) і реалізований в агрегаті `Reader`, бо саме він володіє
списком видач. Правила, які потребують даних поза агрегатом (наприклад, перевірка
наявності примірника у сховищі), виносяться в сервіс рівня застосунку — сутність
не повинна ходити до сховища; це `LendingService` лабораторної 5.

Стан видачі описує `enum LoanStatus { Active, Returned, Cancelled }`, а не набір
булевих прапорців. Допустимі переходи перевіряє один switch expression у
`Loan.EnsureTransition`: з `Active` можна перейти в `Returned` (повернення)
або в `Cancelled` (помилково оформлену видачу скасовано), будь-який інший перехід —
`DomainException` із назвами обох станів у повідомленні. Той самий
підхід у `Loan.Restore` стежить, щоб стан узгоджувався з датою повернення:
`Returned` без дати (чи `Active` з датою) — зіпсований запис, а не коректна сутність.

## Лабораторна 5: сервісний шар, два сховища, ручний DI

Бізнес-операції бібліотеки винесено в `LendingService`, який залежить лише від
інтерфейсу `ILibraryStore`, а не від конкретного сховища. Конкретні класи
створюються в одному місці — `src/Cli/Program.cs` (composition root).
`Microsoft.Extensions.DependencyInjection` не підключено: залежності передаються
вручну через конструктор.

### 1. Домен і контракт

Головна сутність — `BookCopy` (примірник книги); `Reader` — агрегат, який володіє
своїми видачами `Loan`. Файли:

    src/Core/Abstractions/ILibraryStore.cs
    src/Core/Storage/InMemoryLibraryStore.cs
    src/Core/Storage/FileLibraryStore.cs
    src/Core/Services/LendingService.cs
    src/Core/SampleData.cs
    src/Core/Dto/LibraryFileDto.cs

Контракт `ILibraryStore` (8 методів (з лаби 7 додано ListReaders), лише ті, що потрібні сервісу):

| Метод | Навіщо |
|-------|--------|
| `ListCopies()` | показати всі примірники; повертає `IReadOnlyList`, щоб зовнішній код не змінював сховище в обхід Add/Update |
| `GetCopy(id)` | знайти примірник; `BookCopy?` — запису може не бути |
| `AddCopy(copy)` | додати примірник; дубль id — `InvalidOperationException` |
| `UpdateCopy(copy)` | зберегти зміну стану примірника (виданий / на полиці) |
| `GetReader(id)` | знайти читача разом з його видачами; `Reader?` |
| `AddReader(reader)` | зареєструвати читача; дубль id — `InvalidOperationException` |
| `UpdateReader(reader)` | зберегти зміни читача (нова або закрита видача) |
| `ListReaders()` | (лаба 7) перелік читачів для звітів; повертає `IReadOnlyList` |

Методу `Remove` у контракті немає: сервіс нічого не видаляє, а інтерфейс має
містити лише потрібні операції. Інваріанти предметної області перевіряють
сутності, сховище перевіряє тільки унікальність id.

Сервіс `LendingService`: `AddBook`, `RegisterReader`, `IssueCopy`, `ReturnCopy`,
`All`, `Find`. Відсутній читач чи примірник перетворюється на
`DomainException` через `?? throw`.

### 2. Дві реалізації

| | `InMemoryLibraryStore` | `FileLibraryStore` |
|---|---|---|
| Де дані | два `Dictionary` у пам'яті | кеш у пам'яті + JSON-файл |
| Початкові дані | через конструктор (`SampleData`) | з файлу при першому зверненні (`EnsureLoaded`) |
| Збереження | немає — після виходу дані зникають | `Flush()` після кожної зміни |
| Порівняння id | `OrdinalIgnoreCase` | `OrdinalIgnoreCase` |

Файл: `data/library.json` у каталозі застосунку (`AppContext.BaseDirectory`, тобто
`src/Cli/bin/.../data/library.json`). Каталог створюється автоматично.
Формат — JSON з відступами, об'єкт `LibraryFileDto`:

    {
      "Copies":  [ { "Id": "C-001", "Isbn": "...", "Title": "...", "IsIssued": false }, ... ],
      "Readers": [ { "Reader": { "Id": "R-001", "FullName": "...", "Email": "..." },
                     "Loans":  [ { "Id": "L-...", "CopyId": "...", "ReaderId": "...",
                                   "IssuedOn": "2026-10-10", "ReturnedOn": null,
                                   "Status": "Active" } ] } ]
    }

На диск ідуть DTO, а не сутності: сутність має приватні сетери, а формат файлу не
повинен диктувати форму домену. Мапінг — `ToDto()` / `FromDto()`; під час читання
дані проходять ті самі інваріанти, що й створення, тож зіпсований файл не дасть
некоректну сутність. Кирилиця в файлі може виглядати як `\u0410...` — це штатне
екранування `System.Text.Json`.

Кеш потрібен, щоб не читати й не розбирати файл на кожен виклик: файл читається
один раз, а на диск пишеться лише при зміні.

### 3. Схема залежностей

    Cli (Program.cs) → LendingService → ILibraryStore → InMemoryLibraryStore | FileLibraryStore

`LendingService` не знає слів «File» і «Dictionary». У `src/Core` назва
`FileLibraryStore` зустрічається лише у файлі самої реалізації, а `Console.` — ніде.

### 4. Composition root

```csharp
string dataPath = Path.Combine(AppContext.BaseDirectory, "data", "library.json");
ILibraryStore store = useFile
    ? new FileLibraryStore(dataPath)
    : new InMemoryLibraryStore(copies, readers); // (copies, readers) = SampleData.Library()
var service = new LendingService(store);
Console.WriteLine($"Сховище: {store.GetType().Name}");
```

Це єдине місце з конкретними класами сховищ.

### 5. Запуск і вивід

    dotnet run --project src/Cli
    dotnet run --project src/Cli -- --file

Приклад виводу (id видачі генеруються випадково, тому в кожному запуску різні):

    Сховище: InMemoryLibraryStore

    === Сценарій 1: успіх ===
    Додано: C-1a2b3c4d [978-0-00-000000-0] Нова книга — на полиці
    Зареєстровано: R-5e6f7a8b Тестовий Читач <reader@example.com> — відкритих видач: 0
    Видано: L-9c0d1e2f: примірник C-1a2b3c4d → читач R-5e6f7a8b, видано 2026-10-10, не повернено
    Знайдено за id: C-1a2b3c4d [978-0-00-000000-0] Нова книга — виданий
    Повернено: C-1a2b3c4d [978-0-00-000000-0] Нова книга — на полиці
    Усього примірників у сховищі: 21; останні 3: ...

    === Сценарій 2: відмови ===
      неіснуючий читач: DomainException — Немає читача з id=R-999.
      неіснуючий примірник: DomainException — Немає примірника з id=C-999.
      повернення без відкритої видачі: DomainException — У читача ... немає відкритої видачі примірника ...
      дубль id примірника: InvalidOperationException — Примірник з id=... уже існує.

З `--file` перший рядок: `Сховище: FileLibraryStore`, далі `Файл: <шлях до library.json>`.
Кожен запуск у файловому режимі додає нову книгу й читача, тому лічильник
«Усього примірників» зростає (накопичення, а не обнулення). У режимі пам'яті після
виходу дані зникають.

### Додаткове завдання (лабораторна 5)

- `CachingLibraryStore` — декоратор над будь-яким `ILibraryStore`: кешує `GetCopy`/`GetReader`,
  веде лічильники влучань і промахів. Запуск: `-- --cache` (можна разом з `--file`).
- `LendingService.Search(Func<BookCopy, bool>)` — пошук за довільною умовою, напр.
  `service.Search(c => c.IsIssued)`. Контракт сховища не змінено.
- `StoreFactory.Create(args)` (в `src/Cli`) — вибір реалізації за аргументами.
  Порівняно з варіантом «усе в Program.cs»: `Program.cs` став коротшим, а нові реалізації
  (кеш, БД на тижні 11) додаються в одному місці; мінус — ще один клас і те, що конкретні
  типи тепер створює не `Program.cs`, а фабрика. Тому її тримають у Cli, а не в Core.

## Лабораторна 6: доменні події, делегати Action/Func, лямбди

`LendingService` повідомляє про зміни через подію `Changed`, а що з нею робити (консоль,
файл), вирішує Cli. Core не містить `Console` і не пише логів.

    src/Core/Events/LibraryChangeKind.cs          # enum: BookAdded / CopyIssued / CopyReturned
    src/Core/Events/LibraryChangedEventArgs.cs    # дані події: CopyId, Kind, ReaderId, DueDate, At
    src/Core/Services/LendingService.cs           # event Changed + OnChanged + FindAll(Func)
    src/Cli/Program.cs                            # підписка, відписка, лог (режим --events)

**Які зміни є подіями.** Лише зміни книжкового фонду й видач: додано книгу (`BookAdded`),
видано примірник (`CopyIssued`, з терміном повернення), повернено примірник (`CopyReturned`).
Реєстрація читача подією не є.

**Оголошення і підняття події** (`LendingService`):

```csharp
public event EventHandler<LibraryChangedEventArgs>? Changed;

private void OnChanged(string copyId, LibraryChangeKind kind, string? readerId = null, DateOnly? dueDate = null) =>
    Changed?.Invoke(this, new LibraryChangedEventArgs(copyId, kind, readerId, dueDate));
```

`OnChanged` викликається лише після успішної зміни стану (після `AddCopy`, `UpdateCopy`/`UpdateReader`).
Якщо інваріант кинув виняток (примірник уже виданий, ліміт видач, немає читача), події немає.
Термін повернення `DueDate = дата видачі + LendingService.LoanPeriodDays (14)`.

**Підписники в Cli:** локальний метод `OnLibraryChanged` (друк у консоль і дописування в
`logs/app.log`) і лямбда-лічильник із замиканням `service.Changed += (_, _) => changes++`.
Обробники викликаються в порядку підписки. Відписка: `service.Changed -= OnLibraryChanged`
(локальний метод, а не лямбда, щоб відписка спрацювала). Лог-файл:
`Path.Combine(AppContext.BaseDirectory, "logs", "app.log")`, каталог створюється кодом.

**Func замість події:** `service.FindAll(c => c.IsIssued)` — критерій задає викликач, а результат
повертається значенням; подія для цього не підходить.

**Запуск:**

    dotnet run --project src/Cli -f net10.0 -- --events

Приклад виводу (`logs/app.log` містить лише перші два рядки, операції після відписки там немає):

    09:31:07 BookAdded    C-1cd42ff0 додано до фонду
    09:31:07 CopyIssued   C-1cd42ff0 видано читачу R-201cc1bd до 2026-10-31
    Подій отримано: 2
    ...
    Подій отримано: 2 (відмови не додали жодної)
    ...
    Подій отримано: 3 (+1 лише від лямбди-лічильника; у консолі й логу рядка немає)

**Подія чи прямий виклик логера.** Якби сервіс сам писав у консоль чи файл, кожен новий клієнт
(логер Api на тижні 10, Blazor-компонент на тижні 12) вимагав би змін у Core, а тест не міг би
перевірити «що сталося» без читання консолі чи файлу. З подією Core лише повідомляє, а нових
підписників можна додавати без змін у домені, і тест просто підписується на `Changed`.

### Додаткове завдання (лабораторна 6)

    dotnet run --project src/Cli -f net10.0 -- --extra

**1. `INotificationSink` з `ConsoleSink` і `FileSink`.** Інтерфейс `INotificationSink.Notify(LibraryChangedEventArgs)`
лежить у `Core/Abstractions`, реалізації `ConsoleSink` і `FileSink` — у Cli (Core не знає про консоль
і файлову систему). Cli передає їх сервісу через конструктор (ручний DI, як у лабораторній 5):
`new LendingService(store, [new ConsoleSink(), new FileSink(path)])`. Приймачі пишуть у `logs/sinks.log`.
Подія `Changed` залишається, `OnChanged` виконує обидва шляхи.

*Порівняння з подією:*

| | Подія `Changed` | `INotificationSink` через конструктор |
|---|---|---|
| Як підключити | `+=` у будь-який момент | один раз при створенні сервісу |
| Відписка | `-=` | немає (набір фіксований) |
| Залежність | неявна: сервіс не знає про одержувачів | явна: видно в конструкторі |
| Контракт | сигнатура `EventHandler<T>` | інтерфейс, який компілятор змушує реалізувати |
| Підходить, коли | одержувачі динамічні (UI, тести) | одержувачі відомі наперед (логування) |

**2. `Action<string>` в імпорті.** `BookCsvImporter.Load(path, Action<string>? onSkipped = null)`
викликає колбек для кожного пропущеного рядка. Core нічого не друкує, а куди спрямувати звіт
(консоль, файл, лічильник), вирішує викликач; у демо лямбда друкує рядок і збільшує лічильник.
Старий виклик `Load(path)` працює без змін.

**3. Чому `async`-обробник події — це `async void`, і чим це небезпечно.** Тип делегата
`EventHandler<T>` повертає `void`, тому обробник, що використовує `await`, змушений бути `async void`
(`async Task` не підходить під сигнатуру). Небезпека: (а) `Changed?.Invoke` не отримує `Task` і не
може дочекатися завершення, тож видавець іде далі, поки обробник ще працює; (б) виняток із `async void`
неможливо перехопити в `try/catch` навколо виклику, він потрапляє в контекст синхронізації й може
аварійно завершити весь процес; (в) тест не може `await`-ити такий обробник. Тому всередині
`async void`-обробника ризиковану роботу обгортають у `try/catch`, а де потрібен результат чи очікування,
використовують метод, що повертає `Task`, а не подію (детально — на тижні 8).

## Лабораторна 7: звіти через LINQ

Усі запити лежать у `src/Core/Reports/ReportService.cs` (статичний клас, чисті функції): приймають
`IEnumerable<...>` (не сховище) і повертають `IReadOnlyList<DTO>`, а не доменні сутності. У `Program.cs`
немає жодного `Where`/`GroupBy`, лише виклики `ReportService` і вивід.

    src/Core/Reports/OverdueLine.cs      # DTO: прострочена видача
    src/Core/Reports/ReaderLine.cs       # DTO: читач і кількість видач
    src/Core/Reports/GroupSummary.cs     # DTO: група (ключ, кількість, скільки видано)
    src/Core/Reports/ReportService.cs    # усі запити
    src/Core/SampleData.cs               # розширено: 20 примірників, 6 читачів із видачами

### Запити

| Метод | Питання | Оператори |
|-------|---------|-----------|
| `OverdueLoans(readers, today)` | хто прострочив повернення (відкрита видача старша за 14 днів) | `SelectMany`, `Where`, `OrderByDescending` + `ThenBy`, `Select` у DTO |
| `TopReaders(readers, n)` | топ-N читачів за кількістю видач | `OrderByDescending` + `ThenBy(Id)`, `Take`, `Select` |
| `ByPublisher(copies)` | як примірники розподілені за видавцем (префікс ISBN) | `GroupBy`, `g.Key`, `g.Count()`, `OrderByDescending` |
| `Totals(copies)` | усього, виданих, середня й максимальна кількість примірників на книгу | `GroupBy`, `Count`, `Average`, `Max` |

Топ-N має другий ключ сортування (`ThenBy` за унікальним `Id`), тому порядок однаковий між запусками
(у даних є читачі з однаковою кількістю видач). `Totals` перевіряє порожнє джерело, бо `Average` і
`Max` на порожній послідовності кидають `InvalidOperationException`. Терміну повернення в `Loan` немає,
тому «прострочена» означає: видача відкрита і `дата видачі + 14 днів < сьогодні`.

Фрагмент `GroupBy` із проєкцією:

```csharp
copies
    .GroupBy(c => Publisher(c.Isbn), StringComparer.OrdinalIgnoreCase)
    .Select(g => new GroupSummary(g.Key, g.Count(), g.Count(c => c.IsIssued)))
    .OrderByDescending(s => s.Count)
    .ThenBy(s => s.Key, StringComparer.Ordinal)
    .ToList();
```

`g.Key` — значення, за яким згруповано (видавець), `g.Count()` — скільки примірників потрапило в групу.

### Запуск

    dotnet run --project src/Cli -f net10.0 -- report-top
    dotnet run --project src/Cli -f net10.0 -- report-overdue
    dotnet run --project src/Cli -f net10.0 -- report-groups
    dotnet run --project src/Cli -f net10.0 -- report-sum
    dotnet run --project src/Cli -f net10.0 -- report-lazy

Прапорці `--file` і `--cache` назвою звіту не вважаються. Приклад виводу (дати відлічуються від сьогодні):

    report-top:
      Марія Шевчук             R-004  видач:   4  відкритих:  1
      Жегістовський Богдан     R-001  видач:   3  відкритих:  2
      Іван Петренко            R-002  видач:   2  відкритих:  1
      Софія Бондар             R-006  видач:   2  відкритих:  1
      Олена Коваль             R-003  видач:   1  відкритих:  1
    report-groups:
      978-966-10-5555    примірників:  13  виданих:   6
      978-966-10-6666    примірників:   4  виданих:   0
      978-617-12-7777    примірників:   3  виданих:   0
    report-sum:
      примірників 20, виданих 6, середня кількість примірників на книгу 1,25, макс 3

### Відкладене виконання

`report-lazy` будує запит `ReportService.IssuedQuery(source)` над локальним списком `source`.
Запит тільки описується: `Where` нічого не обробляє в момент оголошення. Виконання відбувається під час
`Count()` (і `ToList()`), причому щоразу заново, тому перший `Count()` дав 6, а після додавання в
`source` виданого примірника другий `Count()` дав 7. `ToList()` зафіксував результат, тож після
`source.Clear()` у знімку лишилося 7. Джерелом взято локальний список, бо `service.All()` щоразу
повертає новий знімок і зміни в ньому не були б видні. Метод `IssuedQuery` навмисно повертає
`IEnumerable` (лише для демо), усі справжні звіти матеріалізуються `ToList()`.

    Виданих до змін: 6
    Виданих після змін: 7
    У знімку лишилось: 7

### Додаткове завдання (лабораторна 7)

    dotnet run --project src/Cli -f net10.0 -- report-join
    dotnet run --project src/Cli -f net10.0 -- report-popular
    dotnet run --project src/Cli -f net10.0 -- report-query
    dotnet run --project src/Cli -f net10.0 -c Release -- report-bench

**1. `Join` / `GroupJoin` у зведені DTO.**
- `OverdueWithTitles(readers, copies, today)`: `Join` прострочених видач з примірниками за `CopyId`; DTO
  `OverdueDetail` додає до рядка звіту назву книги (`report-join`).
- `PopularBooks(readers, copies, n)`: `GroupJoin` примірників з видачами (скільки видач у кожного примірника),
  далі `GroupBy` за ISBN і топ-N; DTO `BookLoansLine` (`report-popular`).

**2. Власний метод-розширення `TopBy`** (`Reports/EnumerableExtensions.cs`):

```csharp
public static IEnumerable<T> TopBy<T>(
    this IEnumerable<T> source, Func<T, int> keySelector, int n, Func<T, string> tieBreaker) =>
    source.OrderByDescending(keySelector).ThenBy(tieBreaker, StringComparer.Ordinal).Take(n);
```

Другий ключ `tieBreaker` обов'язковий, щоб топ-N лишався детермінованим. Використано у двох звітах: `TopReaders`
(`readers.TopBy(r => r.Loans.Count, n, r => r.Id)`) і `PopularBooks`. Виведення `report-top` не змінилося.

**3. Синтаксис запитів.** `ByPublisherQuery` — той самий звіт, що й `ByPublisher`, у вигляді
`from c in copies group c by Publisher(c.Isbn) into g orderby g.Count() descending, g.Key select new GroupSummary(...)`.
`report-query` друкує результат і перевіряє, що обидва варіанти дають однаковий список (`True`).
*Порівняння:* запитний синтаксис читається як SQL і зручний для `group … into`, `let` і `join`, але не дозволяє
передати компаратор у `GroupBy`/`orderby` (ключі порівнюються за замовчуванням) і не покриває всі оператори
(`Take`, `ToList` усе одно викликаються як методи). Методний синтаксис довший, зате гнучкіший (компаратори,
`ThenBy(..., StringComparer.Ordinal)`, будь-який оператор), тому в основних звітах використано його.

**4. Вимірювання `Stopwatch`** (`ReportBenchmark`, підкоманда `report-bench`): 100 000 згенерованих (seed = 42)
примірників, 50 видавців, звіт «за видавцем»; один прогрів і середнє за 5 запусків. Три запуски в Release
(мілісекунди, залежать від машини):

| Варіант | Запуск 1 | Запуск 2 | Запуск 3 |
|---------|---------:|---------:|---------:|
| A: один `ToList` наприкінці | 35,0 | 22,7 | 26,4 |
| B: `ToList` після кожного кроку | 21,8 | 27,6 | 22,1 |
| C: запит перебрано двічі (`Count()` + `ToList()`) | 56,4 | 57,4 | 58,0 |
| D: `ToList` один раз, `Count` по списку | 27,9 | 26,5 | 31,8 |

Висновок: різниця між A, B і D лежить у межах розкиду між запусками, тож `ToList` у середині ланцюжка
на цих даних помітної вартості не додає (тут лише 50 груп, проміжні колекції малі). Варіант C стабільно
приблизно вдвічі повільніший: запит без `ToList` виконується заново при кожному перебиранні. Тому результат,
який використовується повторно, варто матеріалізувати один раз.

## Лабораторна 8: async/await, скасування, доменні винятки, unit-тести

    src/Core/DomainException.cs                  # виняток бізнес-правил
    src/Core/Abstractions/IBookImporter.cs       # асинхронний контракт імпорту
    src/Core/Storage/JsonBookImporter.cs         # async-читання JSON
    src/Core/Services/LendingService.cs          # ImportAsync(importer, path, ct)
    tests/Core.Tests/                            # xUnit, посилається лише на Core (не на Cli)

**Що стало асинхронним і чому.** Лише імпорт каталогу: це справжній файловий ввід-вивід, який може
тривати довго і який користувач захоче скасувати. `FileStream(useAsync: true)` і `DeserializeAsync`,
без `Task.Run`. Сховища, звіти й сервісні операції залишились синхронними: вони працюють із пам'яттю
(`FileLibraryStore.Flush` теж міг би стати асинхронним, але ця лаба цього не вимагає).

**Скасування.** Токен створює Cli (`CancellationTokenSource`: Ctrl+C через `Console.CancelKeyPress` або
`--cancel-after <мс>`), а перевіряють його `ImportAsync` і `LoadAsync`: на початку, перед відкриттям файлу
(щоб уже скасований токен не давав «файл не знайдено»), і в кожній ітерації циклу
(`ThrowIfCancellationRequested`). Ланцюжок: Cli → `ImportAsync(ct)` → `LoadAsync(ct)` → `DeserializeAsync(ct)`.
`OperationCanceledException` — очікуване скасування, а не збій, тому в Cli вона має окремий `catch` першою.

```csharp
await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
    FileShare.Read, 4096, useAsync: true);
List<BookDto> dtos = await JsonSerializer.DeserializeAsync<List<BookDto>>(stream, Options, ct)
    ?? throw new DomainException($"Файл {Path.GetFileName(path)} не містить списку.");
for (int i = 0; i < dtos.Count; i++)
{
    ct.ThrowIfCancellationRequested();
    try { result.Add(BookCopy.FromBookDto(dtos[i])); }
    catch (ArgumentException ex) { throw new DomainException($"Запис {i + 1}: {ex.Message}", ex); }
}
```

**`DomainException` і `ArgumentException`.** `DomainException` — порушення бізнес-правила: аргументи самі по
собі коректні, але операція заборонена станом предметної області (повторна видача виданого примірника,
повернення невиданого, ліміт 5 видач, чужа видача, неіснуючий читач чи примірник у сервісі).
`ArgumentException` — некоректний аргумент сам по собі (порожній ISBN, email без `@`). Технічні помилки
(`IOException`, `JsonException`) не маскуються: `FileNotFoundException` і `JsonException` ловить Cli окремо.
При обгортанні `ArgumentException` у `DomainException` (запис №N файлу) початковий виняток зберігається
в `InnerException`. Повторення id у сховищі (`InvalidOperationException`) лишається технічною перевіркою колекції.

### Запуск

    dotnet run --project src/Cli -f net10.0 -- --import-async                    # data/sample.json → «Імпортовано записів: 3»
    dotnet run --project src/Cli -f net10.0 -- --import-async --file             # двічі: 3, потім 0 (імпорт ідемпотентний)
    dotnet run --project src/Cli -f net10.0 -- --import-async --generate 2000000 --cancel-after 150
                                                                                 # «Імпорт скасовано.»
    dotnet run --project src/Cli -f net10.0 -- --import-async <шлях.json>        # поганий файл → «Дані відхилено: Запис N: …»

`--generate N` створює великий тимчасовий JSON (видаляється у `finally`), щоб було що скасовувати. Під час
звичайного імпорту можна натиснути Ctrl+C: буде те саме повідомлення, без стектрейсу.

### Тести

    dotnet test                       # або: dotnet test tests/Core.Tests

Основних тестів 13, диск не використовується (сховище `InMemoryLibraryStore`; два тести мають тимчасовий файл у
`Path.GetTempPath()`, який видаляється у `finally`), жодних посилань на Cli. Дані тестів — `TestData`.

| Тест | Що перевіряє | Очікуваний результат |
|------|--------------|----------------------|
| `IssueCopy_WhenAlreadyIssued_Throws_AndKeepsState` | повторна видача | `DomainException`, стан примірника й читачів не змінився |
| `Return_WhenNotIssued_ThrowsDomainException` | повернення невиданого | `DomainException` |
| `AddBook_RaisesChangedExactlyOnce` | подія | рівно одна подія `BookAdded` |
| `IssueCopy_WhenFails_RaisesNoEvent` | відмова не дає подію | 0 подій |
| `OverdueLoans_CountsOnlyPastDue` (`Theory`, 3 набори) | звіт на кількох наборах | 1, 2 і 0 прострочених |
| `TopReaders_IsDeterministic` / `..DoesNotDependOnSourceOrder` | другий ключ топ-N | порядок `R-A, R-B, R-C` |
| `Totals_OnEmptySource_ReturnsZeros` | порожнє джерело | нулі, без винятку |
| `ImportAsync_WhenAlreadyCancelled_Throws` | скасування | `OperationCanceledException` |
| `ImportAsync_WithBadRecord_ThrowsDomainException_WithRecordNumber` | поганий запис | `DomainException` з «Запис 2» і `inner` |
| `ImportAsync_SkipsExistingIds_AndRaisesEventPerAddedRecord` | ідемпотентність і події | 2, потім 0 доданих; 2 події |

Тест події не потребує ні консолі, ні диска: достатньо підписатися на `Changed` і порахувати аргументи.

### Додаткове завдання (лабораторна 8)

Тестів тепер 20: 13 основних і 7 додаткових (`ExtraImportTests`). Прапорці Cli:
`--stream`, `--progress`, `--timeout <мс>` (разом з `--import-async`, `--generate N`, `--cancel-after <мс>`).

**1. Потоковий імпорт через `IAsyncEnumerable<BookCopy>`.** `IBookStreamImporter.StreamAsync(path)` реалізовано
в `JsonBookImporter` як ітератор на `JsonSerializer.DeserializeAsyncEnumerable`: записи віддаються по одному
(`yield return`), весь список у пам'яті не збирається. Параметр токена має атрибут `[EnumeratorCancellation]`,
тому токен, переданий викликачем через `.WithCancellation(ct)`, потрапляє всередину ітератора:

```csharp
public async IAsyncEnumerable<BookCopy> StreamAsync(
    string path, [EnumeratorCancellation] CancellationToken ct = default) { ... }

await foreach (BookCopy item in importer.StreamAsync(path).WithCancellation(ct)) { ... }
```

Тест `StreamAsync_TokenFromWithCancellation_StopsIteration` це доводить: після першого запису токен
скасовується, і ітерація зупиняється. Якщо прибрати атрибут, тест падає («No exception was thrown»): токен
із `WithCancellation` до методу не доходить і файл дочитується до кінця. Мапінг запису в примірник
(`ToCopy`) спільний для спискового й потокового варіантів, тож правила й повідомлення «Запис N: …» однакові
(у ітераторі `yield` не може стояти в `try/catch`, тому мапінг винесено окремо).

    dotnet run --project src/Cli -f net10.0 -- --import-async --stream --generate 100000

**2. Зв'язані токени.** `LendingService.ImportWithTimeoutAsync` об'єднує токен користувача (Ctrl+C) і таймер
у `CancellationTokenSource.CreateLinkedTokenSource(userToken, timeoutToken)`. Якщо `OperationCanceledException`
виникло через таймер (`timeoutCts.IsCancellationRequested && !userToken.IsCancellationRequested`), кидається
`TimeoutException` з `inner`; скасування користувачем лишається `OperationCanceledException`. Cli розрізняє
їх: «Імпорт скасовано.» (код виходу 2) і «Імпорт перервано за таймаутом: …» (код 3). Тести: `HangingImporter`
(ніколи не завершується сам) доводить `TimeoutException`; скасування користувачем дає
`OperationCanceledException`, а не `TimeoutException`; швидкий імпорт нічого не кидає.

    dotnet run --project src/Cli -f net10.0 -- --import-async --generate 2000000 --timeout 20

**3. `IProgress<int>`.** `ImportAsync(importer, path, ct, progress)` повідомляє відсотки 0–100 (лише коли
відсоток змінився; для порожнього списку одразу 100). Cli малює їх через `\r` у рядку `Імпорт: 100%`. Підписник
у Cli — власний `SyncProgress<T>`, а не стандартний `Progress<T>`: у консольному застосунку без контексту
синхронізації `Progress<T>` викликає обробник через пул потоків, тож відсотки могли б надрукуватися після
завершення імпорту або не по порядку. Тести збирають значення в список: `25, 50, 75, 100`.

    dotnet run --project src/Cli -f net10.0 -- --import-async --generate 100000 --progress

**4. Покриття.**

    dotnet test --collect:"XPlat Code Coverage"

Звіт `coverage.cobertura.xml` з'являється в `tests/Core.Tests/TestResults/<guid>/` (каталог у `.gitignore`).
Результат для всього Core: **35,6 % рядків і 27,2 % гілок**. По ключових класах (рядки):

| Клас | Покриття |
|------|---------:|
| `DomainException`, `LibraryChangedEventArgs`, `ReaderLine`, `EnumerableExtensions` | 100 % |
| `JsonBookImporter` | 90 % |
| `InMemoryLibraryStore` | 85,7 % |
| `BookCopy` | 83,3 % |
| `LendingService` | 65 % |
| `Loan` | 54,2 % |
| `Reader` | 46,8 % |
| `ReportService` | 31,7 % |
| `FileLibraryStore`, `CachingLibraryStore`, `BookCsvImporter`, `BookJsonImporter`, `LibraryMixedImporter`, `SampleData`, `ReportBenchmark`, DTO-записи | 0 % |

*Що не покрито і чому це прийнятно.* Нульове покриття мають: (а) синхронні імпортери CSV/JSON/змішані з
лабораторної 3, які перевіряються запуском (`data/sample*.csv`) і не є ядром цієї лаби; (б) `FileLibraryStore`
і `CachingLibraryStore`: за вимогою лаби тести працюють із сховищем у пам'яті й не торкаються диска; (в) допоміжний
код демо (`SampleData`, `ReportBenchmark`) і DTO-записи без логіки. Найслабше місце в самій логіці: `ReportService`
(31,7 %): покрито `OverdueLoans`, `TopReaders` і порожній `Totals`, а `ByPublisher`, `OverdueWithTitles`,
`PopularBooks`, `ByPublisherQuery` і непорожній `Totals` тестами не охоплені; це наступний кандидат на тести.
Класи правил предметної області й нового асинхронного імпорту (`BookCopy`, `JsonBookImporter`,
`DomainException`) покриті переважно. Загальна цифра занижена нульовими класами, а не ядром.

## Лабораторна 9: шляхи, JSON, конфігурація, secrets

Жорстко прописані шляхи прибрано: файл даних, строк видачі й рівень логу тепер приходять із конфігурації.
Пакети конфігурації стоять у `src/Cli` (точка входу), а `Core` про JSON-файли налаштувань і user-secrets
нічого не знає: він має лише прості класи `Core/Configuration/AppOptions.cs`.

### Порядок джерел конфігурації

Кожне наступне джерело перекриває попереднє (`AppSettings.Build`):

    appsettings.json → appsettings.{профіль}.json → user-secrets → змінні CROSSAPP_… → аргументи командного рядка

Поверх зв'язаних налаштувань ще діє проста змінна `CROSSAPP_DATA_PATH`: вона перекриває `Storage:DataPath`.

### Ключі

| Ключ | За замовчуванням | Що задає |
|------|------------------|----------|
| `EnvironmentName` | `Development` | назва профілю (для виводу) |
| `Logging:MinimumLevel` | `Information` | рівень логу; `Debug`/`Trace` вмикають детальні рядки `[debug]` |
| `Storage:DataPath` | `data` | каталог файлу даних; відносний відлічується від `AppContext.BaseDirectory` |
| `Storage:FileName` | `library.json` | ім'я файлу даних |
| `Library:LoanDays` | `14` | строк видачі, дн. (`DueDate` у події й межа «прострочено» у звітах) |
| `Integration:ApiKey` | не задано | секрет; лише user-secrets або змінна середовища, у git ніколи |
| `CROSSAPP_ENVIRONMENT` (змінна) | `Development` | який `appsettings.{профіль}.json` підключити |
| `CROSSAPP_DATA_PATH` (змінна) | немає | простий спосіб перевизначити `Storage:DataPath` |

Вкладений ключ у змінній середовища записується з подвійним підкресленням і префіксом: `Storage:DataPath` →
`CROSSAPP_Storage__DataPath`. Аргумент командного рядка: `--Storage:FileName=my.json`.

### Профілі

| | Development (за замовчуванням) | Production (`CROSSAPP_ENVIRONMENT=Production`) |
|---|---|---|
| Файл | `appsettings.Development.json` | `appsettings.Production.json` |
| Рівень логу | `Debug` (детальні рядки `[debug]`) | `Warning` (лише важливе) |
| Розташування даних | `…/data/library.json` | `…/data/production/library.json` |

`appsettings*.json` копіюються до вихідного каталогу й до publish (`CopyToOutputDirectory`/`CopyToPublishDirectory`
у `Cli.csproj`), інакше була б `FileNotFoundException`.

### Приклади змінних

PowerShell (змінна діє лише в цьому терміналі):

    $env:CROSSAPP_DATA_PATH = "$env:TEMP\crossapp-data"
    $env:CROSSAPP_ENVIRONMENT = "Production"
    $env:CROSSAPP_Integration__ApiKey = "from-env"
    dotnet run --project src/Cli -f net10.0 -- export
    Remove-Item Env:CROSSAPP_DATA_PATH, Env:CROSSAPP_ENVIRONMENT, Env:CROSSAPP_Integration__ApiKey

bash (змінна лише для однієї команди):

    CROSSAPP_DATA_PATH=/tmp/crossapp-data dotnet run --project src/Cli -f net10.0 -- export
    CROSSAPP_ENVIRONMENT=Production dotnet run --project src/Cli -f net10.0 -- config

### Secret (`Integration:ApiKey`)

У репозиторії лише ідентифікатор, значення там немає. `dotnet user-secrets init` дописав у `src/Cli/Cli.csproj`
`<UserSecretsId>`; цей GUID комітиться, ключ ні.

    dotnet user-secrets init --project src/Cli                                   # один раз на проєкт
    dotnet user-secrets set "Integration:ApiKey" "<ваш-ключ>" --project src/Cli
    dotnet user-secrets list --project src/Cli

Значення лежить поза репозиторієм, у профілі користувача ОС:

| ОС | Файл |
|----|------|
| Windows | `%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\secrets.json` |
| Linux / macOS | `~/.microsoft/usersecrets/<UserSecretsId>/secrets.json` |

Вміст файлу: `{ "Integration:ApiKey": "<ваш-ключ>" }`. Це зручно для локальної розробки, але не для
продакшену: файл звичайний текстовий, не зашифрований і прив'язаний до користувача. У розгорнутому застосунку
секрет задають змінною середовища (`CROSSAPP_Integration__ApiKey`) або спеціалізованим сховищем. У консоль
друкується лише факт наявності й довжина, `git status` після `user-secrets set` чистий.

### Шляхи: `Path.Combine`, а не конкатенація

    string root = Path.IsPathRooted(DataPath) ? DataPath : Path.Combine(baseDir, DataPath);
    return Path.GetFullPath(Path.Combine(root, FileName));

Роздільник каталогів залежить від ОС (`\` у Windows, `/` у Linux і macOS), тому `"data" + "\\" + name` на Linux дало б
хибний шлях, а `Path.Combine` підставляє потрібний роздільник сам. Відносний шлях відлічується від
`AppContext.BaseDirectory` (каталог зі скомпільованими файлами), а не від `Environment.CurrentDirectory`
(каталог запуску): тому запуск з кореня solution і зі `src/Cli` дає той самий файл. Вхідні приклади
`data/sample*` копіюються в `samples/` поруч із програмою, і шлях за замовчуванням для імпорту теж не залежить
від робочого каталогу.

### JSON: формат і атомарний запис

`LibraryJson` (`Core/Storage`) — єдине місце читання й запису всієї колекції (примірники, читачі з видачами);
його використовують і `FileLibraryStore`, і команди export/import. Імена властивостей у camelCase, відступи, а
кирилиця пишеться читабельно (`UnsafeRelaxedJsonEscaping`), а не як `\u0427`: це лише текстовий файл даних,
а не JSON, що вбудовується в HTML. Читання нечутливе до регістру імен, тож файли старого формату
(`Copies`, `\uXXXX`) і далі читаються. Запис атомарний: спершу `library.json.tmp`, потім
`File.Move(tmp, path, overwrite: true)`, тож збій посеред запису не пошкоджує основний файл. Під час читання
`FromDto` знову перевіряє інваріанти; пошкоджений JSON або некоректний запис дають `StorageException`
(технічна помилка, не `DomainException`) із повідомленням замість стектрейсу.

### Команди

    dotnet run --project src/Cli -f net10.0 -- export     # поточне сховище → JSON-файл із конфігурації
    dotnet run --project src/Cli -f net10.0 -- import     # JSON-файл → пам'ять, підсумок і перші записи
    dotnet run --project src/Cli -f net10.0 -- config     # лише профіль, шлях, наявність ApiKey

Приклад виводу `export` (профіль Development):

    Профіль    : Development (рівень логу Debug)
    Файл даних : …\src\Cli\bin\Debug\net10.0\data\library.json
    ApiKey     : присутній, довжина 13
    [debug] базовий каталог: …\net10.0\; поточний каталог: …\CrossApp
    [debug] записано в …\library.json.tmp, потім File.Move з заміною
    Експортовано: примірників 20, читачів 6, видач 12.

З `--file` `export` бере дані з файлового сховища (і нормалізує формат файлу), без нього з пам'яті (`SampleData`).
Зміна шляху: `CROSSAPP_DATA_PATH=<каталог> … -- export` пише в інше місце (див. приклади вище).

### Перевірка

    # літерали шляхів у коді (має бути порожньо)
    git grep -nF -e "C:\" -e "/home/" -- src "*.cs"

    # однаковий файл з будь-якого каталогу
    dotnet run --project src/Cli -f net10.0 -- config
    cd src/Cli; dotnet run -f net10.0 -- config

    dotnet test                     # 35 тестів, із них 15 нових для конфігурації й JSON

Нові тести: `ConfigurationTests` (визначення шляху: відносний/абсолютний, без побічних ефектів; рівні логу;
значення за замовчуванням) і `LibraryJsonTests` (експорт → імпорт із видачами, читабельна кирилиця без `.tmp`,
створення відсутнього каталогу, пошкоджений JSON → `StorageException` з `inner`, порушені інваріанти, старий формат).

## Лабораторна 10: Minimal API над Core (каталог книг)

Друга точка входу `src/Api` працює з тим самим `Core`, що й `Cli` (Cli не змінено). `Core` не залежить від
ASP.NET Core: у ньому лише сутність `Book`, інтерфейс `IBookStore` і `InMemoryBookStore`.

    src/Core/  Domain/Book.cs, Abstractions/IBookStore.cs, Storage/InMemoryBookStore.cs
    src/Api/   Program.cs, Contracts/ (BookDto, SaveBookRequest), Endpoints/BookEndpoints.cs, Api.http

### Запуск і порт

Порт зафіксовано двома способами: у `src/Api/Properties/launchSettings.json` і в аргументі `--urls`.

    dotnet run --project src/Api --urls http://localhost:5080

| Що | Адреса (лише Development) |
|----|---------------------------|
| Scalar UI | http://localhost:5080/scalar/v1 |
| OpenAPI-документ | http://localhost:5080/openapi/v1.json |
| Перевірка | http://localhost:5080/health |

«Address already in use» означає, що порт 5080 зайнятий: закрийте попередній запуск. У Production
(`ASPNETCORE_ENVIRONMENT=Production`) OpenAPI і Scalar не публікуються.

### Маршрути

| Метод | Шлях | Тіло | Коди відповідей |
|-------|------|------|-----------------|
| GET | `/api/books?page=&pageSize=&search=&author=` | немає | 200 (`{ items, total }`), 400 (некоректні page/pageSize) |
| GET | `/api/books/{id}` | немає | 200, 404 |
| POST | `/api/books` | `SaveBookRequest` | 201 + `Location`, 400 (валідація), 409 (ISBN уже є) |
| PUT | `/api/books/{id}` | `SaveBookRequest` | 200, 400, 404, 409 (ISBN іншої книги) |
| DELETE | `/api/books/{id}` | немає | 204, 404 |

`SaveBookRequest`: `isbn` (обов'язковий, до 20), `title` (до 200), `author` (до 100), `year` (1450 … поточний),
`copies` (≥ 0). `BookDto` (відповідь): `id`, `isbn`, `title`, `author`, `year`, `copies`. `id` видає сервер.

### Приклади curl

    curl -i -X POST http://localhost:5080/api/books -H "Content-Type: application/json" \
      -d '{"isbn":"978-966-10-5555-1","title":"Чистий код","author":"Роберт Мартін","year":2008,"copies":3}'
    # HTTP/1.1 201 Created, Location: /api/books/<id>

    curl -i http://localhost:5080/api/books/<id>                                  # 200
    curl -i -X PUT http://localhost:5080/api/books/<id> -H "Content-Type: application/json" \
      -d '{"isbn":"978-966-10-5555-1","title":"Чистий код, 2-ге вид.","author":"Роберт Мартін","year":2009,"copies":5}'
    curl -i -X DELETE http://localhost:5080/api/books/<id>                       # 204
    curl -i http://localhost:5080/api/books/<id>                                 # 404

    # 400 з переліком полів
    curl -i -X POST http://localhost:5080/api/books -H "Content-Type: application/json" \
      -d '{"isbn":"","title":"X","author":"","year":1000,"copies":-1}'

Без `-H "Content-Type: application/json"` сервер відповість 415. У PowerShell використовуйте `curl.exe`
(`curl` там псевдонім `Invoke-WebRequest`). Windows PowerShell 5.1 губить лапки всередині рядка `-d '{"a":1}'`
і сервер отримує зламаний JSON (відповідь 400, це нормальна реакція на такий запит). Надійний спосіб: записати тіло
у файл і передати `--data-binary "@body.json"`. Кирилицю в рядку запиту кодуйте відсотками
(`?author=%D0%BC%D0%B0%D1%80%D1%82%D1%96%D0%BD`) або користуйтеся Scalar UI чи `Api.http`. Готові запити для VS Code (REST Client) лежать у `src/Api/Api.http`.

### Чому DTO окремо від доменної сутності

`Book` має інваріанти й закритий конструктор, а HTTP-контракт мусить лишатися стабільним: Blazor-клієнт
(тиждень 12) залежить від імен полів JSON. DTO дає змогу змінювати доменну модель (нові поля, EF Core на
тижні 11) без поламки відповідей, і навпаки, не віддавати назовні зайве.

### Час життя сервісів у DI

`IBookStore` зареєстровано як **Singleton**: дані в пам'яті мають жити весь час роботи застосунку, інакше
кожен запит бачив би порожній каталог (Scoped створював би сховище на запит, Transient на кожне звернення).
Оскільки запити паралельні, `InMemoryBookStore` потокобезпечний: уся робота зі словником і перевірка
унікальності ISBN виконуються під одним `lock`. Обробники беруть сховище параметром делегата, а не зі
статичного поля.

### Помилки

Валідація → 400 `ValidationProblemDetails` (`errors`: поле → повідомлення), немає книги → 404, повторний
ISBN (`DomainException`) → 409, неочікуваний виняток → 500 `ProblemDetails` без стектрейсу
(`AddProblemDetails` + `UseExceptionHandler`).

### Лабораторна 10, додаткове

**1. Пагінація і пошук.** `GET /api/books?page=1&pageSize=20&search=...` повертає `{ "items": [...], "total": N }`,
де `total` рахується після фільтрів, але до розбиття на сторінки. `search` шукає в назві, авторі й ISBN
(без урахування регістру), `author` лишився окремим фільтром. За замовчуванням `page=1`, `pageSize=20`; `page < 1`
або `pageSize` поза межами 1…100 дає 400. Порядок стабільний (назва, потім id). Це змінило формат відповіді
списку: замість масиву тепер об'єкт.

    curl.exe -i "http://localhost:5080/api/books?page=1&pageSize=2&search=code"

**2. FluentValidation через endpoint filter.** Правила в `Validation/SaveBookRequestValidator.cs`, а виклик
у `Validation/ValidationFilter<T>`: фільтр підключається до POST і PUT (`.AddEndpointFilter<ValidationFilter<SaveBookRequest>>()`),
перевіряє тіло до обробника й повертає 400 зі словником полів. Обробники не містять перевірок: вони бачать лише
коректні дані. Імена полів у `errors` (`Isbn`, `Title`, …) не змінилися, тож контракт для клієнта той самий.

**3. `DomainException` → 409 окремим обробником.** `Infrastructure/DomainExceptionHandler` реалізує
`IExceptionHandler`: доменний виняток стає 409 `ProblemDetails`, решта проходить далі до стандартного 500
без деталей. Блоки `try/catch` в обробниках маршрутів прибрано. Реєстрація: `AddExceptionHandler<DomainExceptionHandler>()`.

**4. Інтеграційні тести.** Проєкт `tests/Api.Tests` (xUnit + `WebApplicationFactory<Program>`): запит проходить
через справжній конвеєр без мережі. Перевіряють: POST дає 201, GET за `Location` дає 200; цикл
створення-читання-оновлення-видалення і 404 після видалення; 400 для порожнього, зламаного й типово хибного тіла;
409 для повторного ISBN без деталей винятку; сторінки й пошук; документ OpenAPI. Окремо модульні тести правил
валідатора. Для цього в `Program.cs` додано `public partial class Program;`.

    dotnet test        # 87 тестів: 56 у Core.Tests і 31 в Api.Tests

## Лабораторна 11: EF Core + SQLite, міграції, зв'язок 1:N

Каталог книг Api тепер зберігається у файлі SQLite `src/Api/data/app.db` і переживає перезапуск. Маршрути,
DTO і формат JSON тижня 10 не змінилися: змінилася лише реєстрація сховища в `Program.cs`.

### Напрямок залежностей

    Core            ← доменна модель (Book) і контракт IBookStore; жодного пакета EF Core
    Infrastructure  → Core + Microsoft.EntityFrameworkCore.Sqlite: AppDbContext, EfBookStore, Migrations/
    Api             → Core + Infrastructure: AddDbContext + AddScoped<IBookStore, EfBookStore>

    src/Infrastructure/
    ├── Persistence/
    │   ├── BookRow.cs                 # таблиця Books (persistence-модель, не доменна сутність)
    │   ├── CopyRow.cs                 # таблиця Copies: інвентарний номер, стан, чи виданий
    │   └── AppDbContext.cs            # Fluent API: ключі, довжини, унікальні індекси, 1:N + Cascade
    ├── Migrations/                    # InitialCreate + знімок моделі (у git)
    ├── EfBookStore.cs                 # IBookStore на EF: BookRow ↔ Book через Book.Create
    └── SqliteConnectionStrings.cs     # відносний Data Source → абсолютний від ContentRootPath

### Схема

| Таблиця | Поле | Тип | Обмеження |
|---------|------|-----|-----------|
| Books | Id | TEXT(32) | PK, COLLATE NOCASE |
| Books | Isbn | TEXT(20) | NOT NULL, UNIQUE |
| Books | Title | TEXT(200) | NOT NULL |
| Books | Author | TEXT(100) | NOT NULL |
| Books | Year, Copies | INTEGER | NOT NULL |
| Copies | Id | INTEGER | PK, AUTOINCREMENT |
| Copies | BookId | TEXT(32) | NOT NULL, FK → Books.Id, ON DELETE CASCADE |
| Copies | InventoryNumber | TEXT(32) | NOT NULL, UNIQUE |
| Copies | Condition | TEXT(30) | NOT NULL |
| Copies | IsIssued | INTEGER (bool) | NOT NULL |

`Book.Copies` — кількість примірників у каталозі; `CopyRow` — інвентарний журнал примірників, який пише окрема
операція інвентаризації, тому звичайний PUT його не змінює. У доменному `Book` навігації немає.

### Рядок підключення

Ключ `ConnectionStrings:AppDb` (у `src/Api/appsettings.json`: `Data Source=data/app.db`). Відносний шлях
завжди рахується від каталогу проєкту Api (`ContentRootPath`), а не від поточного каталогу терміналу, тож
`dotnet run` і `dotnet ef` працюють з одним файлом. Каталог `data/` створюється автоматично. Перевизначити:

    $env:ConnectionStrings__AppDb = "Data Source=D:/tmp/catalog.db"     # PowerShell
    export ConnectionStrings__AppDb="Data Source=/tmp/catalog.db"       # bash

### Команди міграцій

    dotnet tool install --global dotnet-ef --version "10.*"    # один раз на машину
    dotnet ef migrations add InitialCreate --project src/Infrastructure --startup-project src/Api
    dotnet ef database update --project src/Infrastructure --startup-project src/Api
    dotnet ef migrations list --project src/Infrastructure --startup-project src/Api
    dotnet ef migrations script --project src/Infrastructure --startup-project src/Api

У Development `Program.cs` сам викликає `Database.Migrate()` під час старту; у Production схему оновлюють
командою `dotnet ef database update`.

### Як скинути БД

    dotnet ef database drop --force --project src/Infrastructure --startup-project src/Api
    dotnet ef database update --project src/Infrastructure --startup-project src/Api

або просто видалити `src/Api/data/app.db` (і `app.db-shm`, `app.db-wal`, якщо є) — наступний
`database update` чи запуск у Development відтворить схему з міграцій без правок коду.

### Перевірка збереження

    dotnet run --project src/Api
    curl -s -X POST http://localhost:5080/api/books -H "Content-Type: application/json" \
      -d '{"isbn":"978-966-03-1234-5","title":"Кобзар","author":"Тарас Шевченко","year":1840,"copies":3}'
    # Ctrl+C, знову dotnet run --project src/Api
    curl -s http://localhost:5080/api/books        # книга на місці
    sqlite3 src/Api/data/app.db ".tables"          # Books  Copies  __EFMigrationsHistory

Повторний POST з тим самим ISBN дає 409 `ProblemDetails`: `EfBookStore` перевіряє ISBN до вставки, а
`DbUpdateException` з `UNIQUE constraint failed` (гонка двох запитів) теж перетворює на `DomainException`.

### Чому міграції, а не EnsureCreated

`EnsureCreated` створює схему лише для порожньої БД і не вміє її змінювати: після зміни моделі базу довелося б
видаляти разом з даними. Міграції описують кожну зміну схеми як клас з `Up`/`Down`, зберігаються в git разом
з кодом, а таблиця `__EFMigrationsHistory` показує, які з них уже застосовано. Тому будь-яка копія репозиторію
відтворює ту саму схему командою `dotnet ef database update`, а наступні зміни застосовуються без втрати даних.

### Тести

`tests/Api.Tests` використовують `ApiFactory`: кожна фабрика отримує власний тимчасовий файл SQLite і проганяє
міграції під час старту. `PersistenceTests` запускає Api двічі над одним файлом і перевіряє, що книга,
створена до «перезапуску», читається після нього, а повторний ISBN дає 409.
