using System.Text.Json;
using EventOrganizer.Api.Contracts;
using EventOrganizer.Api.Data;
using EventOrganizer.Api.Data.Repositories;
using EventOrganizer.Api.Models;
using EventOrganizer.Api.Services;
using EventOrganizer.Api.Services.Implementations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EventOrganizer.Tests;

public sealed class SqliteEventTypeTests
{
    private static AppDbContext CreateContext(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        return new AppDbContext(options);
    }

    private static async Task<SqliteConnection> CreateMigratedConnectionAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = CreateContext(connection);
        await db.Database.MigrateAsync();
        return connection;
    }

    [Fact]
    public async Task Migration_AddEventType_PreservesExistingV2Records_WithDefaultEqualSplit()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        await using (var dbV2 = CreateContext(connection))
        {
            var migrator = dbV2.GetService<IMigrator>();
            await migrator.MigrateAsync("20261119223354_AddEventBudgetLimit");

            await dbV2.Database.ExecuteSqlRawAsync(
                "INSERT INTO Events (Id, Title, Date, Place, Description, InviteCode, Status, BudgetLimit) " +
                "VALUES (1, 'Подія v2.0.0', '2027-04-01T12:00:00', 'Київ', 'Опис v2', 'V2CODE01', 'Created', '1500.00')");
        }

        await using (var dbNext = CreateContext(connection))
        {
            await dbNext.Database.MigrateAsync();
        }

        await using (var verifyDb = CreateContext(connection))
        {
            var preserved = await verifyDb.Events.AsNoTracking().SingleAsync(e => e.Id == 1);
            Assert.Equal("Подія v2.0.0", preserved.Title);
            Assert.Equal("Київ", preserved.Place);
            Assert.Equal("V2CODE01", preserved.InviteCode);
            Assert.Equal(1500.00m, preserved.BudgetLimit);
            Assert.Equal(EventType.EqualSplit, preserved.Type);
        }
    }

    [Fact]
    public async Task SqliteEventRepo_PersistsAndUpdatesEventType_AsStringColumn()
    {
        await using var connection = await CreateMigratedConnectionAsync();

        int eventId;
        await using (var db = CreateContext(connection))
        {
            var repo = new SqliteEventRepository(db);
            var ev = new Event
            {
                Title = "Корпоратив",
                Date = DateTime.Today.AddDays(5),
                Place = "Ресторан",
                Description = "За рахунок організатора",
                InviteCode = "TYPE0001"
            };
            Assert.Null(ev.TrySetEventType(EventType.OrganizerCovers));

            var created = await repo.AddEventAsync(ev);
            eventId = created.Id;
        }

        await using (var checkCmd = connection.CreateCommand())
        {
            checkCmd.CommandText = "SELECT Type FROM Events WHERE Id = $id";
            checkCmd.Parameters.AddWithValue("$id", eventId);
            var stored = (string?)await checkCmd.ExecuteScalarAsync();
            Assert.Equal("OrganizerCovers", stored);
        }

        await using (var updateDb = CreateContext(connection))
        {
            var repo = new SqliteEventRepository(updateDb);
            var loaded = await repo.GetEventByIdAsync(eventId);
            Assert.NotNull(loaded);
            Assert.Equal(EventType.OrganizerCovers, loaded.Type);

            Assert.Null(loaded.TrySetEventType(EventType.OrganizerExempt));
            await repo.UpdateEventAsync(loaded);
        }

        await using (var verifyDb = CreateContext(connection))
        {
            var reloaded = await verifyDb.Events.AsNoTracking().SingleAsync(e => e.Id == eventId);
            Assert.Equal(EventType.OrganizerExempt, reloaded.Type);
        }

        await using (var checkUpdatedCmd = connection.CreateCommand())
        {
            checkUpdatedCmd.CommandText = "SELECT Type FROM Events WHERE Id = $id";
            checkUpdatedCmd.Parameters.AddWithValue("$id", eventId);
            var storedUpdated = (string?)await checkUpdatedCmd.ExecuteScalarAsync();
            Assert.Equal("OrganizerExempt", storedUpdated);
        }
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(99)]
    public void Event_TrySetEventType_RejectsInvalidEnumValue_WithoutMutatingState(int rawType)
    {
        var ev = new Event
        {
            Title = "Пікнік",
            Date = DateTime.Today.AddDays(3),
            InviteCode = "INVTYPE1"
        };
        Assert.Null(ev.TrySetEventType(EventType.OrganizerCovers));

        var error = ev.TrySetEventType((EventType)rawType);

        Assert.Equal("invalid_event_type", error);
        Assert.Equal(EventType.OrganizerCovers, ev.Type);
    }

    [Theory]
    [InlineData(EventStatus.Closed)]
    [InlineData(EventStatus.Cancelled)]
    public void Event_TrySetEventType_RejectsInactiveEvent_WithoutMutatingState(EventStatus targetStatus)
    {
        var ev = new Event
        {
            Title = "Закрита подія",
            Date = DateTime.Today.AddDays(3),
            InviteCode = "INCTYPE1"
        };
        Assert.Null(ev.TrySetEventType(EventType.OrganizerCovers));
        Assert.Null(ev.TryTransitionTo(targetStatus));

        var error = ev.TrySetEventType(EventType.OrganizerExempt);

        Assert.Equal("event_not_active", error);
        Assert.Equal(EventType.OrganizerCovers, ev.Type);
    }

    [Fact]
    public void EventManagement_TryReadCreate_ParsesValidEventTypes_AndRejectsInvalid()
    {
        var omittedJson = JsonDocument.Parse(
            """{"organizerUserId":1,"title":"Без типу","date":"2027-06-01"}""").RootElement;
        Assert.True(EventManagement.TryReadCreate(omittedJson, out var reqOmitted, out var codeOmitted));
        Assert.Null(codeOmitted);
        Assert.Equal(EventType.EqualSplit, reqOmitted!.Type);

        var nullJson = JsonDocument.Parse(
            """{"organizerUserId":1,"title":"Null тип","date":"2027-06-01","type":null}""").RootElement;
        Assert.True(EventManagement.TryReadCreate(nullJson, out var reqNull, out var codeNull));
        Assert.Null(codeNull);
        Assert.Equal(EventType.EqualSplit, reqNull!.Type);

        var strJson = JsonDocument.Parse(
            """{"organizerUserId":1,"title":"Регістр","date":"2027-06-01","type":"organizercovers"}""").RootElement;
        Assert.True(EventManagement.TryReadCreate(strJson, out var reqStr, out var codeStr));
        Assert.Null(codeStr);
        Assert.Equal(EventType.OrganizerCovers, reqStr!.Type);

        var numJson = JsonDocument.Parse(
            """{"organizerUserId":1,"title":"Числом","date":"2027-06-01","type":2}""").RootElement;
        Assert.True(EventManagement.TryReadCreate(numJson, out var reqNum, out var codeNum));
        Assert.Null(codeNum);
        Assert.Equal(EventType.OrganizerExempt, reqNum!.Type);

        foreach (var rawBad in new[] { "\"Unknown\"", "99", "true" })
        {
            var badJson = JsonDocument.Parse(
                $"{{\"organizerUserId\":1,\"title\":\"Помилка\",\"date\":\"2027-06-01\",\"type\":{rawBad}}}").RootElement;
            Assert.False(EventManagement.TryReadCreate(badJson, out var reqBad, out var codeBad));
            Assert.Null(reqBad);
            Assert.Equal("invalid_event_type", codeBad);
        }
    }

    [Fact]
    public async Task EventService_CreateAndUpdateEvent_PersistsEventTypeInSqlite_AndRejectsInvalidType()
    {
        await using var connection = await CreateMigratedConnectionAsync();

        int organizerId;
        int eventId;
        var eventDate = DateTime.Today.AddDays(5);

        await using (var createDb = CreateContext(connection))
        {
            var userRepo = new SqliteUserRepository(createDb);
            var eventRepo = new SqliteEventRepository(createDb);
            var expenseRepo = new SqliteExpenseRepository(createDb);

            var user = await userRepo.AddUserAsync(new User
            {
                Email = "org-type@test.com",
                Name = "Маргарита",
                PasswordHash = "hash"
            });
            organizerId = user.Id;

            var service = new EventService(eventRepo, userRepo, expenseRepo);
            var (created, error) = await service.CreateEventAsync(
                new CreateEventRequest(organizerId, "Зустріч", eventDate, "Парк", "Опис", 1000m, EventType.OrganizerCovers));

            Assert.Null(error);
            Assert.NotNull(created);
            Assert.Equal("OrganizerCovers", created.Type);
            eventId = created.Id;
        }

        await using (var preserveDb = CreateContext(connection))
        {
            var service = new EventService(
                new SqliteEventRepository(preserveDb),
                new SqliteUserRepository(preserveDb),
                new SqliteExpenseRepository(preserveDb));

            var (updated, error) = await service.UpdateEventAsync(
                eventId,
                new UpdateEventRequest(organizerId, "Зустріч 2", eventDate.ToString("yyyy-MM-dd"), "Парк", "Опис", 1000m, null));

            Assert.Null(error);
            Assert.NotNull(updated);
            Assert.Equal("OrganizerCovers", updated.Type);
        }

        await using (var changeDb = CreateContext(connection))
        {
            var service = new EventService(
                new SqliteEventRepository(changeDb),
                new SqliteUserRepository(changeDb),
                new SqliteExpenseRepository(changeDb));

            var (updated, error) = await service.UpdateEventAsync(
                eventId,
                new UpdateEventRequest(organizerId, "Зустріч 2", eventDate.ToString("yyyy-MM-dd"), "Парк", "Опис", 1000m, EventType.OrganizerExempt));

            Assert.Null(error);
            Assert.NotNull(updated);
            Assert.Equal("OrganizerExempt", updated.Type);
        }

        await using (var rejectDb = CreateContext(connection))
        {
            var service = new EventService(
                new SqliteEventRepository(rejectDb),
                new SqliteUserRepository(rejectDb),
                new SqliteExpenseRepository(rejectDb));

            var (updated, error) = await service.UpdateEventAsync(
                eventId,
                new UpdateEventRequest(organizerId, "Зустріч 3", eventDate.ToString("yyyy-MM-dd"), "Парк", "Опис", 1000m, (EventType)99));

            Assert.Null(updated);
            Assert.Equal("invalid_event_type", error);
        }

        await using (var verifyDb = CreateContext(connection))
        {
            var persisted = await verifyDb.Events.AsNoTracking().SingleAsync(e => e.Id == eventId);
            Assert.Equal("Зустріч 2", persisted.Title);
            Assert.Equal(EventType.OrganizerExempt, persisted.Type);
        }
    }
}
