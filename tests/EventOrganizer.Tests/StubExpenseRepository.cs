using EventOrganizer.Api.Data.Interfaces;
using EventOrganizer.Api.Models;

namespace EventOrganizer.Tests;

public sealed class StubExpenseRepository : IExpenseRepository
{
    public decimal TotalSpentToReturn { get; set; }

    public Task<decimal> GetTotalSpentByEventIdAsync(int eventId, CancellationToken cancellationToken = default) =>
        Task.FromResult(TotalSpentToReturn);

    public Task<List<Expense>> GetExpensesByEventIdAsync(int eventId) => throw new NotSupportedException();

    public Task<Expense?> GetExpenseByIdAsync(int eventId, int expenseId) => throw new NotSupportedException();

    public Task<Expense> AddExpenseAsync(Expense expense) => throw new NotSupportedException();

    public Task<(Expense Expense, List<ExpenseShare> Shares)> AddExpenseWithSharesAsync(
        Expense expense,
        IEnumerable<ExpenseShare> shares,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task<List<ExpenseShare>> GetSharesByExpenseIdAsync(int expenseId) => throw new NotSupportedException();

    public Task<List<ExpenseShare>> GetSharesByEventIdAsync(int eventId) => throw new NotSupportedException();

    public Task ReplaceSharesAsync(int expenseId, IEnumerable<ExpenseShare> newShares) =>
        throw new NotSupportedException();
}
