using EventOrganizer.Api.Contracts;
using EventOrganizer.Api.Data;
using EventOrganizer.Api.Data.Repositories;
using EventOrganizer.Api.Models;
using EventOrganizer.Api.Services.Implementations;
using EventOrganizer.Api.Services.Strategies;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EventOrganizer.Tests;

public class ExpenseSplitStrategyTests
{
    private const int OrganizerId = 1;
    private const int GuestAId = 2;
    private const int GuestBId = 3;

    private static readonly Participation[] Participations =
    [
        new() { Id = OrganizerId, UserId = 10, EventId = 1, Role = ParticipantRole.Organizer },
        new() { Id = GuestAId, UserId = 20, EventId = 1, Role = ParticipantRole.Participant },
        new() { Id = GuestBId, UserId = 30, EventId = 1, Role = ParticipantRole.Participant }
    ];

    [Fact]
    public void EqualSplit_100_Among3_FirstShareTakesRemainderCent()
    {
        var shares = new EqualSplitStrategy().CalculateShares(
            7, 100m, [OrganizerId, GuestAId, GuestBId], Participations);

        Assert.Equal([33.34m, 33.33m, 33.33m], shares.Select(s => s.Amount));
        Assert.Equal(100m, shares.Sum(s => s.Amount));
        Assert.All(shares, s => Assert.Equal(7, s.ExpenseId));
    }

    [Fact]
    public void OrganizerCovers_GuestsSelected_WholeAmountGoesToOrganizer()
    {
        var shares = new OrganizerCoversStrategy().CalculateShares(
            7, 150.555m, [GuestAId, GuestBId], Participations);

        var share = Assert.Single(shares);
        Assert.Equal(OrganizerId, share.ParticipationId);
        Assert.Equal(150.56m, share.Amount);
    }

    [Fact]
    public void OrganizerCovers_NothingSelected_WholeAmountGoesToOrganizer()
    {
        var shares = new OrganizerCoversStrategy().CalculateShares(7, 90m, [], Participations);

        var share = Assert.Single(shares);
        Assert.Equal(OrganizerId, share.ParticipationId);
        Assert.Equal(90m, share.Amount);
    }

    [Fact]
    public void OrganizerCovers_NoOrganizerInEvent_FallsBackToEqualSplit()
    {
        var guestsOnly = Participations.Where(p => p.Role == ParticipantRole.Participant).ToArray();

        var shares = new OrganizerCoversStrategy().CalculateShares(7, 50m, [GuestAId, GuestBId], guestsOnly);

        Assert.Equal([GuestAId, GuestBId], shares.Select(s => s.ParticipationId));
        Assert.Equal([25m, 25m], shares.Select(s => s.Amount));
    }

    [Fact]
    public void OrganizerExempt_OrganizerAndGuestsSelected_OnlyGuestsPay()
    {
        var shares = new OrganizerExemptStrategy().CalculateShares(
            7, 100m, [OrganizerId, GuestAId, GuestBId], Participations);

        Assert.Equal([GuestAId, GuestBId], shares.Select(s => s.ParticipationId));
        Assert.Equal([50m, 50m], shares.Select(s => s.Amount));
    }

    [Fact]
    public void OrganizerExempt_OnlyOrganizerSelected_OrganizerPaysOwnShare()
    {
        var shares = new OrganizerExemptStrategy().CalculateShares(7, 80m, [OrganizerId], Participations);

        var share = Assert.Single(shares);
        Assert.Equal(OrganizerId, share.ParticipationId);
        Assert.Equal(80m, share.Amount);
    }

    [Theory]
    [InlineData(EventType.EqualSplit, typeof(EqualSplitStrategy))]
    [InlineData(EventType.OrganizerCovers, typeof(OrganizerCoversStrategy))]
    [InlineData(EventType.OrganizerExempt, typeof(OrganizerExemptStrategy))]
    public void Resolver_ReturnsStrategyForEventType(EventType type, Type expected)
    {
        var resolver = new ExpenseSplitStrategyResolver(
            [new EqualSplitStrategy(), new OrganizerCoversStrategy(), new OrganizerExemptStrategy()]);

        var strategy = resolver.Resolve(type);

        Assert.IsType(expected, strategy);
        Assert.Equal(type, strategy.SupportedType);
    }

    [Fact]
    public void Resolver_UnregisteredType_Throws()
    {
        var resolver = new ExpenseSplitStrategyResolver([new EqualSplitStrategy()]);

        Assert.Throws<KeyNotFoundException>(() => resolver.Resolve(EventType.OrganizerCovers));
    }

