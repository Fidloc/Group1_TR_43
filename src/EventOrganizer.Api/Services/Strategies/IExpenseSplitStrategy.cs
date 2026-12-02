using EventOrganizer.Api.Models;

namespace EventOrganizer.Api.Services.Strategies;

// GoF «Стратегія»: визначає алгоритм розподілу витрати залежно від типу події
public interface IExpenseSplitStrategy
{
    EventType SupportedType { get; }

    List<ExpenseShare> CalculateShares(
        int expenseId,
        decimal amount,
        int[] selectedParticipationIds,
        IReadOnlyCollection<Participation> eventParticipations,
        int firstShareId = 1);
}
