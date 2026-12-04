using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EventOrganizer.Api.Contracts;
using EventOrganizer.Api.Data;
using EventOrganizer.Api.Data.Interfaces;
using EventOrganizer.Api.Data.Repositories;
using EventOrganizer.Api.Endpoints;
using EventOrganizer.Api.Services.Implementations;
using EventOrganizer.Api.Services.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EventOrganizer.Tests;

public sealed class UserRegistrationSecurityTests
{
    private sealed class TestApiServer : IAsyncDisposable
    {
        public required WebApplication App { get; init; }
        public required SqliteConnection Connection { get; init; }
        public required HttpClient Client { get; init; }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await App.StopAsync();
            await App.DisposeAsync();
            await Connection.DisposeAsync();
        }
    }

    private static async Task<TestApiServer> StartTestServerAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var initOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        await using (var initDb = new AppDbContext(initOptions))
        {
            await initDb.Database.MigrateAsync();
        }

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
        builder.Services.AddScoped<IUserRepository, SqliteUserRepository>();
        builder.Services.AddScoped<IUserService, UserService>();

        var app = builder.Build();
        app.MapUserEndpoints();
        await app.StartAsync();

        var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        return new TestApiServer
        {
            App = app,
            Connection = connection,
            Client = client
        };
    }

    [Fact]
    public async Task Register_ReturnsUserDtoWithoutPassword_AndAllowsLogin()
    {
        await using var server = await StartTestServerAsync();

        using var registerResponse = await server.Client.PostAsJsonAsync(
            "/api/users/register",
            new RegisterUserRequest("sec@test.local", "TestPass-123", "Олена"));

        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);

        var body = await registerResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("TestPass-123", body, StringComparison.Ordinal);

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        var id = root.GetProperty("id").GetInt32();
        Assert.True(id > 0);
        Assert.Equal("sec@test.local", root.GetProperty("email").GetString());
        Assert.Equal("Олена", root.GetProperty("name").GetString());
        Assert.Equal(3, root.EnumerateObject().Count());
        Assert.Equal($"/api/users/{id}", registerResponse.Headers.Location?.ToString());

        using var loginResponse = await server.Client.PostAsJsonAsync(
            "/api/users/login",
            new LoginRequest("sec@test.local", "TestPass-123"));

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
    }

    [Fact]
    public async Task Register_DuplicateEmail_ReturnsConflictWithoutPassword()
    {
        await using var server = await StartTestServerAsync();
        var request = new RegisterUserRequest("dup@test.local", "TestPass-123", "Олена");

        using var firstResponse = await server.Client.PostAsJsonAsync("/api/users/register", request);
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);

        using var duplicateResponse = await server.Client.PostAsJsonAsync("/api/users/register", request);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);

        var conflictBody = await duplicateResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("TestPass-123", conflictBody, StringComparison.Ordinal);
        Assert.DoesNotContain("passwordHash", conflictBody, StringComparison.OrdinalIgnoreCase);
    }
}
