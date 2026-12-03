using EventOrganizer.Api.Models;

namespace EventOrganizer.Api.Services.Strategies;

public sealed class ExpenseSplitStrategyResolver : IExpenseSplitStrategyResolver
{
    private readonly IReadOnlyDictionary<EventType, IExpenseSplitStrategy> _strategies;

    public ExpenseSplitStrategyResolver(IEnumerable<IExpenseSplitStrategy> strategies)
    {
        _strategies = strategies.ToDictionary(s => s.SupportedType);
    }

    public IExpenseSplitStrategy Resolve(EventType eventType) => _strategies[eventType];
}
