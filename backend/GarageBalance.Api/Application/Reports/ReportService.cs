using System.Globalization;
using GarageBalance.Api.Application.Audit;
using GarageBalance.Api.Application.Common;
using GarageBalance.Api.Application.Settings;
using GarageBalance.Api.Domain.Dictionaries;
using GarageBalance.Api.Domain.Finance;

namespace GarageBalance.Api.Application.Reports;

public sealed class ReportService(
    ICashMovementReportQuery cashMovementReportQuery,
    IFundChangeReportQuery fundChangeReportQuery,
    IConsolidatedMonthlyReportQuery consolidatedMonthlyReportQuery,
    IConsolidatedGarageReportQuery consolidatedGarageReportQuery,
    IGarageReportQuery garageReportQuery,
    IFeeReportQuery feeReportQuery,
    IExpenseReportQuery expenseReportQuery,
    IIncomeReportQuery incomeReportQuery,
    IApplicationUnitOfWork unitOfWork,
    IAuditEventWriter auditEventWriter,
    IBusinessDateProvider businessDateProvider) : IReportService
{
    private const string IncomeReportAllRows = "all";
    private const string IncomeReportAccrualRows = "accruals";
    private const string IncomeReportPaymentRows = "payments";
    private const string StartingBalanceRows = "starting_balance";
    private const string ExpenseReportAllRows = "all";
    private const string ExpenseReportAccrualRows = "accruals";
    private const string ExpenseReportPaymentRows = "payments";
    private const int MaximumExportRows = QueryLimits.MaximumReportExportRows;

    public async Task<ReportResult<ConsolidatedReportDto>> GetConsolidatedReportAsync(ConsolidatedReportRequest request, CancellationToken cancellationToken)
    {
        var periodFrom = MonthPeriod.Normalize(request.MonthFrom ?? businessDateProvider.Today);
        var periodTo = MonthPeriod.Normalize(request.MonthTo ?? periodFrom);
        var periodFailure = ValidateReportPeriod<ConsolidatedReportDto>(periodFrom, periodTo);
        if (periodFailure is not null)
        {
            return periodFailure;
        }

        if (!TryNormalizeReportSort<ConsolidatedReportDto>(ReportSortKind.Consolidated, request.SortBy, request.SortDirection, out var sort, out var sortFailure))
        {
            return sortFailure!;
        }

        var monthlyOffset = Math.Max(request.Offset ?? 0, 0);
        int? monthlyLimit = request.Limit is > 0 ? NormalizeReportLimit(request.Limit.Value) : null;
        var monthlyData = await consolidatedMonthlyReportQuery.GetMonthlyDataAsync(
            periodFrom,
            periodTo,
            sort,
            monthlyOffset,
            monthlyLimit,
            cancellationToken);
        var incomeByMonth = monthlyData.IncomeByMonth.ToDictionary(row => row.Month);
        var expenseByMonth = monthlyData.ExpenseByMonth.ToDictionary(row => row.Month);
        var accrualByMonth = monthlyData.AccrualByMonth.ToDictionary(row => row.Month);
        var readingsByMonth = monthlyData.MeterReadingsByMonth.ToDictionary(row => row.Month);
        var incomeBreakdownByMonth = monthlyData.IncomeBreakdownByMonth
            .GroupBy(row => row.AccountingMonth)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<NamedAmountTotalDto>)group
                    .Select(row => new NamedAmountTotalDto(row.TypeId, row.Name, row.Amount))
                    .ToList());
        var expenseBreakdownByMonth = monthlyData.ExpenseBreakdownByMonth
            .GroupBy(row => row.AccountingMonth)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<NamedAmountTotalDto>)group
                    .Select(row => new NamedAmountTotalDto(row.TypeId, row.Name, row.Amount))
                    .ToList());

        var months = MonthPeriod.Enumerate(periodFrom, periodTo).ToList();
        var allMonthlyRows = months
            .Select(month =>
            {
                incomeByMonth.TryGetValue(month, out var income);
                expenseByMonth.TryGetValue(month, out var expense);
                accrualByMonth.TryGetValue(month, out var accrual);
                readingsByMonth.TryGetValue(month, out var readings);
                var startingBalance = month == periodFrom ? monthlyData.GarageStartingBalanceTotal : 0m;
                return new MonthlyReportRowDto(
                    month,
                    income.Amount,
                    expense.Amount,
                    accrual.Amount + startingBalance,
                    income.Amount - expense.Amount,
                    accrual.Amount + startingBalance - income.Amount,
                    income.Count + expense.Count,
                    accrual.Count + (startingBalance != 0 ? 1 : 0),
                    readings.Count);
            })
            .ToList();
        var serviceLinks = await consolidatedMonthlyReportQuery.GetServiceFundLinksAsync(
            monthlyData.IncomeBreakdownByMonth.Where(row => row.TypeId.HasValue).Select(row => row.TypeId!.Value).Distinct().ToArray(),
            monthlyData.ExpenseBreakdownByMonth.Where(row => row.TypeId.HasValue).Select(row => row.TypeId!.Value).Distinct().ToArray(),
            cancellationToken);
        var monthlyRows = monthlyData.MonthlyRows
            .Select(row =>
            {
                incomeBreakdownByMonth.TryGetValue(row.AccountingMonth, out var incomeRows);
                expenseBreakdownByMonth.TryGetValue(row.AccountingMonth, out var expenseRows);
                return new MonthlyReportRowDto(
                    row.AccountingMonth,
                    row.IncomeTotal,
                    row.ExpenseTotal,
                    row.AccrualTotal,
                    row.Balance,
                    row.Debt,
                    row.OperationCount,
                    row.AccrualCount,
                    row.MeterReadingCount,
                    row.BankBalanceOpening,
                    row.BankBalanceClosing,
                    incomeRows ?? [],
                    expenseRows ?? [],
                    ConsolidatedServiceFlows.Build(incomeRows ?? [], expenseRows ?? [], serviceLinks));
            })
            .ToList();

        int? garageRowLimit = request.Limit is > 0 ? NormalizeReportLimit(request.Limit.Value) : null;
        var garageData = await consolidatedGarageReportQuery.GetGarageRowsAsync(
            request.Search,
            periodFrom,
            periodTo,
            garageRowLimit,
            cancellationToken);
        var garageRows = garageData.Rows.Select(row => new GarageReportRowDto(
                row.GarageId,
                row.GarageNumber,
                FormatOwnerName(row.OwnerLastName, row.OwnerFirstName, row.OwnerMiddleName),
                row.IncomeTotal,
                row.AccrualTotal,
                row.AccrualTotal - row.IncomeTotal,
                row.MeterReadingCount))
            .ToList();
        var report = new ConsolidatedReportDto(
            periodFrom,
            periodTo,
            allMonthlyRows.Sum(row => row.IncomeTotal),
            allMonthlyRows.Sum(row => row.ExpenseTotal),
            allMonthlyRows.Sum(row => row.AccrualTotal),
            allMonthlyRows.Sum(row => row.Balance),
            allMonthlyRows.Sum(row => row.Debt),
            allMonthlyRows.Sum(row => row.OperationCount),
            allMonthlyRows.Sum(row => row.AccrualCount),
            allMonthlyRows.Sum(row => row.MeterReadingCount),
            monthlyRows,
            garageData.RowCount,
            garageRows,
            monthlyData.IncomeBreakdown
                .Select(row => new NamedAmountTotalDto(row.TypeId, row.Name, row.Amount))
                .ToList(),
            monthlyData.ExpenseBreakdown
                .Select(row => new NamedAmountTotalDto(row.TypeId, row.Name, row.Amount))
                .ToList());

        await AddReportAuditAsync(
            request.ActorUserId,
            "reports.consolidated_generated",
            "Сводный отчет",
            "generated",
            report.PeriodFrom,
            report.PeriodTo,
            report.GarageRowCount,
            request.Search,
            new Dictionary<string, object?>
            {
                ["limit"] = request.Limit,
                ["offset"] = request.Offset,
                ["sortBy"] = sort.Field,
                ["sortDirection"] = sort.Descending ? "desc" : "asc",
                ["monthlyRowCount"] = report.MonthlyRows.Count,
                ["visibleGarageRows"] = report.GarageRows.Count
            },
            cancellationToken);

        return ReportResult<ConsolidatedReportDto>.Success(report);
    }

    public Task<ReportResult<GarageDetailReportDto>> GetGarageReportAsync(GarageReportRequest request, CancellationToken cancellationToken) =>
        BuildGarageReportAsync(request, NormalizeReportLimit(request.Limit ?? 25), cancellationToken);

    private async Task<ReportResult<GarageDetailReportDto>> BuildGarageReportAsync(GarageReportRequest request, int? queryLimit, CancellationToken cancellationToken)
    {
        var periodFrom = MonthPeriod.Normalize(request.MonthFrom ?? businessDateProvider.Today);
        var periodTo = MonthPeriod.Normalize(request.MonthTo ?? periodFrom);
        var periodFailure = ValidateReportPeriod<GarageDetailReportDto>(periodFrom, periodTo);
        if (periodFailure is not null)
        {
            return periodFailure;
        }

        if (!TryNormalizeReportSort<GarageDetailReportDto>(ReportSortKind.Garages, request.SortBy, request.SortDirection, out var sort, out var sortFailure))
        {
            return sortFailure!;
        }

        var offset = queryLimit.HasValue ? Math.Max(request.Offset ?? 0, 0) : 0;
        var data = await garageReportQuery.GetRowsAsync(
            periodFrom,
            periodTo,
            request.Search,
            (request.GarageIds ?? []).ToHashSet(),
            (request.OwnerIds ?? []).ToHashSet(),
            (request.IncomeTypeIds ?? []).ToHashSet(),
            request.GroupAccruals,
            offset,
            queryLimit,
            sort,
            cancellationToken);
        var rows = data.Rows.Select(row => new GarageDetailReportRowDto(
                row.AccountingMonth,
                row.GarageId,
                row.GarageNumber,
                FormatOwnerName(row.OwnerLastName, row.OwnerFirstName, row.OwnerMiddleName),
                row.IncomeTypeId,
                row.IncomeTypeName,
                row.AccrualAmount,
                row.IncomeAmount,
                row.AccrualAmount - row.IncomeAmount))
            .ToList();
        var report = new GarageDetailReportDto(
            periodFrom,
            periodTo,
            data.AccrualTotal,
            data.IncomeTotal,
            data.AccrualTotal - data.IncomeTotal,
            data.RowCount,
            rows,
            offset,
            queryLimit ?? data.RowCount);

        await AddReportAuditAsync(
            request.ActorUserId,
            "reports.garages_generated",
            "Отчет по гаражам",
            "generated",
            report.PeriodFrom,
            report.PeriodTo,
            report.RowCount,
            request.Search,
            new Dictionary<string, object?>
            {
                ["groupAccruals"] = request.GroupAccruals,
                ["garageFilterCount"] = request.GarageIds?.Count ?? 0,
                ["ownerFilterCount"] = request.OwnerIds?.Count ?? 0,
                ["incomeTypeFilterCount"] = request.IncomeTypeIds?.Count ?? 0,
                ["limit"] = queryLimit,
                ["offset"] = offset,
                ["sortBy"] = sort.Field,
                ["sortDirection"] = sort.Descending ? "desc" : "asc",
                ["visibleRowCount"] = report.Rows.Count
            },
            cancellationToken);

        return ReportResult<GarageDetailReportDto>.Success(report);
    }

    public async Task<ReportResult<ReportExportFileDto>> ExportGarageReportXlsxAsync(GarageReportRequest request, CancellationToken cancellationToken)
    {
        var reportResult = await BuildGarageReportAsync(request with { Offset = 0 }, MaximumExportRows, cancellationToken);
        if (!reportResult.Succeeded)
        {
            return ReportResult<ReportExportFileDto>.Failure(reportResult.ErrorCode!, reportResult.ErrorMessage!);
        }

        var report = reportResult.Value!;
        if (report.RowCount > report.Rows.Count)
        {
            return ExportLimitFailure();
        }
        var layout = BuildGarageReportExportLayout(report, request.GroupAccruals);
        var rows = layout.Rows
            .Concat([layout.Footer])
            .ToArray();
        var content = XlsxWorkbookBuilder.Build(
            [
                new XlsxSheet("Гаражи", layout.Headers, rows, GarageReportComment)
            ], cancellationToken);
        var file = new ReportExportFileDto(
            BuildExportFileName("garages", report.PeriodFrom, report.PeriodTo, "xlsx"),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            content);
        await AddReportExportAuditAsync(request.ActorUserId, "Отчет по гаражам", "xlsx", file.FileName, report.PeriodFrom, report.PeriodTo, report.RowCount, request.Search, cancellationToken);

        return ReportResult<ReportExportFileDto>.Success(file);
    }

    public async Task<ReportResult<ReportExportFileDto>> ExportGarageReportPdfAsync(GarageReportRequest request, CancellationToken cancellationToken)
    {
        var reportResult = await BuildGarageReportAsync(request with { Offset = 0 }, MaximumExportRows, cancellationToken);
        if (!reportResult.Succeeded)
        {
            return ReportResult<ReportExportFileDto>.Failure(reportResult.ErrorCode!, reportResult.ErrorMessage!);
        }

        var report = reportResult.Value!;
        if (report.RowCount > report.Rows.Count)
        {
            return ExportLimitFailure();
        }
        var layout = BuildGarageReportExportLayout(report, request.GroupAccruals);
        var content = GarageReportPdfDocumentBuilder.Build(report, layout, GarageReportComment, cancellationToken);
        var file = new ReportExportFileDto(
            BuildExportFileName("garages", report.PeriodFrom, report.PeriodTo, "pdf"),
            "application/pdf",
            content);
        await AddReportExportAuditAsync(request.ActorUserId, "Отчет по гаражам", "pdf", file.FileName, report.PeriodFrom, report.PeriodTo, report.RowCount, request.Search, cancellationToken);

        return ReportResult<ReportExportFileDto>.Success(file);
    }

    private const string GarageReportComment =
        "Начисления и поступления сопоставлены по месяцу, гаражу и услуге. Разница = начисления - поступления. Группировка объединяет услуги в одну строку по гаражу и месяцу.";

    private static GarageReportExportLayout BuildGarageReportExportLayout(GarageDetailReportDto report, bool groupAccruals)
    {
        var headers = groupAccruals
            ? new[] { "Месяц", "Гараж", "Начисления", "Поступления", "Разница" }
            : new[] { "Месяц", "Гараж", "Услуга", "Начисления", "Поступления", "Разница" };
        var rows = report.Rows.Select(row => groupAccruals
            ? (IReadOnlyList<XlsxCell>)
            [
                XlsxCell.Text(row.AccountingMonth.ToString("MM.yyyy")),
                XlsxCell.Text(row.GarageNumber),
                XlsxCell.Number(row.AccrualAmount),
                XlsxCell.Number(row.IncomeAmount),
                XlsxCell.Number(row.Difference)
            ]
            :
            [
                XlsxCell.Text(row.AccountingMonth.ToString("MM.yyyy")),
                XlsxCell.Text(row.GarageNumber),
                XlsxCell.Text(row.IncomeTypeName),
                XlsxCell.Number(row.AccrualAmount),
                XlsxCell.Number(row.IncomeAmount),
                XlsxCell.Number(row.Difference)
            ]).ToArray();
        IReadOnlyList<XlsxCell> footer = groupAccruals
            ?
            [
                XlsxCell.Text("ИТОГО"),
                XlsxCell.Text(string.Empty),
                XlsxCell.Number(report.AccrualTotal),
                XlsxCell.Number(report.IncomeTotal),
                XlsxCell.Number(report.Difference)
            ]
            :
            [
                XlsxCell.Text("ИТОГО"),
                XlsxCell.Text(string.Empty),
                XlsxCell.Text(string.Empty),
                XlsxCell.Number(report.AccrualTotal),
                XlsxCell.Number(report.IncomeTotal),
                XlsxCell.Number(report.Difference)
            ];

        return new GarageReportExportLayout(headers, rows, footer);
    }

    public async Task<ReportResult<ReportExportFileDto>> ExportConsolidatedReportXlsxAsync(ConsolidatedReportRequest request, CancellationToken cancellationToken)
    {
        var reportResult = await GetConsolidatedReportAsync(
            request with { Offset = 0, Limit = MaximumExportRows },
            cancellationToken);
        if (!reportResult.Succeeded)
        {
            return ReportResult<ReportExportFileDto>.Failure(reportResult.ErrorCode!, reportResult.ErrorMessage!);
        }

        var report = reportResult.Value!;
        if (report.GarageRowCount > report.GarageRows.Count)
        {
            return ExportLimitFailure();
        }
        var rows = report.MonthlyRows.SelectMany(month =>
        {
            var flows = ConsolidatedServiceFlows.ForMonth(month);
            var detailRows = flows.Select((flow, index) => (IReadOnlyList<XlsxCell>)
                [
                    XlsxCell.Text(index == 0 ? month.AccountingMonth.ToString("MM.yyyy") : string.Empty),
                    flow.Income.HasValue ? XlsxCell.Number(flow.Income.Value) : XlsxCell.Text(string.Empty),
                    XlsxCell.Text(flow.ServiceName),
                    flow.Expense.HasValue ? XlsxCell.Number(flow.Expense.Value) : XlsxCell.Text(string.Empty),
                    XlsxCell.Text(string.Empty),
                    XlsxCell.Text(string.Empty),
                    XlsxCell.Text(string.Empty)
                ]);
            return detailRows.Append((IReadOnlyList<XlsxCell>)
            [
                XlsxCell.Text(flows.Count == 0 ? month.AccountingMonth.ToString("MM.yyyy") : string.Empty),
                XlsxCell.Number(month.IncomeTotal),
                XlsxCell.Text("ИТОГО"),
                XlsxCell.Number(month.ExpenseTotal),
                XlsxCell.Number(month.IncomeTotal - month.ExpenseTotal),
                XlsxCell.Number(month.BankBalanceOpening),
                XlsxCell.Number(month.BankBalanceClosing)
            ]);
        }).ToArray();
        var content = XlsxWorkbookBuilder.Build(
            [
                new XlsxSheet(
                    "Консолидированный",
                    ["Месяц", "Поступления", "Услуга", "Выплаты", "Разница", "Остаток по счёту — На начало месяца", "Остаток по счёту — На конец месяца"],
                    rows)
            ], cancellationToken);

        var file = new ReportExportFileDto(
            BuildExportFileName("consolidated", report.PeriodFrom, report.PeriodTo, "xlsx"),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            content);
        await AddReportExportAuditAsync(request.ActorUserId, "Сводный отчет", "xlsx", file.FileName, report.PeriodFrom, report.PeriodTo, report.GarageRowCount, request.Search, cancellationToken);

        return ReportResult<ReportExportFileDto>.Success(file);
    }

    public async Task<ReportResult<ReportExportFileDto>> ExportConsolidatedReportPdfAsync(ConsolidatedReportRequest request, CancellationToken cancellationToken)
    {
        var reportResult = await GetConsolidatedReportAsync(
            request with { Offset = 0, Limit = MaximumExportRows },
            cancellationToken);
        if (!reportResult.Succeeded)
        {
            return ReportResult<ReportExportFileDto>.Failure(reportResult.ErrorCode!, reportResult.ErrorMessage!);
        }

        var report = reportResult.Value!;
        if (report.GarageRowCount > report.GarageRows.Count)
        {
            return ExportLimitFailure();
        }
        var content = ConsolidatedReportPdfDocumentBuilder.Build(report, cancellationToken);
        var file = new ReportExportFileDto(
            BuildExportFileName("consolidated", report.PeriodFrom, report.PeriodTo, "pdf"),
            "application/pdf",
            content);
        await AddReportExportAuditAsync(request.ActorUserId, "Сводный отчет", "pdf", file.FileName, report.PeriodFrom, report.PeriodTo, report.GarageRowCount, request.Search, cancellationToken);

        return ReportResult<ReportExportFileDto>.Success(file);
    }

    public async Task<ReportResult<IncomeReportDto>> GetIncomeReportAsync(IncomeReportRequest request, CancellationToken cancellationToken)
    {
        var (dateFrom, dateTo) = NormalizeDateRange(request.DateFrom, request.DateTo);
        var periodFailure = ValidateReportPeriod<IncomeReportDto>(dateFrom, dateTo);
        if (periodFailure is not null)
        {
            return periodFailure;
        }

        if (!TryNormalizeReportSort<IncomeReportDto>(ReportSortKind.Income, request.SortBy, request.SortDirection, out var sort, out var sortFailure))
        {
            return sortFailure!;
        }

        var rowMode = string.IsNullOrWhiteSpace(request.RowMode)
            ? IncomeReportAllRows
            : request.RowMode.Trim().ToLowerInvariant();
        if (rowMode is not (IncomeReportAllRows or IncomeReportAccrualRows or IncomeReportPaymentRows))
        {
            return ReportResult<IncomeReportDto>.Failure("row_mode_invalid", "Режим строк отчета по поступлениям неизвестен.");
        }

        int? limit = request.Limit is > 0 ? NormalizeReportLimit(request.Limit.Value) : null;
        var offset = Math.Max(request.Offset ?? 0, 0);
        var data = await incomeReportQuery.GetRowsAsync(
            dateFrom,
            dateTo,
            rowMode,
            request.GarageIds.ToHashSet(),
            request.OwnerIds.ToHashSet(),
            request.IncomeTypeIds.ToHashSet(),
            request.Search,
            limit,
            offset,
            sort,
            request.GroupPayments,
            cancellationToken);
        var report = new IncomeReportDto(
            dateFrom,
            dateTo,
            data.AccrualTotal,
            data.IncomeTotal,
            data.AccrualTotal - data.IncomeTotal,
            data.RowCount,
            data.Rows,
            offset,
            limit ?? data.Rows.Count);

        await AddReportAuditAsync(
            request.ActorUserId,
            "reports.income_generated",
            "Отчет по поступлениям",
            "generated",
            report.DateFrom,
            report.DateTo,
            report.RowCount,
            request.Search,
            BuildIncomeReportMetadata(request, rowMode, report.Rows.Count, sort),
            cancellationToken);

        return ReportResult<IncomeReportDto>.Success(report);
    }

    public async Task<ReportResult<ExpenseReportDto>> GetExpenseReportAsync(ExpenseReportRequest request, CancellationToken cancellationToken)
    {
        var (dateFrom, dateTo) = NormalizeDateRange(request.DateFrom, request.DateTo);
        var periodFailure = ValidateReportPeriod<ExpenseReportDto>(dateFrom, dateTo);
        if (periodFailure is not null)
        {
            return periodFailure;
        }

        if (!TryNormalizeReportSort<ExpenseReportDto>(ReportSortKind.Expense, request.SortBy, request.SortDirection, out var sort, out var sortFailure))
        {
            return sortFailure!;
        }

        var rowMode = string.IsNullOrWhiteSpace(request.RowMode)
            ? ExpenseReportAllRows
            : request.RowMode.Trim().ToLowerInvariant();
        if (rowMode is not (ExpenseReportAllRows or ExpenseReportAccrualRows or ExpenseReportPaymentRows))
        {
            return ReportResult<ExpenseReportDto>.Failure("row_mode_invalid", "Режим строк отчета по выплатам неизвестен.");
        }

        int? limit = request.Limit is > 0 ? NormalizeReportLimit(request.Limit.Value) : null;
        var offset = Math.Max(request.Offset ?? 0, 0);
        var data = await expenseReportQuery.GetRowsAsync(
            dateFrom,
            dateTo,
            rowMode,
            request.SupplierIds.ToHashSet(),
            (request.StaffMemberIds ?? []).ToHashSet(),
            request.ExpenseTypeIds.ToHashSet(),
            request.Search,
            limit,
            offset,
            sort,
            cancellationToken);
        var report = new ExpenseReportDto(
            dateFrom,
            dateTo,
            data.AccrualTotal,
            data.ExpenseTotal,
            data.AccrualTotal - data.ExpenseTotal,
            data.RowCount,
            data.Rows,
            offset,
            limit ?? data.Rows.Count);

        await AddReportAuditAsync(
            request.ActorUserId,
            "reports.expense_generated",
            "Отчет по выплатам",
            "generated",
            report.DateFrom,
            report.DateTo,
            report.RowCount,
            request.Search,
            BuildExpenseReportMetadata(request, rowMode, report.Rows.Count, sort),
            cancellationToken);

        return ReportResult<ExpenseReportDto>.Success(report);
    }

    public async Task<ReportResult<FundChangeReportDto>> GetFundChangeReportAsync(FundChangeReportRequest request, CancellationToken cancellationToken)
    {
        var (dateFrom, dateTo) = NormalizeDateRange(request.DateFrom, request.DateTo);
        var periodFailure = ValidateReportPeriod<FundChangeReportDto>(dateFrom, dateTo);
        if (periodFailure is not null)
        {
            return periodFailure;
        }

        if (!TryNormalizeReportSort<FundChangeReportDto>(ReportSortKind.FundChanges, request.SortBy, request.SortDirection, out var sort, out var sortFailure))
        {
            return sortFailure!;
        }

        var offset = Math.Max(request.Offset ?? 0, 0);
        int? limit = request.Limit is > 0 ? NormalizeReportLimit(request.Limit.Value) : null;
        var data = await fundChangeReportQuery.GetFundChangesAsync(dateFrom, dateTo, request.Search, offset, limit, sort, cancellationToken, request.FundIds);
        var rows = data.Rows
            .Select(row => new FundChangeReportRowDto(
                row.Id,
                row.FundId,
                row.FundName,
                DateOnly.FromDateTime(row.CreatedAtUtc.UtcDateTime),
                row.OperationKind,
                FormatFundOperationKind(row.OperationKind),
                row.Amount,
                row.BalanceBefore,
                row.BalanceAfter,
                row.ActorUserId,
                row.ActorDisplayName ?? row.ActorUserId?.ToString(),
                row.Reason))
            .ToList();
        var report = new FundChangeReportDto(dateFrom, dateTo, data.DepositTotal, data.WithdrawalTotal, data.RowCount, offset, limit ?? data.RowCount, rows);

        await AddReportAuditAsync(
            request.ActorUserId,
            "reports.fund_changes_generated",
            "Отчет по изменению фондов",
            "generated",
            report.DateFrom,
            report.DateTo,
            report.RowCount,
            request.Search,
            new Dictionary<string, object?>
            {
                ["reportType"] = "fund_changes",
                ["fundIds"] = request.FundIds,
                ["visibleRowCount"] = report.Rows.Count,
                ["depositTotal"] = report.DepositTotal,
                ["withdrawalTotal"] = report.WithdrawalTotal,
                ["limit"] = request.Limit,
                ["offset"] = request.Offset
                ,
                ["sortBy"] = sort.Field
                ,
                ["sortDirection"] = sort.Descending ? "desc" : "asc"
            },
            cancellationToken);

        return ReportResult<FundChangeReportDto>.Success(report);
    }

    public async Task<ReportResult<ReportExportFileDto>> ExportFundChangeReportXlsxAsync(FundChangeReportRequest request, CancellationToken cancellationToken)
    {
        var reportResult = await GetFundChangeReportAsync(
            request with { Offset = 0, Limit = MaximumExportRows },
            cancellationToken);
        if (!reportResult.Succeeded)
        {
            return ReportResult<ReportExportFileDto>.Failure(reportResult.ErrorCode!, reportResult.ErrorMessage!);
        }

        var report = reportResult.Value!;
        if (report.RowCount > report.Rows.Count)
        {
            return ExportLimitFailure();
        }
        var content = XlsxWorkbookBuilder.Build(
            [
                new XlsxSheet(
                    "Изменение фондов",
                    ["Фонд", "Дата", "Операция", "Изменение, руб.", "Сумма до", "Сумма после", "Пользователь", "Комментарий"],
                    report.Rows.Select(row => (IReadOnlyList<XlsxCell>)
                    [
                        XlsxCell.Text(row.FundName),
                        XlsxCell.Text(row.Date.ToString("dd.MM.yyyy")),
                        XlsxCell.Text(row.ChangeName),
                        XlsxCell.Number(row.Amount),
                        XlsxCell.Number(row.BalanceBefore),
                        XlsxCell.Number(row.BalanceAfter),
                        XlsxCell.Text(row.ActorDisplayName),
                        XlsxCell.Text(row.Reason)
                    ]).ToArray()),
                new XlsxSheet(
                    "Итоги",
                    ["Период с", "Период по", "Пополнено", "Изъято", "Строк"],
                    [
                        [
                            XlsxCell.Text(report.DateFrom.ToString("dd.MM.yyyy")),
                            XlsxCell.Text(report.DateTo.ToString("dd.MM.yyyy")),
                            XlsxCell.Number(report.DepositTotal),
                            XlsxCell.Number(report.WithdrawalTotal),
                            XlsxCell.Number(report.RowCount)
                        ]
                    ])
            ], cancellationToken);

        var file = new ReportExportFileDto(
            BuildExportFileName("fund-changes", report.DateFrom, report.DateTo, "xlsx"),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            content);
        await AddReportExportAuditAsync(request.ActorUserId, "Отчет по изменению фондов", "xlsx", file.FileName, report.DateFrom, report.DateTo, report.RowCount, request.Search, cancellationToken);

        return ReportResult<ReportExportFileDto>.Success(file);
    }

    public async Task<ReportResult<ReportExportFileDto>> ExportFundChangeReportPdfAsync(FundChangeReportRequest request, CancellationToken cancellationToken)
    {
        var reportResult = await GetFundChangeReportAsync(
            request with { Offset = 0, Limit = MaximumExportRows },
            cancellationToken);
        if (!reportResult.Succeeded)
        {
            return ReportResult<ReportExportFileDto>.Failure(reportResult.ErrorCode!, reportResult.ErrorMessage!);
        }

        var report = reportResult.Value!;
        if (report.RowCount > report.Rows.Count)
        {
            return ExportLimitFailure();
        }
        var content = TabularReportPdfDocumentBuilder.Build(
            "Отчёт по изменению фондов",
            $"Период: {report.DateFrom:dd.MM.yyyy} — {report.DateTo:dd.MM.yyyy}",
            [
                new("Пополнено", $"{FormatAmount(report.DepositTotal)} руб."),
                new("Изъято", $"{FormatAmount(report.WithdrawalTotal)} руб."),
                new("Операций", report.RowCount.ToString())
            ],
            [
                new(
                    null,
                    [
                        new("Фонд", 1.5f),
                        new("Дата", 0.8f, false, true),
                        new("Операция", 1),
                        new("Изменение, руб.", 1, true),
                        new("Сумма до", 1, true),
                        new("Сумма после", 1, true),
                        new("Пользователь", 1.2f),
                        new("Комментарий", 2)
                    ],
                    report.Rows.Select(row => (IReadOnlyList<string>)[
                        row.FundName,
                        row.Date.ToString("dd.MM.yyyy"),
                        row.ChangeName,
                        FormatAmount(row.Amount),
                        FormatAmount(row.BalanceBefore),
                        FormatAmount(row.BalanceAfter),
                        row.ActorDisplayName ?? string.Empty,
                        row.Reason
                    ]).ToArray())
            ],
            cancellationToken);
        var file = new ReportExportFileDto(
            BuildExportFileName("fund-changes", report.DateFrom, report.DateTo, "pdf"),
            "application/pdf",
            content);
        await AddReportExportAuditAsync(request.ActorUserId, "Отчет по изменению фондов", "pdf", file.FileName, report.DateFrom, report.DateTo, report.RowCount, request.Search, cancellationToken);

        return ReportResult<ReportExportFileDto>.Success(file);
    }

    public async Task<ReportResult<CashPaymentReportDto>> GetCashPaymentReportAsync(CashPaymentReportRequest request, CancellationToken cancellationToken)
    {
        var (dateFrom, dateTo) = NormalizeDateRange(request.DateFrom, request.DateTo);
        var periodFailure = ValidateReportPeriod<CashPaymentReportDto>(dateFrom, dateTo);
        if (periodFailure is not null)
        {
            return periodFailure;
        }

        if (!TryNormalizeReportSort<CashPaymentReportDto>(ReportSortKind.CashPayments, request.SortBy, request.SortDirection, out var sort, out var sortFailure))
        {
            return sortFailure!;
        }

        var offset = Math.Max(request.Offset ?? 0, 0);
        int? limit = request.Limit is > 0 ? NormalizeReportLimit(request.Limit.Value) : null;
        var data = await cashMovementReportQuery.GetCashPaymentsAsync(dateFrom, dateTo, request.Search, offset, limit, sort, cancellationToken);

        var rows = data.Operations
            .Select(operation => new CashPaymentReportRowDto(
                operation.Id,
                operation.OperationDate,
                operation.Amount,
                operation.HasReceipt,
                BuildCashPaymentPurpose(operation.ExpenseTypeName, operation.SupplierName, operation.Comment),
                operation.SupplierName,
                operation.ExpenseTypeName,
                operation.DocumentNumber,
                operation.Comment))
            .ToList();
        var report = new CashPaymentReportDto(dateFrom, dateTo, data.Total, data.RowCount, offset, limit ?? data.RowCount, rows);

        await AddReportAuditAsync(
            request.ActorUserId,
            "reports.cash_payments_generated",
            "Отчет по оплатам из кассы",
            "generated",
            report.DateFrom,
            report.DateTo,
            report.RowCount,
            request.Search,
            new Dictionary<string, object?>
            {
                ["reportType"] = "cash_payments",
                ["visibleRowCount"] = report.Rows.Count,
                ["total"] = report.Total,
                ["limit"] = request.Limit,
                ["offset"] = request.Offset
                ,
                ["sortBy"] = sort.Field
                ,
                ["sortDirection"] = sort.Descending ? "desc" : "asc"
            },
            cancellationToken);

        return ReportResult<CashPaymentReportDto>.Success(report);
    }

    public async Task<ReportResult<ReportExportFileDto>> ExportCashPaymentReportXlsxAsync(CashPaymentReportRequest request, CancellationToken cancellationToken)
    {
        var reportResult = await GetCashPaymentReportAsync(
            request with { Offset = 0, Limit = MaximumExportRows },
            cancellationToken);
        if (!reportResult.Succeeded)
        {
            return ReportResult<ReportExportFileDto>.Failure(reportResult.ErrorCode!, reportResult.ErrorMessage!);
        }

        var report = reportResult.Value!;
        if (report.RowCount > report.Rows.Count)
        {
            return ExportLimitFailure();
        }
        var content = XlsxWorkbookBuilder.Build(
            [
                new XlsxSheet(
                    "Оплаты из кассы",
                    ["Дата", "Сумма", "Наличие чека", "Назначение", "Поставщик", "Услуга", "Документ", "Комментарий"],
                    report.Rows.Select(row => (IReadOnlyList<XlsxCell>)
                    [
                        XlsxCell.Text(row.Date.ToString("dd.MM.yyyy")),
                        XlsxCell.Number(row.Amount),
                        XlsxCell.Text(row.HasReceipt ? "Да" : "Нет"),
                        XlsxCell.Text(row.Purpose),
                        XlsxCell.Text(row.SupplierName),
                        XlsxCell.Text(row.ExpenseTypeName),
                        XlsxCell.Text(row.DocumentNumber),
                        XlsxCell.Text(row.Comment)
                    ]).ToArray()),
                new XlsxSheet(
                    "Итоги",
                    ["Период с", "Период по", "Сумма", "Строк"],
                    [
                        [
                            XlsxCell.Text(report.DateFrom.ToString("dd.MM.yyyy")),
                            XlsxCell.Text(report.DateTo.ToString("dd.MM.yyyy")),
                            XlsxCell.Number(report.Total),
                            XlsxCell.Number(report.RowCount)
                        ]
                    ])
            ], cancellationToken);

        var file = new ReportExportFileDto(
            BuildExportFileName("cash-payments", report.DateFrom, report.DateTo, "xlsx"),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            content);
        await AddReportExportAuditAsync(request.ActorUserId, "Отчет по оплатам из кассы", "xlsx", file.FileName, report.DateFrom, report.DateTo, report.RowCount, request.Search, cancellationToken);

        return ReportResult<ReportExportFileDto>.Success(file);
    }

    public async Task<ReportResult<ReportExportFileDto>> ExportCashPaymentReportPdfAsync(CashPaymentReportRequest request, CancellationToken cancellationToken)
    {
        var reportResult = await GetCashPaymentReportAsync(
            request with { Offset = 0, Limit = MaximumExportRows },
            cancellationToken);
        if (!reportResult.Succeeded)
        {
            return ReportResult<ReportExportFileDto>.Failure(reportResult.ErrorCode!, reportResult.ErrorMessage!);
        }

        var report = reportResult.Value!;
        if (report.RowCount > report.Rows.Count)
        {
            return ExportLimitFailure();
        }
        var content = TabularReportPdfDocumentBuilder.Build(
            "Отчёт по оплатам из кассы",
            $"Период: {report.DateFrom:dd.MM.yyyy} — {report.DateTo:dd.MM.yyyy}",
            [new("Итого оплачено", $"{FormatAmount(report.Total)} руб."), new("Операций", report.RowCount.ToString())],
            [
                new(
                    null,
                    [
                        new("Дата", 0.8f, false, true),
                        new("Сумма, руб.", 0.9f, true),
                        new("Чек", 0.55f),
                        new("Документ", 1),
                        new("Назначение", 2.2f),
                        new("Комментарий", 1.8f)
                    ],
                    report.Rows.Select(row => (IReadOnlyList<string>)[
                        row.Date.ToString("dd.MM.yyyy"),
                        FormatAmount(row.Amount),
                        row.HasReceipt ? "Да" : "Нет",
                        row.DocumentNumber ?? string.Empty,
                        row.Purpose,
                        row.Comment ?? string.Empty
                    ]).ToArray(),
                    ["ИТОГО", FormatAmount(report.Total), string.Empty, string.Empty, string.Empty, FormatRussianCount(report.RowCount, "операция", "операции", "операций")])
            ],
            cancellationToken);
        var file = new ReportExportFileDto(
            BuildExportFileName("cash-payments", report.DateFrom, report.DateTo, "pdf"),
            "application/pdf",
            content);
        await AddReportExportAuditAsync(request.ActorUserId, "Отчет по оплатам из кассы", "pdf", file.FileName, report.DateFrom, report.DateTo, report.RowCount, request.Search, cancellationToken);

        return ReportResult<ReportExportFileDto>.Success(file);
    }

    public async Task<ReportResult<BankDepositReportDto>> GetBankDepositReportAsync(BankDepositReportRequest request, CancellationToken cancellationToken)
    {
        var (dateFrom, dateTo) = NormalizeDateRange(request.DateFrom, request.DateTo);
        var periodFailure = ValidateReportPeriod<BankDepositReportDto>(dateFrom, dateTo);
        if (periodFailure is not null)
        {
            return periodFailure;
        }

        if (!TryNormalizeReportSort<BankDepositReportDto>(ReportSortKind.BankDeposits, request.SortBy, request.SortDirection, out var sort, out var sortFailure))
        {
            return sortFailure!;
        }

        var offset = Math.Max(request.Offset ?? 0, 0);
        int? limit = request.Limit is > 0 ? NormalizeReportLimit(request.Limit.Value) : null;
        var data = await cashMovementReportQuery.GetBankDepositsAsync(dateFrom, dateTo, request.Search, offset, limit, sort, cancellationToken);

        var rows = data.Operations
            .Select(operation => new BankDepositReportRowDto(
                operation.Id,
                operation.TransferDate,
                operation.Amount,
                operation.Comment))
            .ToList();
        var report = new BankDepositReportDto(dateFrom, dateTo, data.Total, data.RowCount, offset, limit ?? data.RowCount, rows);

        await AddReportAuditAsync(
            request.ActorUserId,
            "reports.bank_deposits_generated",
            "Отчет по сдаче кассы в банк",
            "generated",
            report.DateFrom,
            report.DateTo,
            report.RowCount,
            request.Search,
            new Dictionary<string, object?>
            {
                ["reportType"] = "bank_deposits",
                ["visibleRowCount"] = report.Rows.Count,
                ["total"] = report.Total,
                ["limit"] = request.Limit,
                ["offset"] = request.Offset
                ,
                ["sortBy"] = sort.Field
                ,
                ["sortDirection"] = sort.Descending ? "desc" : "asc"
            },
            cancellationToken);

        return ReportResult<BankDepositReportDto>.Success(report);
    }

    public async Task<ReportResult<ReportExportFileDto>> ExportBankDepositReportXlsxAsync(BankDepositReportRequest request, CancellationToken cancellationToken)
    {
        var reportResult = await GetBankDepositReportAsync(
            request with { Offset = 0, Limit = MaximumExportRows },
            cancellationToken);
        if (!reportResult.Succeeded)
        {
            return ReportResult<ReportExportFileDto>.Failure(reportResult.ErrorCode!, reportResult.ErrorMessage!);
        }

        var report = reportResult.Value!;
        if (report.RowCount > report.Rows.Count)
        {
            return ExportLimitFailure();
        }
        var content = XlsxWorkbookBuilder.Build(
            [
                new XlsxSheet(
                    "Сдача кассы в банк",
                    ["Дата", "Сумма", "Комментарий"],
                    report.Rows.Select(row => (IReadOnlyList<XlsxCell>)
                    [
                        XlsxCell.Text(row.Date.ToString("dd.MM.yyyy")),
                        XlsxCell.Number(row.Amount),
                        XlsxCell.Text(row.Comment)
                    ]).ToArray()),
                new XlsxSheet(
                    "Итоги",
                    ["Период с", "Период по", "Сумма", "Строк"],
                    [
                        [
                            XlsxCell.Text(report.DateFrom.ToString("dd.MM.yyyy")),
                            XlsxCell.Text(report.DateTo.ToString("dd.MM.yyyy")),
                            XlsxCell.Number(report.Total),
                            XlsxCell.Number(report.RowCount)
                        ]
                    ])
            ], cancellationToken);

        var file = new ReportExportFileDto(
            BuildExportFileName("bank-deposits", report.DateFrom, report.DateTo, "xlsx"),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            content);
        await AddReportExportAuditAsync(request.ActorUserId, "Отчет по сдаче кассы в банк", "xlsx", file.FileName, report.DateFrom, report.DateTo, report.RowCount, request.Search, cancellationToken);

        return ReportResult<ReportExportFileDto>.Success(file);
    }

    public async Task<ReportResult<ReportExportFileDto>> ExportBankDepositReportPdfAsync(BankDepositReportRequest request, CancellationToken cancellationToken)
    {
        var reportResult = await GetBankDepositReportAsync(
            request with { Offset = 0, Limit = MaximumExportRows },
            cancellationToken);
        if (!reportResult.Succeeded)
        {
            return ReportResult<ReportExportFileDto>.Failure(reportResult.ErrorCode!, reportResult.ErrorMessage!);
        }

        var report = reportResult.Value!;
        if (report.RowCount > report.Rows.Count)
        {
            return ExportLimitFailure();
        }
        var content = TabularReportPdfDocumentBuilder.Build(
            "Отчёт по сдаче кассы в банк",
            $"Период: {report.DateFrom:dd.MM.yyyy} — {report.DateTo:dd.MM.yyyy}",
            [new("Итого сдано", $"{FormatAmount(report.Total)} руб."), new("Операций", report.RowCount.ToString())],
            [
                new(
                    null,
                    [new("Дата", 1, false, true), new("Сумма, руб.", 1, true), new("Комментарий", 3)],
                    report.Rows.Select(row => (IReadOnlyList<string>)[
                        row.Date.ToString("dd.MM.yyyy"),
                        FormatAmount(row.Amount),
                        row.Comment ?? string.Empty
                    ]).ToArray(),
                    ["ИТОГО", FormatAmount(report.Total), FormatRussianCount(report.RowCount, "операция", "операции", "операций")])
            ],
            cancellationToken);
        var file = new ReportExportFileDto(
            BuildExportFileName("bank-deposits", report.DateFrom, report.DateTo, "pdf"),
            "application/pdf",
            content);
        await AddReportExportAuditAsync(request.ActorUserId, "Отчет по сдаче кассы в банк", "pdf", file.FileName, report.DateFrom, report.DateTo, report.RowCount, request.Search, cancellationToken);

        return ReportResult<ReportExportFileDto>.Success(file);
    }

    public async Task<ReportResult<FeeReportDto>> GetFeeReportAsync(FeeReportRequest request, CancellationToken cancellationToken)
    {
        if (!TryNormalizeReportSort<FeeReportDto>(ReportSortKind.Fees, request.SortBy, request.SortDirection, out var sort, out var sortFailure))
        {
            return sortFailure!;
        }

        var variation = request.Variation?.Trim();
        var selectedFeeEntryIds = request.FeeEntryIds?
            .Distinct()
            .ToHashSet() ?? [];
        var campaigns = (await feeReportQuery.GetActiveCampaignsAsync(cancellationToken)).ToList();
        var hasFeeCampaigns = campaigns.Count > 0;

        if (hasFeeCampaigns && selectedFeeEntryIds.Count > 0)
        {
            campaigns = campaigns.Where(campaign => selectedFeeEntryIds.Contains(campaign.Id)).ToList();
        }
        else if (hasFeeCampaigns && !string.IsNullOrWhiteSpace(variation))
        {
            var normalizedVariation = variation.ToUpperInvariant();
            campaigns = campaigns
                .Where(campaign =>
                    campaign.Name.ToUpperInvariant().Contains(normalizedVariation, StringComparison.Ordinal) ||
                    (campaign.Goal != null && campaign.Goal.ToUpperInvariant().Contains(normalizedVariation, StringComparison.Ordinal)) ||
                    campaign.IncomeType.Name.ToUpperInvariant().Contains(normalizedVariation, StringComparison.Ordinal))
                .ToList();
        }

        var incomeTypes = hasFeeCampaigns
            ? new List<IncomeType>()
            : (await feeReportQuery.GetActiveIncomeTypesAsync(cancellationToken)).ToList();

        if (!hasFeeCampaigns && selectedFeeEntryIds.Count > 0)
        {
            incomeTypes = incomeTypes.Where(incomeType => selectedFeeEntryIds.Contains(incomeType.Id)).ToList();
        }
        else if (!hasFeeCampaigns && !string.IsNullOrWhiteSpace(variation))
        {
            var normalizedVariation = variation.ToUpperInvariant();
            incomeTypes = incomeTypes
                .Where(incomeType => incomeType.Name.ToUpperInvariant().Contains(normalizedVariation, StringComparison.Ordinal))
                .ToList();
        }

        var feeEntries = hasFeeCampaigns
            ? campaigns
                .Select(campaign => (
                    Id: campaign.Id,
                    campaign.Name,
                    Goal: string.IsNullOrWhiteSpace(campaign.Goal) ? BuildFeeGoal(campaign.Name) : campaign.Goal.Trim(),
                    TargetAmount: (decimal?)campaign.TargetAmount))
                .OrderBy(entry => entry.Name)
                .ToList()
            : incomeTypes
                .Select(incomeType => (
                    Id: incomeType.Id,
                    incomeType.Name,
                    Goal: BuildFeeGoal(incomeType.Name),
                    TargetAmount: (decimal?)null))
                .OrderBy(entry => entry.Name)
                .ToList();

        if (feeEntries.Count == 0)
        {
            var emptyReport = new FeeReportDto(BuildFeeSelectionLabel(variation, selectedFeeEntryIds.Count, []), 0m, 0m, 0m, 0, [], [], []);
            await AddFeeReportAuditAsync(request, emptyReport, cancellationToken);
            return ReportResult<FeeReportDto>.Success(emptyReport);
        }

        var feeEntryIds = feeEntries.Select(entry => entry.Id).ToList();
        var offset = Math.Max(request.Offset ?? 0, 0);
        int? limit = request.Limit is > 0 ? NormalizeReportLimit(request.Limit.Value) : null;
        var feeData = await feeReportQuery.GetFeeReportPageAsync(
            feeEntryIds,
            hasFeeCampaigns,
            sort,
            offset,
            limit,
            cancellationToken);

        var summaryRows = feeEntries
            .Select(entry =>
            {
                feeData.AccrualTotals.TryGetValue(entry.Id, out var accrued);
                feeData.CollectedTotals.TryGetValue(entry.Id, out var collected);
                return new FeeReportSummaryRowDto(entry.Id, entry.Name, entry.Goal, entry.TargetAmount ?? accrued, collected);
            })
            .Where(row =>
                hasFeeCampaigns ||
                row.FeeAmount != 0 ||
                row.Collected != 0 ||
                !string.IsNullOrWhiteSpace(variation))
            .ToList();

        var feeGarageRows = feeData.GarageRows
            .Select(row => new FeeReportGarageRowDto(
                row.GarageId,
                row.GarageNumber,
                FormatOwnerName(row.OwnerLastName, row.OwnerFirstName, row.OwnerMiddleName),
                row.FeeEntryId,
                row.FeeName,
                row.Accrued,
                row.Paid,
                row.LastPaymentDate,
                row.Debt))
            .ToList();
        var debtorRows = feeData.DebtorRows
            .Select(row => new FeeReportDebtorRowDto(
                row.GarageId,
                row.GarageNumber,
                FormatOwnerName(row.OwnerLastName, row.OwnerFirstName, row.OwnerMiddleName),
                row.FeeEntryId,
                row.FeeName,
                row.Paid,
                row.LastPaymentDate,
                row.Debt))
            .ToList();

        var rowCount = summaryRows.Count + feeData.GarageRowCount;
        var report = new FeeReportDto(
            BuildFeeSelectionLabel(variation, selectedFeeEntryIds.Count, feeEntries.Select(entry => entry.Name).ToList()),
            summaryRows.Sum(row => row.FeeAmount),
            summaryRows.Sum(row => row.Collected),
            feeData.DebtTotal,
            rowCount,
            summaryRows,
            feeGarageRows,
            debtorRows);

        await AddFeeReportAuditAsync(request, report, cancellationToken);

        return ReportResult<FeeReportDto>.Success(report);
    }

    private static string BuildFeeSelectionLabel(string? variation, int selectedCount, IReadOnlyList<string> selectedNames)
    {
        if (selectedCount == 1 && selectedNames.Count == 1)
        {
            return selectedNames[0];
        }

        if (selectedCount > 1)
        {
            return $"Выбрано сборов: {selectedNames.Count}";
        }

        return variation ?? "Все сборы";
    }

    public async Task<ReportResult<ReportExportFileDto>> ExportFeeReportXlsxAsync(FeeReportRequest request, CancellationToken cancellationToken)
    {
        var reportResult = await GetFeeReportAsync(
            request with { Offset = 0, Limit = MaximumExportRows },
            cancellationToken);
        if (!reportResult.Succeeded)
        {
            return ReportResult<ReportExportFileDto>.Failure(reportResult.ErrorCode!, reportResult.ErrorMessage!);
        }

        var report = reportResult.Value!;
        if (report.RowCount > report.SummaryRows.Count + report.GarageRows.Count)
        {
            return ExportLimitFailure();
        }
        var content = XlsxWorkbookBuilder.Build(
            [
                new XlsxSheet(
                    "Сборы",
                    ["Наименование", "Цель", "Сумма сбора", "Собрано", "Задолженность"],
                    report.SummaryRows.Select(row => (IReadOnlyList<XlsxCell>)
                    [
                        XlsxCell.Text(row.Name),
                        XlsxCell.Text(row.Goal),
                        XlsxCell.Number(row.FeeAmount),
                        XlsxCell.Number(row.Collected),
                        XlsxCell.Number(Math.Max(row.FeeAmount - row.Collected, 0m))
                    ]).ToArray()),
                new XlsxSheet(
                    "Гаражи",
                    ["Сбор", "Гараж", "Владелец", "Начислено", "Оплачено", "Дата платежа", "Задолженность"],
                    report.GarageRows.Select(row => (IReadOnlyList<XlsxCell>)
                    [
                        XlsxCell.Text(row.FeeName),
                        XlsxCell.Text(row.GarageNumber),
                        XlsxCell.Text(row.OwnerName),
                        XlsxCell.Number(row.Accrued),
                        XlsxCell.Number(row.Paid),
                        XlsxCell.Text(row.LastPaymentDate?.ToString("dd.MM.yyyy") ?? string.Empty),
                        XlsxCell.Number(row.Debt)
                    ]).ToArray()),
                new XlsxSheet(
                    "Должники",
                    ["Сбор", "Гараж", "Владелец", "Оплачено", "Дата платежа", "Задолженность"],
                    report.DebtorRows.Select(row => (IReadOnlyList<XlsxCell>)
                    [
                        XlsxCell.Text(row.FeeName),
                        XlsxCell.Text(row.GarageNumber),
                        XlsxCell.Text(row.OwnerName),
                        XlsxCell.Number(row.Paid),
                        XlsxCell.Text(row.LastPaymentDate?.ToString("dd.MM.yyyy") ?? string.Empty),
                        XlsxCell.Number(row.Debt)
                    ]).ToArray()),
                new XlsxSheet(
                    "Итоги",
                    ["Вариация", "Начислено", "Собрано", "Задолженность", "Строк"],
                    [
                        [
                            XlsxCell.Text(report.Variation),
                            XlsxCell.Number(report.AccruedTotal),
                            XlsxCell.Number(report.CollectedTotal),
                            XlsxCell.Number(report.DebtTotal),
                            XlsxCell.Number(report.RowCount)
                        ]
                    ])
            ], cancellationToken);

        var file = new ReportExportFileDto(
            BuildSnapshotExportFileName("fees", "xlsx"),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            content);
        await AddFeeReportExportAuditAsync(request, report, "xlsx", file.FileName, cancellationToken);

        return ReportResult<ReportExportFileDto>.Success(file);
    }

    public async Task<ReportResult<ReportExportFileDto>> ExportFeeReportPdfAsync(FeeReportRequest request, CancellationToken cancellationToken)
    {
        var reportResult = await GetFeeReportAsync(
            request with { Offset = 0, Limit = MaximumExportRows },
            cancellationToken);
        if (!reportResult.Succeeded)
        {
            return ReportResult<ReportExportFileDto>.Failure(reportResult.ErrorCode!, reportResult.ErrorMessage!);
        }

        var report = reportResult.Value!;
        if (report.RowCount > report.SummaryRows.Count + report.GarageRows.Count)
        {
            return ExportLimitFailure();
        }
        var content = TabularReportPdfDocumentBuilder.Build(
            "Отчёт по сборам",
            string.IsNullOrWhiteSpace(report.Variation) ? null : $"Вариация: {report.Variation}",
            [
                new("Начислено", $"{FormatAmount(report.AccruedTotal)} руб."),
                new("Собрано", $"{FormatAmount(report.CollectedTotal)} руб."),
                new("Задолженность", $"{FormatAmount(report.DebtTotal)} руб.")
            ],
            [
                new(
                    "Сборы",
                    [new("Наименование", 1.6f), new("Цель", 2), new("Начислено", 1, true), new("Собрано", 1, true)],
                    report.SummaryRows.Select(row => (IReadOnlyList<string>)[row.Name, row.Goal, FormatAmount(row.FeeAmount), FormatAmount(row.Collected)]).ToArray(),
                    ["ИТОГО", string.Empty, FormatAmount(report.AccruedTotal), FormatAmount(report.CollectedTotal)]),
                new(
                    "Гаражи",
                    [
                        new("Сбор", 1.4f), new("Гараж", 0.6f), new("Владелец", 1.6f),
                        new("Начислено", 0.9f, true), new("Оплачено", 0.9f, true), new("Дата оплаты", 0.9f, false, true), new("Долг", 0.9f, true)
                    ],
                    report.GarageRows.Select(row => (IReadOnlyList<string>)[
                        row.FeeName,
                        row.GarageNumber,
                        row.OwnerName ?? string.Empty,
                        FormatAmount(row.Accrued),
                        FormatAmount(row.Paid),
                        row.LastPaymentDate?.ToString("dd.MM.yyyy") ?? string.Empty,
                        FormatAmount(row.Debt)
                    ]).ToArray()),
                new(
                    "Должники",
                    [
                        new("Сбор", 1.4f), new("Гараж", 0.6f), new("Владелец", 1.6f),
                        new("Оплачено", 0.9f, true), new("Дата оплаты", 0.9f, false, true), new("Долг", 0.9f, true)
                    ],
                    report.DebtorRows.Select(row => (IReadOnlyList<string>)[
                        row.FeeName,
                        row.GarageNumber,
                        row.OwnerName ?? string.Empty,
                        FormatAmount(row.Paid),
                        row.LastPaymentDate?.ToString("dd.MM.yyyy") ?? string.Empty,
                        FormatAmount(row.Debt)
                    ]).ToArray())
            ],
            cancellationToken);
        var file = new ReportExportFileDto(
            BuildSnapshotExportFileName("fees", "pdf"),
            "application/pdf",
            content);
        await AddFeeReportExportAuditAsync(request, report, "pdf", file.FileName, cancellationToken);

        return ReportResult<ReportExportFileDto>.Success(file);
    }

    public async Task<ReportResult<ReportExportFileDto>> ExportIncomeReportXlsxAsync(IncomeReportRequest request, CancellationToken cancellationToken)
    {
        var reportResult = await GetIncomeReportAsync(
            request with { Offset = 0, Limit = MaximumExportRows },
            cancellationToken);
        if (!reportResult.Succeeded)
        {
            return ReportResult<ReportExportFileDto>.Failure(reportResult.ErrorCode!, reportResult.ErrorMessage!);
        }

        var report = reportResult.Value!;
        if (report.RowCount > report.Rows.Count)
        {
            return ExportLimitFailure();
        }
        var content = XlsxWorkbookBuilder.Build(
            [
                new XlsxSheet(
                    "Поступления",
                    ["Тип", "Дата", "Месяц учета", "Гараж", "Владелец", "Назначение поступления", "Начислено", "Оплачено", "Разница", "Остаток после платежа", "Документ", "Комментарий"],
                    report.Rows.Select(row => (IReadOnlyList<XlsxCell>)
                    [
                        XlsxCell.Text(FormatIncomeRowType(row.RowType)),
                        XlsxCell.Text(row.Date.ToString("dd.MM.yyyy")),
                        XlsxCell.Text(row.AccountingMonth.ToString("yyyy-MM")),
                        XlsxCell.Text(row.GarageNumber),
                        XlsxCell.Text(row.OwnerName),
                        XlsxCell.Text(row.IncomeTypeName),
                        XlsxCell.Number(row.AccrualAmount),
                        XlsxCell.Number(row.IncomeAmount),
                        XlsxCell.Number(row.Debt),
                        row.DebtAfterPayment.HasValue ? XlsxCell.Number(row.DebtAfterPayment.Value) : XlsxCell.Text(string.Empty),
                        XlsxCell.Text(row.DocumentNumber),
                        XlsxCell.Text(row.Comment)
                    ]).ToArray()),
                new XlsxSheet(
                    "Итоги",
                    ["Период с", "Период по", "Начислено", "Оплачено", "Разница", "Строк"],
                    [
                        [
                            XlsxCell.Text(report.DateFrom.ToString("dd.MM.yyyy")),
                            XlsxCell.Text(report.DateTo.ToString("dd.MM.yyyy")),
                            XlsxCell.Number(report.AccrualTotal),
                            XlsxCell.Number(report.IncomeTotal),
                            XlsxCell.Number(report.Debt),
                            XlsxCell.Number(report.RowCount)
                        ]
                    ])
            ], cancellationToken);

        var file = new ReportExportFileDto(
            BuildExportFileName("income", report.DateFrom, report.DateTo, "xlsx"),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            content);
        await AddReportExportAuditAsync(request.ActorUserId, "Отчет по поступлениям", "xlsx", file.FileName, report.DateFrom, report.DateTo, report.RowCount, request.Search, cancellationToken);

        return ReportResult<ReportExportFileDto>.Success(file);
    }

    public async Task<ReportResult<ReportExportFileDto>> ExportIncomeReportPdfAsync(IncomeReportRequest request, CancellationToken cancellationToken)
    {
        var reportResult = await GetIncomeReportAsync(
            request with { Offset = 0, Limit = MaximumExportRows },
            cancellationToken);
        if (!reportResult.Succeeded)
        {
            return ReportResult<ReportExportFileDto>.Failure(reportResult.ErrorCode!, reportResult.ErrorMessage!);
        }

        var report = reportResult.Value!;
        if (report.RowCount > report.Rows.Count)
        {
            return ExportLimitFailure();
        }
        var content = TabularReportPdfDocumentBuilder.Build(
            "Отчёт по поступлениям",
            $"Период: {report.DateFrom:dd.MM.yyyy} — {report.DateTo:dd.MM.yyyy}",
            [
                new("Начислено", $"{FormatAmount(report.AccrualTotal)} руб."),
                new("Поступило", $"{FormatAmount(report.IncomeTotal)} руб."),
                new("Разница", $"{FormatAmount(report.Debt)} руб.")
            ],
            [
                new(
                    null,
                    [
                        new("Тип", 0.8f), new("Дата", 0.8f, false, true), new("Месяц", 0.7f, false, true), new("Гараж", 0.6f, false, true),
                        new("Владелец", 1.4f), new("Назначение", 1.3f), new("Начислено", 0.8f, true),
                        new("Оплачено", 0.8f, true), new("Разница", 0.8f, true), new("Долг после оплаты", 0.9f, true),
                        new("Документ", 0.9f), new("Комментарий", 1.3f)
                    ],
                    report.Rows.Select(row => (IReadOnlyList<string>)[
                        FormatIncomeRowType(row.RowType),
                        row.Date.ToString("dd.MM.yyyy"),
                        row.AccountingMonth.ToString("MM.yyyy"),
                        row.GarageNumber,
                        row.OwnerName ?? string.Empty,
                        row.IncomeTypeName,
                        FormatAmount(row.AccrualAmount),
                        FormatAmount(row.IncomeAmount),
                        FormatAmount(row.Debt),
                        row.DebtAfterPayment.HasValue ? FormatAmount(row.DebtAfterPayment.Value) : string.Empty,
                        row.DocumentNumber ?? string.Empty,
                        row.Comment ?? string.Empty
                    ]).ToArray(),
                    ["ИТОГО", string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, FormatAmount(report.AccrualTotal), FormatAmount(report.IncomeTotal), FormatAmount(report.Debt), string.Empty, string.Empty, FormatRussianCount(report.RowCount, "строка", "строки", "строк")])
            ],
            cancellationToken);
        var file = new ReportExportFileDto(
            BuildExportFileName("income", report.DateFrom, report.DateTo, "pdf"),
            "application/pdf",
            content);
        await AddReportExportAuditAsync(request.ActorUserId, "Отчет по поступлениям", "pdf", file.FileName, report.DateFrom, report.DateTo, report.RowCount, request.Search, cancellationToken);

        return ReportResult<ReportExportFileDto>.Success(file);
    }

    public async Task<ReportResult<ReportExportFileDto>> ExportExpenseReportXlsxAsync(ExpenseReportRequest request, CancellationToken cancellationToken)
    {
        var reportResult = await GetExpenseReportAsync(
            request with { Offset = 0, Limit = MaximumExportRows },
            cancellationToken);
        if (!reportResult.Succeeded)
        {
            return ReportResult<ReportExportFileDto>.Failure(reportResult.ErrorCode!, reportResult.ErrorMessage!);
        }

        var report = reportResult.Value!;
        if (report.RowCount > report.Rows.Count)
        {
            return ExportLimitFailure();
        }
        var content = XlsxWorkbookBuilder.Build(
            [
                new XlsxSheet(
                    "Выплаты",
                    ["Тип", "Дата", "Месяц учета", "Поставщик или сотрудник", "Услуга", "Начислено", "Выплачено", "Разница", "Документ", "Комментарий"],
                    report.Rows.Select(row => (IReadOnlyList<XlsxCell>)
                    [
                        XlsxCell.Text(FormatExpenseRowType(row.RowType)),
                        XlsxCell.Text(row.Date.ToString("dd.MM.yyyy")),
                        XlsxCell.Text(row.AccountingMonth.ToString("yyyy-MM")),
                        XlsxCell.Text(row.SupplierName),
                        XlsxCell.Text(row.ExpenseTypeName),
                        XlsxCell.Number(row.AccrualAmount),
                        XlsxCell.Number(row.ExpenseAmount),
                        XlsxCell.Number(row.Difference),
                        XlsxCell.Text(row.DocumentNumber),
                        XlsxCell.Text(row.Comment)
                    ]).ToArray()),
                new XlsxSheet(
                    "Итоги",
                    ["Период с", "Период по", "Начислено", "Выплачено", "Разница", "Строк"],
                    [
                        [
                            XlsxCell.Text(report.DateFrom.ToString("dd.MM.yyyy")),
                            XlsxCell.Text(report.DateTo.ToString("dd.MM.yyyy")),
                            XlsxCell.Number(report.AccrualTotal),
                            XlsxCell.Number(report.ExpenseTotal),
                            XlsxCell.Number(report.Difference),
                            XlsxCell.Number(report.RowCount)
                        ]
                    ])
            ], cancellationToken);

        var file = new ReportExportFileDto(
            BuildExportFileName("expense", report.DateFrom, report.DateTo, "xlsx"),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            content);
        await AddReportExportAuditAsync(request.ActorUserId, "Отчет по выплатам", "xlsx", file.FileName, report.DateFrom, report.DateTo, report.RowCount, request.Search, cancellationToken);

        return ReportResult<ReportExportFileDto>.Success(file);
    }

    public async Task<ReportResult<ReportExportFileDto>> ExportExpenseReportPdfAsync(ExpenseReportRequest request, CancellationToken cancellationToken)
    {
        var reportResult = await GetExpenseReportAsync(
            request with { Offset = 0, Limit = MaximumExportRows },
            cancellationToken);
        if (!reportResult.Succeeded)
        {
            return ReportResult<ReportExportFileDto>.Failure(reportResult.ErrorCode!, reportResult.ErrorMessage!);
        }

        var report = reportResult.Value!;
        if (report.RowCount > report.Rows.Count)
        {
            return ExportLimitFailure();
        }
        var content = TabularReportPdfDocumentBuilder.Build(
            "Отчёт по выплатам",
            $"Период: {report.DateFrom:dd.MM.yyyy} — {report.DateTo:dd.MM.yyyy}",
            [
                new("Начислено", $"{FormatAmount(report.AccrualTotal)} руб."),
                new("Выплачено", $"{FormatAmount(report.ExpenseTotal)} руб."),
                new("Разница", $"{FormatAmount(report.Difference)} руб.")
            ],
            [
                new(
                    null,
                    [
                        new("Тип", 0.8f), new("Дата", 0.8f, false, true), new("Месяц", 0.7f, false, true), new("Поставщик / сотрудник", 1.7f),
                        new("Услуга", 1.5f), new("Начислено", 0.9f, true), new("Выплачено", 0.9f, true),
                        new("Разница", 0.9f, true), new("Документ", 1), new("Комментарий", 1.5f)
                    ],
                    report.Rows.Select(row => (IReadOnlyList<string>)[
                        FormatExpenseRowType(row.RowType),
                        row.Date.ToString("dd.MM.yyyy"),
                        row.AccountingMonth.ToString("MM.yyyy"),
                        row.SupplierName,
                        row.ExpenseTypeName,
                        FormatAmount(row.AccrualAmount),
                        FormatAmount(row.ExpenseAmount),
                        FormatAmount(row.Difference),
                        row.DocumentNumber ?? string.Empty,
                        row.Comment ?? string.Empty
                    ]).ToArray(),
                    ["ИТОГО", string.Empty, string.Empty, string.Empty, string.Empty, FormatAmount(report.AccrualTotal), FormatAmount(report.ExpenseTotal), FormatAmount(report.Difference), string.Empty, FormatRussianCount(report.RowCount, "строка", "строки", "строк")])
            ],
            cancellationToken);
        var file = new ReportExportFileDto(
            BuildExportFileName("expense", report.DateFrom, report.DateTo, "pdf"),
            "application/pdf",
            content);
        await AddReportExportAuditAsync(request.ActorUserId, "Отчет по выплатам", "pdf", file.FileName, report.DateFrom, report.DateTo, report.RowCount, request.Search, cancellationToken);

        return ReportResult<ReportExportFileDto>.Success(file);
    }

    private async Task AddReportExportAuditAsync(
        Guid? actorUserId,
        string reportTitle,
        string format,
        string fileName,
        DateOnly dateFrom,
        DateOnly dateTo,
        int rowCount,
        string? search,
        CancellationToken cancellationToken)
    {
        await AddReportAuditAsync(
            actorUserId,
            $"reports.{NormalizeReportActionName(reportTitle)}_exported",
            reportTitle,
            "exported",
            dateFrom,
            dateTo,
            rowCount,
            search,
            new Dictionary<string, object?>
            {
                ["format"] = format,
                ["fileName"] = fileName
            },
            cancellationToken);
    }

    private async Task AddReportAuditAsync(
        Guid? actorUserId,
        string action,
        string reportTitle,
        string operation,
        DateOnly dateFrom,
        DateOnly dateTo,
        int rowCount,
        string? search,
        IReadOnlyDictionary<string, object?> metadata,
        CancellationToken cancellationToken)
    {
        var period = dateFrom == dateTo
            ? dateFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : $"{dateFrom:yyyy-MM-dd} - {dateTo:yyyy-MM-dd}";
        var allMetadata = new Dictionary<string, object?>(metadata, StringComparer.Ordinal)
        {
            ["reportTitle"] = reportTitle,
            ["operation"] = operation,
            ["periodFrom"] = dateFrom,
            ["periodTo"] = dateTo,
            ["rowCount"] = rowCount,
            ["hasSearch"] = !string.IsNullOrWhiteSpace(search),
            ["searchLength"] = string.IsNullOrWhiteSpace(search) ? 0 : search.Trim().Length
        };

        auditEventWriter.Add(new AuditEventWriteRequest(
            actorUserId,
            action,
            "report",
            NormalizeReportActionName(reportTitle),
            operation == "exported"
                ? $"Выгружен отчет \"{reportTitle}\" за период {period}."
                : $"Сформирован отчет \"{reportTitle}\" за период {period}.",
            EntityDisplayName: reportTitle,
            RelatedAccountingMonth: dateFrom.Year == dateTo.Year && dateFrom.Month == dateTo.Month
                ? dateFrom.ToString("yyyy-MM", CultureInfo.InvariantCulture)
                : null,
            Metadata: allMetadata));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static Dictionary<string, object?> BuildIncomeReportMetadata(IncomeReportRequest request, string rowMode, int visibleRowCount, ReportSort sort)
    {
        return new Dictionary<string, object?>
        {
            ["reportType"] = "income",
            ["rowMode"] = rowMode,
            ["groupPayments"] = request.GroupPayments,
            ["visibleRowCount"] = visibleRowCount,
            ["garageFilterCount"] = request.GarageIds.Count,
            ["ownerFilterCount"] = request.OwnerIds.Count,
            ["incomeTypeFilterCount"] = request.IncomeTypeIds.Count,
            ["limit"] = request.Limit,
            ["offset"] = request.Offset,
            ["sortBy"] = sort.Field,
            ["sortDirection"] = sort.Descending ? "desc" : "asc"
        };
    }

    private static Dictionary<string, object?> BuildExpenseReportMetadata(ExpenseReportRequest request, string rowMode, int visibleRowCount, ReportSort sort)
    {
        return new Dictionary<string, object?>
        {
            ["reportType"] = "expense",
            ["rowMode"] = rowMode,
            ["visibleRowCount"] = visibleRowCount,
            ["supplierFilterCount"] = request.SupplierIds.Count,
            ["staffMemberFilterCount"] = request.StaffMemberIds?.Count ?? 0,
            ["expenseTypeFilterCount"] = request.ExpenseTypeIds.Count,
            ["limit"] = request.Limit,
            ["offset"] = request.Offset,
            ["sortBy"] = sort.Field,
            ["sortDirection"] = sort.Descending ? "desc" : "asc"
        };
    }

    private async Task AddFeeReportAuditAsync(FeeReportRequest request, FeeReportDto report, CancellationToken cancellationToken)
    {
        var today = businessDateProvider.Today;
        await AddReportAuditAsync(
            request.ActorUserId,
            "reports.fees_generated",
            "Отчет по сборам",
            "generated",
            today,
            today,
            report.RowCount,
            request.Variation,
            new Dictionary<string, object?>
            {
                ["reportType"] = "fees",
                ["visibleSummaryRowCount"] = report.SummaryRows.Count,
                ["visibleDebtorRowCount"] = report.DebtorRows.Count,
                ["accruedTotal"] = report.AccruedTotal,
                ["collectedTotal"] = report.CollectedTotal,
                ["debtTotal"] = report.DebtTotal,
                ["variation"] = report.Variation,
                ["feeEntryFilterCount"] = request.FeeEntryIds?.Distinct().Count() ?? 0,
                ["limit"] = request.Limit,
                ["offset"] = request.Offset,
                ["sortBy"] = request.SortBy,
                ["sortDirection"] = request.SortDirection
            },
            cancellationToken);
    }

    private async Task AddFeeReportExportAuditAsync(FeeReportRequest request, FeeReportDto report, string format, string fileName, CancellationToken cancellationToken)
    {
        var today = businessDateProvider.Today;
        await AddReportAuditAsync(
            request.ActorUserId,
            "reports.fees_exported",
            "Отчет по сборам",
            "exported",
            today,
            today,
            report.RowCount,
            request.Variation,
            new Dictionary<string, object?>
            {
                ["reportType"] = "fees",
                ["format"] = format,
                ["fileName"] = fileName,
                ["visibleSummaryRowCount"] = report.SummaryRows.Count,
                ["visibleGarageRowCount"] = report.GarageRows.Count,
                ["visibleDebtorRowCount"] = report.DebtorRows.Count,
                ["accruedTotal"] = report.AccruedTotal,
                ["collectedTotal"] = report.CollectedTotal,
                ["debtTotal"] = report.DebtTotal,
                ["variation"] = report.Variation,
                ["feeEntryFilterCount"] = request.FeeEntryIds?.Distinct().Count() ?? 0,
                ["limit"] = request.Limit,
                ["offset"] = request.Offset,
                ["sortBy"] = request.SortBy,
                ["sortDirection"] = request.SortDirection
            },
            cancellationToken);
    }

    private static string NormalizeReportActionName(string reportTitle)
    {
        return reportTitle switch
        {
            "Сводный отчет" => "consolidated",
            "Отчет по гаражам" => "garages",
            "Отчет по поступлениям" => "income",
            "Отчет по выплатам" => "expense",
            "Отчет по оплатам из кассы" => "cash_payments",
            "Отчет по сдаче кассы в банк" => "bank_deposits",
            "Отчет по сборам" => "fees",
            "Отчет по изменению фондов" => "fund_changes",
            _ => "custom"
        };
    }

    private (DateOnly DateFrom, DateOnly DateTo) NormalizeDateRange(DateOnly? dateFrom, DateOnly? dateTo)
    {
        var today = businessDateProvider.Today;
        var start = dateFrom ?? MonthPeriod.Normalize(today);
        var end = dateTo ?? new DateOnly(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month));
        return (start, end);
    }

    private static ReportResult<T>? ValidateReportPeriod<T>(DateOnly periodFrom, DateOnly periodTo)
    {
        if (periodTo < periodFrom)
        {
            return ReportResult<T>.Failure(
                "period_invalid",
                "Дата окончания отчета не может быть раньше даты начала.");
        }

        if (QueryLimits.ExceedsMaximumReportPeriod(periodFrom, periodTo))
        {
            return ReportResult<T>.Failure(
                "period_too_large",
                $"Период отчета или экспорта не может превышать {QueryLimits.MaximumReportPeriodMonths} месяцев.");
        }

        return null;
    }

    private static string BuildExportFileName(string reportType, DateOnly dateFrom, DateOnly dateTo, string extension)
    {
        return $"garagebalance-{reportType}-{dateFrom:yyyyMMdd}-{dateTo:yyyyMMdd}.{extension}";
    }

    private static string BuildSnapshotExportFileName(string reportType, string extension)
    {
        return $"garagebalance-{reportType}.{extension}";
    }

    private static IEnumerable<T> ApplyEnumerableReportRowLimit<T>(IEnumerable<T> rows, int? limit)
    {
        return limit is > 0
            ? rows.Take(NormalizeReportLimit(limit.Value))
            : rows;
    }

    private static IEnumerable<T> ApplyPage<T>(IEnumerable<T> rows, int offset, int? limit)
    {
        var page = offset > 0 ? rows.Skip(offset) : rows;
        return limit is > 0 ? page.Take(NormalizeReportLimit(limit.Value)) : page;
    }

    private static bool TryNormalizeReportSort<T>(
        ReportSortKind kind,
        string? sortBy,
        string? sortDirection,
        out ReportSort sort,
        out ReportResult<T>? failure)
    {
        if (ReportSorting.TryNormalize(kind, sortBy, sortDirection, out sort, out var errorCode, out var errorMessage))
        {
            failure = null;
            return true;
        }

        failure = ReportResult<T>.Failure(errorCode!, errorMessage!);
        return false;
    }

    private static string BuildCashPaymentPurpose(string? expenseTypeName, string? supplierName, string? comment)
    {
        var parts = new[] { expenseTypeName, supplierName }
            .Where(part => !string.IsNullOrWhiteSpace(part));
        var purpose = string.Join(": ", parts);
        return string.IsNullOrWhiteSpace(purpose)
            ? comment ?? "Оплата из кассы"
            : purpose;
    }

    private static string BuildFeeGoal(string name)
    {
        if (name.Contains("цел", StringComparison.OrdinalIgnoreCase))
        {
            return "Целевой сбор";
        }

        if (name.Contains("член", StringComparison.OrdinalIgnoreCase))
        {
            return "Членский взнос";
        }

        if (name.Contains("вступ", StringComparison.OrdinalIgnoreCase))
        {
            return "Вступительный взнос";
        }

        return name.Contains("сбор", StringComparison.OrdinalIgnoreCase)
            ? "Сбор"
            : "Поступление";
    }

    private static int NormalizeReportLimit(int limit) =>
        QueryLimits.NormalizePageSize(limit, defaultSize: 1, maximumSize: MaximumExportRows);

    private static ReportResult<ReportExportFileDto> ExportLimitFailure() =>
        ReportResult<ReportExportFileDto>.Failure(
            "export_too_large",
            $"В экспорт попало больше {MaximumExportRows} строк. Сократите период или уточните фильтры и повторите выгрузку.");

    private static string FormatAmount(decimal value) => MoneyFormatting.Format(value);

    private static string FormatRussianCount(int value, string singular, string few, string many)
    {
        var absolute = Math.Abs(value);
        var lastTwoDigits = absolute % 100;
        var word = lastTwoDigits is >= 11 and <= 14
            ? many
            : (absolute % 10) switch
            {
                1 => singular,
                2 or 3 or 4 => few,
                _ => many
            };
        return $"{value} {word}";
    }

    private static string? FormatOwnerName(string? lastName, string? firstName, string? middleName)
    {
        var fullName = string.Join(' ', new[] { lastName, firstName, middleName }.Where(part => !string.IsNullOrWhiteSpace(part)));
        return string.IsNullOrWhiteSpace(fullName) ? null : fullName;
    }

    private static string FormatIncomeRowType(string rowType)
    {
        return rowType switch
        {
            IncomeReportAllRows => "Операция",
            StartingBalanceRows => "Стартовый баланс",
            IncomeReportAccrualRows => "Начисление",
            IncomeReportPaymentRows => "Оплата",
            _ => rowType
        };
    }

    private static string FormatExpenseRowType(string rowType)
    {
        return rowType switch
        {
            ExpenseReportAllRows => "Операция",
            StartingBalanceRows => "Стартовый баланс",
            ExpenseReportAccrualRows => "Начисление",
            ExpenseReportPaymentRows => "Выплата",
            _ => rowType
        };
    }

    private static string FormatFundOperationKind(string operationKind)
    {
        return operationKind switch
        {
            FundOperationKinds.Deposit => "Пополнение",
            FundOperationKinds.Withdraw => "Изъятие",
            _ => operationKind
        };
    }

}

internal sealed record GarageReportExportLayout(
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<XlsxCell>> Rows,
    IReadOnlyList<XlsxCell> Footer);
