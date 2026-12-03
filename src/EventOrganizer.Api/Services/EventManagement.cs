using System.Globalization;
using System.Text.Json;
using EventOrganizer.Api.Contracts;
using EventOrganizer.Api.Models;

namespace EventOrganizer.Api.Services;

public static class EventManagement
{
    public const int InviteCodeLength = 8;

    // UC-07

    public static bool TryReadCreate(JsonElement body, out CreateEventRequest? request, out string? code)
    {
        request = null;
        code = "invalid_request";

        if (body.ValueKind != JsonValueKind.Object)
            return false;
        if (!TryReadPositiveInt(body, "organizerUserId", out var organizerId))
            return false;
        if (!TryReadOptionalString(body, "title", out var title) ||
            !TryReadOptionalString(body, "place", out var place) ||
            !TryReadOptionalString(body, "description", out var description))
            return false;

        code = "missing_title";
        if (string.IsNullOrWhiteSpace(title))
            return false;

        code = "invalid_date";
        if (!body.TryGetProperty("date", out var dateElement) ||
            dateElement.ValueKind != JsonValueKind.String ||
            !DateTime.TryParse(dateElement.GetString(), CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out var date))
            return false;

        // необов'язковий бюджет: відсутній або null = без ліміту (US-03)
        decimal? budgetLimit = null;
        code = "invalid_budget";
        if (body.TryGetProperty("budgetLimit", out var budgetElement) && budgetElement.ValueKind != JsonValueKind.Null)
        {
            if (budgetElement.ValueKind != JsonValueKind.Number || !budgetElement.TryGetDecimal(out var parsedBudget))
                return false;
            budgetLimit = parsedBudget;
        }

        // необов'язковий тип події: відсутній або null = EqualSplit
        var eventType = EventType.EqualSplit;
        code = "invalid_event_type";
        if (body.TryGetProperty("type", out var typeElement) && typeElement.ValueKind != JsonValueKind.Null)
        {
            if (!TryParseEventType(typeElement, out eventType))
                return false;
        }

        request = new CreateEventRequest(organizerId, title.Trim(), date, place.Trim(), description.Trim(), budgetLimit, eventType);
        code = null;
        return true;
    }

    public static bool IsValidDate(DateTime date, DateTime now) =>
        date != default && date.Date >= now.Date;

    public static string? TryCreate(
        List<Event> events,
        List<Participation> participations,
        CreateEventRequest request,
        DateTime now,
        out Event? created,
        out Participation? organizer)
    {
        created = null;
        organizer = null;

        if (request.OrganizerUserId <= 0)
            return "invalid_request";
        if (string.IsNullOrWhiteSpace(request.Title))
            return "missing_title";
        if (!IsValidDate(request.Date, now))
            return "invalid_date";

        created = new Event
        {
            Id = NextId(events.Select(e => e.Id)),
            Title = request.Title.Trim(),
            Date = request.Date,
            Place = (request.Place ?? "").Trim(),
            Description = (request.Description ?? "").Trim(),
            InviteCode = NewInviteCode(events),
            Status = EventStatus.Created
        };

        if (request.BudgetLimit is not null)
        {
            var budgetError = created.TrySetBudgetLimit(request.BudgetLimit);
            if (budgetError is not null)
            {
                created = null;
                return budgetError;
            }
        }

        var typeError = created.TrySetEventType(request.Type);
        if (typeError is not null)
        {
            created = null;
            return typeError;
        }

        organizer = new Participation
        {
            Id = NextId(participations.Select(p => p.Id)),
            UserId = request.OrganizerUserId,
            EventId = created.Id,
            Role = ParticipantRole.Organizer,
            JoinedAt = now
        };

        events.Add(created);
        participations.Add(organizer);
        return null;
    }

    // UC-04

    public static bool TryReadJoin(JsonElement body, out JoinEventRequest? request)
    {
        request = null;
        if (body.ValueKind != JsonValueKind.Object ||
            !TryReadPositiveInt(body, "userId", out var userId) ||
            !TryReadOptionalString(body, "inviteCode", out var inviteCode) ||
            string.IsNullOrWhiteSpace(inviteCode))
            return false;

        request = new JoinEventRequest(userId, inviteCode.Trim());
        return true;
    }

    public static string? TryJoin(
        List<Event> events,
        List<Participation> participations,
        JoinEventRequest request,
        DateTime now,
        out Event? ev,
        out Participation? participation)
    {
        participation = null;
        ev = events.SingleOrDefault(e =>
            string.Equals(e.InviteCode, request.InviteCode.Trim(), StringComparison.OrdinalIgnoreCase));

        if (ev is null)
            return "event_not_found";
        if (ev.Status != EventStatus.Created)
            return "event_not_active";
        var eventId = ev.Id;
        if (participations.Any(p => p.EventId == eventId && p.UserId == request.UserId))
            return "already_joined";

        participation = new Participation
        {
            Id = NextId(participations.Select(p => p.Id)),
            UserId = request.UserId,
            EventId = ev.Id,
            Role = ParticipantRole.Participant,
            JoinedAt = now
        };
        participations.Add(participation);
        return null;
    }

