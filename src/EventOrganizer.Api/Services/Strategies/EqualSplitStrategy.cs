using EventOrganizer.Api.Models;

namespace EventOrganizer.Api.Services.Strategies;

public sealed class EqualSplitStrategy : IExpenseSplitStrategy
{
    public EventType SupportedType => EventType.EqualSplit;

    public List<ExpenseShare> CalculateShares(
        int expenseId,
        decimal amount,
        int[] selectedParticipationIds,
        IReadOnlyCollection<Participation> eventParticipations,
        int firstShareId = 1) =>
        ExpenseCalculator.SplitEqually(expenseId, amount, selectedParticipationIds, firstShareId);
}
