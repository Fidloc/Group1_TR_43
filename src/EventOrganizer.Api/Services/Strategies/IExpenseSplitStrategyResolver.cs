using EventOrganizer.Api.Models;

namespace EventOrganizer.Api.Services.Strategies;

public interface IExpenseSplitStrategyResolver
{
    IExpenseSplitStrategy Resolve(EventType eventType);
}
