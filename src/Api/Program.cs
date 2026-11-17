using Api.Contracts;
using Api.Endpoints;
using Api.Infrastructure;
using Api.Validation;
using Core.Abstractions;
using Core.Storage;
using FluentValidation;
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

// Сховище: один екземпляр на весь застосунок (Singleton). Потокобезпечність забезпечує сам InMemoryBookStore.
// На тижні 11 тут з'явиться реалізація на EF Core + SQLite; маршрути не зміняться.
builder.Services.AddSingleton<IBookStore, InMemoryBookStore>();

var app = builder.Build();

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
