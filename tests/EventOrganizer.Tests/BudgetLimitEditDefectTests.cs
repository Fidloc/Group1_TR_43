using EventOrganizer.Api.Contracts;
using EventOrganizer.Api.Data;
using EventOrganizer.Api.Data.Interfaces;
using EventOrganizer.Api.Data.Repositories;
using EventOrganizer.Api.Models;
using EventOrganizer.Api.Services.Implementations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EventOrganizer.Tests;

public sealed class BudgetLimitEditDefectTests
{
    private const int OrganizerUserId = 1;

    private sealed class DummyUserRepository : IUserRepository
    {
        public Task<User?> GetUserByIdAsync(int id) => throw new NotSupportedException();
        public Task<User?> GetUserByEmailAsync(string email) => throw new NotSupportedException();
        public Task<List<User>> GetAllUsersAsync() => throw new NotSupportedException();
        public Task<User> AddUserAsync(User user) => throw new NotSupportedException();
    }

    private static string FutureDate() => DateTime.Today.AddDays(5).ToString("yyyy-MM-dd");

    private static (EventService Service, FakeEventRepository Events, StubExpenseRepository Expenses) CreateService(
        decimal? currentLimit, decimal totalSpent)
    {
        var ev = new Event
        {
            Id = 1,
            Title = "Пікнік",
            Date = DateTime.Today.AddDays(5),
            Place = "Парк",
            Description = "Опис",
            InviteCode = "BUDGET01"
        };
        Assert.Null(ev.TrySetBudgetLimit(currentLimit));

        var events = new FakeEventRepository();
        events.Seed(ev, new Participation
        {
            Id = 1,
            EventId = 1,
            UserId = OrganizerUserId,
            Role = ParticipantRole.Organizer,
            JoinedAt = DateTime.UtcNow
        });
        var expenses = new StubExpenseRepository { TotalSpentToReturn = totalSpent };

        return (new EventService(events, new DummyUserRepository(), expenses), events, expenses);
    }

    [Fact]
    public async Task UpdateEvent_BudgetBelowAlreadySpent_IsRejectedWithoutUpdatingRepository()
    {
        var (service, events, _) = CreateService(currentLimit: 1000m, totalSpent: 800m);

        var (updated, error) = await service.UpdateEventAsync(
            1, new UpdateEventRequest(OrganizerUserId, "Нова назва", FutureDate(), "Парк", "Опис", 500m));

        Assert.Equal("budget_exceeded", error);
        Assert.Null(updated);
        Assert.Equal(0, events.UpdateCallCount);
        Assert.Equal(1000m, events.Stored(1).BudgetLimit);
        Assert.Equal("Пікнік", events.Stored(1).Title);
    }

    [Fact]
    public async Task UpdateEvent_BudgetEqualToAlreadySpent_IsAccepted()
    {
        var (service, events, _) = CreateService(currentLimit: 1000m, totalSpent: 800m);

        var (updated, error) = await service.UpdateEventAsync(
            1, new UpdateEventRequest(OrganizerUserId, "Нова назва", FutureDate(), "Парк", "Опис", 800m));

        Assert.Null(error);
        Assert.NotNull(updated);
        Assert.Equal(1, events.UpdateCallCount);
        Assert.Equal(800m, events.Stored(1).BudgetLimit);
    }

    [Fact]
    public async Task UpdateEvent_WithoutBudgetLimit_KeepsCurrentLimitEvenIfSpentIsHigher()
    {
        var (service, events, _) = CreateService(currentLimit: 1000m, totalSpent: 1200m);

        var (updated, error) = await service.UpdateEventAsync(
            1, new UpdateEventRequest(OrganizerUserId, "Нова назва", FutureDate(), "Парк", "Опис"));

        Assert.Null(error);
        Assert.NotNull(updated);
        Assert.Equal(1, events.UpdateCallCount);
        Assert.Equal(1000m, events.Stored(1).BudgetLimit);
        Assert.Equal("Нова назва", events.Stored(1).Title);
    }

    [Fact]
    public async Task UpdateEvent_BudgetBelowAlreadySpent_InSqlite_LeavesDatabaseUnchanged()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;

        int eventId;
        await using (var seedDb = new AppDbContext(options))
        {
            await seedDb.Database.MigrateAsync();

            var user = await new SqliteUserRepository(seedDb)
                .AddUserAsync(new User { Email = "org@budget.com", Name = "Орг", PasswordHash = "1" });

            var ev = new Event
            {
                Title = "Пікнік",
                Date = DateTime.Today.AddDays(5),
                Place = "Парк",
                Description = "Опис",
                InviteCode = "BUDGET02"
            };
            Assert.Null(ev.TrySetBudgetLimit(1000m));

            var eventRepo = new SqliteEventRepository(seedDb);
            var created = await eventRepo.AddEventWithOrganizerAsync(ev,
                new Participation { UserId = user.Id, Role = ParticipantRole.Organizer, JoinedAt = DateTime.UtcNow });
            eventId = created.Id;

            var organizer = (await eventRepo.GetParticipationsByEventIdAsync(eventId)).Single();
            await new SqliteExpenseRepository(seedDb).AddExpenseAsync(new Expense
            {
                EventId = eventId,
                PayerParticipationId = organizer.Id,
                Amount = 800m,
                Description = "Їжа",
                CreatedAt = DateTime.UtcNow
            });
        }

        await using (var actDb = new AppDbContext(options))
        {
            var organizerUserId = (await actDb.Users.AsNoTracking().SingleAsync()).Id;
            var service = new EventService(
                new SqliteEventRepository(actDb),
                new SqliteUserRepository(actDb),
                new SqliteExpenseRepository(actDb));

            var (updated, error) = await service.UpdateEventAsync(
                eventId,
                new UpdateEventRequest(organizerUserId, "Нова назва", FutureDate(), "Парк", "Опис", 500m));

            Assert.Equal("budget_exceeded", error);
            Assert.Null(updated);
        }

        await using (var verifyDb = new AppDbContext(options))
        {
            var stored = await verifyDb.Events.AsNoTracking().SingleAsync(e => e.Id == eventId);
            Assert.Equal(1000m, stored.BudgetLimit);
            Assert.Equal("Пікнік", stored.Title);
        }
    }
}
