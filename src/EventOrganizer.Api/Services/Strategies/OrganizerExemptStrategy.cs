using EventOrganizer.Api.Models;

namespace EventOrganizer.Api.Services.Strategies;

public sealed class OrganizerExemptStrategy : IExpenseSplitStrategy
{
    public EventType SupportedType => EventType.OrganizerExempt;

    public List<ExpenseShare> CalculateShares(
        int expenseId,
        decimal amount,
        int[] selectedParticipationIds,
        IReadOnlyCollection<Participation> eventParticipations,
        int firstShareId = 1)
    {
        var organizerIds = eventParticipations
            .Where(p => p.Role == ParticipantRole.Organizer)
            .Select(p => p.Id)
            .ToHashSet();

        var guestIds = selectedParticipationIds
            .Where(id => !organizerIds.Contains(id))
            .ToArray();

        var payers = guestIds.Length > 0 ? guestIds : selectedParticipationIds;
        return ExpenseCalculator.SplitEqually(expenseId, amount, payers, firstShareId);
    }
}
