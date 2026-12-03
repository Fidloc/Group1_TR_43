using EventOrganizer.Api.Models;

namespace EventOrganizer.Api.Services.Strategies;

public sealed class OrganizerCoversStrategy : IExpenseSplitStrategy
{
    public EventType SupportedType => EventType.OrganizerCovers;

    public List<ExpenseShare> CalculateShares(
        int expenseId,
        decimal amount,
        int[] selectedParticipationIds,
        IReadOnlyCollection<Participation> eventParticipations,
        int firstShareId = 1)
    {
        var organizer = eventParticipations.FirstOrDefault(p => p.Role == ParticipantRole.Organizer);
        if (organizer is null)
            return ExpenseCalculator.SplitEqually(expenseId, amount, selectedParticipationIds, firstShareId);

        return
        [
            new ExpenseShare
            {
                Id = firstShareId,
                ExpenseId = expenseId,
                ParticipationId = organizer.Id,
                Amount = decimal.Round(amount, 2)
            }
        ];
    }
}
