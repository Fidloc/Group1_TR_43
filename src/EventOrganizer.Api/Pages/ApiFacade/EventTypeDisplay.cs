using EventOrganizer.Api.Models;

namespace EventOrganizer.Api.Pages.ApiFacade;

public static class EventTypeDisplay
{
    public static string GetLabel(string? type) => type switch
    {
        nameof(EventType.OrganizerCovers) => "За рахунок організатора",
        nameof(EventType.OrganizerExempt) => "Організатор не скидається",
        _ => "Спільна (порівну)"
    };

    public static string GetDescription(string? type) => type switch
    {
        nameof(EventType.OrganizerCovers) => "Усі витрати цієї події автоматично бере на себе Організатор.",
        nameof(EventType.OrganizerExempt) => "Витрати діляться порівну між обраними гостями без участі Організатора.",
        _ => "Витрати діляться порівну між обраними учасниками."
    };

    public static string GetBadgeClass(string? type) => type switch
    {
        nameof(EventType.OrganizerCovers) => "badge type-badge type-covers",
        nameof(EventType.OrganizerExempt) => "badge type-badge type-exempt",
        _ => "badge type-badge type-equal"
    };

    public static bool TryParse(string? raw, out EventType parsed)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            parsed = EventType.EqualSplit;
            return false;
        }

        return Enum.TryParse(raw.Trim(), ignoreCase: true, out parsed) && Enum.IsDefined(parsed);
    }
}
