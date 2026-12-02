using EventOrganizer.Api.Models;

namespace EventOrganizer.Api.Services.Strategies;

// Тимчасова заглушка резолвера для Кроку 0; на наступному кроці замінюється повною реєстрацією всіх стратегій
public sealed class DefaultExpenseSplitStrategyResolver : IExpenseSplitStrategyResolver
{
    private sealed class FallbackEqualStrategy : IExpenseSplitStrategy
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

    private readonly IExpenseSplitStrategy _fallback = new FallbackEqualStrategy();

    public IExpenseSplitStrategy Resolve(EventType eventType) => _fallback;
}