    [Fact]
    public async Task Service_OrganizerCovers_GuestPaysWithoutSelection_OrganizerOwesGuest()
    {
        await using var f = await Fixture.CreateAsync(EventType.OrganizerCovers);

        var (result, error) = await f.Expenses.AddExpenseAsync(f.EventId,
            new CreateExpenseRequest(f.OrganizerUserId, f.GuestParticipationId, 300m, "Квитки"));

        Assert.Null(error);
        var share = Assert.Single(result!.Shares);
        Assert.Equal(f.OrganizerParticipationId, share.ParticipationId);
        Assert.Equal(300m, share.Amount);

        var (settlements, settlementsError) = await f.Expenses.GetSettlementsAsync(f.EventId);
        Assert.Null(settlementsError);
        var transfer = Assert.Single(settlements!);
        Assert.Equal(f.OrganizerParticipationId, transfer.FromParticipationId);
        Assert.Equal(f.GuestParticipationId, transfer.ToParticipationId);
        Assert.Equal(300m, transfer.Amount);
    }

    [Fact]
    public async Task Service_OrganizerCovers_OrganizerPays_NoSettlements()
    {
        await using var f = await Fixture.CreateAsync(EventType.OrganizerCovers);

        var (_, error) = await f.Expenses.AddExpenseAsync(f.EventId,
            new CreateExpenseRequest(f.OrganizerUserId, f.OrganizerParticipationId, 200m, "Піца",
                [f.OrganizerParticipationId, f.GuestParticipationId]));

        Assert.Null(error);
        var (settlements, _) = await f.Expenses.GetSettlementsAsync(f.EventId);
        Assert.Empty(settlements!);
    }

    [Fact]
    public async Task Service_EqualSplit_WithoutSelection_CreatesNoShares()
    {
        await using var f = await Fixture.CreateAsync(EventType.EqualSplit);

        var (result, error) = await f.Expenses.AddExpenseAsync(f.EventId,
            new CreateExpenseRequest(f.OrganizerUserId, f.OrganizerParticipationId, 120m, "Таксі"));

        Assert.Null(error);
        Assert.Empty(result!.Shares);
    }

    [Fact]
    public async Task Service_OrganizerExempt_Distribute_ExcludesOrganizer()
    {
        await using var f = await Fixture.CreateAsync(EventType.OrganizerExempt);
        var (added, addError) = await f.Expenses.AddExpenseAsync(f.EventId,
            new CreateExpenseRequest(f.OrganizerUserId, f.OrganizerParticipationId, 100m, "Продукти"));
        Assert.Null(addError);

        var (shares, error) = await f.Expenses.DistributeExpenseAsync(f.EventId, added!.Expense.Id,
            new DistributeExpenseRequest(f.OrganizerUserId, [f.OrganizerParticipationId, f.GuestParticipationId]));

        Assert.Null(error);
        var share = Assert.Single(shares!);
        Assert.Equal(f.GuestParticipationId, share.ParticipationId);
        Assert.Equal(100m, share.Amount);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly AppDbContext _db;

        public EventService Events { get; }
        public ExpenseService Expenses { get; }
        public int EventId { get; private set; }
        public int OrganizerUserId { get; private set; }
        public int OrganizerParticipationId { get; private set; }
        public int GuestParticipationId { get; private set; }

        private Fixture(SqliteConnection connection, AppDbContext db)
        {
            _connection = connection;
            _db = db;
            var userRepo = new SqliteUserRepository(db);
            var eventRepo = new SqliteEventRepository(db);
            var expenseRepo = new SqliteExpenseRepository(db);
            Events = new EventService(eventRepo, userRepo, expenseRepo);
            Expenses = new ExpenseService(expenseRepo, eventRepo, userRepo, new ExpenseSplitStrategyResolver(
                [new EqualSplitStrategy(), new OrganizerCoversStrategy(), new OrganizerExemptStrategy()]));
        }

        public static async Task<Fixture> CreateAsync(EventType type)
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();
            var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
            var db = new AppDbContext(options);
            db.Database.EnsureCreated();

            var fixture = new Fixture(connection, db);
            var userRepo = new SqliteUserRepository(db);
            var organizer = await userRepo.AddUserAsync(new User { Email = "org@test.com", Name = "Орг", PasswordHash = "1" });
            var guest = await userRepo.AddUserAsync(new User { Email = "guest@test.com", Name = "Гість", PasswordHash = "1" });
            fixture.OrganizerUserId = organizer.Id;

            var (created, error) = await fixture.Events.CreateEventAsync(new CreateEventRequest(
                organizer.Id, "Похід", DateTime.Today.AddDays(5), "Карпати", "", null, type));
            Assert.Null(error);
            Assert.Equal(type.ToString(), created!.Type);
            fixture.EventId = created.Id;
            fixture.OrganizerParticipationId = created.Participants.Single().ParticipationId;

            var (_, guestParticipant, joinError) = await fixture.Events.JoinEventAsync(
                new JoinEventRequest(guest.Id, created.InviteCode));
            Assert.Null(joinError);
            fixture.GuestParticipationId = guestParticipant!.ParticipationId;
            return fixture;
        }

        public async ValueTask DisposeAsync()
        {
            await _db.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
