namespace GarageBalance.Api.Application.Reports;

internal static class ConsolidatedServiceFlows
{
    public static IReadOnlyList<ConsolidatedServiceFlowDto> ForMonth(MonthlyReportRowDto month) =>
        month.ServiceRows ?? Build(month.IncomeBreakdown ?? [], month.ExpenseBreakdown ?? [], new Dictionary<Guid, Guid>());

    public static IReadOnlyList<ConsolidatedServiceFlowDto> Build(
        IReadOnlyList<NamedAmountTotalDto> income,
        IReadOnlyList<NamedAmountTotalDto> expense,
        IReadOnlyDictionary<Guid, Guid> fundLinks)
    {
        var matches = new Dictionary<NamedAmountTotalDto, NamedAmountTotalDto>();
        var remainingExpenses = expense.ToList();
        foreach (var row in income)
        {
            if (row.TypeId is Guid id && fundLinks.TryGetValue(id, out var expenseId) &&
                remainingExpenses.Find(item => item.TypeId == expenseId) is { } match)
            {
                matches.Add(row, match);
                remainingExpenses.Remove(match);
            }
        }

        var unmatchedIncome = income.Where(row => !matches.ContainsKey(row)).ToList();
        var incomeByName = unmatchedIncome.ToLookup(row => row.Name.Trim(), StringComparer.OrdinalIgnoreCase);
        var expensesByName = remainingExpenses.ToLookup(row => row.Name.Trim(), StringComparer.OrdinalIgnoreCase);
        foreach (var group in incomeByName)
        {
            var candidates = expensesByName[group.Key];
            if (group.Count() == 1 && candidates.Count() == 1)
            {
                var row = group.Single();
                var match = candidates.Single();
                matches.Add(row, match);
                remainingExpenses.Remove(match);
            }
        }

        return income.Select(row => new ConsolidatedServiceFlowDto(row.Name, row.Amount, matches.GetValueOrDefault(row)?.Amount))
            .Concat(remainingExpenses.Select(row => new ConsolidatedServiceFlowDto(row.Name, null, row.Amount)))
            .OrderBy(row => row.ServiceName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