    // UC-08

    public static string? TryUpdate(
        Event? ev,
        IEnumerable<Participation> participations,
        int eventId,
        UpdateEventRequest request,
        DateTime today)
    {
        if (eventId <= 0 || request.UserId <= 0)
            return "invalid_request";

        if (ev is null)
            return "event_not_found";

        if (!ev.IsActive)
            return "event_not_active";

        if (!IsOrganizer(participations, eventId, request.UserId))
            return "forbidden_not_organizer";

        var error = ev.TryUpdateDetails(request.Title, request.Date, request.Place, request.Description, today);
        if (error is not null)
            return error;

        if (request.BudgetLimit is not null)
        {
            error = ev.TrySetBudgetLimit(request.BudgetLimit);
            if (error is not null)
                return error;
        }

        // null = тип події не змінюється
        return request.Type is null ? null : ev.TrySetEventType(request.Type.Value);
    }

    // UC-10 UC-11

    public static bool TryReadUserId(JsonElement body, out int userId)
    {
        userId = 0;
        return body.ValueKind == JsonValueKind.Object && TryReadPositiveInt(body, "userId", out userId);
    }

    public static string? TryChangeStatus(
        List<Event> events,
        List<Participation> participations,
        int eventId,
        int userId,
        EventStatus target,
        out Event? ev)
    {
        ev = null;
        if (target == EventStatus.Created)
            return "invalid_request";

        ev = events.SingleOrDefault(e => e.Id == eventId);
        if (ev is null)
            return "event_not_found";
        if (!IsOrganizer(participations, eventId, userId))
            return "forbidden_not_organizer";

        return ev.TryTransitionTo(target);
    }

    // UC-03

    public static EventDetailsDto ToDetails(Event ev, IEnumerable<Participation> participations, decimal totalSpent = 0m)
    {
        var members = participations
            .Where(p => p.EventId == ev.Id)
            .OrderBy(p => p.Id)
            .ToArray();
        var organizerId = members.FirstOrDefault(p => p.Role == ParticipantRole.Organizer)?.UserId ?? 0;

        return new EventDetailsDto(
            ev.Id, ev.Title, ev.Date, ev.Place, ev.Description, ev.InviteCode,
            ev.Status.ToString(), organizerId,
            members.Select(ToParticipant).ToArray(),
            ev.BudgetLimit, totalSpent, ev.Type.ToString());
    }

    public static ParticipantDto ToParticipant(Participation p) =>
        new(p.Id, p.UserId, p.Role.ToString(), p.JoinedAt);

    public static bool IsOrganizer(IEnumerable<Participation> participations, int eventId, int userId) =>
        participations.Any(p => p.EventId == eventId && p.UserId == userId && p.Role == ParticipantRole.Organizer);

    private static int NextId(IEnumerable<int> ids) => ids.DefaultIfEmpty(0).Max() + 1;

    private static string NewInviteCode(List<Event> events)
    {
        while (true)
        {
            var code = Guid.NewGuid().ToString("N")[..InviteCodeLength].ToUpperInvariant();
            if (!events.Any(e => string.Equals(e.InviteCode, code, StringComparison.OrdinalIgnoreCase)))
                return code;
        }
    }

    private static bool TryReadPositiveInt(JsonElement body, string name, out int value)
    {
        value = 0;
        return body.TryGetProperty(name, out var element) &&
               element.ValueKind == JsonValueKind.Number &&
               element.TryGetInt32(out value) &&
               value > 0;
    }

    private static bool TryReadOptionalString(JsonElement body, string name, out string value)
    {
        value = "";
        if (!body.TryGetProperty(name, out var element) || element.ValueKind == JsonValueKind.Null)
            return true;
        if (element.ValueKind != JsonValueKind.String)
            return false;
        value = element.GetString() ?? "";
        return true;
    }

    private static bool TryParseEventType(JsonElement element, out EventType eventType)
    {
        eventType = EventType.EqualSplit;

        if (element.ValueKind == JsonValueKind.String)
        {
            var text = element.GetString();
            return !string.IsNullOrWhiteSpace(text) &&
                   Enum.TryParse(text.Trim(), ignoreCase: true, out eventType) &&
                   Enum.IsDefined(eventType);
        }

        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var raw))
        {
            eventType = (EventType)raw;
            return Enum.IsDefined(eventType);
        }

        return false;
    }
}
