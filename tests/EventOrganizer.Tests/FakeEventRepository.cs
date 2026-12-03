using EventOrganizer.Api.Data.Interfaces;
using EventOrganizer.Api.Models;

namespace EventOrganizer.Tests;

public sealed class FakeEventRepository : IEventRepository
{
    private readonly Dictionary<int, Event> _events = [];
    private readonly List<Participation> _participations = [];

    public int UpdateCallCount { get; private set; }

    public void Seed(Event ev, params Participation[] participations)
    {
        _events[ev.Id] = Clone(ev);
        _participations.AddRange(participations);
    }

    public Event Stored(int id) => _events[id];

    public Task<Event?> GetEventByIdAsync(int id) =>
        Task.FromResult(_events.TryGetValue(id, out var ev) ? Clone(ev) : null);

    public Task<List<Participation>> GetParticipationsByEventIdAsync(int eventId) =>
        Task.FromResult(_participations.Where(p => p.EventId == eventId).ToList());

    public Task UpdateEventAsync(Event ev)
    {
        UpdateCallCount++;
        _events[ev.Id] = Clone(ev);
        return Task.CompletedTask;
    }

    public Task<List<Event>> GetEventsAsync(int? userId = null, EventStatus? status = null, string? search = null) =>
        throw new NotSupportedException();

    public Task<Event> AddEventAsync(Event ev) => throw new NotSupportedException();

    public Task<Event> AddEventWithOrganizerAsync(Event ev, Participation organizer) =>
        throw new NotSupportedException();

    public Task<Participation?> GetParticipationAsync(int eventId, int userId) =>
        throw new NotSupportedException();

    public Task<Participation> AddParticipationAsync(Participation participation) =>
        throw new NotSupportedException();

    private static Event Clone(Event source)
    {
        var copy = new Event
        {
            Id = source.Id,
            Title = source.Title,
            Date = source.Date,
            Place = source.Place,
            Description = source.Description,
            InviteCode = source.InviteCode
        };
        copy.TrySetBudgetLimit(source.BudgetLimit);
        copy.Status = source.Status;
        return copy;
    }
}
