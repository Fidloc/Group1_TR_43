using System.Text.Json;
using System.Text.Json.Serialization;
using EventOrganizer.Api.Contracts;
using EventOrganizer.Api.Data;
using EventOrganizer.Api.Data.Interfaces;
using EventOrganizer.Api.Data.Repositories;
using EventOrganizer.Api.Endpoints;
using EventOrganizer.Api.Pages.ApiFacade;
using EventOrganizer.Api.Services.Implementations;
using EventOrganizer.Api.Services.Interfaces;
using EventOrganizer.Api.Services.Strategies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Налаштування серіалізації JSON у camelCase та підтримка enum у вигляді рядків
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddRazorPages();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(60);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient<IEventOrganizerApiFacade, EventOrganizerApiFacade>((sp, client) =>
{
    var httpContext = sp.GetRequiredService<IHttpContextAccessor>().HttpContext;
    client.BaseAddress = httpContext is not null
        ? new Uri($"{httpContext.Request.Scheme}://{httpContext.Request.Host}")
        : new Uri("http://localhost:5076");
});

var dbPath = Path.Combine(builder.Environment.ContentRootPath, "eventorganizer.db");
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    connectionString = $"Data Source={dbPath}";
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(connectionString));

// Реєстрація розділені репозиторії SQLite у DI (ISP)
builder.Services.AddScoped<IUserRepository, SqliteUserRepository>();
builder.Services.AddScoped<IEventRepository, SqliteEventRepository>();
builder.Services.AddScoped<IExpenseRepository, SqliteExpenseRepository>();

// Реєстрація сервіси прикладної та предметної логіки у DI (BLL)
builder.Services.AddSingleton<IExpenseSplitStrategy, EqualSplitStrategy>();
builder.Services.AddSingleton<IExpenseSplitStrategy, OrganizerCoversStrategy>();
builder.Services.AddSingleton<IExpenseSplitStrategy, OrganizerExemptStrategy>();
builder.Services.AddSingleton<IExpenseSplitStrategyResolver, ExpenseSplitStrategyResolver>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IEventService, EventService>();
builder.Services.AddScoped<IExpenseService, ExpenseService>();

var app = builder.Build();

// Автоматичне застосування міграцій бази даних при запуску
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
}

app.UseStaticFiles();
app.UseSession();

// Middleware перехоплення некоректного JSON
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (BadHttpRequestException)
    {
        context.Response.StatusCode = 400;
        await context.Response.WriteAsJsonAsync(new ApiError("invalid_request", "Некоректний запит."));
    }
});

// Перевірка працездатності сервера
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

// Підключення модульних груп ендпоінтів 
app.MapUserEndpoints();
app.MapEventEndpoints();
app.MapExpenseEndpoints();
app.MapDistributionEndpoints();

// Razor Pages
app.MapRazorPages();

await app.RunAsync();

public partial class Program { }
