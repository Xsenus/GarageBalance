using GarageBalance.Api.Application.Audit;
using GarageBalance.Api.Application.Common;
using GarageBalance.Api.Application.Finance;
using GarageBalance.Api.Application.Reports;
using GarageBalance.Api.Application.Settings;
using GarageBalance.Api.Tests.Common;
using GarageBalance.Api.Domain.Dictionaries;
using GarageBalance.Api.Domain.Finance;
using GarageBalance.Api.Domain.Users;
using GarageBalance.Api.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;
using System.Globalization;
using System.IO.Compression;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace GarageBalance.Api.Tests.Reports;

public sealed class ReportServiceTests
{
    private const decimal SeededBankAmount = 1000000m;

    [Fact]
    public async Task GetConsolidatedReportAsync_ReturnsMonthlyTotalsAndGarageRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 2000m, "regular", null), null, CancellationToken.None);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.SecondGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 1000m, "regular", null), null, CancellationToken.None);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 1500m, "1", null), null, CancellationToken.None);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 11), new DateOnly(2026, 6, 1), 400m, "2", null), null, CancellationToken.None);
        await finance.CreateMeterReadingAsync(new CreateMeterReadingRequest(fixtures.FirstGarage.Id, "water", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 20), 15m, null), null, CancellationToken.None);

        var result = await service.GetConsolidatedReportAsync(new ConsolidatedReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 1), null), CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(1500m, result.Value!.IncomeTotal);
        Assert.Equal(400m, result.Value.ExpenseTotal);
        Assert.Equal(3000m, result.Value.AccrualTotal);
        Assert.Equal(1100m, result.Value.Balance);
        Assert.Equal(1500m, result.Value.Debt);
        var month = Assert.Single(result.Value.MonthlyRows);
        Assert.Equal(2, month.OperationCount);
        Assert.Equal(2, month.AccrualCount);
        Assert.Equal(1, month.MeterReadingCount);
        Assert.Equal(SeededBankAmount, month.BankBalanceOpening);
        Assert.Equal(SeededBankAmount - 400m, month.BankBalanceClosing);
        Assert.Equal(1500m, Assert.Single(month.IncomeBreakdown!).Amount);
        Assert.Equal(400m, Assert.Single(month.ExpenseBreakdown!).Amount);
        Assert.Equal(2, result.Value.GarageRowCount);
        Assert.Equal(2, result.Value.GarageRows.Count);
        Assert.Contains(result.Value.GarageRows, row => row.GarageNumber == "12" && row.Debt == 500m && row.MeterReadingCount == 1);
        Assert.Contains(result.Value.GarageRows, row => row.GarageNumber == "21" && row.Debt == 1000m);
        var incomeBreakdown = Assert.Single(result.Value.IncomeBreakdown);
        Assert.Equal(fixtures.IncomeType.Id, incomeBreakdown.TypeId);
        Assert.Equal("Членский взнос", incomeBreakdown.Name);
        Assert.Equal(1500m, incomeBreakdown.Amount);
        var expenseBreakdown = Assert.Single(result.Value.ExpenseBreakdown);
        Assert.Equal(fixtures.ExpenseType.Id, expenseBreakdown.TypeId);
        Assert.Equal("Вода", expenseBreakdown.Name);
        Assert.Equal(400m, expenseBreakdown.Amount);
    }

    [Fact]
    public async Task GetConsolidatedReportAsync_ReturnsMonthlyCategoriesAndActualBankOpeningClosingBalances()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var june = new DateOnly(2026, 6, 1);
        var july = june.AddMonths(1);
        database.Context.CashBankTransfers.AddRange(
            new CashBankTransfer { TransferDate = new DateOnly(2026, 5, 20), Amount = 100m },
            new CashBankTransfer { TransferDate = new DateOnly(2026, 6, 15), Amount = 500m },
            new CashBankTransfer { TransferDate = new DateOnly(2026, 7, 15), Amount = 900m, IsCanceled = true });
        database.Context.FinancialOperations.AddRange(
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = new DateOnly(2026, 6, 10),
                AccountingMonth = june.AddMonths(-1),
                Amount = 700m,
                Garage = fixtures.FirstGarage,
                IncomeType = fixtures.IncomeType
            },
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = new DateOnly(2026, 7, 10),
                AccountingMonth = july,
                Amount = 300m,
                Garage = fixtures.FirstGarage,
                IncomeType = fixtures.IncomeType
            },
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Expense,
                OperationDate = new DateOnly(2026, 6, 20),
                AccountingMonth = june,
                Amount = 120m,
                Supplier = fixtures.Supplier,
                ExpenseType = fixtures.ExpenseType,
                ExpensePaymentType = ExpensePaymentTypes.WithReceipt
            },
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Expense,
                OperationDate = new DateOnly(2026, 6, 21),
                AccountingMonth = june,
                Amount = 70m,
                Supplier = fixtures.Supplier,
                ExpenseType = fixtures.ExpenseType,
                ExpensePaymentType = ExpensePaymentTypes.WithoutReceipt
            },
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Expense,
                OperationDate = new DateOnly(2026, 7, 20),
                AccountingMonth = june,
                Amount = 80m,
                Supplier = fixtures.Supplier,
                ExpenseType = fixtures.ExpenseType,
                ExpensePaymentType = ExpensePaymentTypes.WithReceipt
            });
        await database.Context.SaveChangesAsync();

        var result = await CreateService(database.Context).GetConsolidatedReportAsync(
            new ConsolidatedReportRequest(june, july, null),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        var juneRow = Assert.Single(result.Value!.MonthlyRows, row => row.AccountingMonth == june);
        var julyRow = Assert.Single(result.Value.MonthlyRows, row => row.AccountingMonth == july);
        Assert.Equal(700m, Assert.Single(juneRow.IncomeBreakdown!).Amount);
        Assert.Equal(190m, Assert.Single(juneRow.ExpenseBreakdown!).Amount);
        Assert.Equal(300m, Assert.Single(julyRow.IncomeBreakdown!).Amount);
        Assert.Equal(80m, Assert.Single(julyRow.ExpenseBreakdown!).Amount);
        Assert.Equal(SeededBankAmount + 100m, juneRow.BankBalanceOpening);
        Assert.Equal(SeededBankAmount + 480m, juneRow.BankBalanceClosing);
        Assert.Equal(juneRow.BankBalanceClosing, julyRow.BankBalanceOpening);
        Assert.Equal(SeededBankAmount + 400m, julyRow.BankBalanceClosing);
        Assert.Equal(result.Value.MonthlyRows.Sum(row => row.IncomeTotal), result.Value.IncomeTotal);
        Assert.Equal(result.Value.MonthlyRows.Sum(row => row.ExpenseTotal), result.Value.ExpenseTotal);
        Assert.Equal(result.Value.MonthlyRows.Sum(row => row.AccrualTotal), result.Value.AccrualTotal);
        Assert.Equal(result.Value.MonthlyRows.Sum(row => row.Balance), result.Value.Balance);
        Assert.Equal(result.Value.MonthlyRows.Sum(row => row.Debt), result.Value.Debt);
        Assert.Equal(result.Value.MonthlyRows.Sum(row => row.OperationCount), result.Value.OperationCount);
        Assert.Equal(result.Value.MonthlyRows.Sum(row => row.AccrualCount), result.Value.AccrualCount);
        Assert.Equal(result.Value.MonthlyRows.Sum(row => row.MeterReadingCount), result.Value.MeterReadingCount);
    }

    [Fact]
    public async Task ReportScreensXlsxAndPdfContainTheSameSyntheticRowsAndTotals()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        var month = new DateOnly(2026, 6, 1);
        var dateFrom = new DateOnly(2026, 6, 1);
        var dateTo = new DateOnly(2026, 6, 30);

        Assert.True((await finance.CreateAccrualAsync(
            new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, month, 2000m, AccrualSources.Manual, "PARITY-ACCRUAL"),
            null,
            CancellationToken.None)).Succeeded);
        Assert.True((await finance.CreateIncomeAsync(
            new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), month, 1500m, "PARITY-PKO", "PARITY-INCOME"),
            null,
            CancellationToken.None)).Succeeded);
        database.Context.FinancialOperations.Add(new FinancialOperation
        {
            OperationKind = FinancialOperationKinds.Expense,
            OperationDate = new DateOnly(2026, 6, 12),
            AccountingMonth = month,
            Amount = 400m,
            ExpensePaymentSource = ExpensePaymentSources.Cash,
            ExpensePaymentType = ExpensePaymentTypes.WithReceipt,
            Supplier = fixtures.Supplier,
            ExpenseType = fixtures.ExpenseType,
            DocumentNumber = "PARITY-RKO",
            Comment = "PARITY-EXPENSE"
        });
        database.Context.SupplierAccruals.Add(new SupplierAccrual
        {
            SupplierId = fixtures.Supplier.Id,
            ExpenseTypeId = fixtures.ExpenseType.Id,
            AccountingMonth = month,
            Amount = 900m,
            Source = AccrualSources.Manual,
            DocumentNumber = "PARITY-INVOICE"
        });
        var fund = new Fund { Name = "Parity reserve", NormalizedName = "PARITY RESERVE", SortOrder = 100 };
        database.Context.Funds.Add(fund);
        database.Context.FundOperations.AddRange(
            new FundOperation
            {
                Fund = fund,
                OperationKind = FundOperationKinds.Deposit,
                Amount = 600m,
                BalanceBefore = 0m,
                BalanceAfter = 600m,
                Reason = "PARITY-FUND-DEPOSIT",
                CreatedAtUtc = new DateTimeOffset(2026, 6, 15, 9, 0, 0, TimeSpan.Zero)
            },
            new FundOperation
            {
                Fund = fund,
                OperationKind = FundOperationKinds.Withdraw,
                Amount = 150m,
                BalanceBefore = 600m,
                BalanceAfter = 450m,
                Reason = "PARITY-FUND-WITHDRAWAL",
                CreatedAtUtc = new DateTimeOffset(2026, 6, 16, 9, 0, 0, TimeSpan.Zero)
            });
        database.Context.CashBankTransfers.Add(new CashBankTransfer
        {
            TransferDate = new DateOnly(2026, 6, 17),
            Amount = 700m,
            Comment = "PARITY-BANK-DEPOSIT",
            CreatedAtUtc = new DateTimeOffset(2026, 6, 17, 9, 0, 0, TimeSpan.Zero)
        });
        await database.Context.SaveChangesAsync();

        var consolidatedRequest = new ConsolidatedReportRequest(month, month, null);
        var consolidated = await service.GetConsolidatedReportAsync(consolidatedRequest, CancellationToken.None);
        Assert.True(consolidated.Succeeded);
        Assert.Equal((2000m, 1500m, 400m, 1100m, 500m),
            (consolidated.Value!.AccrualTotal, consolidated.Value.IncomeTotal, consolidated.Value.ExpenseTotal, consolidated.Value.Balance, consolidated.Value.Debt));
        Assert.Contains(consolidated.Value.GarageRows, row => row.GarageNumber == fixtures.FirstGarage.Number);
        await AssertReportFormatParityAsync(
            service.ExportConsolidatedReportXlsxAsync(consolidatedRequest, CancellationToken.None),
            service.ExportConsolidatedReportPdfAsync(consolidatedRequest, CancellationToken.None),
            "06.2026",
            consolidated.Value.IncomeTotal,
            consolidated.Value.ExpenseTotal,
            consolidated.Value.IncomeTotal - consolidated.Value.ExpenseTotal);

        var garageRequest = new GarageReportRequest(month, month, null, false);
        var garages = await service.GetGarageReportAsync(garageRequest, CancellationToken.None);
        Assert.True(garages.Succeeded);
        Assert.Equal((2000m, 1500m, 500m), (garages.Value!.AccrualTotal, garages.Value.IncomeTotal, garages.Value.Difference));
        Assert.Contains(garages.Value.Rows, row => row.GarageNumber == fixtures.FirstGarage.Number);
        await AssertReportFormatParityAsync(
            service.ExportGarageReportXlsxAsync(garageRequest, CancellationToken.None),
            service.ExportGarageReportPdfAsync(garageRequest, CancellationToken.None),
            fixtures.FirstGarage.Number,
            garages.Value!.AccrualTotal,
            garages.Value.IncomeTotal,
            garages.Value.Difference);

        var incomeRequest = new IncomeReportRequest(dateFrom, dateTo, null, [], [], [], "all");
        var income = await service.GetIncomeReportAsync(incomeRequest, CancellationToken.None);
        Assert.True(income.Succeeded);
        Assert.Equal((2000m, 1500m, 500m), (income.Value!.AccrualTotal, income.Value.IncomeTotal, income.Value.Debt));
        Assert.Contains(income.Value.Rows, row => row.DocumentNumber == "PARITY-PKO");
        await AssertReportFormatParityAsync(
            service.ExportIncomeReportXlsxAsync(incomeRequest, CancellationToken.None),
            service.ExportIncomeReportPdfAsync(incomeRequest, CancellationToken.None),
            "PARITY-PKO",
            income.Value!.AccrualTotal,
            income.Value.IncomeTotal,
            income.Value.Debt);

        var expenseRequest = new ExpenseReportRequest(dateFrom, dateTo, null, [], [], "all");
        var expenses = await service.GetExpenseReportAsync(expenseRequest, CancellationToken.None);
        Assert.True(expenses.Succeeded);
        Assert.Equal((900m, 400m, 500m), (expenses.Value!.AccrualTotal, expenses.Value.ExpenseTotal, expenses.Value.Difference));
        Assert.Contains(expenses.Value.Rows, row => row.DocumentNumber?.Contains("PARITY-RKO", StringComparison.Ordinal) == true);
        await AssertReportFormatParityAsync(
            service.ExportExpenseReportXlsxAsync(expenseRequest, CancellationToken.None),
            service.ExportExpenseReportPdfAsync(expenseRequest, CancellationToken.None),
            "PARITY-RKO",
            expenses.Value!.AccrualTotal,
            expenses.Value.ExpenseTotal,
            expenses.Value.Difference);

        var fundRequest = new FundChangeReportRequest(dateFrom, dateTo, null);
        var fundChanges = await service.GetFundChangeReportAsync(fundRequest, CancellationToken.None);
        Assert.True(fundChanges.Succeeded);
        Assert.Equal((600m, 150m), (fundChanges.Value!.DepositTotal, fundChanges.Value.WithdrawalTotal));
        Assert.Contains(fundChanges.Value.Rows, row => row.Reason == "PARITY-FUND-DEPOSIT");
        await AssertReportFormatParityAsync(
            service.ExportFundChangeReportXlsxAsync(fundRequest, CancellationToken.None),
            service.ExportFundChangeReportPdfAsync(fundRequest, CancellationToken.None),
            "PARITY-FUND-DEPOSIT",
            fundChanges.Value!.DepositTotal,
            fundChanges.Value.WithdrawalTotal);

        var cashRequest = new CashPaymentReportRequest(dateFrom, dateTo, null);
        var cashPayments = await service.GetCashPaymentReportAsync(cashRequest, CancellationToken.None);
        Assert.True(cashPayments.Succeeded);
        Assert.Equal(400m, cashPayments.Value!.Total);
        Assert.Contains(cashPayments.Value.Rows, row => row.DocumentNumber == "PARITY-RKO");
        await AssertReportFormatParityAsync(
            service.ExportCashPaymentReportXlsxAsync(cashRequest, CancellationToken.None),
            service.ExportCashPaymentReportPdfAsync(cashRequest, CancellationToken.None),
            "PARITY-RKO",
            cashPayments.Value!.Total);

        var bankRequest = new BankDepositReportRequest(dateFrom, dateTo, null);
        var bankDeposits = await service.GetBankDepositReportAsync(bankRequest, CancellationToken.None);
        Assert.True(bankDeposits.Succeeded);
        Assert.Equal(700m, bankDeposits.Value!.Total);
        Assert.Contains(bankDeposits.Value.Rows, row => row.Comment == "PARITY-BANK-DEPOSIT");
        await AssertReportFormatParityAsync(
            service.ExportBankDepositReportXlsxAsync(bankRequest, CancellationToken.None),
            service.ExportBankDepositReportPdfAsync(bankRequest, CancellationToken.None),
            "PARITY-BANK-DEPOSIT",
            bankDeposits.Value!.Total);

        await LinkFeeTestAccrualsAsync(database.Context, fixtures.IncomeType, 2000m);
        var feeRequest = new FeeReportRequest(fixtures.IncomeType.Name);
        var fees = await service.GetFeeReportAsync(feeRequest, CancellationToken.None);
        Assert.True(fees.Succeeded);
        Assert.Equal((2000m, 1500m, 500m), (fees.Value!.AccruedTotal, fees.Value.CollectedTotal, fees.Value.DebtTotal));
        Assert.Contains(fees.Value.GarageRows, row => row.GarageNumber == fixtures.FirstGarage.Number);
        await AssertReportFormatParityAsync(
            service.ExportFeeReportXlsxAsync(feeRequest, CancellationToken.None),
            service.ExportFeeReportPdfAsync(feeRequest, CancellationToken.None),
            fixtures.FirstGarage.Number,
            fees.Value!.AccruedTotal,
            fees.Value.CollectedTotal,
            fees.Value.DebtTotal);
    }

    [Fact]
    public async Task ConsolidatedServiceFlowsPairAUniqueSharedFundAndLeaveUnrelatedRowsSeparate()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        fixtures.IncomeType.DestinationFundId = fixtures.ExpenseFund.Id;
        var month = new DateOnly(2026, 6, 1);
        database.Context.FinancialOperations.AddRange(
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = month,
                AccountingMonth = month,
                IncomeType = fixtures.IncomeType,
                Garage = fixtures.FirstGarage,
                Amount = 500m
            },
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Expense,
                OperationDate = month,
                AccountingMonth = month,
                ExpenseType = fixtures.ExpenseType,
                Supplier = fixtures.Supplier,
                Amount = 100m
            },
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Expense,
                OperationDate = month,
                AccountingMonth = month,
                ExpenseType = new ExpenseType { Name = "Отдельная статья" },
                Amount = 200m
            });
        await database.Context.SaveChangesAsync();
        var result = await CreateService(database.Context).GetConsolidatedReportAsync(
            new ConsolidatedReportRequest(month, month, null), CancellationToken.None);
        var flows = Assert.Single(result.Value!.MonthlyRows).ServiceRows!;

        Assert.Equal(2, flows.Count);
        Assert.Contains(new ConsolidatedServiceFlowDto(fixtures.IncomeType.Name, 500m, 100m), flows);
        Assert.Contains(new ConsolidatedServiceFlowDto("Отдельная статья", null, 200m), flows);
    }

    [Fact]
    public async Task GetConsolidatedReportAsync_ReturnsCompleteServerBreakdownsBeyondLegacyPageLimit()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var month = new DateOnly(2026, 6, 1);
        var operations = Enumerable.Range(0, 600)
            .SelectMany(index => new[]
            {
                new FinancialOperation
                {
                    OperationKind = FinancialOperationKinds.Income,
                    OperationDate = month.AddDays(index % 28),
                    AccountingMonth = month,
                    Amount = 10m,
                    IncomeTypeId = fixtures.IncomeType.Id
                },
                new FinancialOperation
                {
                    OperationKind = FinancialOperationKinds.Expense,
                    OperationDate = month.AddDays(index % 28),
                    AccountingMonth = month,
                    Amount = 4m,
                    ExpenseTypeId = fixtures.ExpenseType.Id
                }
            })
            .ToList();
        database.Context.FinancialOperations.AddRange(operations);
        await database.Context.SaveChangesAsync();
        var service = CreateService(database.Context);

        var result = await service.GetConsolidatedReportAsync(
            new ConsolidatedReportRequest(month, month, null),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(6000m, result.Value!.IncomeTotal);
        Assert.Equal(2400m, result.Value.ExpenseTotal);
        Assert.Equal(1200, result.Value.OperationCount);
        Assert.Equal(6000m, Assert.Single(result.Value.IncomeBreakdown).Amount);
        Assert.Equal(2400m, Assert.Single(result.Value.ExpenseBreakdown).Amount);
    }

    [Fact]
    public async Task ConsolidatedMonthlyQuery_LoadsCompleteAggregatesAndBankBalancesInTwoSelects()
    {
        var commandCounter = new SelectCommandCounter();
        await using var database = await TestDatabase.CreateAsync(commandCounter);
        var fixtures = await database.SeedAsync();
        fixtures.FirstGarage.StartingBalance = 125m;
        await database.Context.SaveChangesAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 1500m, "IN-FAST", null), null, CancellationToken.None);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 11), new DateOnly(2026, 6, 1), 400m, "OUT-FAST", null), null, CancellationToken.None);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 1800m, "regular", null), null, CancellationToken.None);
        await finance.CreateMeterReadingAsync(new CreateMeterReadingRequest(fixtures.FirstGarage.Id, "water", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 20), 15m, null), null, CancellationToken.None);
        commandCounter.Reset();

        var result = await new EfConsolidatedMonthlyReportQuery(database.Context).GetMonthlyDataAsync(
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 1),
            CancellationToken.None);

        Assert.Equal(1500m, Assert.Single(result.IncomeBreakdown).Amount);
        Assert.Equal(400m, Assert.Single(result.ExpenseBreakdown).Amount);
        Assert.Equal(1500m, Assert.Single(result.IncomeBreakdownByMonth).Amount);
        Assert.Equal(400m, Assert.Single(result.ExpenseBreakdownByMonth).Amount);
        Assert.Equal(1800m, Assert.Single(result.AccrualByMonth).Amount);
        Assert.Equal(1, Assert.Single(result.MeterReadingsByMonth).Count);
        Assert.Equal(125m, result.GarageStartingBalanceTotal);
        Assert.Equal(2, commandCounter.Count);
    }

    [Fact]
    public async Task ConsolidatedMonthlyQuery_ReturnsEmptyDataInTwoSelects()
    {
        var commandCounter = new SelectCommandCounter();
        await using var database = await TestDatabase.CreateAsync(commandCounter);
        var query = new EfConsolidatedMonthlyReportQuery(database.Context);
        commandCounter.Reset();

        var result = await query.GetMonthlyDataAsync(
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 1),
            CancellationToken.None);

        Assert.Equal(2, commandCounter.Count);
        Assert.Empty(result.IncomeByMonth);
        Assert.Empty(result.ExpenseByMonth);
        Assert.Empty(result.AccrualByMonth);
        Assert.Empty(result.MeterReadingsByMonth);
        Assert.Equal(0m, result.GarageStartingBalanceTotal);
        Assert.Empty(result.IncomeBreakdown);
        Assert.Empty(result.ExpenseBreakdown);
        Assert.Empty(result.IncomeBreakdownByMonth);
        Assert.Empty(result.ExpenseBreakdownByMonth);
    }

    [Fact]
    public async Task ConsolidatedMonthlyQuery_PropagatesCancellation()
    {
        await using var database = await TestDatabase.CreateAsync();
        var query = new EfConsolidatedMonthlyReportQuery(database.Context);
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => query.GetMonthlyDataAsync(
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 1),
            cancellationSource.Token));
    }

    [Fact]
    public async Task GetConsolidatedReportAsync_AppliesGarageRowLimitWithoutChangingTotals()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 2000m, "regular", null), null, CancellationToken.None);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.SecondGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 1000m, "regular", null), null, CancellationToken.None);

        var result = await service.GetConsolidatedReportAsync(new ConsolidatedReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 1), null, 1), CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(3000m, result.Value!.AccrualTotal);
        Assert.Equal(2, result.Value.GarageRowCount);
        var row = Assert.Single(result.Value.GarageRows);
        Assert.Equal("12", row.GarageNumber);
    }

    [Fact]
    public async Task GetConsolidatedReportAsync_FiltersGarageRowsByOwnerOrGarage()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 2000m, "regular", null), null, CancellationToken.None);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.SecondGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 1000m, "regular", null), null, CancellationToken.None);

        var result = await service.GetConsolidatedReportAsync(new ConsolidatedReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 1), "Петров"), CancellationToken.None);

        Assert.True(result.Succeeded);
        var row = Assert.Single(result.Value!.GarageRows);
        Assert.Equal("21", row.GarageNumber);
        Assert.Equal(1000m, row.AccrualTotal);
    }

    [Fact]
    public async Task GetConsolidatedReportAsync_NormalizesReportPeriodToMonthStarts()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 23), 2000m, "regular", null), null, CancellationToken.None);

        var result = await service.GetConsolidatedReportAsync(new ConsolidatedReportRequest(new DateOnly(2026, 6, 30), new DateOnly(2026, 6, 15), null), CancellationToken.None);

        Assert.True(result.Succeeded);
        var month = Assert.Single(result.Value!.MonthlyRows);
        Assert.Equal(new DateOnly(2026, 6, 1), month.AccountingMonth);
        Assert.Equal(2000m, month.AccrualTotal);
    }

    [Fact]
    public async Task GetConsolidatedReportAsync_ReturnsErrorForInvalidPeriod()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = CreateService(database.Context);

        var result = await service.GetConsolidatedReportAsync(new ConsolidatedReportRequest(new DateOnly(2026, 7, 1), new DateOnly(2026, 6, 1), null), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal("period_invalid", result.ErrorCode);
    }

    [Fact]
    public async Task GetConsolidatedReportAsync_RejectsPeriodLongerThanSharedMaximum()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = CreateService(database.Context);

        var result = await service.GetConsolidatedReportAsync(
            new ConsolidatedReportRequest(
                new DateOnly(2016, 12, 1),
                new DateOnly(2026, 12, 1),
                null),
            CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal("period_too_large", result.ErrorCode);
        Assert.Contains("120 месяцев", result.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetGarageReportAsync_AppliesPageAfterAggregationWithoutChangingTotals()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 1200m, "regular", null), null, CancellationToken.None);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 800m, "manual", "Корректировка"), null, CancellationToken.None);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.SecondGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 1000m, "regular", null), null, CancellationToken.None);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 1500m, "1", null), null, CancellationToken.None);
        var actorUserId = Guid.NewGuid();

        var result = await service.GetGarageReportAsync(
            new GarageReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 1), null, false, 1, 1, actorUserId),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(3000m, result.Value!.AccrualTotal);
        Assert.Equal(1500m, result.Value.IncomeTotal);
        Assert.Equal(1500m, result.Value.Difference);
        Assert.Equal(2, result.Value.RowCount);
        Assert.Equal(1, result.Value.Offset);
        Assert.Equal(1, result.Value.Limit);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal("21", row.GarageNumber);
        Assert.Equal(1000m, row.AccrualAmount);
        Assert.Equal(0m, row.IncomeAmount);
        Assert.Contains(database.Context.AuditEvents, auditEvent =>
            auditEvent.Action == "reports.garages_generated" &&
            auditEvent.ActorUserId == actorUserId &&
            auditEvent.RelatedAccountingMonth == "2026-06");
    }

    [Fact]
    public async Task GetGarageReportAsync_GroupsServicesBeforeCountingAndPaging()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        fixtures.FirstGarage.StartingBalance = 100m;
        await database.Context.SaveChangesAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 2000m, "regular", null), null, CancellationToken.None);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 1500m, "1", null), null, CancellationToken.None);

        var result = await service.GetGarageReportAsync(
            new GarageReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 1), null, true, 25, 0),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(1, result.Value!.RowCount);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal("ИТОГО", row.IncomeTypeName);
        Assert.Null(row.IncomeTypeId);
        Assert.Equal(2100m, row.AccrualAmount);
        Assert.Equal(1500m, row.IncomeAmount);
        Assert.Equal(600m, row.Difference);
    }

    [Fact]
    public async Task GetGarageReportAsync_AppliesGarageSearchBeforeTotals()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 2000m, "regular", null), null, CancellationToken.None);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.SecondGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 1000m, "regular", null), null, CancellationToken.None);

        var result = await service.GetGarageReportAsync(
            new GarageReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 1), "Петров Петр", false, 25, 0),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(1000m, result.Value!.AccrualTotal);
        Assert.Equal(1, result.Value.RowCount);
        Assert.Equal("21", Assert.Single(result.Value.Rows).GarageNumber);
    }

    [Fact]
    public async Task GetGarageReportAsync_ReturnsErrorForInvalidPeriod()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = CreateService(database.Context);

        var result = await service.GetGarageReportAsync(
            new GarageReportRequest(new DateOnly(2026, 7, 1), new DateOnly(2026, 6, 1), null, false),
            CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal("period_invalid", result.ErrorCode);
    }

    [Fact]
    public async Task ExportIncomeReportXlsxAsync_RejectsPeriodLongerThanSharedMaximum()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = CreateService(database.Context);

        var result = await service.ExportIncomeReportXlsxAsync(
            new IncomeReportRequest(
                new DateOnly(2016, 12, 31),
                new DateOnly(2026, 12, 1),
                null,
                [],
                [],
                [],
                null),
            CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal("period_too_large", result.ErrorCode);
        Assert.Contains("120 месяцев", result.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GarageReportQuery_LoadsTotalsCountAndPageInTwoSelects()
    {
        var commandCounter = new SelectCommandCounter();
        await using var database = await TestDatabase.CreateAsync(commandCounter);
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 900m, "regular", null), null, CancellationToken.None);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 400m, "GARAGE-FAST", null), null, CancellationToken.None);
        commandCounter.Reset();

        var result = await new EfGarageReportQuery(database.Context).GetRowsAsync(
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 1),
            null,
            false,
            0,
            25,
            CancellationToken.None);

        Assert.Equal(900m, result.AccrualTotal);
        Assert.Equal(400m, result.IncomeTotal);
        Assert.NotEmpty(result.Rows);
        Assert.Equal(2, commandCounter.Count);
    }

    [Fact]
    public async Task GarageReportQuery_ReturnsEmptyDataInOneSelect()
    {
        var commandCounter = new SelectCommandCounter();
        await using var database = await TestDatabase.CreateAsync(commandCounter);
        var query = new EfGarageReportQuery(database.Context);
        commandCounter.Reset();

        var result = await query.GetRowsAsync(
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 1),
            null,
            false,
            0,
            25,
            CancellationToken.None);

        Assert.Equal(1, commandCounter.Count);
        Assert.Equal(0m, result.AccrualTotal);
        Assert.Equal(0m, result.IncomeTotal);
        Assert.Equal(0, result.RowCount);
        Assert.Empty(result.Rows);
    }

    [Fact]
    public async Task GarageReportQuery_PropagatesCancellation()
    {
        await using var database = await TestDatabase.CreateAsync();
        var query = new EfGarageReportQuery(database.Context);
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => query.GetRowsAsync(
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 1),
            null,
            false,
            0,
            25,
            cancellationSource.Token));
    }

    [Fact]
    public async Task ConsolidatedGarageSearch_LoadsIdentitiesAndAllAggregatesInTwoSelects()
    {
        var commandCounter = new SelectCommandCounter();
        await using var database = await TestDatabase.CreateAsync(commandCounter);
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.SecondGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 700m, "regular", null), null, CancellationToken.None);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.SecondGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 1), 300m, "SEARCH-FAST", null), null, CancellationToken.None);
        await finance.CreateMeterReadingAsync(new CreateMeterReadingRequest(fixtures.SecondGarage.Id, "water", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 20), 12m, null), null, CancellationToken.None);
        commandCounter.Reset();

        var result = await new EfConsolidatedGarageReportQuery(database.Context).GetGarageRowsAsync(
            fixtures.SecondGarage.Number,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 1),
            25,
            CancellationToken.None);

        var row = Assert.Single(result.Rows);
        Assert.Equal(300m, row.IncomeTotal);
        Assert.Equal(700m + fixtures.SecondGarage.StartingBalance, row.AccrualTotal);
        Assert.Equal(1, row.MeterReadingCount);
        Assert.Equal(2, commandCounter.Count);
    }

    [Fact]
    public async Task GetGarageReportAsync_ReturnsEmptyPageForPeriodWithoutData()
    {
        await using var database = await TestDatabase.CreateAsync();
        await database.SeedAsync();
        var service = CreateService(database.Context);

        var result = await service.GetGarageReportAsync(
            new GarageReportRequest(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 1), null, false),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(0m, result.Value!.AccrualTotal);
        Assert.Equal(0m, result.Value.IncomeTotal);
        Assert.Equal(0, result.Value.RowCount);
        Assert.Empty(result.Value.Rows);
        Assert.Equal(0, result.Value.Offset);
        Assert.Equal(25, result.Value.Limit);
    }

    [Fact]
    public async Task ExportGarageReports_KeepFiltersGroupingAndSortAndIgnoreScreenPage()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 1200m, "regular", null), null, CancellationToken.None);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.SecondGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 800m, "regular", null), null, CancellationToken.None);
        var request = new GarageReportRequest(
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 1),
            null,
            true,
            1,
            1,
            Guid.NewGuid(),
            "garageNumber",
            "desc",
            [fixtures.FirstGarage.Id, fixtures.SecondGarage.Id]);

        var xlsx = await service.ExportGarageReportXlsxAsync(request, CancellationToken.None);
        var pdf = await service.ExportGarageReportPdfAsync(request, CancellationToken.None);

        Assert.True(xlsx.Succeeded);
        Assert.Equal("garagebalance-garages-20260601-20260601.xlsx", xlsx.Value!.FileName);
        AssertWorkbookHasSingleSheet(xlsx.Value.Content, "Гаражи");
        var workbookRows = ReadFirstWorksheetRows(xlsx.Value.Content);
        Assert.Equal(["Месяц", "Гараж", "Начисления", "Поступления", "Разница"], workbookRows[0]);
        Assert.Equal("06.2026", workbookRows[1][0]);
        Assert.Equal(fixtures.SecondGarage.Number, workbookRows[1][1]);
        Assert.Equal("06.2026", workbookRows[2][0]);
        Assert.Equal(fixtures.FirstGarage.Number, workbookRows[2][1]);
        Assert.Equal(["ИТОГО", "", "2000.0", "0.0", "2000.0"], workbookRows[3]);
        Assert.StartsWith("Начисления и поступления сопоставлены", workbookRows[4][0]);
        AssertWorkbookDoesNotContain(xlsx.Value.Content, "Владелец");
        AssertWorkbookDoesNotContain(xlsx.Value.Content, "Итоги");
        Assert.True(pdf.Succeeded);
        Assert.Equal("garagebalance-garages-20260601-20260601.pdf", pdf.Value!.FileName);
        var pdfText = ReadPdfText(pdf.Value.Content);
        Assert.Contains("Отчёт по гаражам", pdfText);
        Assert.Contains("Месяц", pdfText);
        Assert.Contains("Гараж", pdfText);
        Assert.Contains("Начисления", pdfText);
        Assert.Contains("Поступления", pdfText);
        Assert.Contains("Разница", pdfText);
        Assert.Contains(fixtures.SecondGarage.Number, pdfText);
        Assert.Contains("2 000.00", pdfText);
        Assert.DoesNotContain("Владелец", pdfText);
        Assert.DoesNotContain("Услуга", pdfText);
        AssertPdfIsLandscape(pdf.Value.Content);
        Assert.Contains(database.Context.AuditEvents, auditEvent => auditEvent.Action == "reports.garages_exported" && auditEvent.EntityType == "report");
    }

    [Fact]
    public async Task ExportGarageReports_DetailedLayoutMatchesScreenColumnsRowsAndTotals()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 1200m, "regular", null), null, CancellationToken.None);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 1), 500m, "GARAGE-EXPORT", null), null, CancellationToken.None);
        var request = new GarageReportRequest(
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 1),
            null,
            false,
            GarageIds: [fixtures.FirstGarage.Id]);

        var xlsx = await service.ExportGarageReportXlsxAsync(request, CancellationToken.None);
        var pdf = await service.ExportGarageReportPdfAsync(request, CancellationToken.None);

        Assert.True(xlsx.Succeeded, xlsx.ErrorMessage);
        var workbookRows = ReadFirstWorksheetRows(xlsx.Value!.Content);
        Assert.Equal(["Месяц", "Гараж", "Услуга", "Начисления", "Поступления", "Разница"], workbookRows[0]);
        Assert.Equal(["06.2026", fixtures.FirstGarage.Number, fixtures.IncomeType.Name, "1200.0", "500.0", "700.0"], workbookRows[1]);
        Assert.Equal(["ИТОГО", "", "", "1200.0", "500.0", "700.0"], workbookRows[2]);
        AssertWorkbookDoesNotContain(xlsx.Value.Content, "Владелец");
        AssertWorkbookDoesNotContain(xlsx.Value.Content, "Вид поступления");
        Assert.True(pdf.Succeeded, pdf.ErrorMessage);
        var pdfText = ReadPdfText(pdf.Value!.Content);
        Assert.Contains("Месяц", pdfText);
        Assert.Contains("Гараж", pdfText);
        Assert.Contains("Услуга", pdfText);
        Assert.Contains("Начисления", pdfText);
        Assert.Contains("Поступления", pdfText);
        Assert.Contains("Разница", pdfText);
        Assert.Contains(fixtures.FirstGarage.Number, pdfText);
        Assert.Contains(fixtures.IncomeType.Name, pdfText);
        Assert.Contains("1 200.00", pdfText);
        Assert.DoesNotContain("Владелец", pdfText);
    }

    [Fact]
    public async Task ExportGarageReports_EmptyPeriodKeepsScreenHeadersZeroTotalsAndExplanation()
    {
        await using var database = await TestDatabase.CreateAsync();
        await database.SeedAsync();
        var service = CreateService(database.Context);
        var request = new GarageReportRequest(
            new DateOnly(2027, 1, 1),
            new DateOnly(2027, 1, 1),
            null,
            false);

        var xlsx = await service.ExportGarageReportXlsxAsync(request, CancellationToken.None);
        var pdf = await service.ExportGarageReportPdfAsync(request, CancellationToken.None);

        Assert.True(xlsx.Succeeded, xlsx.ErrorMessage);
        var workbookRows = ReadFirstWorksheetRows(xlsx.Value!.Content);
        Assert.Equal(["Месяц", "Гараж", "Услуга", "Начисления", "Поступления", "Разница"], workbookRows[0]);
        Assert.Equal(["ИТОГО", "", "", "0", "0", "0"], workbookRows[1]);
        Assert.StartsWith("Начисления и поступления сопоставлены", workbookRows[2][0]);
        Assert.True(pdf.Succeeded, pdf.ErrorMessage);
        var pdfText = ReadPdfText(pdf.Value!.Content);
        Assert.Contains("Период: 01.2027 - 01.2027", pdfText);
        Assert.Contains("Услуга", pdfText);
        Assert.Contains("ИТОГО начислений", pdfText);
        Assert.Contains("0.00", pdfText);
        Assert.Contains("Группировка объединяет услуги", pdfText);
        AssertPdfIsLandscape(pdf.Value.Content);
    }

    [Fact]
    public async Task AnnualConsolidatedScreenAndExportsContainEveryMonth()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var january = new DateOnly(2026, 1, 1);
        foreach (var month in new[] { 0, 5, 8 })
        {
            var payment = await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, january.AddMonths(month).AddDays(5), january.AddMonths(month), 100m, $"ANNUAL-{month}", null), null, CancellationToken.None);
            Assert.True(payment.Succeeded, payment.ErrorMessage);
        }
        var service = CreateService(database.Context);
        var request = new ConsolidatedReportRequest(january, january.AddMonths(11), null, Limit: 120, SortBy: "accountingMonth", SortDirection: "asc");
        var screen = await service.GetConsolidatedReportAsync(request, CancellationToken.None);
        Assert.True(screen.Succeeded, screen.ErrorMessage);
        Assert.Equal(12, screen.Value!.MonthlyRows.Count);
        Assert.Equal(300m, screen.Value.MonthlyRows.Sum(row => row.IncomeTotal));
        var xlsx = await service.ExportConsolidatedReportXlsxAsync(request, CancellationToken.None);
        var pdf = await service.ExportConsolidatedReportPdfAsync(request, CancellationToken.None);
        Assert.True(xlsx.Succeeded, xlsx.ErrorMessage);
        Assert.True(pdf.Succeeded, pdf.ErrorMessage);
        var pdfText = ReadPdfText(pdf.Value!.Content);
        foreach (var month in Enumerable.Range(0, 12).Select(january.AddMonths))
        {
            AssertWorkbookContains(xlsx.Value!.Content, month.ToString("MM.yyyy"));
            Assert.Contains(month.ToString("MM.yyyy"), pdfText);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IncomeDebtSortIsPreservedInXlsxAndPdf(bool descending)
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        fixtures.FirstGarage.StartingBalance = 1000m;
        var month = new DateOnly(2026, 6, 1);
        foreach (var (day, amount, document) in new[] { (1, 100m, "SORT-FIRST"), (2, 300m, "SORT-SECOND"), (3, 50m, "SORT-THIRD") })
        {
            database.Context.FinancialOperations.Add(new FinancialOperation { Garage = fixtures.FirstGarage, IncomeType = fixtures.IncomeType, OperationKind = FinancialOperationKinds.Income, OperationDate = month.AddDays(day), AccountingMonth = month, Amount = amount, DocumentNumber = document });
        }
        await database.Context.SaveChangesAsync();
        var service = CreateService(database.Context);
        var request = new IncomeReportRequest(month, month.AddMonths(1).AddDays(-1), null, [fixtures.FirstGarage.Id], [], [], "payments", SortBy: "debt", SortDirection: descending ? "desc" : "asc");
        var expected = new[] { "SORT-THIRD", "SORT-SECOND", "SORT-FIRST" };
        if (descending) Array.Reverse(expected);
        var xlsx = await service.ExportIncomeReportXlsxAsync(request, CancellationToken.None);
        var pdf = await service.ExportIncomeReportPdfAsync(request, CancellationToken.None);
        Assert.True(xlsx.Succeeded, xlsx.ErrorMessage);
        Assert.True(pdf.Succeeded, pdf.ErrorMessage);
        Assert.Equal(expected, ReadFirstWorksheetRows(xlsx.Value!.Content).Skip(1).Select(row => row[10]));
        var pdfText = string.Concat(ReadPdfText(pdf.Value!.Content).Where(character => !char.IsWhiteSpace(character)));
        var positions = expected.Select(value => pdfText.IndexOf(value, StringComparison.Ordinal)).ToArray();
        Assert.All(positions, position => Assert.True(position >= 0));
        Assert.True(positions[0] < positions[1] && positions[1] < positions[2]);
    }

    [Fact]
    public async Task ExportConsolidatedReportXlsxAsync_ReturnsCustomerMonthlyLayout()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 1500m, "PKO-1", "Оплата"), null, CancellationToken.None);

        var result = await service.ExportConsolidatedReportXlsxAsync(new ConsolidatedReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 1), null), CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("garagebalance-consolidated-20260601-20260601.xlsx", result.Value!.FileName);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.Value.ContentType);
        AssertWorkbookContains(result.Value.Content, "Консолидированный");
        AssertWorkbookContains(result.Value.Content, "Услуга");
        AssertWorkbookContains(result.Value.Content, "На начало месяца");
        AssertWorkbookContains(result.Value.Content, "На конец месяца");
        AssertWorkbookContains(result.Value.Content, "06.2026");
        AssertWorkbookContains(result.Value.Content, "Членский взнос");
        AssertWorkbookDoesNotContain(result.Value.Content, "Гаражи");
    }

    [Fact]
    public async Task ExportConsolidatedReportPdfAsync_ReturnsCustomerMonthlyLayout()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 1500m, "PKO-1", "Оплата"), null, CancellationToken.None);

        var result = await service.ExportConsolidatedReportPdfAsync(new ConsolidatedReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 1), null), CancellationToken.None);
        Assert.True(result.Succeeded);
        Assert.Equal("garagebalance-consolidated-20260601-20260601.pdf", result.Value!.FileName);
        Assert.Equal("application/pdf", result.Value.ContentType);
        var pdfText = ReadPdfText(result.Value.Content);
        Assert.Contains("Консолидированный отчёт", pdfText);
        Assert.Contains("06.2026", pdfText);
        Assert.Contains("Услуга", pdfText);
        Assert.Contains("Остаток по счёту на начало", pdfText);
        Assert.Contains("Членский взнос", pdfText);
        AssertPdfIsLandscape(result.Value.Content);
    }

    [Fact]
    public async Task ExportConsolidatedReportXlsxAsync_DoesNotIncludeUnrelatedGarageRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 2000m, "regular", null), null, CancellationToken.None);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.SecondGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 1000m, "regular", null), null, CancellationToken.None);

        var result = await service.ExportConsolidatedReportXlsxAsync(new ConsolidatedReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 1), "21"), CancellationToken.None);

        Assert.True(result.Succeeded);
        AssertWorkbookContains(result.Value!.Content, "Консолидированный");
        AssertWorkbookDoesNotContain(result.Value.Content, "21");
        AssertWorkbookDoesNotContain(result.Value.Content, "12");
    }

    [Fact]
    public async Task ExportConsolidatedReportPdfAsync_DoesNotIncludeUnrelatedGarageRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 2000m, "regular", null), null, CancellationToken.None);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.SecondGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 1000m, "regular", null), null, CancellationToken.None);

        var result = await service.ExportConsolidatedReportPdfAsync(new ConsolidatedReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 1), "21"), CancellationToken.None);

        Assert.True(result.Succeeded);
        var pdfText = ReadPdfText(result.Value!.Content);
        Assert.Contains("Консолидированный отчёт", pdfText);
        Assert.DoesNotContain("21 |", pdfText);
        Assert.DoesNotContain("12 |", pdfText);
    }

    [Fact]
    public async Task GetIncomeReportAsync_ReturnsAccrualAndPaymentRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 2000m, "manual", "Начисление за июнь"), null, CancellationToken.None);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 1500m, "PKO-1", "Оплата за июнь"), null, CancellationToken.None);

        var result = await service.GetIncomeReportAsync(
            new IncomeReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), null, [], [], [], "all"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(2000m, result.Value!.AccrualTotal);
        Assert.Equal(1500m, result.Value.IncomeTotal);
        Assert.Equal(500m, result.Value.Debt);
        Assert.Equal(2, result.Value.RowCount);
        Assert.Contains(result.Value.Rows, row => row.RowType == "accruals" && row.AccrualAmount == 2000m && row.GarageNumber == "12");
        Assert.Contains(result.Value.Rows, row => row.RowType == "payments" && row.IncomeAmount == 1500m && row.DocumentNumber == "PKO-1");
        Assert.Contains(result.Value.Rows, row => row.RowType == "payments" && row.CreatedAtUtc is not null);
    }

    [Fact]
    public async Task GetIncomeReportAsync_AppliesPageWithoutChangingTotals()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 1500m, "PKO-1", null), null, CancellationToken.None);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.SecondGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 11), new DateOnly(2026, 6, 1), 700m, "PKO-2", null), null, CancellationToken.None);

        var result = await service.GetIncomeReportAsync(
            new IncomeReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), null, [], [], [], "payments", 1, Offset: 1),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(2, result.Value!.RowCount);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal("PKO-1", row.DocumentNumber);
        Assert.Equal(2200m, result.Value.IncomeTotal);
        Assert.Equal(-2200m, result.Value.Debt);
        Assert.Equal(1, result.Value.Offset);
        Assert.Equal(1, result.Value.Limit);
    }

    [Fact]
    public async Task GetIncomeReportAsync_AppliesSearchBeforePageAndTotals()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 1500m, "MATCH-1", null), null, CancellationToken.None);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.SecondGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 11), new DateOnly(2026, 6, 1), 700m, "MATCH-2", null), null, CancellationToken.None);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 1), 900m, "OTHER", null), null, CancellationToken.None);

        var result = await service.GetIncomeReportAsync(
            new IncomeReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), "MATCH", [], [], [], "payments", 1, Offset: 1),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(2, result.Value!.RowCount);
        Assert.Equal(2200m, result.Value.IncomeTotal);
        Assert.Equal("MATCH-1", Assert.Single(result.Value.Rows).DocumentNumber);
    }

    [Fact]
    public async Task GetIncomeReportAsync_ReturnsDebtAfterEachPaymentInThreeSelects()
    {
        var commandCounter = new SelectCommandCounter();
        await using var database = await TestDatabase.CreateAsync(commandCounter);
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        var accrual = await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 2000m, "manual", "Начисление за июнь"), null, CancellationToken.None);
        Assert.True(accrual.Succeeded);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 700m, "PKO-1", null), null, CancellationToken.None);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 11), new DateOnly(2026, 6, 1), 300m, "PKO-2", null), null, CancellationToken.None);
        commandCounter.Reset();

        var result = await service.GetIncomeReportAsync(
            new IncomeReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), null, [], [], [], "payments"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(3, commandCounter.Count);
        var rows = result.Value!.Rows.OrderBy(row => row.Date).ToArray();
        Assert.Equal(2, rows.Length);
        Assert.Equal("PKO-1", rows[0].DocumentNumber);
        Assert.Equal(1300m, rows[0].DebtAfterPayment);
        Assert.Equal("PKO-2", rows[1].DocumentNumber);
        Assert.Equal(1000m, rows[1].DebtAfterPayment);
    }

    [Fact]
    public async Task GetIncomeReportAsync_IncludesGarageStartingBalanceAsDebt()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        fixtures.FirstGarage.StartingBalance = 750m;
        await database.Context.SaveChangesAsync();
        var service = CreateService(database.Context);

        var result = await service.GetIncomeReportAsync(
            new IncomeReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), null, [], [], [], "accruals"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(750m, result.Value!.AccrualTotal);
        Assert.Equal(750m, result.Value.Debt);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal("starting_balance", row.RowType);
        Assert.Equal("Стартовый баланс", row.IncomeTypeName);
        Assert.Equal(750m, row.AccrualAmount);
    }

    [Fact]
    public async Task GetIncomeReportAsync_FiltersByOwnerIncomeTypeAndRowMode()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var targetIncomeType = new IncomeType { Name = "Целевой взнос", Code = "target" };
        database.Context.IncomeTypes.Add(targetIncomeType);
        await database.Context.SaveChangesAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 1500m, "PKO-1", null), null, CancellationToken.None);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.SecondGarage.Id, targetIncomeType.Id, new DateOnly(2026, 6, 11), new DateOnly(2026, 6, 1), 700m, "PKO-2", null), null, CancellationToken.None);

        var result = await service.GetIncomeReportAsync(
            new IncomeReportRequest(
                new DateOnly(2026, 6, 1),
                new DateOnly(2026, 6, 30),
                "Петров",
                [],
                [fixtures.SecondGarage.OwnerId!.Value],
                [targetIncomeType.Id],
                "payments"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        var row = Assert.Single(result.Value!.Rows);
        Assert.Equal("payments", row.RowType);
        Assert.Equal("21", row.GarageNumber);
        Assert.Equal("Целевой взнос", row.IncomeTypeName);
        Assert.Equal(700m, result.Value.IncomeTotal);
        Assert.Equal(-700m, result.Value.Debt);
    }

    [Fact]
    public async Task GetIncomeReportAsync_ReturnsErrorForInvalidPeriod()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = CreateService(database.Context);

        var result = await service.GetIncomeReportAsync(
            new IncomeReportRequest(new DateOnly(2026, 7, 1), new DateOnly(2026, 6, 30), null, [], [], [], "all"),
            CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal("period_invalid", result.ErrorCode);
    }

    [Fact]
    public async Task GetExpenseReportAsync_ReturnsPaymentRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 1), 400m, "RKO-1", "Оплата воды"), null, CancellationToken.None);

        var result = await service.GetExpenseReportAsync(
            new ExpenseReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), null, [], [], "all"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(0m, result.Value!.AccrualTotal);
        Assert.Equal(400m, result.Value.ExpenseTotal);
        Assert.Equal(-400m, result.Value.Difference);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal("payments", row.RowType);
        Assert.Equal("Vodokanal", row.SupplierName);
        Assert.Equal("RKO-1", row.DocumentNumber);
        Assert.Equal(400m, row.ExpenseAmount);
        Assert.Equal(new DateOnly(2026, 6, 12), row.FirstPaymentDate);
        Assert.Equal(row.FirstPaymentDate, row.LastPaymentDate);
    }

    [Fact]
    public async Task ExpenseReport_KeepsPaymentDatesWhenCombiningRowsInReportAndExports()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateSupplierAccrualAsync(
            new CreateSupplierAccrualRequest(
                fixtures.Supplier.Id,
                fixtures.ExpenseType.Id,
                new DateOnly(2026, 6, 1),
                650m,
                "manual",
                "INV-1",
                "Счет поставщика"),
            null,
            CancellationToken.None);
        await finance.CreateExpenseAsync(
            new CreateExpenseOperationRequest(
                fixtures.Supplier.Id,
                fixtures.ExpenseType.Id,
                new DateOnly(2026, 6, 12),
                new DateOnly(2026, 6, 1),
                400m,
                "RKO-1",
                "Оплата воды"),
            null,
            CancellationToken.None);
        await finance.CreateExpenseAsync(
            new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 18), new DateOnly(2026, 6, 1), 100m, "RKO-2", null),
            null,
            CancellationToken.None);

        var request = new ExpenseReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), null, [], [], "all");
        var result = await service.GetExpenseReportAsync(request, CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(1, result.Value!.RowCount);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal("all", row.RowType);
        Assert.Equal(new DateOnly(2026, 6, 1), row.AccountingMonth);
        Assert.Equal(new DateOnly(2026, 6, 12), row.FirstPaymentDate);
        Assert.Equal(new DateOnly(2026, 6, 18), row.LastPaymentDate);
        Assert.Equal(650m, row.AccrualAmount);
        Assert.Equal(500m, row.ExpenseAmount);
        Assert.Equal(150m, row.Difference);
        Assert.Equal("INV-1; RKO-1; RKO-2", row.DocumentNumber);
        Assert.Equal("Оплата воды; Счет поставщика", row.Comment);
        Assert.Equal(650m, result.Value.AccrualTotal);
        Assert.Equal(500m, result.Value.ExpenseTotal);
        Assert.Equal(150m, result.Value.Difference);

        var xlsx = await service.ExportExpenseReportXlsxAsync(request, CancellationToken.None);
        Assert.True(xlsx.Succeeded);
        AssertWorkbookContains(xlsx.Value!.Content, "Даты выплат");
        AssertWorkbookContains(xlsx.Value.Content, "12.06.2026 – 18.06.2026");

        var pdf = await service.ExportExpenseReportPdfAsync(request, CancellationToken.None);
        Assert.True(pdf.Succeeded);
        var pdfText = ReadPdfText(pdf.Value!.Content);
        Assert.Contains("Даты выплат", pdfText);
        Assert.Contains("12.06.2026–18.06.2026", string.Concat(pdfText.Where(character => !char.IsWhiteSpace(character))));
    }

    [Fact]
    public async Task GetExpenseReportAsync_AppliesPageWithoutChangingTotals()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 1), 400m, "RKO-1", null), null, CancellationToken.None);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 13), new DateOnly(2026, 6, 1), 300m, "RKO-2", null), null, CancellationToken.None);

        var result = await service.GetExpenseReportAsync(
            new ExpenseReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), null, [], [], "payments", 1, 1),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(2, result.Value!.RowCount);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal("RKO-1", row.DocumentNumber);
        Assert.Equal(700m, result.Value.ExpenseTotal);
        Assert.Equal(-700m, result.Value.Difference);
        Assert.Equal(1, result.Value.Offset);
        Assert.Equal(1, result.Value.Limit);
    }

    [Fact]
    public async Task GetExpenseReportAsync_AppliesSearchBeforePageAndTotals()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 1), 400m, "MATCH-1", null), null, CancellationToken.None);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 13), new DateOnly(2026, 6, 1), 300m, "MATCH-2", null), null, CancellationToken.None);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 14), new DateOnly(2026, 6, 1), 200m, "OTHER", null), null, CancellationToken.None);

        var result = await service.GetExpenseReportAsync(
            new ExpenseReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), "MATCH", [], [], "payments", 1, 1),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(2, result.Value!.RowCount);
        Assert.Equal(700m, result.Value.ExpenseTotal);
        Assert.Equal("MATCH-1", Assert.Single(result.Value.Rows).DocumentNumber);
    }

    [Fact]
    public async Task GetExpenseReportAsync_IncludesSupplierStartingBalanceAsObligation()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        fixtures.Supplier.StartingBalance = 1200m;
        fixtures.Supplier.CreatedAtUtc = new DateTimeOffset(2026, 6, 18, 0, 0, 0, TimeSpan.Zero);
        await database.Context.SaveChangesAsync();
        var service = CreateService(database.Context);

        var result = await service.GetExpenseReportAsync(
            new ExpenseReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), null, [], [], "accruals"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(1200m, result.Value!.AccrualTotal);
        Assert.Equal(1200m, result.Value.Difference);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal("starting_balance", row.RowType);
        Assert.Equal("Стартовый баланс", row.ExpenseTypeName);
        Assert.Equal(1200m, row.AccrualAmount);
        Assert.Equal(new DateOnly(2026, 6, 1), row.AccountingMonth);

        var laterPeriod = await service.GetExpenseReportAsync(
            new ExpenseReportRequest(new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 31), null, [], [], "accruals"),
            CancellationToken.None);

        Assert.True(laterPeriod.Succeeded);
        Assert.Equal(0m, laterPeriod.Value!.AccrualTotal);
        Assert.Equal(0, laterPeriod.Value.RowCount);
        Assert.Empty(laterPeriod.Value.Rows);
    }

    [Fact]
    public async Task GetExpenseReportAsync_FiltersBySupplierExpenseTypeAndSearch()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var secondExpenseType = new ExpenseType { Name = "Связь", Code = "internet" };
        var secondService = new SupplierService { Name = "Связь" };
        var secondSupplier = new Supplier { Name = "Siberia Online", GroupId = fixtures.Supplier.GroupId, SupplierService = secondService, ExpenseType = secondExpenseType, ExpenseFund = fixtures.ExpenseFund };
        database.Context.AddRange(secondExpenseType, secondService, secondSupplier);
        await database.Context.SaveChangesAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 1), 400m, "RKO-1", null), null, CancellationToken.None);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(secondSupplier.Id, secondExpenseType.Id, new DateOnly(2026, 6, 13), new DateOnly(2026, 6, 1), 900m, "RKO-2", null), null, CancellationToken.None);

        var result = await service.GetExpenseReportAsync(
            new ExpenseReportRequest(
                new DateOnly(2026, 6, 1),
                new DateOnly(2026, 6, 30),
                "Online",
                [secondSupplier.Id],
                [secondExpenseType.Id],
                "payments"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        var row = Assert.Single(result.Value!.Rows);
        Assert.Equal("Siberia Online", row.SupplierName);
        Assert.Equal("Связь", row.ExpenseTypeName);
        Assert.Equal(900m, result.Value.ExpenseTotal);
        Assert.Equal(-900m, result.Value.Difference);
    }

    [Fact]
    public async Task GetExpenseReportAsync_ReturnsSupplierAccrualRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 1), 400m, "RKO-1", null), null, CancellationToken.None);
        await finance.CreateSupplierAccrualAsync(new CreateSupplierAccrualRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 1), 650m, "manual", "INV-1", "Счет поставщика"), null, CancellationToken.None);

        var result = await service.GetExpenseReportAsync(
            new ExpenseReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), null, [], [], "accruals"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(650m, result.Value!.AccrualTotal);
        Assert.Equal(0m, result.Value.ExpenseTotal);
        Assert.Equal(650m, result.Value.Difference);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal("accruals", row.RowType);
        Assert.Equal("Vodokanal", row.SupplierName);
        Assert.Equal("INV-1", row.DocumentNumber);
        Assert.Equal(650m, row.AccrualAmount);
    }

    [Fact]
    public async Task GetExpenseReportAsync_ReturnsErrorForInvalidPeriod()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = CreateService(database.Context);

        var result = await service.GetExpenseReportAsync(
            new ExpenseReportRequest(new DateOnly(2026, 7, 1), new DateOnly(2026, 6, 30), null, [], [], "all"),
            CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal("period_invalid", result.ErrorCode);
    }

    [Fact]
    public async Task IncomeAccrualQuery_LoadsTotalsAndPageInTwoSelects()
    {
        var commandCounter = new SelectCommandCounter();
        await using var database = await TestDatabase.CreateAsync(commandCounter);
        var fixtures = await database.SeedAsync();
        database.Context.Accruals.Add(new Accrual
        {
            GarageId = fixtures.FirstGarage.Id,
            IncomeTypeId = fixtures.IncomeType.Id,
            AccountingMonth = new DateOnly(2026, 6, 1),
            Amount = 125m,
            Source = "manual"
        });
        await database.Context.SaveChangesAsync();
        commandCounter.Reset();

        var result = await new EfIncomeReportQuery(database.Context).GetRowsAsync(
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 30),
            "accruals",
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid> { fixtures.IncomeType.Id },
            null,
            25,
            0,
            CancellationToken.None);

        Assert.Equal(125m, result.AccrualTotal);
        Assert.Equal(1, result.RowCount);
        Assert.Single(result.Rows);
        Assert.Equal(2, commandCounter.Count);
    }

    [Fact]
    public async Task ConsolidatedGarageQuery_BoundsTwoHundredRowsBeforeMaterialization()
    {
        var commandCounter = new SelectCommandCounter();
        await using var database = await TestDatabase.CreateAsync(commandCounter);
        database.Context.Garages.AddRange(Enumerable.Range(1, 200).Select(index => new Garage
        {
            Number = index.ToString("D4"),
            StartingBalance = index
        }));
        await database.Context.SaveChangesAsync();
        commandCounter.Reset();

        var result = await new EfConsolidatedGarageReportQuery(database.Context).GetGarageRowsAsync(
            null,
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 1),
            25,
            CancellationToken.None);

        Assert.Equal(2, commandCounter.Count);
        Assert.Equal(200, result.RowCount);
        Assert.Equal(25, result.Rows.Count);
        Assert.Equal("0001", result.Rows[0].GarageNumber);
        Assert.Equal(1m, result.Rows[0].AccrualTotal);
        Assert.Equal("0025", result.Rows[^1].GarageNumber);
        Assert.Equal(25m, result.Rows[^1].AccrualTotal);
    }

    [Fact]
    public async Task IncomePaymentQuery_LoadsPageAndDebtsInThreeSelectsRegardlessOfRowCount()
    {
        var commandCounter = new SelectCommandCounter();
        await using var database = await TestDatabase.CreateAsync(commandCounter);
        var fixtures = await database.SeedAsync();
        var month = new DateOnly(2026, 6, 1);
        database.Context.Accruals.Add(new Accrual
        {
            GarageId = fixtures.FirstGarage.Id,
            IncomeTypeId = fixtures.IncomeType.Id,
            AccountingMonth = month,
            Amount = 5000m,
            Source = "manual"
        });
        for (var index = 0; index < 25; index++)
        {
            database.Context.FinancialOperations.Add(new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = new DateOnly(2026, 6, index + 1),
                AccountingMonth = month,
                Amount = 100m,
                DocumentNumber = $"PKO-PERF-{index:00}",
                GarageId = fixtures.FirstGarage.Id,
                IncomeTypeId = fixtures.IncomeType.Id,
                CreatedAtUtc = new DateTimeOffset(2026, 6, index + 1, 12, 0, 0, TimeSpan.Zero)
            });
        }

        await database.Context.SaveChangesAsync();
        commandCounter.Reset();

        var result = await new EfIncomeReportQuery(database.Context).GetRowsAsync(
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 30),
            "payments",
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            null,
            25,
            0,
            CancellationToken.None);

        Assert.Equal(3, commandCounter.Count);
        Assert.Equal(25, result.RowCount);
        Assert.Equal(25, result.Rows.Count);
        Assert.Equal(4900m, result.Rows[0].DebtAfterPayment);
        Assert.Equal(2500m, result.Rows[^1].DebtAfterPayment);
    }

    [Fact]
    public async Task IncomePaymentQuery_GroupsReceiptBatchInFallbackProvider()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var month = new DateOnly(2026, 6, 1);
        var receiptBatchId = Guid.NewGuid();
        database.Context.Accruals.Add(new Accrual
        {
            GarageId = fixtures.FirstGarage.Id,
            IncomeTypeId = fixtures.IncomeType.Id,
            AccountingMonth = month,
            Amount = 500m,
            Source = "grouped-fallback"
        });
        database.Context.FinancialOperations.AddRange(
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = month.AddDays(4),
                AccountingMonth = month,
                Amount = 100m,
                ReceiptBatchId = receiptBatchId,
                DocumentNumber = "PKO-BATCH-1",
                GarageId = fixtures.FirstGarage.Id,
                IncomeTypeId = fixtures.IncomeType.Id,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 5, 10, 0, 0, TimeSpan.Zero)
            },
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = month.AddDays(4),
                AccountingMonth = month,
                Amount = 200m,
                ReceiptBatchId = receiptBatchId,
                DocumentNumber = "PKO-BATCH-2",
                GarageId = fixtures.FirstGarage.Id,
                IncomeTypeId = fixtures.IncomeType.Id,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 5, 11, 0, 0, TimeSpan.Zero)
            },
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = month.AddDays(8),
                AccountingMonth = month,
                Amount = 50m,
                DocumentNumber = "PKO-STANDALONE",
                GarageId = fixtures.FirstGarage.Id,
                IncomeTypeId = fixtures.IncomeType.Id,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 9, 10, 0, 0, TimeSpan.Zero)
            });
        await database.Context.SaveChangesAsync();

        var result = await new EfIncomeReportQuery(database.Context).GetRowsAsync(
            month,
            month.AddMonths(1).AddDays(-1),
            "payments",
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            null,
            25,
            0,
            new ReportSort("date", false),
            true,
            CancellationToken.None);

        Assert.Equal(2, result.RowCount);
        Assert.Equal(350m, result.IncomeTotal);
        Assert.Collection(
            result.Rows,
            grouped =>
            {
                Assert.Equal(300m, grouped.IncomeAmount);
                Assert.Equal(200m, grouped.DebtAfterPayment);
                Assert.Equal("PKO-BATCH-1, PKO-BATCH-2", grouped.DocumentNumber);
            },
            standalone =>
            {
                Assert.Equal(50m, standalone.IncomeAmount);
                Assert.Equal(150m, standalone.DebtAfterPayment);
                Assert.Equal("PKO-STANDALONE", standalone.DocumentNumber);
            });
    }

    [Fact]
    public async Task IncomePaymentQuery_GroupsLegacyFullPaymentSessionInFallbackProvider()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var month = new DateOnly(2026, 6, 1);
        database.Context.FinancialOperations.AddRange(
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = month.AddDays(4),
                AccountingMonth = month,
                Amount = 100m,
                DocumentNumber = "PKO-LEGACY-1",
                Comment = "Полная оплата Членский взнос июнь 2026",
                GarageId = fixtures.FirstGarage.Id,
                IncomeTypeId = fixtures.IncomeType.Id,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 5, 10, 0, 0, TimeSpan.Zero)
            },
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = month.AddDays(4),
                AccountingMonth = month,
                Amount = 200m,
                DocumentNumber = "PKO-LEGACY-2",
                Comment = "Полная оплата Электроэнергия июнь 2026",
                GarageId = fixtures.FirstGarage.Id,
                IncomeTypeId = fixtures.IncomeType.Id,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 5, 10, 1, 0, TimeSpan.Zero)
            },
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = month.AddDays(4),
                AccountingMonth = month,
                Amount = 50m,
                DocumentNumber = "PKO-INDEPENDENT",
                Comment = "Обычный отдельный платеж",
                GarageId = fixtures.FirstGarage.Id,
                IncomeTypeId = fixtures.IncomeType.Id,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 5, 10, 2, 0, TimeSpan.Zero)
            },
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = month.AddDays(4),
                AccountingMonth = month,
                Amount = 25m,
                DocumentNumber = "PKO-LEGACY-LATER",
                Comment = "Полная оплата Электроэнергия июнь 2026",
                GarageId = fixtures.FirstGarage.Id,
                IncomeTypeId = fixtures.IncomeType.Id,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 5, 10, 10, 0, TimeSpan.Zero)
            });
        await database.Context.SaveChangesAsync();

        var result = await new EfIncomeReportQuery(database.Context).GetRowsAsync(
            month,
            month.AddMonths(1).AddDays(-1),
            "payments",
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            null,
            25,
            0,
            new ReportSort("date", false),
            true,
            CancellationToken.None);

        Assert.Equal(3, result.RowCount);
        Assert.Equal(375m, result.IncomeTotal);
        var grouped = Assert.Single(result.Rows, row => row.IncomeAmount == 300m);
        Assert.Equal("PKO-LEGACY-1, PKO-LEGACY-2", grouped.DocumentNumber);
        Assert.Contains(result.Rows, row => row.DocumentNumber == "PKO-INDEPENDENT");
        Assert.Contains(result.Rows, row => row.DocumentNumber == "PKO-LEGACY-LATER");
    }

    [Fact]
    public async Task IncomeAllRowsQuery_LoadsThreeSectionsDebtAndCombinedTotalsInFiveSelects()
    {
        var commandCounter = new SelectCommandCounter();
        await using var database = await TestDatabase.CreateAsync(commandCounter);
        var fixtures = await database.SeedAsync();
        fixtures.FirstGarage.StartingBalance = 100m;
        for (var index = 0; index < 200; index++)
        {
            database.Context.Accruals.Add(new Accrual
            {
                GarageId = fixtures.FirstGarage.Id,
                IncomeTypeId = fixtures.IncomeType.Id,
                AccountingMonth = new DateOnly(2026, 6, 1),
                Amount = 50m,
                Source = $"performance-test-{index:000}"
            });
            database.Context.FinancialOperations.Add(new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = new DateOnly(2026, 6, 15),
                AccountingMonth = new DateOnly(2026, 6, 1),
                Amount = 20m,
                DocumentNumber = $"PKO-ALL-{index:000}",
                GarageId = fixtures.FirstGarage.Id,
                IncomeTypeId = fixtures.IncomeType.Id,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero).AddTicks(index)
            });
        }

        await database.Context.SaveChangesAsync();
        commandCounter.Reset();

        var result = await new EfIncomeReportQuery(database.Context).GetRowsAsync(
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 30),
            "all",
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            null,
            25,
            0,
            CancellationToken.None);

        Assert.Equal(5, commandCounter.Count);
        Assert.Equal(10100m, result.AccrualTotal);
        Assert.Equal(4000m, result.IncomeTotal);
        Assert.Equal(401, result.RowCount);
        Assert.Equal(25, result.Rows.Count);
        Assert.All(result.Rows, row => Assert.Equal(fixtures.FirstGarage.Id, row.GarageId));
    }

    [Fact]
    public async Task ExpenseAccrualQuery_LoadsTotalsAndPageInTwoSelects()
    {
        var commandCounter = new SelectCommandCounter();
        await using var database = await TestDatabase.CreateAsync(commandCounter);
        var fixtures = await database.SeedAsync();
        database.Context.SupplierAccruals.Add(new SupplierAccrual
        {
            SupplierId = fixtures.Supplier.Id,
            ExpenseTypeId = fixtures.ExpenseType.Id,
            AccountingMonth = new DateOnly(2026, 6, 1),
            Amount = 275m,
            Source = "manual"
        });
        await database.Context.SaveChangesAsync();
        commandCounter.Reset();

        var result = await new EfExpenseReportQuery(database.Context).GetRowsAsync(
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 30),
            "accruals",
            new HashSet<Guid> { fixtures.Supplier.Id },
            new HashSet<Guid> { fixtures.ExpenseType.Id },
            null,
            25,
            0,
            CancellationToken.None);

        Assert.Equal(275m, result.AccrualTotal);
        Assert.Equal(1, result.RowCount);
        Assert.Single(result.Rows);
        Assert.Equal(2, commandCounter.Count);
    }

    [Fact]
    public async Task ExpenseAllRowsQuery_LoadsSupplierAndHistoricalStaffSectionsInEightBoundedSelects()
    {
        var commandCounter = new SelectCommandCounter();
        await using var database = await TestDatabase.CreateAsync(commandCounter);
        var fixtures = await database.SeedAsync();
        fixtures.Supplier.StartingBalance = 100m;
        fixtures.Supplier.CreatedAtUtc = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
        for (var index = 0; index < 200; index++)
        {
            database.Context.SupplierAccruals.Add(new SupplierAccrual
            {
                SupplierId = fixtures.Supplier.Id,
                ExpenseTypeId = fixtures.ExpenseType.Id,
                AccountingMonth = new DateOnly(2026, 6, 1),
                Amount = 50m,
                Source = "performance-test",
                DocumentNumber = $"INV-PERF-{index:000}"
            });
            database.Context.FinancialOperations.Add(new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Expense,
                OperationDate = new DateOnly(2026, 6, 15),
                AccountingMonth = new DateOnly(2026, 6, 1),
                Amount = 20m,
                DocumentNumber = $"RKO-PERF-{index:000}",
                SupplierId = fixtures.Supplier.Id,
                ExpenseTypeId = fixtures.ExpenseType.Id
            });
        }

        await database.Context.SaveChangesAsync();
        commandCounter.Reset();

        var result = await new EfExpenseReportQuery(database.Context).GetRowsAsync(
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 30),
            "all",
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            null,
            25,
            0,
            CancellationToken.None);

        Assert.Equal(8, commandCounter.Count);
        Assert.Equal(10100m, result.AccrualTotal);
        Assert.Equal(4000m, result.ExpenseTotal);
        Assert.Equal(2, result.RowCount);
        Assert.Equal(2, result.Rows.Count);
        Assert.All(result.Rows, row => Assert.Equal(fixtures.Supplier.Id, row.SupplierId));
    }

    [Fact]
    public async Task ExpenseQuery_WithStaffSelection_ReturnsOnlyStaffAccrualAndPaymentOnSqlite()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var department = new StaffDepartment { Name = "Отдел отчета" };
        var staff = new StaffMember
        {
            FullName = "Сотрудник отчета",
            Rate = 300m,
            Department = department,
            CreatedAtUtc = new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero)
        };
        var salaryType = new ExpenseType { Name = "Зарплата", Code = "salary", IsSystem = true };
        database.Context.AddRange(department, staff, salaryType);
        database.Context.FinancialOperations.Add(new FinancialOperation
        {
            OperationKind = FinancialOperationKinds.Expense,
            OperationDate = new DateOnly(2026, 6, 15),
            AccountingMonth = new DateOnly(2026, 6, 1),
            Amount = 125m,
            StaffMember = staff,
            ExpenseType = salaryType
        });
        database.Context.FinancialOperations.Add(new FinancialOperation
        {
            OperationKind = FinancialOperationKinds.Expense,
            OperationDate = new DateOnly(2026, 6, 16),
            AccountingMonth = new DateOnly(2026, 6, 1),
            Amount = 999m,
            Supplier = fixtures.Supplier,
            ExpenseType = fixtures.ExpenseType
        });
        database.Context.StaffSalaryAdjustments.AddRange(
            new StaffSalaryAdjustment
            {
                StaffMember = staff,
                AccountingMonth = new DateOnly(2026, 6, 1),
                AdjustmentType = StaffSalaryAdjustmentTypes.Bonus,
                Amount = 70m,
                Reason = "Премия"
            },
            new StaffSalaryAdjustment
            {
                StaffMember = staff,
                AccountingMonth = new DateOnly(2026, 6, 1),
                AdjustmentType = StaffSalaryAdjustmentTypes.Penalty,
                Amount = 20m,
                Reason = "Штраф"
            });
        await database.Context.SaveChangesAsync();

        var result = await new EfExpenseReportQuery(database.Context).GetRowsAsync(
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 30),
            "all",
            new HashSet<Guid>(),
            new HashSet<Guid> { staff.Id },
            new HashSet<Guid> { salaryType.Id },
            null,
            25,
            0,
            new ReportSort("date", false),
            CancellationToken.None);

        Assert.Equal(1, result.RowCount);
        Assert.Equal(350m, result.AccrualTotal);
        Assert.Equal(125m, result.ExpenseTotal);
        var combinedRow = Assert.Single(result.Rows);
        Assert.Equal("all", combinedRow.RowType);
        Assert.Equal(350m, combinedRow.AccrualAmount);
        Assert.Equal(125m, combinedRow.ExpenseAmount);
        Assert.Equal(225m, combinedRow.Difference);
        Assert.Equal("Оклад с учетом премий и штрафов", combinedRow.Comment);
        Assert.All(result.Rows, row =>
        {
            Assert.Equal("staff", row.CounterpartyKind);
            Assert.Equal(staff.Id, row.StaffMemberId);
        });
    }

    [Fact]
    public async Task ExpenseQuery_UsesSalaryAccrualDayAndBusinessTimeZoneWhileKeepingAdjustments()
    {
        await using var database = await TestDatabase.CreateAsync();
        var department = new StaffDepartment { Name = "Отдел Петрова" };
        var staff = new StaffMember
        {
            FullName = "Петров Петр Петрович",
            Rate = 300m,
            Department = department,
            CreatedAtUtc = new DateTimeOffset(2026, 8, 31, 18, 30, 0, TimeSpan.Zero)
        };
        var salaryType = new ExpenseType { Name = "Зарплата", Code = "salary", IsSystem = true };
        database.Context.AddRange(department, staff, salaryType);
        database.Context.ApplicationSettings.Add(new GarageBalance.Api.Domain.Settings.ApplicationSetting
        {
            Key = ApplicationSettingsService.SalaryAccrualDayKey,
            IntegerValue = 15
        });
        database.Context.StaffSalaryAdjustments.AddRange(
            new StaffSalaryAdjustment
            {
                StaffMember = staff,
                AccountingMonth = new DateOnly(2026, 9, 1),
                AdjustmentType = StaffSalaryAdjustmentTypes.Bonus,
                Amount = 50m,
                Reason = "Премия"
            },
            new StaffSalaryAdjustment
            {
                StaffMember = staff,
                AccountingMonth = new DateOnly(2026, 9, 1),
                AdjustmentType = StaffSalaryAdjustmentTypes.Penalty,
                Amount = 20m,
                Reason = "Штраф"
            });
        await database.Context.SaveChangesAsync();

        var beforeAccrualDay = await new EfExpenseReportQuery(
                database.Context,
                new TestBusinessDateProvider(new DateOnly(2026, 9, 2), "Asia/Novosibirsk"))
            .GetRowsAsync(
                new DateOnly(2026, 8, 1),
                new DateOnly(2026, 9, 30),
                "accruals",
                new HashSet<Guid>(),
                new HashSet<Guid> { staff.Id },
                new HashSet<Guid> { salaryType.Id },
                null,
                25,
                0,
                new ReportSort("date", false),
                CancellationToken.None);

        var beforeRow = Assert.Single(beforeAccrualDay.Rows);
        Assert.Equal(new DateOnly(2026, 9, 1), beforeRow.AccountingMonth);
        Assert.Equal(30m, beforeAccrualDay.AccrualTotal);
        Assert.Equal(30m, beforeRow.AccrualAmount);
        Assert.Equal("Оклад с учетом премий и штрафов", beforeRow.Comment);

        var afterAccrualDay = await new EfExpenseReportQuery(
                database.Context,
                new TestBusinessDateProvider(new DateOnly(2026, 9, 15), "Asia/Novosibirsk"))
            .GetRowsAsync(
                new DateOnly(2026, 8, 1),
                new DateOnly(2026, 9, 30),
                "accruals",
                new HashSet<Guid>(),
                new HashSet<Guid> { staff.Id },
                new HashSet<Guid> { salaryType.Id },
                null,
                25,
                0,
                new ReportSort("date", false),
                CancellationToken.None);

        var afterRow = Assert.Single(afterAccrualDay.Rows);
        Assert.Equal(new DateOnly(2026, 9, 1), afterRow.AccountingMonth);
        Assert.Equal(330m, afterAccrualDay.AccrualTotal);
        Assert.Equal(330m, afterRow.AccrualAmount);
    }

    [Fact]
    public async Task ExpenseQuery_UsesHistoricalSalaryRatesAndSkipsArchivedEmploymentGap()
    {
        await using var database = await TestDatabase.CreateAsync();
        var department = new StaffDepartment { Name = "Отдел исторических ставок" };
        var staff = new StaffMember
        {
            FullName = "Петров Петр Петрович",
            Rate = 200m,
            Department = department,
            CreatedAtUtc = new DateTimeOffset(2026, 1, 10, 8, 0, 0, TimeSpan.Zero)
        };
        var salaryType = new ExpenseType { Name = "Зарплата", Code = "salary", IsSystem = true };
        database.Context.AddRange(
            department,
            staff,
            salaryType,
            new StaffSalaryRatePeriod { StaffMember = staff, EffectiveFrom = new DateOnly(2026, 1, 1), Rate = 100m },
            new StaffSalaryRatePeriod { StaffMember = staff, EffectiveFrom = new DateOnly(2026, 3, 1), Rate = 200m },
            new StaffEmploymentPeriod { StaffMember = staff, EffectiveFrom = new DateOnly(2026, 1, 1), EffectiveTo = new DateOnly(2026, 2, 1) },
            new StaffEmploymentPeriod { StaffMember = staff, EffectiveFrom = new DateOnly(2026, 4, 1) });
        await database.Context.SaveChangesAsync();

        var result = await new EfExpenseReportQuery(
                database.Context,
                new TestBusinessDateProvider(new DateOnly(2026, 6, 1)))
            .GetRowsAsync(
                new DateOnly(2026, 1, 1),
                new DateOnly(2026, 5, 31),
                "accruals",
                new HashSet<Guid>(),
                new HashSet<Guid> { staff.Id },
                new HashSet<Guid> { salaryType.Id },
                null,
                25,
                0,
                new ReportSort("date", false),
                CancellationToken.None);

        Assert.Equal(600m, result.AccrualTotal);
        Assert.Equal(
            [
                new DateOnly(2026, 1, 1),
                new DateOnly(2026, 2, 1),
                new DateOnly(2026, 4, 1),
                new DateOnly(2026, 5, 1)
            ],
            result.Rows.Select(row => row.AccountingMonth).ToArray());
        Assert.Equal([100m, 100m, 200m, 200m], result.Rows.Select(row => row.AccrualAmount).ToArray());
    }

    [Fact]
    public async Task GetFundChangeReportAsync_ReturnsPagedFundOperationsAndWritesAudit()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = CreateService(database.Context);
        var actorUserId = Guid.NewGuid();
        var operatorUser = new AppUser
        {
            Id = actorUserId,
            Email = "funds@example.test",
            NormalizedEmail = "FUNDS@EXAMPLE.TEST",
            DisplayName = "Администратор ГСК",
            PasswordHash = "hash"
        };
        var fund = new Fund { Name = "Электроэнергия", NormalizedName = "ЭЛЕКТРОЭНЕРГИЯ", SortOrder = 10 };
        database.Context.Users.Add(operatorUser);
        database.Context.Funds.Add(fund);
        database.Context.FundOperations.AddRange(
            new FundOperation
            {
                Fund = fund,
                OperationKind = FundOperationKinds.Deposit,
                Amount = 1500m,
                BalanceBefore = 0m,
                BalanceAfter = 1500m,
                Reason = "Распределение средств",
                ActorUserId = actorUserId,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 10, 9, 0, 0, TimeSpan.Zero)
            },
            new FundOperation
            {
                Fund = fund,
                OperationKind = FundOperationKinds.Deposit,
                Amount = 700m,
                BalanceBefore = 1500m,
                BalanceAfter = 2200m,
                Reason = "Canceled fund operation",
                ActorUserId = actorUserId,
                IsCanceled = true,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 10, 10, 0, 0, TimeSpan.Zero)
            },
            new FundOperation
            {
                Fund = fund,
                OperationKind = FundOperationKinds.Withdraw,
                Amount = 300m,
                BalanceBefore = 1500m,
                BalanceAfter = 1200m,
                Reason = "Оплата счета",
                ActorUserId = actorUserId,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 11, 9, 0, 0, TimeSpan.Zero)
            },
            new FundOperation
            {
                Fund = fund,
                OperationKind = FundOperationKinds.Deposit,
                Amount = 500m,
                BalanceBefore = 1200m,
                BalanceAfter = 1700m,
                Reason = "Вне периода",
                ActorUserId = actorUserId,
                CreatedAtUtc = new DateTimeOffset(2026, 7, 1, 9, 0, 0, TimeSpan.Zero)
            });
        await database.Context.SaveChangesAsync();

        var result = await service.GetFundChangeReportAsync(
            new FundChangeReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), "электро", Limit: 1, Offset: 1, ActorUserId: actorUserId),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(1500m, result.Value!.DepositTotal);
        Assert.Equal(300m, result.Value.WithdrawalTotal);
        Assert.Equal(2, result.Value.RowCount);
        Assert.Equal(1, result.Value.Offset);
        Assert.Equal(1, result.Value.Limit);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal(FundOperationKinds.Deposit, row.ChangeKind);
        Assert.Equal("Пополнение", row.ChangeName);
        Assert.Equal(1500m, row.BalanceAfter);
        Assert.Equal("Администратор ГСК", row.ActorDisplayName);
        Assert.DoesNotContain(result.Value.Rows, row => row.Reason == "Canceled fund operation");
        Assert.Contains(database.Context.AuditEvents, auditEvent =>
            auditEvent.Action == "reports.fund_changes_generated" &&
            auditEvent.EntityId == "fund_changes" &&
            auditEvent.ActorUserId == actorUserId);
    }

    [Fact]
    public async Task FundChanges_ManualFilterWorksWithSqlite()
    {
        await using var database = await TestDatabase.CreateAsync();
        await AssertManualFundChangesAsync(database.Context);
    }

    [PostgreSqlFact]
    public async Task FundChanges_ManualFilterWorksWithPostgreSql()
    {
        await using var database = await PostgreSqlTestDatabase.CreateAsync();
        await using var context = database.CreateContext();
        await AssertManualFundChangesAsync(context);
    }

    private static async Task AssertManualFundChangesAsync(GarageBalanceDbContext context)
    {
        var fund = new Fund { Name = "Тест ручных операций", NormalizedName = "ТЕСТ РУЧНЫХ ОПЕРАЦИЙ" };
        var timestamp = new DateTimeOffset(2046, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var manual = new FundOperation
        {
            Fund = fund,
            Amount = 123m,
            OperationKind = FundOperationKinds.Deposit,
            CreatedAtUtc = timestamp,
            Reason = "Ручное пополнение"
        };
        var automatic = new FundOperation
        {
            Fund = fund,
            Amount = 80m,
            OperationKind = FundOperationKinds.Withdraw,
            CreatedAtUtc = timestamp,
            Reason = "Корректировка остатка счёта"
        };
        context.AddRange(manual, automatic, new GarageBalance.Api.Domain.Audit.AuditEvent
        {
            Action = "fund.operation_deposited",
            EntityType = "fund_operation",
            EntityId = manual.Id.ToString(),
            Summary = "Пополнение из формы «Фонды»"
        });
        await context.SaveChangesAsync();
        var service = CreateService(context);
        var result = await service.GetFundChangeReportAsync(
            new FundChangeReportRequest(new DateOnly(2046, 6, 1), new DateOnly(2046, 6, 30), null,
                FundIds: [fund.Id], ManualOnly: true), CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(manual.Id, Assert.Single(result.Value!.Rows).OperationId);
        Assert.Equal(123m, result.Value.DepositTotal);
        Assert.Equal(0m, result.Value.WithdrawalTotal);
        Assert.Equal(1, result.Value.RowCount);
    }

    [Fact]
    public async Task FundChangeQuery_LoadsPagedRowsAndActorsInOneSqliteSelect()
    {
        var commandCounter = new SelectCommandCounter();
        await using var database = await TestDatabase.CreateAsync(commandCounter);
        var actor = new AppUser
        {
            Email = "fund-query@example.test",
            NormalizedEmail = "FUND-QUERY@EXAMPLE.TEST",
            DisplayName = "Fund operator",
            PasswordHash = "hash"
        };
        var fund = new Fund { Name = "Reserve fund", NormalizedName = "RESERVE FUND", SortOrder = 10 };
        database.Context.Users.Add(actor);
        database.Context.Funds.Add(fund);
        var createdAt = new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
        database.Context.FundOperations.AddRange(Enumerable.Range(0, 200).Select(index => new FundOperation
        {
            Fund = fund,
            OperationKind = index % 2 == 0 ? FundOperationKinds.Deposit : FundOperationKinds.Withdraw,
            Amount = 10m,
            BalanceBefore = index * 10m,
            BalanceAfter = (index + 1) * 10m,
            Reason = $"Operation {index}",
            ActorUserId = index == 0 ? null : actor.Id,
            CreatedAtUtc = createdAt.AddMinutes(index)
        }));
        await database.Context.SaveChangesAsync();

        commandCounter.Reset();
        var result = await new EfFundChangeReportQuery(database.Context).GetFundChangesAsync(
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 30),
            null,
            0,
            25,
            CancellationToken.None);

        Assert.Equal(1, commandCounter.Count);
        Assert.Equal(200, result.RowCount);
        Assert.Equal(1000m, result.DepositTotal);
        Assert.Equal(1000m, result.WithdrawalTotal);
        Assert.Equal(25, result.Rows.Count);
        var rowWithoutActor = result.Rows[0];
        Assert.Null(rowWithoutActor.ActorUserId);
        Assert.Null(rowWithoutActor.ActorDisplayName);
        Assert.All(result.Rows.Skip(1), row =>
        {
            Assert.Equal(fund.Id, row.FundId);
            Assert.Equal(fund.Name, row.FundName);
            Assert.Equal(actor.Id, row.ActorUserId);
            Assert.Equal(actor.DisplayName, row.ActorDisplayName);
        });
    }

    [Fact]
    public async Task ExportFundChangeReportXlsxAsync_ReturnsWorkbookWithFilteredRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = CreateService(database.Context);
        var actorUserId = Guid.NewGuid();
        var operatorUser = new AppUser
        {
            Id = actorUserId,
            Email = "funds-export@example.test",
            NormalizedEmail = "FUNDS-EXPORT@EXAMPLE.TEST",
            DisplayName = "Администратор ГСК",
            PasswordHash = "hash"
        };
        var fund = new Fund { Name = "Электроэнергия", NormalizedName = "ЭЛЕКТРОЭНЕРГИЯ", SortOrder = 10 };
        database.Context.Users.Add(operatorUser);
        database.Context.Funds.Add(fund);
        database.Context.FundOperations.AddRange(
            new FundOperation
            {
                Fund = fund,
                OperationKind = FundOperationKinds.Deposit,
                Amount = 1500m,
                BalanceBefore = 0m,
                BalanceAfter = 1500m,
                Reason = "Распределение средств",
                ActorUserId = actorUserId,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 10, 9, 0, 0, TimeSpan.Zero)
            },
            new FundOperation
            {
                Fund = fund,
                OperationKind = FundOperationKinds.Withdraw,
                Amount = 300m,
                BalanceBefore = 1500m,
                BalanceAfter = 1200m,
                Reason = "Оплата счета",
                ActorUserId = actorUserId,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 11, 9, 0, 0, TimeSpan.Zero)
            },
            new FundOperation
            {
                Fund = fund,
                OperationKind = FundOperationKinds.Deposit,
                Amount = 500m,
                BalanceBefore = 1200m,
                BalanceAfter = 1700m,
                Reason = "Вне периода",
                ActorUserId = actorUserId,
                CreatedAtUtc = new DateTimeOffset(2026, 7, 1, 9, 0, 0, TimeSpan.Zero)
            });
        database.Context.FundOperations.Add(new FundOperation
        {
            Fund = new Fund { Name = "Электроэнергия чужого фонда", NormalizedName = "ДРУГОЙ ФОНД", SortOrder = 11 },
            OperationKind = FundOperationKinds.Deposit,
            Amount = 9876m,
            BalanceBefore = 0m,
            BalanceAfter = 9876m,
            Reason = "Исключённая операция",
            CreatedAtUtc = new DateTimeOffset(2026, 6, 10, 9, 0, 0, TimeSpan.Zero)
        });
        await database.Context.SaveChangesAsync();

        var result = await service.ExportFundChangeReportXlsxAsync(
            new FundChangeReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), "электро", ActorUserId: actorUserId, FundIds: [fund.Id]),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("garagebalance-fund-changes-20260601-20260630.xlsx", result.Value!.FileName);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.Value.ContentType);
        AssertWorkbookContains(result.Value.Content, "Изменение фондов");
        AssertWorkbookContains(result.Value.Content, "Изменение, руб.");
        AssertWorkbookContains(result.Value.Content, "Пополнение");
        AssertWorkbookContains(result.Value.Content, "Изъятие");
        AssertWorkbookContains(result.Value.Content, "Распределение средств");
        AssertWorkbookContains(result.Value.Content, "10.06.2026");
        AssertWorkbookDoesNotContain(result.Value.Content, "2026-06-10");
        AssertWorkbookDoesNotContain(result.Value.Content, "Вне периода");
        AssertWorkbookDoesNotContain(result.Value.Content, "Исключённая операция");
        Assert.Contains(database.Context.AuditEvents, auditEvent =>
            auditEvent.Action == "reports.fund_changes_exported" &&
            auditEvent.ActorUserId == actorUserId &&
            auditEvent.MetadataJson != null &&
            auditEvent.MetadataJson.Contains("xlsx", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ExportFundChangeReportPdfAsync_ReturnsDocumentWithFilteredRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = CreateService(database.Context);
        var actorUserId = Guid.NewGuid();
        var fund = new Fund { Name = "Электроэнергия", NormalizedName = "ЭЛЕКТРОЭНЕРГИЯ", SortOrder = 10 };
        database.Context.Funds.Add(fund);
        database.Context.FundOperations.Add(new FundOperation
        {
            Fund = fund,
            OperationKind = FundOperationKinds.Deposit,
            Amount = 1500m,
            BalanceBefore = 0m,
            BalanceAfter = 1500m,
            Reason = "Распределение средств",
            ActorUserId = actorUserId,
            CreatedAtUtc = new DateTimeOffset(2026, 6, 10, 9, 0, 0, TimeSpan.Zero)
        });
        database.Context.FundOperations.Add(new FundOperation
        {
            Fund = new Fund { Name = "Электроэнергия чужого фонда", NormalizedName = "ДРУГОЙ ФОНД", SortOrder = 11 },
            OperationKind = FundOperationKinds.Deposit,
            Amount = 9876m,
            BalanceBefore = 0m,
            BalanceAfter = 9876m,
            Reason = "Исключённая операция",
            CreatedAtUtc = new DateTimeOffset(2026, 6, 10, 9, 0, 0, TimeSpan.Zero)
        });
        await database.Context.SaveChangesAsync();

        var result = await service.ExportFundChangeReportPdfAsync(
            new FundChangeReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), "электро", ActorUserId: actorUserId, FundIds: [fund.Id]),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("garagebalance-fund-changes-20260601-20260630.pdf", result.Value!.FileName);
        Assert.Equal("application/pdf", result.Value.ContentType);
        var pdfText = ReadPdfText(result.Value.Content);
        Assert.Contains("Отчёт по изменению фондов", pdfText);
        Assert.Contains("Изменение, руб.", pdfText);
        Assert.Contains("10.06.2026", pdfText);
        Assert.Contains("1 500.00", pdfText);
        Assert.DoesNotContain("Исключённая операция", pdfText);
        Assert.DoesNotContain("9 876.00", pdfText);
        AssertPdfIsLandscape(result.Value.Content);
        Assert.Contains(database.Context.AuditEvents, auditEvent =>
            auditEvent.Action == "reports.fund_changes_exported" &&
            auditEvent.ActorUserId == actorUserId &&
            auditEvent.MetadataJson != null &&
            auditEvent.MetadataJson.Contains("pdf", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task GetCashPaymentReportAsync_ReturnsExpenseRowsAndWritesAudit()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        database.Context.FinancialOperations.Add(CreateCashIncome(fixtures, SeededBankAmount + 2000m));
        await database.Context.SaveChangesAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        var actorUserId = Guid.NewGuid();
        var cashExpense = await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 1), 400m, "RKO-1", "Оплата воды", ExpensePaymentSource: ExpensePaymentSources.Cash), null, CancellationToken.None);
        Assert.True(cashExpense.Succeeded, cashExpense.ErrorMessage);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 13), new DateOnly(2026, 6, 1), 250m, "BANK-EXCLUDED", "Оплата воды через банк", ExpensePaymentSource: ExpensePaymentSources.Bank), null, CancellationToken.None);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 1), 800m, "RKO-2", "Вне периода", ExpensePaymentSource: ExpensePaymentSources.Cash), null, CancellationToken.None);

        var result = await service.GetCashPaymentReportAsync(
            new CashPaymentReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), "вод", 10, ActorUserId: actorUserId),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(400m, result.Value!.Total);
        Assert.Equal(1, result.Value.RowCount);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal(new DateOnly(2026, 6, 12), row.Date);
        Assert.Equal(400m, row.Amount);
        Assert.True(row.HasReceipt);
        Assert.Equal("Вода: Vodokanal", row.Purpose);
        Assert.Contains(database.Context.AuditEvents, auditEvent =>
            auditEvent.Action == "reports.cash_payments_generated" &&
            auditEvent.EntityId == "cash_payments" &&
            auditEvent.ActorUserId == actorUserId);
    }

    [Fact]
    public async Task GetCashPaymentReportAsync_AppliesPageWithoutChangingTotals()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var service = CreateService(database.Context);
        database.Context.FinancialOperations.AddRange(
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Expense,
                OperationDate = new DateOnly(2026, 6, 10),
                AccountingMonth = new DateOnly(2026, 6, 1),
                Amount = 100m,
                ExpensePaymentSource = ExpensePaymentSources.Cash,
                DocumentNumber = "RKO-LIMIT-1",
                SupplierId = fixtures.Supplier.Id,
                ExpenseTypeId = fixtures.ExpenseType.Id
            },
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Expense,
                OperationDate = new DateOnly(2026, 6, 11),
                AccountingMonth = new DateOnly(2026, 6, 1),
                Amount = 200m,
                ExpensePaymentSource = ExpensePaymentSources.Cash,
                DocumentNumber = "RKO-LIMIT-2",
                SupplierId = fixtures.Supplier.Id,
                ExpenseTypeId = fixtures.ExpenseType.Id
            },
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Expense,
                OperationDate = new DateOnly(2026, 6, 12),
                AccountingMonth = new DateOnly(2026, 6, 1),
                Amount = 300m,
                ExpensePaymentSource = ExpensePaymentSources.Cash,
                DocumentNumber = "RKO-LIMIT-3",
                SupplierId = fixtures.Supplier.Id,
                ExpenseTypeId = fixtures.ExpenseType.Id
            });
        await database.Context.SaveChangesAsync();

        var result = await service.GetCashPaymentReportAsync(
            new CashPaymentReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), Search: null, Limit: 1, Offset: 1),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(600m, result.Value!.Total);
        Assert.Equal(3, result.Value.RowCount);
        Assert.Equal(1, result.Value.Offset);
        Assert.Equal(1, result.Value.Limit);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal("RKO-LIMIT-2", row.DocumentNumber);
    }

    [Fact]
    public async Task GetBankDepositReportAsync_ReturnsDepositRowsAndWritesAudit()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = CreateService(database.Context);
        var actorUserId = Guid.NewGuid();
        var fund = new Fund { Name = "Прочее", NormalizedName = "ПРОЧЕЕ", SortOrder = 10 };
        database.Context.Funds.Add(fund);
        database.Context.CashBankTransfers.AddRange(
            new CashBankTransfer
            {
                TransferDate = new DateOnly(2026, 6, 15),
                Amount = 3000m,
                Comment = "Сдача наличных в банк",
                ActorUserId = actorUserId,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 15, 9, 0, 0, TimeSpan.Zero)
            },
            new CashBankTransfer
            {
                TransferDate = new DateOnly(2026, 6, 15),
                Amount = 900m,
                Comment = "Canceled bank deposit",
                ActorUserId = actorUserId,
                IsCanceled = true,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero)
            });
        database.Context.FundOperations.AddRange(
            new FundOperation
            {
                Fund = fund,
                OperationKind = FundOperationKinds.Withdraw,
                Amount = 1000m,
                BalanceBefore = 3000m,
                BalanceAfter = 2000m,
                Reason = "Не сдача",
                ActorUserId = actorUserId,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 16, 9, 0, 0, TimeSpan.Zero)
            },
            new FundOperation
            {
                Fund = fund,
                OperationKind = FundOperationKinds.Deposit,
                Amount = 500m,
                BalanceBefore = 2000m,
                BalanceAfter = 2500m,
                Reason = "Обычное распределение фонда",
                ActorUserId = actorUserId,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 17, 9, 0, 0, TimeSpan.Zero)
            });
        await database.Context.SaveChangesAsync();

        var result = await service.GetBankDepositReportAsync(
            new BankDepositReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), "банк", 10, ActorUserId: actorUserId),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(3000m, result.Value!.Total);
        Assert.Equal(1, result.Value.RowCount);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal(new DateOnly(2026, 6, 15), row.Date);
        Assert.Equal("Сдача наличных в банк", row.Comment);
        Assert.DoesNotContain(result.Value.Rows, item => item.Comment == "Canceled bank deposit");
        Assert.DoesNotContain(result.Value.Rows, item => item.Comment == "Обычное распределение фонда");
        Assert.Contains(database.Context.AuditEvents, auditEvent =>
            auditEvent.Action == "reports.bank_deposits_generated" &&
            auditEvent.EntityId == "bank_deposits" &&
            auditEvent.ActorUserId == actorUserId);
    }

    [Fact]
    public async Task GetBankDepositReportAsync_AppliesPageWithoutChangingTotals()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = CreateService(database.Context);
        var fund = new Fund { Name = "Банк", NormalizedName = "БАНК", SortOrder = 10 };
        database.Context.Funds.Add(fund);
        database.Context.CashBankTransfers.AddRange(
            new CashBankTransfer
            {
                TransferDate = new DateOnly(2026, 6, 10),
                Amount = 100m,
                Comment = "Сдача 1",
                CreatedAtUtc = new DateTimeOffset(2026, 6, 10, 9, 0, 0, TimeSpan.Zero)
            },
            new CashBankTransfer
            {
                TransferDate = new DateOnly(2026, 6, 11),
                Amount = 200m,
                Comment = "Сдача 2",
                CreatedAtUtc = new DateTimeOffset(2026, 6, 11, 9, 0, 0, TimeSpan.Zero)
            },
            new CashBankTransfer
            {
                TransferDate = new DateOnly(2026, 6, 12),
                Amount = 300m,
                Comment = "Сдача 3",
                CreatedAtUtc = new DateTimeOffset(2026, 6, 12, 9, 0, 0, TimeSpan.Zero)
            });
        await database.Context.SaveChangesAsync();

        var result = await service.GetBankDepositReportAsync(
            new BankDepositReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), Search: null, Limit: 1, Offset: 1),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(600m, result.Value!.Total);
        Assert.Equal(3, result.Value.RowCount);
        Assert.Equal(1, result.Value.Offset);
        Assert.Equal(1, result.Value.Limit);
        var row = Assert.Single(result.Value.Rows);
        Assert.Equal(new DateOnly(2026, 6, 11), row.Date);
        Assert.Equal("Сдача 2", row.Comment);
    }

    [Fact]
    public async Task GetFeeReportAsync_ExcludesOrdinaryReceiptsWhenThereAreNoCampaigns()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var month = new DateOnly(2026, 6, 1);
        Assert.True((await finance.CreateIncomeAsync(
            new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, month, month, 200m, null, null),
            null,
            CancellationToken.None)).Succeeded);

        var result = await CreateService(database.Context).GetFeeReportAsync(new FeeReportRequest(null), CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Empty(result.Value!.SummaryRows);
        Assert.Empty(result.Value.GarageRows);
        Assert.Equal(0m, result.Value.CollectedTotal);
    }

    [Fact]
    public async Task GetFeeReportAsync_ReturnsSummaryDebtorsAndWritesAudit()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        var actorUserId = Guid.NewGuid();
        var firstAccrual = await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 500m, "manual", "Сбор"), null, CancellationToken.None);
        var secondAccrual = await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.SecondGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 500m, "manual", "Сбор"), null, CancellationToken.None);
        var payment = await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 200m, "PKO-1", "Частичная оплата"), null, CancellationToken.None);
        Assert.True(firstAccrual.Succeeded, firstAccrual.ErrorMessage);
        Assert.True(secondAccrual.Succeeded, secondAccrual.ErrorMessage);
        Assert.True(payment.Succeeded, payment.ErrorMessage);
        await LinkFeeTestAccrualsAsync(database.Context, fixtures.IncomeType, 1000m);

        var result = await service.GetFeeReportAsync(
            new FeeReportRequest("член", 10, actorUserId),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("член", result.Value!.Variation);
        Assert.Equal(1000m, result.Value.AccruedTotal);
        Assert.Equal(200m, result.Value.CollectedTotal);
        Assert.Equal(800m, result.Value.DebtTotal);
        var summary = Assert.Single(result.Value.SummaryRows);
        Assert.Equal("Членский взнос", summary.Name);
        Assert.Equal("Членский взнос", summary.Goal);
        Assert.Equal(2, result.Value.GarageRows.Count);
        Assert.Contains(result.Value.GarageRows, row => row.GarageNumber == "12" && row.Accrued == 500m && row.Paid == 200m && row.Debt == 300m);
        Assert.Contains(result.Value.GarageRows, row => row.GarageNumber == "21" && row.Accrued == 500m && row.Paid == 0m && row.Debt == 500m);
        Assert.Equal(2, result.Value.DebtorRows.Count);
        Assert.Contains(result.Value.DebtorRows, row => row.GarageNumber == "12" && row.Paid == 200m && row.Debt == 300m);
        Assert.Contains(result.Value.DebtorRows, row => row.GarageNumber == "21" && row.Paid == 0m && row.Debt == 500m);
        Assert.Contains(database.Context.AuditEvents, auditEvent =>
            auditEvent.Action == "reports.fees_generated" &&
            auditEvent.EntityId == "fees" &&
            auditEvent.ActorUserId == actorUserId);
    }

    [Fact]
    public async Task FeeReportQuery_LoadsAccrualsPaymentsAndGarageIdentitiesInOneSelect()
    {
        var commandCounter = new SelectCommandCounter();
        await using var database = await TestDatabase.CreateAsync(commandCounter);
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        Assert.True((await finance.CreateAccrualAsync(
            new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 500m, "manual", "Сбор"),
            null,
            CancellationToken.None)).Succeeded);
        Assert.True((await finance.CreateIncomeAsync(
            new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 200m, "PKO-1", "Частичная оплата"),
            null,
            CancellationToken.None)).Succeeded);
        database.Context.FinancialOperations.Add(new FinancialOperation
        {
            OperationKind = FinancialOperationKinds.Income,
            OperationDate = new DateOnly(2026, 6, 10),
            AccountingMonth = new DateOnly(2026, 6, 1),
            Amount = 25m,
            IncomeTypeId = fixtures.IncomeType.Id,
            DocumentNumber = "PKO-WITHOUT-GARAGE"
        });
        await database.Context.SaveChangesAsync();

        var query = new EfFeeReportQuery(database.Context);
        commandCounter.Reset();
        var sameGarageData = await query.GetFeeDataAsync([fixtures.IncomeType.Id], CancellationToken.None);

        Assert.Equal(1, commandCounter.Count);
        Assert.Equal(500m, sameGarageData.AccrualTotals[fixtures.IncomeType.Id]);
        Assert.Equal(225m, sameGarageData.CollectedTotals[fixtures.IncomeType.Id]);
        Assert.Single(sameGarageData.PaymentsByGarage);
        Assert.Equal(fixtures.FirstGarage.Number, sameGarageData.GaragesById[fixtures.FirstGarage.Id].GarageNumber);

        Assert.True((await finance.CreateIncomeAsync(
            new CreateIncomeOperationRequest(fixtures.SecondGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 11), new DateOnly(2026, 6, 1), 75m, "PKO-2", "Оплата без начисления"),
            null,
            CancellationToken.None)).Succeeded);
        commandCounter.Reset();
        var paymentOnlyGarageData = await query.GetFeeDataAsync([fixtures.IncomeType.Id], CancellationToken.None);

        Assert.Equal(1, commandCounter.Count);
        Assert.Equal(500m, paymentOnlyGarageData.AccrualTotals[fixtures.IncomeType.Id]);
        Assert.Equal(300m, paymentOnlyGarageData.CollectedTotals[fixtures.IncomeType.Id]);
        Assert.Equal(fixtures.SecondGarage.Number, paymentOnlyGarageData.GaragesById[fixtures.SecondGarage.Id].GarageNumber);
    }

    [Fact]
    public async Task FeeReportQuery_ReturnsEmptyDataInOneSelect()
    {
        var commandCounter = new SelectCommandCounter();
        await using var database = await TestDatabase.CreateAsync(commandCounter);
        var query = new EfFeeReportQuery(database.Context);
        commandCounter.Reset();

        var result = await query.GetFeeDataAsync([Guid.NewGuid()], CancellationToken.None);

        Assert.Equal(1, commandCounter.Count);
        Assert.Empty(result.AccrualTotals);
        Assert.Empty(result.CollectedTotals);
        Assert.Empty(result.AccrualsByGarage);
        Assert.Empty(result.PaymentsByGarage);
        Assert.Empty(result.GaragesById);
    }

    [Fact]
    public async Task FeeReportQuery_PropagatesCancellation()
    {
        await using var database = await TestDatabase.CreateAsync();
        var query = new EfFeeReportQuery(database.Context);
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            query.GetFeeDataAsync([Guid.NewGuid()], cancellationSource.Token));
    }

    [Fact]
    public async Task GetFeeReportAsync_UsesFeeCampaignGoalAndTargetAmountWhenCampaignExists()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        var campaign = new FeeCampaign
        {
            Name = "Сбор на ворота",
            IncomeTypeId = fixtures.IncomeType.Id,
            IncomeType = fixtures.IncomeType,
            Goal = "Замена ворот",
            ContributionAmount = 500m,
            TargetAmount = 33500m,
            StartsOn = new DateOnly(2026, 5, 1),
            AppliesToAllGarages = true,
            OverdueGraceDays = 30
        };
        var accrual = new Accrual
        {
            GarageId = fixtures.FirstGarage.Id,
            Garage = fixtures.FirstGarage,
            IncomeTypeId = fixtures.IncomeType.Id,
            IncomeType = fixtures.IncomeType,
            FeeCampaignId = campaign.Id,
            FeeCampaign = campaign,
            AccountingMonth = new DateOnly(2026, 6, 1),
            DueDate = new DateOnly(2026, 6, 30),
            OverdueFromDate = new DateOnly(2026, 7, 31),
            Amount = 500m,
            Source = AccrualSources.FeeCampaign
        };
        database.Context.AddRange(campaign, accrual);
        await database.Context.SaveChangesAsync();
        Assert.True((await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 200m, "PKO-1", "Частичная оплата"), null, CancellationToken.None)).Succeeded);

        var result = await service.GetFeeReportAsync(
            new FeeReportRequest("ворота", 10),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(33500m, result.Value!.AccruedTotal);
        Assert.Equal(200m, result.Value.CollectedTotal);
        var summary = Assert.Single(result.Value.SummaryRows);
        Assert.Equal("Сбор на ворота", summary.Name);
        Assert.Equal("Замена ворот", summary.Goal);
        Assert.Equal(33500m, summary.FeeAmount);
        var garageRow = Assert.Single(result.Value.GarageRows);
        Assert.Equal("Сбор на ворота", garageRow.FeeName);
        Assert.Equal(500m, garageRow.Accrued);
        Assert.Equal(200m, garageRow.Paid);
        Assert.Equal(300m, garageRow.Debt);
    }

    [Fact]
    public async Task GetFeeReportAsync_IncludesNewActiveCampaignBeforeAccrualsExist()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var campaign = new FeeCampaign
        {
            Name = "Сбор на камеры",
            IncomeTypeId = fixtures.IncomeType.Id,
            IncomeType = fixtures.IncomeType,
            Goal = "Установка камер",
            ContributionAmount = 500m,
            TargetAmount = 0m,
            StartsOn = new DateOnly(2026, 7, 1),
            AppliesToAllGarages = true,
            OverdueGraceDays = 30
        };
        var secondCampaign = new FeeCampaign
        {
            Name = "Сбор на освещение",
            IncomeTypeId = fixtures.IncomeType.Id,
            IncomeType = fixtures.IncomeType,
            Goal = "Освещение территории",
            ContributionAmount = 300m,
            TargetAmount = 0m,
            StartsOn = new DateOnly(2026, 7, 1),
            AppliesToAllGarages = true,
            OverdueGraceDays = 30
        };
        database.Context.AddRange(campaign, secondCampaign);
        await database.Context.SaveChangesAsync();

        var service = CreateService(database.Context);
        var limitedResult = await service.GetFeeReportAsync(
            new FeeReportRequest(null, 1),
            CancellationToken.None);
        var result = await service.GetFeeReportAsync(
            new FeeReportRequest(null, 10),
            CancellationToken.None);

        Assert.True(limitedResult.Succeeded);
        Assert.Equal(2, limitedResult.Value!.SummaryRows.Count);
        Assert.Empty(limitedResult.Value.GarageRows);
        Assert.Equal(2, limitedResult.Value.RowCount);
        Assert.True(result.Succeeded);
        Assert.Equal("Все сборы", result.Value!.Variation);
        Assert.Equal(2, result.Value.RowCount);
        Assert.Equal(2, result.Value.SummaryRows.Count);
        var summary = Assert.Single(result.Value.SummaryRows, row => row.IncomeTypeId == campaign.Id);
        Assert.Equal(campaign.Id, summary.IncomeTypeId);
        Assert.Equal("Сбор на камеры", summary.Name);
        Assert.Equal("Установка камер", summary.Goal);
        Assert.Equal(0m, summary.FeeAmount);
        Assert.Equal(0m, summary.Collected);
        Assert.Empty(result.Value.GarageRows);
        Assert.Empty(result.Value.DebtorRows);
    }

    [Fact]
    public async Task GetFeeReportAsync_SeparatesCampaignsSharingOtherIncomeDestination()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var firstCampaign = new FeeCampaign
        {
            Name = "Сбор на ворота",
            IncomeTypeId = fixtures.IncomeType.Id,
            IncomeType = fixtures.IncomeType,
            ContributionAmount = 500m,
            TargetAmount = 5000m,
            StartsOn = new DateOnly(2026, 1, 1),
            AppliesToAllGarages = true,
            OverdueGraceDays = 30
        };
        var secondCampaign = new FeeCampaign
        {
            Name = "Сбор на камеры",
            IncomeTypeId = fixtures.IncomeType.Id,
            IncomeType = fixtures.IncomeType,
            ContributionAmount = 700m,
            TargetAmount = 7000m,
            StartsOn = new DateOnly(2026, 1, 1),
            AppliesToAllGarages = true,
            OverdueGraceDays = 30
        };
        var firstAccrual = CreateFeeAccrual(firstCampaign, fixtures.FirstGarage, fixtures.IncomeType, 500m);
        var secondAccrual = CreateFeeAccrual(secondCampaign, fixtures.FirstGarage, fixtures.IncomeType, 700m);
        var firstPayment = CreateFeePayment(fixtures.FirstGarage, fixtures.IncomeType, 200m, "FEE-1");
        var secondPayment = CreateFeePayment(fixtures.FirstGarage, fixtures.IncomeType, 300m, "FEE-2");
        database.Context.AddRange(
            firstCampaign,
            secondCampaign,
            firstAccrual,
            secondAccrual,
            firstPayment,
            secondPayment,
            new AccrualPaymentAllocation { Accrual = firstAccrual, FinancialOperation = firstPayment, Amount = 200m },
            new AccrualPaymentAllocation { Accrual = secondAccrual, FinancialOperation = secondPayment, Amount = 300m });
        await database.Context.SaveChangesAsync();

        var result = await CreateService(database.Context).GetFeeReportAsync(
            new FeeReportRequest(null, 10),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(2, result.Value!.SummaryRows.Count);
        Assert.Equal(2, result.Value.GarageRows.Count);
        Assert.Contains(result.Value.SummaryRows, row => row.IncomeTypeId == firstCampaign.Id && row.Name == firstCampaign.Name && row.Collected == 200m);
        Assert.Contains(result.Value.SummaryRows, row => row.IncomeTypeId == secondCampaign.Id && row.Name == secondCampaign.Name && row.Collected == 300m);
        Assert.Contains(result.Value.GarageRows, row => row.IncomeTypeId == firstCampaign.Id && row.Paid == 200m && row.Debt == 300m);
        Assert.Contains(result.Value.GarageRows, row => row.IncomeTypeId == secondCampaign.Id && row.Paid == 300m && row.Debt == 400m);
    }

    [Fact]
    public async Task GetFeeReportAsync_FiltersSeveralSelectedCampaignsById()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var firstCampaign = new FeeCampaign
        {
            Name = "Сбор на ворота",
            IncomeTypeId = fixtures.IncomeType.Id,
            IncomeType = fixtures.IncomeType,
            Goal = "Ворота",
            ContributionAmount = 500m,
            TargetAmount = 5000m,
            StartsOn = new DateOnly(2026, 1, 1),
            AppliesToAllGarages = true,
            OverdueGraceDays = 30
        };
        var secondCampaign = new FeeCampaign
        {
            Name = "Сбор на камеры",
            IncomeTypeId = fixtures.IncomeType.Id,
            IncomeType = fixtures.IncomeType,
            Goal = "Камеры",
            ContributionAmount = 700m,
            TargetAmount = 7000m,
            StartsOn = new DateOnly(2026, 1, 1),
            AppliesToAllGarages = true,
            OverdueGraceDays = 30
        };
        var excludedCampaign = new FeeCampaign
        {
            Name = "Сбор на освещение",
            IncomeTypeId = fixtures.IncomeType.Id,
            IncomeType = fixtures.IncomeType,
            Goal = "Освещение",
            ContributionAmount = 300m,
            TargetAmount = 3000m,
            StartsOn = new DateOnly(2026, 1, 1),
            AppliesToAllGarages = true,
            OverdueGraceDays = 30
        };
        database.Context.AddRange(
            firstCampaign,
            secondCampaign,
            excludedCampaign,
            CreateFeeAccrual(firstCampaign, fixtures.FirstGarage, fixtures.IncomeType, 500m),
            CreateFeeAccrual(secondCampaign, fixtures.FirstGarage, fixtures.IncomeType, 700m),
            CreateFeeAccrual(excludedCampaign, fixtures.FirstGarage, fixtures.IncomeType, 300m));
        await database.Context.SaveChangesAsync();

        var result = await CreateService(database.Context).GetFeeReportAsync(
            new FeeReportRequest(null, 25, FeeEntryIds: [firstCampaign.Id, secondCampaign.Id]),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("Выбрано сборов: 2", result.Value!.Variation);
        Assert.Equal(12000m, result.Value.AccruedTotal);
        Assert.Equal(2, result.Value.SummaryRows.Count);
        Assert.Contains(result.Value.SummaryRows, row => row.IncomeTypeId == firstCampaign.Id);
        Assert.Contains(result.Value.SummaryRows, row => row.IncomeTypeId == secondCampaign.Id);
        Assert.DoesNotContain(result.Value.SummaryRows, row => row.IncomeTypeId == excludedCampaign.Id);
        Assert.DoesNotContain(result.Value.GarageRows, row => row.IncomeTypeId == excludedCampaign.Id);
    }

    private static async Task LinkFeeTestAccrualsAsync(GarageBalanceDbContext context, IncomeType incomeType, decimal target)
    {
        var campaign = new FeeCampaign
        {
            Name = incomeType.Name,
            IncomeType = incomeType,
            TargetAmount = target,
            ContributionAmount = 500m,
            StartsOn = new DateOnly(2026, 6, 1),
            AppliesToAllGarages = true
        };
        context.FeeCampaigns.Add(campaign);
        foreach (var accrual in await context.Accruals.Where(item => item.IncomeTypeId == incomeType.Id).ToListAsync())
        {
            accrual.FeeCampaign = campaign;
        }

        await context.SaveChangesAsync();
    }

    private static Accrual CreateFeeAccrual(FeeCampaign campaign, Garage garage, IncomeType incomeType, decimal amount) =>
        new()
        {
            GarageId = garage.Id,
            Garage = garage,
            IncomeTypeId = incomeType.Id,
            IncomeType = incomeType,
            FeeCampaignId = campaign.Id,
            FeeCampaign = campaign,
            AccountingMonth = new DateOnly(2026, 6, 1),
            DueDate = new DateOnly(2026, 6, 30),
            OverdueFromDate = new DateOnly(2026, 7, 31),
            Amount = amount,
            Source = AccrualSources.FeeCampaign
        };

    private static FinancialOperation CreateFeePayment(Garage garage, IncomeType incomeType, decimal amount, string documentNumber) =>
        new()
        {
            OperationKind = FinancialOperationKinds.Income,
            GarageId = garage.Id,
            Garage = garage,
            IncomeTypeId = incomeType.Id,
            IncomeType = incomeType,
            OperationDate = new DateOnly(2026, 6, 10),
            AccountingMonth = new DateOnly(2026, 6, 1),
            Amount = amount,
            DocumentNumber = documentNumber
        };

    [Fact]
    public async Task ExportIncomeReportXlsxAsync_ReturnsWorkbookWithFilteredRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 1500m, "PKO-1", "Оплата"), null, CancellationToken.None);

        var result = await service.ExportIncomeReportXlsxAsync(
            new IncomeReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), "PKO-1", [], [], [], "payments"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("garagebalance-income-20260601-20260630.xlsx", result.Value!.FileName);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.Value.ContentType);
        AssertWorkbookContains(result.Value.Content, "PKO-1");
        AssertWorkbookContains(result.Value.Content, "Поступления");
        AssertWorkbookContains(result.Value.Content, "10.06.2026");
        AssertWorkbookDoesNotContain(result.Value.Content, "2026-06-10");
    }

    [Fact]
    public async Task ExportIncomeReports_UseGroupedReceiptRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var service = CreateService(database.Context);
        var month = new DateOnly(2026, 6, 1);
        var receiptBatchId = Guid.NewGuid();
        database.Context.FinancialOperations.AddRange(
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = month.AddDays(9),
                AccountingMonth = month,
                Amount = 400m,
                ReceiptBatchId = receiptBatchId,
                DocumentNumber = "PKO-GROUP-1",
                GarageId = fixtures.FirstGarage.Id,
                IncomeTypeId = fixtures.IncomeType.Id,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 10, 10, 0, 0, TimeSpan.Zero)
            },
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = month.AddDays(9),
                AccountingMonth = month,
                Amount = 600m,
                ReceiptBatchId = receiptBatchId,
                DocumentNumber = "PKO-GROUP-2",
                GarageId = fixtures.FirstGarage.Id,
                IncomeTypeId = fixtures.IncomeType.Id,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 10, 11, 0, 0, TimeSpan.Zero)
            },
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = month.AddDays(11),
                AccountingMonth = month,
                Amount = 200m,
                DocumentNumber = "PKO-SINGLE",
                GarageId = fixtures.FirstGarage.Id,
                IncomeTypeId = fixtures.IncomeType.Id,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 12, 10, 0, 0, TimeSpan.Zero)
            });
        await database.Context.SaveChangesAsync();
        var request = new IncomeReportRequest(
            month,
            month.AddMonths(1).AddDays(-1),
            null,
            [],
            [],
            [],
            "payments",
            SortBy: "date",
            SortDirection: "asc",
            GroupPayments: true);

        var xlsx = await service.ExportIncomeReportXlsxAsync(request, CancellationToken.None);
        var pdf = await service.ExportIncomeReportPdfAsync(request, CancellationToken.None);

        Assert.True(xlsx.Succeeded, xlsx.ErrorMessage);
        var workbookRows = ReadFirstWorksheetRows(xlsx.Value!.Content);
        Assert.Equal(3, workbookRows.Count);
        Assert.Equal("1000.0", workbookRows[1][7]);
        Assert.Equal("PKO-GROUP-1, PKO-GROUP-2", workbookRows[1][10]);
        Assert.Equal("200.0", workbookRows[2][7]);
        Assert.Equal("PKO-SINGLE", workbookRows[2][10]);
        Assert.True(pdf.Succeeded, pdf.ErrorMessage);
        var pdfText = ReadPdfText(pdf.Value!.Content);
        var compactPdfText = string.Concat(pdfText.Where(character => !char.IsWhiteSpace(character)));
        Assert.Contains("2 строки", pdfText);
        Assert.Contains("PKO-GROUP-1", compactPdfText);
        Assert.Contains("PKO-GROUP-2", compactPdfText);
        Assert.Contains("1 000.00", pdfText);
    }

    [Fact]
    public async Task ExportIncomeReports_GroupLegacyFullPaymentPartsLikeScreen()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var service = CreateService(database.Context);
        var month = new DateOnly(2026, 6, 1);
        database.Context.FinancialOperations.AddRange(
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = month.AddDays(9),
                AccountingMonth = month,
                Amount = 400m,
                DocumentNumber = "PKO-LEGACY-EXPORT-1",
                Comment = "Полная оплата Членский взнос июнь 2026",
                GarageId = fixtures.FirstGarage.Id,
                IncomeTypeId = fixtures.IncomeType.Id,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 10, 10, 0, 0, TimeSpan.Zero)
            },
            new FinancialOperation
            {
                OperationKind = FinancialOperationKinds.Income,
                OperationDate = month.AddDays(9),
                AccountingMonth = month,
                Amount = 600m,
                DocumentNumber = "PKO-LEGACY-EXPORT-2",
                Comment = "Полная оплата Электроэнергия июнь 2026",
                GarageId = fixtures.FirstGarage.Id,
                IncomeTypeId = fixtures.IncomeType.Id,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 10, 10, 1, 0, TimeSpan.Zero)
            });
        await database.Context.SaveChangesAsync();
        var request = new IncomeReportRequest(
            month,
            month.AddMonths(1).AddDays(-1),
            null,
            [],
            [],
            [],
            "payments",
            SortBy: "date",
            SortDirection: "asc",
            GroupPayments: true);

        var xlsx = await service.ExportIncomeReportXlsxAsync(request, CancellationToken.None);
        var pdf = await service.ExportIncomeReportPdfAsync(request, CancellationToken.None);

        Assert.True(xlsx.Succeeded, xlsx.ErrorMessage);
        var workbookRows = ReadFirstWorksheetRows(xlsx.Value!.Content);
        Assert.Equal(2, workbookRows.Count);
        Assert.Equal("1000.0", workbookRows[1][7]);
        Assert.Equal("PKO-LEGACY-EXPORT-1, PKO-LEGACY-EXPORT-2", workbookRows[1][10]);
        Assert.True(pdf.Succeeded, pdf.ErrorMessage);
        var pdfText = ReadPdfText(pdf.Value!.Content);
        var compactPdfText = string.Concat(pdfText.Where(character => !char.IsWhiteSpace(character)));
        Assert.Contains("1 строка", pdfText);
        Assert.Contains("PKO-LEGACY-EXPORT-1", compactPdfText);
        Assert.Contains("PKO-LEGACY-EXPORT-2", compactPdfText);
        Assert.Contains("1 000.00", pdfText);
    }

    [Fact]
    public async Task ExportExpenseReportXlsxAsync_ReturnsWorkbookWithFilteredRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 1), 400m, "RKO-1", "Оплата воды"), null, CancellationToken.None);

        var result = await service.ExportExpenseReportXlsxAsync(
            new ExpenseReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), "RKO-1", [], [], "payments"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("garagebalance-expense-20260601-20260630.xlsx", result.Value!.FileName);
        AssertWorkbookContains(result.Value.Content, "RKO-1");
        AssertWorkbookContains(result.Value.Content, "Выплаты");
        AssertWorkbookContains(result.Value.Content, "12.06.2026");
        AssertWorkbookDoesNotContain(result.Value.Content, "2026-06-12");
    }

    [Fact]
    public async Task ExportIncomeReportPdfAsync_ReturnsDocumentWithFilteredRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 1500m, "PKO-1", "Оплата"), null, CancellationToken.None);

        var result = await service.ExportIncomeReportPdfAsync(
            new IncomeReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), "PKO-1", [], [], [], "payments"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("garagebalance-income-20260601-20260630.pdf", result.Value!.FileName);
        Assert.Equal("application/pdf", result.Value.ContentType);
        var pdfText = ReadPdfText(result.Value.Content);
        Assert.Contains("Отчёт по поступлениям", pdfText);
        Assert.Contains("PKO-1", pdfText);
        Assert.Contains("Назначение", pdfText);
        Assert.DoesNotContain("Вид поступления", pdfText);
        AssertPdfIsLandscape(result.Value.Content);
    }

    [Fact]
    public async Task ExportExpenseReportPdfAsync_ReturnsDocumentWithFilteredRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 1), 400m, "RKO-1", "Оплата воды"), null, CancellationToken.None);

        var result = await service.ExportExpenseReportPdfAsync(
            new ExpenseReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), "RKO-1", [], [], "payments"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("garagebalance-expense-20260601-20260630.pdf", result.Value!.FileName);
        Assert.Equal("application/pdf", result.Value.ContentType);
        var pdfText = ReadPdfText(result.Value.Content);
        Assert.Contains("Отчёт по выплатам", pdfText);
        Assert.Contains("RKO-1", pdfText);
        Assert.Contains("Поставщик / сотрудник", pdfText);
        Assert.Contains("Услуга", pdfText);
        Assert.DoesNotContain("статья", pdfText, StringComparison.OrdinalIgnoreCase);
        AssertPdfIsLandscape(result.Value.Content);
    }

    [Fact]
    public async Task ExportCashPaymentReportXlsxAsync_ReturnsWorkbookWithFilteredRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        database.Context.FinancialOperations.Add(CreateCashIncome(fixtures, SeededBankAmount + 2000m));
        await database.Context.SaveChangesAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        var actorUserId = Guid.NewGuid();
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 1), 400m, "RKO-1", "Оплата воды", ExpensePaymentSource: ExpensePaymentSources.Cash), null, CancellationToken.None);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 1), 800m, "RKO-2", "Вне периода", ExpensePaymentSource: ExpensePaymentSources.Cash), null, CancellationToken.None);

        var result = await service.ExportCashPaymentReportXlsxAsync(
            new CashPaymentReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), "RKO-1", ActorUserId: actorUserId),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("garagebalance-cash-payments-20260601-20260630.xlsx", result.Value!.FileName);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.Value.ContentType);
        AssertWorkbookContains(result.Value.Content, "Оплаты из кассы");
        AssertWorkbookContains(result.Value.Content, "RKO-1");
        AssertWorkbookContains(result.Value.Content, "Оплата воды");
        AssertWorkbookContains(result.Value.Content, "12.06.2026");
        AssertWorkbookDoesNotContain(result.Value.Content, "2026-06-12");
        AssertWorkbookDoesNotContain(result.Value.Content, "RKO-2");
        Assert.Contains(database.Context.AuditEvents, auditEvent =>
            auditEvent.Action == "reports.cash_payments_exported" &&
            auditEvent.ActorUserId == actorUserId &&
            auditEvent.MetadataJson != null &&
            auditEvent.MetadataJson.Contains("xlsx", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ExportCashPaymentReportPdfAsync_ReturnsDocumentWithFilteredRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        database.Context.FinancialOperations.Add(CreateCashIncome(fixtures, SeededBankAmount + 1000m));
        await database.Context.SaveChangesAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateExpenseAsync(new CreateExpenseOperationRequest(fixtures.Supplier.Id, fixtures.ExpenseType.Id, new DateOnly(2026, 6, 12), new DateOnly(2026, 6, 1), 400m, "RKO-1", "Оплата воды", ExpensePaymentSource: ExpensePaymentSources.Cash), null, CancellationToken.None);

        var result = await service.ExportCashPaymentReportPdfAsync(
            new CashPaymentReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), "RKO-1"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("garagebalance-cash-payments-20260601-20260630.pdf", result.Value!.FileName);
        Assert.Equal("application/pdf", result.Value.ContentType);
        var pdfText = ReadPdfText(result.Value.Content);
        Assert.Contains("Отчёт по оплатам из кассы", pdfText);
        Assert.Contains("RKO-1", pdfText);
        Assert.Contains("Назначение", pdfText);
        AssertPdfIsLandscape(result.Value.Content);
    }

    [Fact]
    public async Task ExportBankDepositReportXlsxAsync_ReturnsWorkbookWithFilteredRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = CreateService(database.Context);
        var actorUserId = Guid.NewGuid();
        var fund = new Fund { Name = "Прочее", NormalizedName = "ПРОЧЕЕ", SortOrder = 10 };
        database.Context.Funds.Add(fund);
        database.Context.CashBankTransfers.AddRange(
            new CashBankTransfer
            {
                TransferDate = new DateOnly(2026, 6, 15),
                Amount = 3000m,
                Comment = "Сдача наличных в банк",
                ActorUserId = actorUserId,
                CreatedAtUtc = new DateTimeOffset(2026, 6, 15, 9, 0, 0, TimeSpan.Zero)
            },
            new CashBankTransfer
            {
                TransferDate = new DateOnly(2026, 7, 1),
                Amount = 500m,
                Comment = "Вне периода",
                ActorUserId = actorUserId,
                CreatedAtUtc = new DateTimeOffset(2026, 7, 1, 9, 0, 0, TimeSpan.Zero)
            });
        await database.Context.SaveChangesAsync();

        var result = await service.ExportBankDepositReportXlsxAsync(
            new BankDepositReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), "банк", ActorUserId: actorUserId),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("garagebalance-bank-deposits-20260601-20260630.xlsx", result.Value!.FileName);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.Value.ContentType);
        AssertWorkbookContains(result.Value.Content, "Сдача кассы в банк");
        AssertWorkbookContains(result.Value.Content, "Сдача наличных в банк");
        AssertWorkbookContains(result.Value.Content, "15.06.2026");
        AssertWorkbookDoesNotContain(result.Value.Content, "2026-06-15");
        AssertWorkbookDoesNotContain(result.Value.Content, "Вне периода");
        Assert.Contains(database.Context.AuditEvents, auditEvent =>
            auditEvent.Action == "reports.bank_deposits_exported" &&
            auditEvent.ActorUserId == actorUserId &&
            auditEvent.MetadataJson != null &&
            auditEvent.MetadataJson.Contains("xlsx", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ExportBankDepositReportPdfAsync_ReturnsDocumentWithFilteredRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = CreateService(database.Context);
        var actorUserId = Guid.NewGuid();
        var fund = new Fund { Name = "Прочее", NormalizedName = "ПРОЧЕЕ", SortOrder = 10 };
        database.Context.Funds.Add(fund);
        database.Context.CashBankTransfers.Add(new CashBankTransfer
        {
            TransferDate = new DateOnly(2026, 6, 15),
            Amount = 3000m,
            Comment = "Сдача наличных в банк",
            ActorUserId = actorUserId,
            CreatedAtUtc = new DateTimeOffset(2026, 6, 15, 9, 0, 0, TimeSpan.Zero)
        });
        await database.Context.SaveChangesAsync();

        var result = await service.ExportBankDepositReportPdfAsync(
            new BankDepositReportRequest(new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), "банк"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("garagebalance-bank-deposits-20260601-20260630.pdf", result.Value!.FileName);
        Assert.Equal("application/pdf", result.Value.ContentType);
        var pdfText = ReadPdfText(result.Value.Content);
        Assert.Contains("Отчёт по сдаче кассы в банк", pdfText);
        Assert.Contains("15.06.2026", pdfText);
        AssertPdfIsLandscape(result.Value.Content);
    }

    [Fact]
    public async Task ExportFeeReportXlsxAsync_ReturnsWorkbookWithSummaryGaragesAndDebtors()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        var actorUserId = Guid.NewGuid();
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 500m, "manual", "Сбор"), null, CancellationToken.None);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.SecondGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 500m, "manual", "Сбор"), null, CancellationToken.None);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 200m, "PKO-1", "Частичная оплата"), null, CancellationToken.None);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.SecondGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 11), new DateOnly(2026, 6, 1), 500m, "PKO-2", "Полная оплата"), null, CancellationToken.None);

        await LinkFeeTestAccrualsAsync(database.Context, fixtures.IncomeType, 1000m);

        var result = await service.ExportFeeReportXlsxAsync(
            new FeeReportRequest("член", ActorUserId: actorUserId),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("garagebalance-fees.xlsx", result.Value!.FileName);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", result.Value.ContentType);
        AssertWorkbookContains(result.Value.Content, "Сборы");
        AssertWorkbookContains(result.Value.Content, "Гаражи");
        AssertWorkbookContains(result.Value.Content, "Должники");
        AssertWorkbookContains(result.Value.Content, "Иванов Иван");
        AssertWorkbookContains(result.Value.Content, "Петров Петр");
        AssertWorkbookContains(result.Value.Content, "10.06.2026");
        AssertWorkbookDoesNotContain(result.Value.Content, "2026-06-10");
        Assert.Contains(database.Context.AuditEvents, auditEvent =>
            auditEvent.Action == "reports.fees_exported" &&
            auditEvent.ActorUserId == actorUserId &&
            auditEvent.MetadataJson != null &&
            auditEvent.MetadataJson.Contains("xlsx", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ExportFeeReportPdfAsync_ReturnsDocumentWithTotals()
    {
        await using var database = await TestDatabase.CreateAsync();
        var fixtures = await database.SeedAsync();
        var finance = FinanceServiceTestFactory.Create(database.Context);
        var service = CreateService(database.Context);
        await finance.CreateAccrualAsync(new CreateAccrualRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 1), 500m, "manual", "Сбор"), null, CancellationToken.None);
        await finance.CreateIncomeAsync(new CreateIncomeOperationRequest(fixtures.FirstGarage.Id, fixtures.IncomeType.Id, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 1), 200m, "PKO-1", "Частичная оплата"), null, CancellationToken.None);

        await LinkFeeTestAccrualsAsync(database.Context, fixtures.IncomeType, 500m);

        var result = await service.ExportFeeReportPdfAsync(
            new FeeReportRequest("член"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("garagebalance-fees.pdf", result.Value!.FileName);
        Assert.Equal("application/pdf", result.Value.ContentType);
        var pdfText = ReadPdfText(result.Value.Content);
        Assert.Contains("Отчёт по сборам", pdfText);
        Assert.Contains("Сборы", pdfText);
        Assert.Contains("Гаражи", pdfText);
        Assert.Contains("Должники", pdfText);
        Assert.Contains("500.00", pdfText);
        Assert.Contains("300.00", pdfText);
        AssertPdfIsLandscape(result.Value.Content);
    }

    [Fact]
    public async Task ExportBankDepositReportXlsxAsync_RejectsMoreThanMaximumExportRows()
    {
        await using var database = await TestDatabase.CreateAsync();
        database.Context.CashBankTransfers.AddRange(
            Enumerable.Range(0, QueryLimits.MaximumReportExportRows + 1)
                .Select(index => new CashBankTransfer
                {
                    TransferDate = new DateOnly(2026, 6, 1).AddDays(index % 28),
                    Amount = 1m,
                    Comment = $"Экспорт {index}",
                    CreatedAtUtc = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(index)
                }));
        await database.Context.SaveChangesAsync();

        var result = await CreateService(database.Context).ExportBankDepositReportXlsxAsync(
            new BankDepositReportRequest(
                new DateOnly(2026, 6, 1),
                new DateOnly(2026, 6, 30),
                null),
            CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal("export_too_large", result.ErrorCode);
        Assert.Contains(QueryLimits.MaximumReportExportRows.ToString(CultureInfo.InvariantCulture), result.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExportIncomeReportXlsxAsync_WritesGeneratedAndExportedAuditWithoutRawSearch()
    {
        await using var database = await TestDatabase.CreateAsync();
        var service = CreateService(database.Context);
        var actorUserId = Guid.NewGuid();
        var rawSearch = "private@example.com";

        var result = await service.ExportIncomeReportXlsxAsync(
            new IncomeReportRequest(
                new DateOnly(2026, 6, 1),
                new DateOnly(2026, 6, 30),
                rawSearch,
                [],
                [],
                [],
                "all",
                ActorUserId: actorUserId),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        var auditEvents = await database.Context.AuditEvents
            .Where(auditEvent => auditEvent.Action.StartsWith("reports."))
            .ToListAsync();
        auditEvents = auditEvents.OrderBy(auditEvent => auditEvent.CreatedAtUtc).ToList();
        Assert.Collection(
            auditEvents,
            generated =>
            {
                Assert.Equal("reports.income_generated", generated.Action);
                Assert.Equal("reports", generated.Section);
                Assert.Equal("generate", generated.ActionKind);
                Assert.Equal(actorUserId, generated.ActorUserId);
                Assert.Equal("report", generated.EntityType);
                Assert.Equal("income", generated.EntityId);
                Assert.Equal("Отчет по поступлениям", generated.EntityDisplayName);
                Assert.DoesNotContain(rawSearch, generated.Summary, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(rawSearch, generated.MetadataJson, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("searchLength", generated.MetadataJson, StringComparison.Ordinal);
            },
            exported =>
            {
                Assert.Equal("reports.income_exported", exported.Action);
                Assert.Equal("export", exported.ActionKind);
                Assert.Equal(actorUserId, exported.ActorUserId);
                Assert.Contains("xlsx", exported.MetadataJson, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(rawSearch, exported.Summary, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(rawSearch, exported.MetadataJson, StringComparison.OrdinalIgnoreCase);
            });
    }

    [Fact]
    public async Task ReportsWithoutPeriod_UseConfiguredBusinessDateForRowsAndAudit()
    {
        await using var database = await TestDatabase.CreateAsync();
        var businessDate = new DateOnly(2031, 4, 15);
        var actorUserId = Guid.NewGuid();
        var service = CreateService(database.Context, new TestBusinessDateProvider(businessDate));

        var consolidated = await service.GetConsolidatedReportAsync(
            new ConsolidatedReportRequest(null, null, null, ActorUserId: actorUserId),
            CancellationToken.None);
        var income = await service.GetIncomeReportAsync(
            new IncomeReportRequest(null, null, null, [], [], [], "all", ActorUserId: actorUserId),
            CancellationToken.None);
        var fees = await service.GetFeeReportAsync(
            new FeeReportRequest(null, ActorUserId: actorUserId),
            CancellationToken.None);

        Assert.True(consolidated.Succeeded);
        Assert.Equal(new DateOnly(2031, 4, 1), consolidated.Value!.PeriodFrom);
        Assert.Equal(new DateOnly(2031, 4, 1), consolidated.Value.PeriodTo);
        Assert.True(income.Succeeded);
        Assert.Equal(new DateOnly(2031, 4, 1), income.Value!.DateFrom);
        Assert.Equal(new DateOnly(2031, 4, 30), income.Value.DateTo);
        Assert.True(fees.Succeeded);

        var feeAudit = await database.Context.AuditEvents
            .SingleAsync(item => item.Action == "reports.fees_generated");
        Assert.Equal("2031-04", feeAudit.RelatedAccountingMonth);
        Assert.Contains("2031-04-15", feeAudit.MetadataJson, StringComparison.Ordinal);
    }

    private static ReportService CreateService(
        GarageBalanceDbContext context,
        IBusinessDateProvider? businessDateProvider = null)
    {
        return new ReportService(
            new EfCashMovementReportQuery(context),
            new EfFundChangeReportQuery(context),
            new EfConsolidatedMonthlyReportQuery(context),
            new EfConsolidatedGarageReportQuery(context),
            new EfGarageReportQuery(context),
            new EfFeeReportQuery(context),
            new EfExpenseReportQuery(context),
            new EfIncomeReportQuery(context),
            new EfApplicationUnitOfWork(context),
            new AuditEventWriter(context),
            businessDateProvider ?? TestBusinessDateProvider.From(null));
    }

    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection connection;

        private TestDatabase(SqliteConnection connection, GarageBalanceDbContext context)
        {
            this.connection = connection;
            Context = context;
        }

        public GarageBalanceDbContext Context { get; }

        public static async Task<TestDatabase> CreateAsync(params IInterceptor[] interceptors)
        {
            var connection = new SqliteConnection("DataSource=:memory:");
            await connection.OpenAsync();
            var optionsBuilder = new DbContextOptionsBuilder<GarageBalanceDbContext>()
                .UseSqlite(connection);
            if (interceptors.Length > 0)
            {
                optionsBuilder.AddInterceptors(interceptors);
            }

            var options = optionsBuilder.Options;
            var context = new GarageBalanceDbContext(options);
            await context.Database.EnsureCreatedAsync();
            return new TestDatabase(connection, context);
        }

        public async Task<Fixtures> SeedAsync()
        {
            var firstOwner = new Owner { LastName = "Иванов", FirstName = "Иван" };
            var secondOwner = new Owner { LastName = "Петров", FirstName = "Петр" };
            var firstGarage = new Garage { Number = "12", PeopleCount = 1, FloorCount = 1, Owner = firstOwner, InitialWaterMeterValue = 10m, InitialElectricityMeterValue = 100m };
            var secondGarage = new Garage { Number = "21", PeopleCount = 2, FloorCount = 1, Owner = secondOwner, InitialWaterMeterValue = 5m, InitialElectricityMeterValue = 50m };
            var group = new SupplierGroup { Name = "Коммунальные услуги" };
            var incomeType = new IncomeType { Name = "Членский взнос", Code = "membership" };
            var expenseType = new ExpenseType { Name = "Вода", Code = "water" };
            var expenseFund = new Fund
            {
                Name = "Расходы по услугам",
                NormalizedName = "РАСХОДЫ ПО УСЛУГАМ",
                Balance = SeededBankAmount,
                AllowOperations = true
            };
            var openingFundOperation = new FundOperation
            {
                Fund = expenseFund,
                OperationKind = FundOperationKinds.Deposit,
                Amount = SeededBankAmount,
                BalanceBefore = 0m,
                BalanceAfter = SeededBankAmount,
                Reason = "Тестовый остаток фонда",
                CreatedAtUtc = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero)
            };
            var chargeService = new SupplierService { Name = "Вода" };
            var supplier = new Supplier { Name = "Vodokanal", Group = group, SupplierService = chargeService, ExpenseType = expenseType, ExpenseFund = expenseFund };
            var bankDeposit = new CashBankTransfer
            {
                TransferDate = new DateOnly(2000, 1, 1),
                Amount = SeededBankAmount,
                Comment = "Тестовая сумма на банковском счете",
                CreatedAtUtc = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero)
            };

            Context.AddRange(firstOwner, secondOwner, firstGarage, secondGarage, group, supplier, incomeType, expenseType, expenseFund, openingFundOperation, chargeService, bankDeposit);
            await Context.SaveChangesAsync();
            return new Fixtures(firstGarage, secondGarage, supplier, incomeType, expenseType, expenseFund);
        }

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            await connection.DisposeAsync();
        }
    }

    private sealed record Fixtures(Garage FirstGarage, Garage SecondGarage, Supplier Supplier, IncomeType IncomeType, ExpenseType ExpenseType, Fund ExpenseFund);

    private sealed class SelectCommandCounter : DbCommandInterceptor
    {
        public int Count { get; private set; }

        public void Reset() => Count = 0;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
            {
                Count++;
            }

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private static async Task AssertReportFormatParityAsync(
        Task<ReportResult<ReportExportFileDto>> xlsxTask,
        Task<ReportResult<ReportExportFileDto>> pdfTask,
        string rowMarker,
        params decimal[] totals)
    {
        var xlsx = await xlsxTask;
        var pdf = await pdfTask;
        Assert.True(xlsx.Succeeded, xlsx.ErrorMessage);
        Assert.True(pdf.Succeeded, pdf.ErrorMessage);
        WriteReportQaArtifactIfRequested(xlsx.Value!);
        WriteReportQaArtifactIfRequested(pdf.Value!);
        AssertWorkbookContains(xlsx.Value!.Content, rowMarker);
        AssertWorkbookPresentation(xlsx.Value.Content);
        var pdfText = ReadPdfText(pdf.Value!.Content);
        Assert.Contains(rowMarker, pdfText);

        foreach (var total in totals.Distinct())
        {
            AssertWorkbookContainsNumber(xlsx.Value.Content, total);
            Assert.Contains(MoneyFormatting.Format(total), pdfText);
        }
    }

    private static void WriteReportQaArtifactIfRequested(ReportExportFileDto export)
    {
        var outputDirectory = Environment.GetEnvironmentVariable("GARAGEBALANCE_REPORT_EXPORT_QA_DIR");
        if (string.IsNullOrWhiteSpace(outputDirectory))
        {
            return;
        }

        Directory.CreateDirectory(outputDirectory);
        File.WriteAllBytes(Path.Combine(outputDirectory, export.FileName), export.Content);
    }

    private static void AssertWorkbookPresentation(byte[] content)
    {
        using var stream = new MemoryStream(content);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        foreach (var entry in archive.Entries.Where(entry => entry.FullName.StartsWith("xl/worksheets/", StringComparison.Ordinal)))
        {
            var sheet = System.Xml.Linq.XDocument.Parse(ReadEntry(entry));
            Assert.DoesNotContain(sheet.Descendants(), element => element.Name.LocalName is "mergeCell" or "mergeCells");
            var garageHeader = sheet.Descendants().First(element => element.Name.LocalName == "row")
                .Elements().FirstOrDefault(cell => cell.Value == "Гараж");
            if (garageHeader is null)
            {
                continue;
            }
            var column = new string(garageHeader.Attribute("r")!.Value.TakeWhile(char.IsAsciiLetter).ToArray());
            var garageCells = sheet.Descendants().Where(element => element.Name.LocalName == "c"
                && new string(element.Attribute("r")!.Value.TakeWhile(char.IsAsciiLetter).ToArray()) == column
                && element != garageHeader);
            Assert.All(garageCells.Where(cell => cell.Value.Length is > 0 and <= 15 && cell.Value.All(char.IsAsciiDigit)),
                cell => Assert.Null(cell.Attribute("t")));
        }
        var styles = System.Xml.Linq.XDocument.Parse(ReadEntry(archive.GetEntry("xl/styles.xml")!));
        var worksheet = System.Xml.Linq.XDocument.Parse(ReadEntry(archive.GetEntry("xl/worksheets/sheet1.xml")!));
        Assert.Equal("2", styles.Descendants().Single(element => element.Name.LocalName == "fonts").Attribute("count")?.Value);
        Assert.Equal("6", styles.Descendants().Single(element => element.Name.LocalName == "cellXfs").Attribute("count")?.Value);
        Assert.Contains(worksheet.Descendants(), element => element.Name.LocalName == "pane" && element.Attribute("state")?.Value == "frozen" && element.Attribute("topLeftCell")?.Value == "A2");
        Assert.Contains(worksheet.Descendants(), element => element.Name.LocalName == "autoFilter");
        Assert.Contains(worksheet.Descendants(), element => element.Name.LocalName == "pageSetup" && element.Attribute("orientation")?.Value == "landscape" && element.Attribute("fitToWidth")?.Value == "1");
        Assert.Contains(worksheet.Descendants(), element => element.Name.LocalName == "sheetView" && element.Attribute("showGridLines")?.Value == "0");
        Assert.Contains(worksheet.Descendants(), element => element.Name.LocalName == "row" && element.Attribute("r")?.Value == "1" && element.Attribute("ht")?.Value == "36");
        Assert.All(
            worksheet.Descendants().First(element => element.Name.LocalName == "row").Elements().Where(element => element.Name.LocalName == "c"),
            cell => Assert.Equal("1", cell.Attribute("s")?.Value));
        Assert.Contains(worksheet.Descendants(), element => element.Name.LocalName == "col" && element.Attribute("customWidth")?.Value == "1");
    }

    private static void AssertWorkbookContainsNumber(byte[] content, decimal expected)
    {
        var expectedText = expected.ToString(CultureInfo.InvariantCulture);
        using var stream = new MemoryStream(content);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        var values = archive.Entries
            .Where(entry => entry.FullName.StartsWith("xl/worksheets/", StringComparison.Ordinal))
            .Select(ReadEntry)
            .SelectMany(text => System.Xml.Linq.XDocument.Parse(text)
                .Descendants()
                .Where(element => element.Name.LocalName == "v")
                .Select(element => element.Value));
        Assert.Contains(expectedText, values);
    }

    private static void AssertWorkbookHasSingleSheet(byte[] content, string expectedSheetName)
    {
        using var stream = new MemoryStream(content);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        var workbook = System.Xml.Linq.XDocument.Parse(ReadEntry(archive.GetEntry("xl/workbook.xml")!));
        var sheet = Assert.Single(workbook.Descendants(), element => element.Name.LocalName == "sheet");
        Assert.Equal(expectedSheetName, sheet.Attribute("name")?.Value);
    }

    private static string ReadPdfText(byte[] content)
    {
        using var document = PdfDocument.Open(content);
        Assert.All(document.GetPages(), page => Assert.All(page.Letters, letter =>
        {
            Assert.InRange(letter.BoundingBox.Left, -0.5, page.Width + 0.5);
            Assert.InRange(letter.BoundingBox.Right, -0.5, page.Width + 0.5);
            Assert.InRange(letter.BoundingBox.Bottom, -0.5, page.Height + 0.5);
            Assert.InRange(letter.BoundingBox.Top, -0.5, page.Height + 0.5);
        }));
        return string.Join(
            Environment.NewLine,
            document.GetPages().Select(page => ContentOrderTextExtractor.GetText(page)));
    }

    private static FinancialOperation CreateCashIncome(Fixtures fixtures, decimal amount) => new()
    {
        OperationKind = FinancialOperationKinds.Income,
        OperationDate = new DateOnly(2026, 5, 31),
        AccountingMonth = new DateOnly(2026, 5, 1),
        Amount = amount,
        DocumentNumber = "CASH-SEED",
        Garage = fixtures.FirstGarage,
        IncomeType = fixtures.IncomeType
    };

    private static void AssertPdfIsLandscape(byte[] content)
    {
        using var document = PdfDocument.Open(content);
        Assert.All(document.GetPages(), page => Assert.True(page.Width > page.Height));
    }

    private static IReadOnlyList<IReadOnlyList<string>> ReadFirstWorksheetRows(byte[] content)
    {
        using var stream = new MemoryStream(content);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        var worksheet = System.Xml.Linq.XDocument.Parse(ReadEntry(archive.GetEntry("xl/worksheets/sheet1.xml")!));
        return worksheet.Descendants()
            .Where(element => element.Name.LocalName == "row")
            .Select(row => (IReadOnlyList<string>)row.Elements()
                .Where(element => element.Name.LocalName == "c")
                .Select(cell => cell.Descendants().FirstOrDefault(element => element.Name.LocalName is "t" or "v")?.Value ?? string.Empty)
                .ToArray())
            .ToArray();
    }

    private static void AssertWorkbookContains(byte[] content, string expected)
    {
        using var stream = new MemoryStream(content);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        Assert.NotNull(archive.GetEntry("xl/workbook.xml"));
        Assert.NotNull(archive.GetEntry("xl/worksheets/sheet1.xml"));
        var text = GetWorkbookSearchText(archive);
        Assert.Contains(expected, text);
    }

    private static void AssertWorkbookDoesNotContain(byte[] content, string unexpected)
    {
        using var stream = new MemoryStream(content);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        var text = GetWorkbookSearchText(archive);
        Assert.DoesNotContain(unexpected, text);
    }

    private static string GetWorkbookSearchText(ZipArchive archive)
    {
        var workbook = System.Xml.Linq.XDocument.Parse(ReadEntry(archive.GetEntry("xl/workbook.xml")!));
        var worksheetValues = archive.Entries
            .Where(entry => entry.FullName.StartsWith("xl/worksheets/", StringComparison.Ordinal) && entry.FullName.EndsWith(".xml", StringComparison.Ordinal))
            .SelectMany(entry => System.Xml.Linq.XDocument.Parse(ReadEntry(entry)).Descendants()
                .Where(element => element.Name.LocalName is "t" or "v")
                .Select(element => element.Value));
        return string.Join(
            '\n',
            workbook.Descendants()
                .Where(element => element.Name.LocalName == "sheet")
                .Select(element => element.Attribute("name")?.Value ?? string.Empty)
                .Concat(worksheetValues));
    }

    private static string ReadEntry(ZipArchiveEntry entry)
    {
        using var reader = new StreamReader(entry.Open());
        return reader.ReadToEnd();
    }
}
