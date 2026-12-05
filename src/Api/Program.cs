using Api.Contracts;
using Api.Endpoints;
using Api.Infrastructure;
using Api.Validation;
using Core.Abstractions;
using FluentValidation;
using Infrastructure;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails(); // формат помилок RFC 9457 (application/problem+json)

// Доменний виняток (DomainException) → 409 окремим обробником; решта винятків → стандартний 500 без деталей.
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

// Валідація вхідних DTO: правила в SaveBookRequestValidator, запускає їх ValidationFilter на маршрутах.
builder.Services.AddSingleton<IValidator<SaveBookRequest>, SaveBookRequestValidator>();

// Тіло, що не розібралося (порожнє, зламаний JSON, "copies":"abc"), має давати 400, а не 500. У Development
// Minimal API за замовчуванням кидає BadHttpRequestException, який UseExceptionHandler перетворює на 500.
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = false);

// Сховище (тиждень 11): SQLite через EF Core. Рядок підключення — ConnectionStrings:AppDb; відносний шлях
// перетворюється на абсолютний від ContentRootPath (не від cwd), каталог data/ створюється за потреби.
// Рядок читається з конфігурації в момент створення контексту, тож тести можуть підмінити його на свій файл.
builder.Services.AddDbContext<AppDbContext>((services, options) =>
    options.UseSqlite(SqliteConnectionStrings.Resolve(
        services.GetRequiredService<IConfiguration>().GetConnectionString("AppDb"),
        services.GetRequiredService<IHostEnvironment>().ContentRootPath)));

// DbContext не потокобезпечний, тому і він, і сховище — Scoped: окремий екземпляр на кожен HTTP-запит.
// Маршрути не змінилися: вони, як і раніше, отримують IBookStore.
builder.Services.AddScoped<IBookStore, EfBookStore>();

var app = builder.Build();

// У Development схема оновлюється автоматично; у Production — свідомо, командою dotnet ef database update.
if (app.Environment.IsDevelopment())
{
    using IServiceScope scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

// Необроблений виняток → 500 у вигляді ProblemDetails без стектрейсу, шляхів і назв типів.
app.UseExceptionHandler();
app.UseStatusCodePages(); // порожні 404/405 теж стають ProblemDetails

// Документ /openapi/v1.json і UI /scalar/v1 лише в Development: у Production схема API не публікується.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapBooks();

app.Run();

// Робить клас Program доступним для WebApplicationFactory<Program> в інтеграційних тестах.
public partial class Program;
