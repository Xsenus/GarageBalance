using System.Security.Claims;
using GarageBalance.Api.Application.Finance;
using GarageBalance.Api.Application.Settings;
using GarageBalance.Api.Controllers;
using GarageBalance.Api.Domain.Finance;
using GarageBalance.Api.Domain.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace GarageBalance.Api.Tests.Finance;

public sealed partial class FinanceControllerTests
{
    [Fact]
    public async Task GetFinancialReportPeriod_ReturnsValueAndPassesTargetToService()
    {
        var supplierId = Guid.NewGuid();
        var dto = new FinancialReportPeriodDto(new DateOnly(2024, 3, 1), new DateOnly(2026, 7, 1));
        var service = new FakeFinanceService
        {
            FinancialReportPeriodResult = FinanceResult<FinancialReportPeriodDto>.Success(dto)
        };

        var result = await CreateController(service).GetFinancialReportPeriod(null, supplierId, null, CancellationToken.None);

        Assert.Same(dto, Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(supplierId, service.LastFinancialReportPeriodRequest?.SupplierId);
    }

    [Fact]
    public async Task GetFinancialReportPeriod_MapsInvalidAndMissingTargets()
    {
        var badRequest = await CreateController(new FakeFinanceService
        {
            FinancialReportPeriodResult = FinanceResult<FinancialReportPeriodDto>.Failure("financial_report_target_invalid", "Неверная цель.")
        }).GetFinancialReportPeriod(null, null, null, CancellationToken.None);
        var notFound = await CreateController(new FakeFinanceService
        {
            FinancialReportPeriodResult = FinanceResult<FinancialReportPeriodDto>.Failure("financial_report_target_not_found", "Не найдено.")
        }).GetFinancialReportPeriod(Guid.NewGuid(), null, null, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(badRequest.Result);
        Assert.IsType<NotFoundObjectResult>(notFound.Result);
    }

    [Fact]
    public async Task GetSupplierOpeningBalance_ReturnsValueAndPassesPeriodToService()
    {
        var supplierId = Guid.NewGuid();
        var monthFrom = new DateOnly(2026, 6, 1);
        var dto = new SupplierOpeningBalanceDto(supplierId, monthFrom, 250m, 500m, 100m, 650m);
        var service = new FakeFinanceService
        {
            SupplierOpeningBalanceResult = FinanceResult<SupplierOpeningBalanceDto>.Success(dto)
        };

        var result = await CreateController(service).GetSupplierOpeningBalance(supplierId, monthFrom, CancellationToken.None);

        Assert.Same(dto, Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(supplierId, service.LastSupplierOpeningBalanceSupplierId);
        Assert.Equal(monthFrom, service.LastSupplierOpeningBalanceRequest?.MonthFrom);
    }

    [Fact]
    public async Task GetSupplierOpeningBalance_ReturnsNotFoundForMissingSupplier()
    {
        var controller = CreateController(new FakeFinanceService
        {
            SupplierOpeningBalanceResult = FinanceResult<SupplierOpeningBalanceDto>.Failure("supplier_not_found", "Не найден.")
        });

        var result = await controller.GetSupplierOpeningBalance(Guid.NewGuid(), null, CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        Assert.Equal("supplier_not_found", Assert.IsType<ProblemDetails>(notFound.Value).Extensions["code"]);
    }

    [Fact]
    public async Task ListEndpoints_PassLimitToService()
    {
        var service = new FakeFinanceService();
        var controller = CreateController(service);

        await controller.GetOperations(null, null, "income", "12", 50, null, null, null, CancellationToken.None);
        await controller.GetAccruals(null, null, "12", 51, CancellationToken.None);
        await controller.GetSupplierAccruals(null, null, "water", 52, null, CancellationToken.None);
        await controller.GetMeterReadings(null, null, "electricity", "12", 53, CancellationToken.None);
        await controller.GetMissingMeterReadings(new DateOnly(2026, 6, 1), "water", "12", 54, CancellationToken.None);

        Assert.Equal(50, service.LastFinancialOperationListRequest?.Limit);
        Assert.Equal(51, service.LastAccrualListRequest?.Limit);
        Assert.Equal(52, service.LastSupplierAccrualListRequest?.Limit);
        Assert.Equal(53, service.LastMeterReadingListRequest?.Limit);
        Assert.Equal(54, service.LastMissingMeterReadingListRequest?.Limit);
        Assert.Equal(new DateOnly(2026, 6, 1), service.LastMissingMeterReadingListRequest?.AccountingMonth);
        Assert.Equal("water", service.LastMissingMeterReadingListRequest?.MeterKind);
    }

    [Fact]
    public async Task ListEndpoints_PassCounterpartyFiltersToService()
    {
        var supplierId = Guid.NewGuid();
        var staffMemberId = Guid.NewGuid();
        var service = new FakeFinanceService();
        var controller = CreateController(service);

        await controller.GetOperationsPage(null, null, "expense", null, 0, 25, null, supplierId, staffMemberId, CancellationToken.None);
        await controller.GetSupplierAccrualsPage(null, null, null, 0, 25, supplierId, CancellationToken.None);

        Assert.Equal(supplierId, service.LastFinancialOperationListRequest?.SupplierId);
        Assert.Equal(staffMemberId, service.LastFinancialOperationListRequest?.StaffMemberId);
        Assert.Equal(supplierId, service.LastSupplierAccrualListRequest?.SupplierId);
    }

    [Fact]
    public async Task PagedListEndpoints_PassOffsetAndLimitToService()
    {
        var service = new FakeFinanceService();
        var controller = CreateController(service);

        await controller.GetOperationsPage(null, null, "income", "12", 10, 25, null, null, null, CancellationToken.None);
        Assert.Equal(10, service.LastFinancialOperationListRequest?.Offset);
        Assert.Equal(25, service.LastFinancialOperationListRequest?.Limit);

        var garageId = Guid.NewGuid();
        var incomeTypeId = Guid.NewGuid();
        var irregularPaymentId = Guid.NewGuid();
        var feeCampaignId = Guid.NewGuid();
        var accrualId = Guid.NewGuid();
        await controller.GetAccrualsPage(null, null, "12", 20, 30, CancellationToken.None, true, garageId, incomeTypeId, irregularPaymentId, feeCampaignId, accrualId);
        Assert.Equal(accrualId, service.LastAccrualListRequest?.AccrualId);
        Assert.Equal(20, service.LastAccrualListRequest?.Offset);
        Assert.Equal(30, service.LastAccrualListRequest?.Limit);
        Assert.True(service.LastAccrualListRequest?.IncludeCanceled);
        Assert.Equal(garageId, service.LastAccrualListRequest?.GarageId);
        Assert.Equal(incomeTypeId, service.LastAccrualListRequest?.IncomeTypeId);
        Assert.Equal(irregularPaymentId, service.LastAccrualListRequest?.IrregularPaymentId);
        Assert.Equal(feeCampaignId, service.LastAccrualListRequest?.FeeCampaignId);

        await controller.GetAccrualDueDateReviewPage(21, 31, CancellationToken.None);
        Assert.Equal((21, 31), service.LastAccrualDueDateReviewRequest);

        await controller.GetSupplierAccrualsPage(null, null, "water", 40, 50, null, CancellationToken.None);
        Assert.Equal(40, service.LastSupplierAccrualListRequest?.Offset);
        Assert.Equal(50, service.LastSupplierAccrualListRequest?.Limit);

        await controller.GetMeterReadingsPage(null, null, "electricity", "12", 60, 70, CancellationToken.None);
        Assert.Equal(60, service.LastMeterReadingListRequest?.Offset);
        Assert.Equal(70, service.LastMeterReadingListRequest?.Limit);
    }

    [Fact]
    public async Task GetSummary_ReturnsSectionCountsAndPassesFiltersToService()
    {
        var summary = new FinanceSummaryDto(1500m, 400m, 2000m, 1100m, 500m, 2, 1, 3)
        {
            IncomeCount = 1,
            ExpenseCount = 1,
            SupplierAccrualCount = 4
        };
        var service = new FakeFinanceService { SummaryResult = summary };
        var controller = CreateController(service);

        var result = await controller.GetSummary(
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 30),
            "income",
            "гараж 12",
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(summary, ok.Value);
        Assert.Equal(1, Assert.IsType<FinanceSummaryDto>(ok.Value).IncomeCount);
        Assert.Equal(4, Assert.IsType<FinanceSummaryDto>(ok.Value).SupplierAccrualCount);
        Assert.Equal(new DateOnly(2026, 6, 1), service.LastSummaryRequest?.DateFrom);
        Assert.Equal(new DateOnly(2026, 6, 30), service.LastSummaryRequest?.DateTo);
        Assert.Equal("income", service.LastSummaryRequest?.OperationKind);
        Assert.Equal("гараж 12", service.LastSummaryRequest?.Search);
    }

    [Fact]
    public async Task GetIncomePaymentWarning_ReturnsPreviewAndPassesRequestToService()
    {
        var request = new IncomePaymentWarningRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new DateOnly(2026, 6, 30),
            Guid.NewGuid());
        var service = new FakeFinanceService
        {
            IncomePaymentWarningResult = FinanceResult<IncomePaymentWarningDto>.Success(
                new IncomePaymentWarningDto(true, new DateOnly(2026, 6, 1), 29, true))
        };
        var controller = CreateController(service);

        var result = await controller.GetIncomePaymentWarning(request, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var warning = Assert.IsType<IncomePaymentWarningDto>(ok.Value);
        Assert.True(warning.RequiresConfirmation);
        Assert.Equal(29, warning.DaysSincePreviousPayment);
        Assert.Same(request, service.LastIncomePaymentWarningRequest);
    }

    [Fact]
    public async Task GetIncomePaymentWarning_ReturnsNotFoundForMissingGarage()
    {
        var controller = CreateController(new FakeFinanceService
        {
            IncomePaymentWarningResult = FinanceResult<IncomePaymentWarningDto>.Failure(
                "garage_not_found",
                "Гараж для поступления не найден.")
        });

        var result = await controller.GetIncomePaymentWarning(
            new IncomePaymentWarningRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 6, 30)),
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("garage_not_found", problem.Title);
    }

    [Fact]
    public async Task GetMeterReadingYearPage_PassesCompactYearRequestToService()
    {
        var page = new MeterReadingYearPageDto([], [], 0, 25, 50);
        var service = new FakeFinanceService
        {
            MeterReadingYearPageResult = FinanceResult<MeterReadingYearPageDto>.Success(page)
        };
        var controller = CreateController(service);

        var result = await controller.GetMeterReadingYearPage(2026, "electricity", 25, 50, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(page, ok.Value);
        Assert.Equal(new MeterReadingYearRequest(2026, "electricity", 50, 25), service.LastMeterReadingYearRequest);
    }

    [Fact]
    public async Task GetMeterReadingYearPage_ReturnsBadRequestForInvalidFilter()
    {
        var service = new FakeFinanceService
        {
            MeterReadingYearPageResult = FinanceResult<MeterReadingYearPageDto>.Failure("meter_kind_invalid", "Некорректный тип счетчика.")
        };
        var controller = CreateController(service);

        var result = await controller.GetMeterReadingYearPage(2026, "gas", 0, 25, CancellationToken.None);

        var problem = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
    }

    [Fact]
    public async Task GetMeterDevices_PassesGarageAndKindToService()
    {
        var garageId = Guid.NewGuid();
        var device = new MeterDeviceDto(Guid.NewGuid(), garageId, MeterKinds.Electricity, "ЭЛ-001", new DateOnly(2026, 2, 1), null, 0m, null, Guid.NewGuid());
        var service = new FakeFinanceService { MeterDevices = [device] };
        var controller = CreateController(service);

        var result = await controller.GetMeterDevices(garageId, MeterKinds.Electricity, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(service.MeterDevices, ok.Value);
        Assert.Equal(garageId, service.LastMeterDevicesGarageId);
        Assert.Equal(MeterKinds.Electricity, service.LastMeterDevicesKind);
    }

    [Fact]
    public async Task ReplaceMeterDevice_PassesActorAndReturnsReplacement()
    {
        var garageId = Guid.NewGuid();
        var actorUserId = Guid.NewGuid();
        var request = new ReplaceMeterDeviceRequest(
            garageId, MeterKinds.Electricity, new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 15),
            "ЭЛ-002", 0m, 5m, 150m, "Замена", null, null);
        var device = new MeterDeviceDto(Guid.NewGuid(), garageId, MeterKinds.Electricity, "ЭЛ-002", request.ReplacementDate, null, 0m, null, Guid.NewGuid());
        var reading = CreateMeterReading() with { GarageId = garageId, MeterDeviceId = device.Id, MeterDeviceSerialNumber = device.SerialNumber };
        var replacement = new MeterDeviceReplacementDto(device, reading);
        var service = new FakeFinanceService
        {
            ReplaceMeterDeviceResult = FinanceResult<MeterDeviceReplacementDto>.Success(replacement)
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.ReplaceMeterDevice(request, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(replacement, ok.Value);
        Assert.Same(request, service.LastReplaceMeterDeviceRequest);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task ReplaceMeterDevice_AllowsCurrentMonthWithoutHistoricalPermission()
    {
        var request = new ReplaceMeterDeviceRequest(
            Guid.NewGuid(),
            MeterKinds.Electricity,
            new DateOnly(2026, 2, 1),
            new DateOnly(2026, 2, 14),
            "Э-2",
            0m,
            4m,
            900m,
            "Плановая замена",
            null,
            null);
        var service = new FakeFinanceService
        {
            ReplaceMeterDeviceResult = FinanceResult<MeterDeviceReplacementDto>.Success(
                new MeterDeviceReplacementDto(CreateMeterDevice(), CreateMeterReading()))
        };
        var controller = CreateController(service, businessDate: new DateOnly(2026, 2, 20));

        var result = await controller.ReplaceMeterDevice(request, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(request, service.LastReplaceMeterDeviceRequest);
    }

    [Fact]
    public async Task ReplaceMeterDevice_RequiresHistoricalPermissionForPastMonth()
    {
        var request = new ReplaceMeterDeviceRequest(
            Guid.NewGuid(),
            MeterKinds.Water,
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 1, 14),
            "В-2",
            0m,
            4m,
            900m,
            "Сверка архива",
            null,
            null);
        var service = new FakeFinanceService();
        var controller = CreateController(service, businessDate: new DateOnly(2026, 2, 20));

        var result = await controller.ReplaceMeterDevice(request, CancellationToken.None);

        Assert.IsType<ForbidResult>(result.Result);
        Assert.Null(service.LastReplaceMeterDeviceRequest);
    }

    [Fact]
    public async Task ReplaceMeterDevice_AllowsPastMonthWithHistoricalPermission()
    {
        var request = new ReplaceMeterDeviceRequest(
            Guid.NewGuid(),
            MeterKinds.Water,
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 1, 14),
            "В-2",
            0m,
            4m,
            900m,
            "Сверка архива",
            null,
            null);
        var service = new FakeFinanceService
        {
            ReplaceMeterDeviceResult = FinanceResult<MeterDeviceReplacementDto>.Success(
                new MeterDeviceReplacementDto(CreateMeterDevice(), CreateMeterReading()))
        };
        var controller = CreateController(
            service,
            businessDate: new DateOnly(2026, 2, 20),
            permissions: [SystemPermissions.HistoricalMeterReadingsCorrect]);

        var result = await controller.ReplaceMeterDevice(request, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(request, service.LastReplaceMeterDeviceRequest);
    }

    [Fact]
    public async Task ReplaceMeterDevice_ReturnsConflictForConcurrentChange()
    {
        var controller = CreateController(new FakeFinanceService
        {
            ReplaceMeterDeviceResult = FinanceResult<MeterDeviceReplacementDto>.Failure("meter_device_conflict", "Обновите страницу.")
        });

        var result = await controller.ReplaceMeterDevice(
            new ReplaceMeterDeviceRequest(Guid.NewGuid(), MeterKinds.Water, new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 1), "В-2", 0m, 1m, 10m, "Замена", null, null),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status409Conflict, conflict.StatusCode);
    }

    [Fact]
    public async Task GetGarageBalanceHistory_PassesGarageAndPeriodToService()
    {
        var garageId = Guid.NewGuid();
        var history = CreateGarageBalanceHistory(garageId);
        var service = new FakeFinanceService
        {
            GarageBalanceHistoryResult = FinanceResult<GarageBalanceHistoryDto>.Success(history)
        };
        var controller = CreateController(service);

        var result = await controller.GetGarageBalanceHistory(garageId, new DateOnly(2026, 6, 1), new DateOnly(2026, 7, 1), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(history, ok.Value);
        Assert.Equal(garageId, service.LastGarageBalanceHistoryGarageId);
        Assert.Equal(new DateOnly(2026, 6, 1), service.LastGarageBalanceHistoryRequest?.MonthFrom);
        Assert.Equal(new DateOnly(2026, 7, 1), service.LastGarageBalanceHistoryRequest?.MonthTo);
    }

    [Fact]
    public async Task GetGarageBalanceHistory_ReturnsNotFoundForMissingGarage()
    {
        var controller = CreateController(new FakeFinanceService
        {
            GarageBalanceHistoryResult = FinanceResult<GarageBalanceHistoryDto>.Failure("garage_not_found", "Гараж не найден.")
        });

        var result = await controller.GetGarageBalanceHistory(Guid.NewGuid(), new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 1), CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("garage_not_found", problem.Title);
    }

    [Fact]
    public async Task GetGarageBalanceHistory_ReturnsBadRequestForInvalidPeriod()
    {
        var controller = CreateController(new FakeFinanceService
        {
            GarageBalanceHistoryResult = FinanceResult<GarageBalanceHistoryDto>.Failure("balance_history_period_invalid", "Дата начала истории баланса не может быть позже даты окончания.")
        });

        var result = await controller.GetGarageBalanceHistory(Guid.NewGuid(), new DateOnly(2026, 7, 1), new DateOnly(2026, 6, 1), CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
        Assert.Equal("balance_history_period_invalid", problem.Title);
    }

    [Fact]
    public async Task GetGarageOverdueDebt_ReturnsBreakdownAndPassesGarageToService()
    {
        var garageId = Guid.NewGuid();
        var breakdown = new GarageOverdueDebtDto(
            garageId,
            "12",
            "Иванов Иван",
            new DateOnly(2026, 7, 17),
            300m,
            [new GarageOverdueDebtRowDto("accrual", Guid.NewGuid(), "Вода", new DateOnly(2026, 5, 1), new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 11), 500m, 200m, 300m)], 900m);
        var service = new FakeFinanceService
        {
            GarageOverdueDebtResult = FinanceResult<GarageOverdueDebtDto>.Success(breakdown)
        };
        var controller = CreateController(service);

        var result = await controller.GetGarageOverdueDebt(garageId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(breakdown, ok.Value);
        var json = System.Text.Json.JsonSerializer.SerializeToElement(breakdown, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        Assert.Equal(900m, json.GetProperty("balance").GetDecimal());
        Assert.Equal(garageId, service.LastGarageOverdueDebtGarageId);
    }

    [Fact]
    public async Task GetGarageOverdueDebt_ReturnsNotFoundForMissingGarage()
    {
        var service = new FakeFinanceService
        {
            GarageOverdueDebtResult = FinanceResult<GarageOverdueDebtDto>.Failure("garage_not_found", "Гараж не найден.")
        };
        var controller = CreateController(service);

        var result = await controller.GetGarageOverdueDebt(Guid.NewGuid(), CancellationToken.None);

        var problem = Assert.IsType<NotFoundObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status404NotFound, problem.StatusCode);
    }

    [Fact]
    public async Task GetGarageFullPaymentQuote_ReturnsAuthoritativeDebtAndPassesGarageToService()
    {
        var garageId = Guid.NewGuid();
        var quote = new GarageFullPaymentQuoteDto(
            garageId,
            "102",
            "Тестовый владелец",
            3800m,
            [new GarageFullPaymentQuoteLineDto(Guid.NewGuid(), "Внеочередной вывоз мусора", new DateOnly(2026, 8, 1), 3000m)],
            new DateOnly(2026, 9, 1));
        var service = new FakeFinanceService
        {
            GarageFullPaymentQuoteResult = FinanceResult<GarageFullPaymentQuoteDto>.Success(quote)
        };

        var result = await CreateController(service).GetGarageFullPaymentQuote(garageId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(quote, ok.Value);
        Assert.Equal(garageId, service.LastGarageFullPaymentQuoteGarageId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetGarageIncomeWorksheet_PassesGaragePeriodAndRefreshModeToService(bool refreshOnly)
    {
        var garageId = Guid.NewGuid();
        var worksheet = new GarageIncomeWorksheetDto(
            garageId,
            "12",
            "Иванов Иван",
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 7, 1),
            250m,
            250m,
            250m,
            1000m,
            400m,
            0m,
            600m,
            850m,
            850m,
            []);
        var service = new FakeFinanceService
        {
            GarageIncomeWorksheetResult = FinanceResult<GarageIncomeWorksheetDto>.Success(worksheet)
        };
        var controller = CreateController(service);

        var result = await controller.GetGarageIncomeWorksheet(garageId, new DateOnly(2026, 6, 1), new DateOnly(2026, 7, 1), CancellationToken.None, refreshOnly);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(worksheet, ok.Value);
        Assert.Equal(garageId, service.LastGarageIncomeWorksheetGarageId);
        Assert.Equal(new DateOnly(2026, 6, 1), service.LastGarageIncomeWorksheetRequest?.MonthFrom);
        Assert.Equal(new DateOnly(2026, 7, 1), service.LastGarageIncomeWorksheetRequest?.MonthTo);
        Assert.Equal(refreshOnly, service.LastGarageIncomeWorksheetRequest?.RefreshOnly);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetGarageIncomeWorksheet_ReturnsNotFoundForMissingGarage(bool refreshOnly)
    {
        var controller = CreateController(new FakeFinanceService
        {
            GarageIncomeWorksheetResult = FinanceResult<GarageIncomeWorksheetDto>.Failure("garage_not_found", "Гараж не найден.")
        });

        var result = await controller.GetGarageIncomeWorksheet(Guid.NewGuid(), new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 1), CancellationToken.None, refreshOnly);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("garage_not_found", problem.Title);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetGarageIncomeWorksheet_ReturnsBadRequestForInvalidPeriod(bool refreshOnly)
    {
        var controller = CreateController(new FakeFinanceService
        {
            GarageIncomeWorksheetResult = FinanceResult<GarageIncomeWorksheetDto>.Failure("income_worksheet_period_invalid", "Дата начала формы поступлений не может быть позже даты окончания.")
        });

        var result = await controller.GetGarageIncomeWorksheet(Guid.NewGuid(), new DateOnly(2026, 7, 1), new DateOnly(2026, 6, 1), CancellationToken.None, refreshOnly);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
        Assert.Equal("income_worksheet_period_invalid", problem.Title);
    }

    [Fact]
    public async Task CalculateGarageIncomeWorksheet_PassesGaragePeriodAndActorToService()
    {
        var garageId = Guid.NewGuid();
        var actorUserId = Guid.NewGuid();
        var request = new GarageIncomeWorksheetRequest(
            new DateOnly(2024, 2, 1),
            new DateOnly(2024, 3, 1));
        var worksheet = new GarageIncomeWorksheetDto(
            garageId,
            "12",
            "Owner",
            request.MonthFrom!.Value,
            request.MonthTo!.Value,
            0m,
            0m,
            0m,
            100m,
            0m,
            0m,
            100m,
            100m,
            100m,
            []);
        var service = new FakeFinanceService
        {
            GarageIncomeWorksheetResult = FinanceResult<GarageIncomeWorksheetDto>.Success(worksheet)
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CalculateGarageIncomeWorksheet(
            garageId,
            request,
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(worksheet, ok.Value);
        Assert.Equal(garageId, service.LastGarageIncomeWorksheetGarageId);
        Assert.Same(request, service.LastGarageIncomeWorksheetRequest);
        Assert.Equal(actorUserId, service.LastGarageIncomeWorksheetActorUserId);
    }

    [Fact]
    public async Task CalculateGarageIncomeWorksheet_ReturnsNotFoundForMissingGarage()
    {
        var controller = CreateController(new FakeFinanceService
        {
            GarageIncomeWorksheetResult = FinanceResult<GarageIncomeWorksheetDto>.Failure(
                "garage_not_found",
                "Garage was not found.")
        });

        var result = await controller.CalculateGarageIncomeWorksheet(
            Guid.NewGuid(),
            new GarageIncomeWorksheetRequest(new DateOnly(2024, 2, 1), new DateOnly(2024, 2, 1)),
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("garage_not_found", problem.Title);
    }

    [Fact]
    public async Task GarageAnnualPaymentsEndpoints_PassGarageYearAndActorToService()
    {
        var garageId = Guid.NewGuid();
        var actorUserId = Guid.NewGuid();
        var annualPayments = new GarageAnnualPaymentsDto(
            garageId,
            "12",
            "Иванов Иван",
            2026,
            900m,
            0m,
            900m,
            []);
        var service = new FakeFinanceService
        {
            GarageAnnualPaymentsResult = FinanceResult<GarageAnnualPaymentsDto>.Success(annualPayments)
        };
        var controller = CreateController(service, actorUserId);

        var read = await controller.GetGarageAnnualPayments(garageId, 2026, CancellationToken.None);
        var calculated = await controller.CalculateGarageAnnualPayments(garageId, 2026, CancellationToken.None);

        Assert.Same(annualPayments, Assert.IsType<OkObjectResult>(read.Result).Value);
        Assert.Same(annualPayments, Assert.IsType<OkObjectResult>(calculated.Result).Value);
        Assert.Equal(garageId, service.LastGarageAnnualPaymentsGarageId);
        Assert.Equal(2026, service.LastGarageAnnualPaymentsYear);
        Assert.Equal(actorUserId, service.LastGarageAnnualPaymentsActorUserId);
    }

    [Fact]
    public async Task PreviewGarageAnnualPayments_PassesGarageParametersToService()
    {
        var preview = new GarageAnnualPaymentPreviewDto(2026, []);
        var service = new FakeFinanceService
        {
            GarageAnnualPaymentPreviewResult = FinanceResult<GarageAnnualPaymentPreviewDto>.Success(preview)
        };
        var request = new GarageAnnualPaymentPreviewRequest(3, 2, 10m, 20m);

        var result = await CreateController(service).PreviewGarageAnnualPayments(request, CancellationToken.None);

        Assert.Same(preview, Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(request, service.LastGarageAnnualPaymentPreviewRequest);
    }

    [Fact]
    public async Task GarageAnnualPaymentsEndpoints_MapInvalidYearAndMissingGarage()
    {
        var invalid = await CreateController(new FakeFinanceService
        {
            GarageAnnualPaymentsResult = FinanceResult<GarageAnnualPaymentsDto>.Failure(
                "annual_payment_year_invalid",
                "Неверный год.")
        }).GetGarageAnnualPayments(Guid.NewGuid(), 1999, CancellationToken.None);
        var missing = await CreateController(new FakeFinanceService
        {
            GarageAnnualPaymentsResult = FinanceResult<GarageAnnualPaymentsDto>.Failure(
                "garage_not_found",
                "Гараж не найден.")
        }).CalculateGarageAnnualPayments(Guid.NewGuid(), 2026, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(invalid.Result);
        Assert.IsType<NotFoundObjectResult>(missing.Result);
    }

    [Fact]
    public async Task GetExpenseWorksheet_PassesAccountingMonthToService()
    {
        var worksheet = new ExpenseWorksheetDto(
            new DateOnly(2026, 6, 1),
            1000m,
            400m,
            600m,
            1200m,
            200m,
            0m,
            800m,
            []);
        var service = new FakeFinanceService
        {
            ExpenseWorksheetResult = FinanceResult<ExpenseWorksheetDto>.Success(worksheet)
        };
        var controller = CreateController(service);

        var result = await controller.GetExpenseWorksheet(new DateOnly(2026, 6, 1), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(worksheet, ok.Value);
        Assert.Equal(new DateOnly(2026, 6, 1), service.LastExpenseWorksheetRequest?.AccountingMonth);
    }

    [Fact]
    public async Task GetExpenseWorksheet_PassesSelectedPeriodToService()
    {
        var worksheet = new ExpenseWorksheetDto(
            new DateOnly(2026, 12, 1), 0m, 0m, 0m, 0m, 0m, 0m, 0m, []);
        var service = new FakeFinanceService
        {
            ExpenseWorksheetResult = FinanceResult<ExpenseWorksheetDto>.Success(worksheet)
        };
        var controller = CreateController(service);

        var result = await controller.GetExpenseWorksheet(
            null,
            CancellationToken.None,
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 12, 1));

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(new DateOnly(2026, 1, 1), service.LastExpenseWorksheetRequest?.MonthFrom);
        Assert.Equal(new DateOnly(2026, 12, 1), service.LastExpenseWorksheetRequest?.MonthTo);
    }

    [Fact]
    public async Task GetExpenseWorksheetSupplierBreakdown_PassesFiltersAndPagingToService()
    {
        var supplierId = Guid.NewGuid();
        var expenseTypeId = Guid.NewGuid();
        var monthFrom = new DateOnly(2026, 6, 1);
        var monthTo = new DateOnly(2026, 8, 1);
        var breakdown = new ExpenseWorksheetSupplierBreakdownDto(
            supplierId,
            expenseTypeId,
            monthFrom,
            monthTo,
            1250m,
            400m,
            [],
            3,
            25,
            25);
        var service = new FakeFinanceService
        {
            ExpenseWorksheetSupplierBreakdownResult = FinanceResult<ExpenseWorksheetSupplierBreakdownDto>.Success(breakdown)
        };
        var controller = CreateController(service);

        var result = await controller.GetExpenseWorksheetSupplierBreakdown(
            supplierId,
            expenseTypeId,
            monthFrom,
            monthTo,
            25,
            25,
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(breakdown, ok.Value);
        Assert.Equal(supplierId, service.LastExpenseWorksheetSupplierBreakdownRequest?.SupplierId);
        Assert.Equal(expenseTypeId, service.LastExpenseWorksheetSupplierBreakdownRequest?.ExpenseTypeId);
        Assert.Equal(monthFrom, service.LastExpenseWorksheetSupplierBreakdownRequest?.MonthFrom);
        Assert.Equal(monthTo, service.LastExpenseWorksheetSupplierBreakdownRequest?.MonthTo);
        Assert.Equal(25, service.LastExpenseWorksheetSupplierBreakdownRequest?.Offset);
        Assert.Equal(25, service.LastExpenseWorksheetSupplierBreakdownRequest?.Limit);
    }

    [Fact]
    public async Task GetExpenseWorksheetStaffBreakdown_PassesFiltersAndPagingToService()
    {
        var staffMemberId = Guid.NewGuid();
        var expenseTypeId = Guid.NewGuid();
        var monthFrom = new DateOnly(2026, 7, 1);
        var monthTo = new DateOnly(2026, 8, 1);
        var breakdown = new ExpenseWorksheetStaffBreakdownDto(
            staffMemberId,
            expenseTypeId,
            monthFrom,
            monthTo,
            90000m,
            5123m,
            2111m,
            93012m,
            48002m,
            [],
            6,
            0,
            25);
        var service = new FakeFinanceService
        {
            ExpenseWorksheetStaffBreakdownResult = FinanceResult<ExpenseWorksheetStaffBreakdownDto>.Success(breakdown)
        };
        var controller = CreateController(service);

        var result = await controller.GetExpenseWorksheetStaffBreakdown(
            staffMemberId,
            expenseTypeId,
            monthFrom,
            monthTo,
            0,
            25,
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(breakdown, ok.Value);
        Assert.Equal(staffMemberId, service.LastExpenseWorksheetStaffBreakdownRequest?.StaffMemberId);
        Assert.Equal(expenseTypeId, service.LastExpenseWorksheetStaffBreakdownRequest?.ExpenseTypeId);
        Assert.Equal(monthFrom, service.LastExpenseWorksheetStaffBreakdownRequest?.MonthFrom);
        Assert.Equal(monthTo, service.LastExpenseWorksheetStaffBreakdownRequest?.MonthTo);
        Assert.Equal(0, service.LastExpenseWorksheetStaffBreakdownRequest?.Offset);
        Assert.Equal(25, service.LastExpenseWorksheetStaffBreakdownRequest?.Limit);
    }

    [Fact]
    public async Task GetExpenseWorksheetStaffBreakdown_AllowsAllEmployeeExpenseTypes()
    {
        var staffMemberId = Guid.NewGuid();
        var month = new DateOnly(2026, 8, 1);
        var breakdown = new ExpenseWorksheetStaffBreakdownDto(
            staffMemberId,
            null,
            month,
            month,
            45000m,
            0m,
            0m,
            45000m,
            10000m,
            [],
            2,
            0,
            25);
        var service = new FakeFinanceService
        {
            ExpenseWorksheetStaffBreakdownResult = FinanceResult<ExpenseWorksheetStaffBreakdownDto>.Success(breakdown)
        };
        var controller = CreateController(service);

        var result = await controller.GetExpenseWorksheetStaffBreakdown(
            staffMemberId,
            null,
            month,
            month,
            0,
            25,
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Null(service.LastExpenseWorksheetStaffBreakdownRequest?.ExpenseTypeId);
    }

    [Fact]
    public async Task GetExpenseWorksheetStaffBreakdown_MapsInvalidPeriodToBadRequest()
    {
        var service = new FakeFinanceService
        {
            ExpenseWorksheetStaffBreakdownResult = FinanceResult<ExpenseWorksheetStaffBreakdownDto>.Failure(
                "expense_worksheet_staff_breakdown_period_invalid",
                "Некорректный период.")
        };
        var controller = CreateController(service);

        var result = await controller.GetExpenseWorksheetStaffBreakdown(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new DateOnly(2026, 8, 1),
            new DateOnly(2026, 7, 1),
            null,
            null,
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
        Assert.Equal("Некорректный период.", problem.Detail);
    }

    [Fact]
    public async Task CreateIncome_PassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var operation = CreateOperation("income");
        var service = new FakeFinanceService
        {
            CreateIncomeResult = FinanceResult<FinancialOperationDto>.Success(operation)
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateIncome(
            new CreateIncomeOperationRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 6, 19), new DateOnly(2026, 6, 1), 100m, "1", null),
            CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task CreateGarageDebtPayment_PassesActorUserIdAndRequestToService()
    {
        var actorUserId = Guid.NewGuid();
        var operation = CreateOperation("income");
        var request = new CreateGarageDebtPaymentRequest(Guid.NewGuid(), new DateOnly(2026, 6, 19), new DateOnly(2026, 6, 1), 900m, "Оплата долга");
        var service = new FakeFinanceService
        {
            CreateGarageDebtPaymentResult = FinanceResult<FinancialOperationDto>.Success(operation)
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateGarageDebtPayment(request, CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Same(request, service.LastGarageDebtPaymentRequest);
    }

    [Fact]
    public async Task CreateGarageDebtPayment_ReturnsNotFoundForMissingGarage()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CreateGarageDebtPaymentResult = FinanceResult<FinancialOperationDto>.Failure("garage_not_found", "Гараж не найден.")
        });

        var result = await controller.CreateGarageDebtPayment(
            new CreateGarageDebtPaymentRequest(Guid.NewGuid(), new DateOnly(2026, 6, 19), new DateOnly(2026, 6, 1), 900m, "Оплата долга"),
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("garage_not_found", problem.Title);
    }

    [Fact]
    public async Task CreateFullGaragePayment_PassesActorAndWholeBatchToService()
    {
        var actorUserId = Guid.NewGuid();
        var receiptBatchId = Guid.NewGuid();
        var request = new CreateFullGaragePaymentRequest(
            Guid.NewGuid(),
            new DateOnly(2026, 7, 12),
            [new CreateFullGaragePaymentLineRequest(Guid.NewGuid(), new DateOnly(2026, 7, 1), 900m, "Полная оплата")],
            receiptBatchId);
        var dto = new FullGaragePaymentDto(receiptBatchId, 900m, [CreateOperation("income")]);
        var service = new FakeFinanceService
        {
            CreateFullGaragePaymentResult = FinanceResult<FullGaragePaymentDto>.Success(dto)
        };

        var result = await CreateController(service, actorUserId)
            .CreateFullGaragePayment(request, CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Same(dto, created.Value);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Same(request, service.LastFullGaragePaymentRequest);
    }

    [Fact]
    public async Task CreateFullGaragePayment_MapsValidationAndMissingIncomeTypeErrors()
    {
        var request = new CreateFullGaragePaymentRequest(
            Guid.NewGuid(),
            new DateOnly(2026, 7, 12),
            [new CreateFullGaragePaymentLineRequest(Guid.NewGuid(), new DateOnly(2026, 7, 1), 900m, null)]);
        var invalid = await CreateController(new FakeFinanceService
        {
            CreateFullGaragePaymentResult = FinanceResult<FullGaragePaymentDto>.Failure(
                "full_payment_amount_invalid",
                "Некорректная сумма.")
        }).CreateFullGaragePayment(request, CancellationToken.None);
        var missing = await CreateController(new FakeFinanceService
        {
            CreateFullGaragePaymentResult = FinanceResult<FullGaragePaymentDto>.Failure(
                "income_type_not_found",
                "Вид поступления не найден.")
        }).CreateFullGaragePayment(request, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(invalid.Result);
        Assert.IsType<NotFoundObjectResult>(missing.Result);
    }

    [Fact]
    public async Task CreateGarageDebtPayment_ReturnsConflictForDuplicateOperation()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CreateGarageDebtPaymentResult = FinanceResult<FinancialOperationDto>.Failure("operation_duplicate", "Операция уже внесена.")
        });

        var result = await controller.CreateGarageDebtPayment(
            new CreateGarageDebtPaymentRequest(Guid.NewGuid(), new DateOnly(2026, 6, 19), new DateOnly(2026, 6, 1), 900m, "Оплата долга"),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("operation_duplicate", problem.Title);
    }

    [Fact]
    public async Task UpdateIncome_ReturnsOkAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var operationId = Guid.NewGuid();
        var service = new FakeFinanceService
        {
            UpdateIncomeResult = FinanceResult<FinancialOperationDto>.Success(CreateOperation("income", operationId, amount: 350m))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.UpdateIncome(
            operationId,
            new CreateIncomeOperationRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 6, 20), new DateOnly(2026, 6, 1), 350m, "PAY-20", "Исправили сумму"),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<FinancialOperationDto>(ok.Value);
        Assert.Equal(operationId, dto.Id);
        Assert.Equal("income", dto.OperationKind);
        Assert.Equal(350m, dto.Amount);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(operationId, service.LastUpdatedOperationId);
    }

    [Fact]
    public async Task UpdateIncome_ReturnsConflictForStaleVersion()
    {
        var operationId = Guid.NewGuid();
        var controller = CreateController(new FakeFinanceService
        {
            UpdateIncomeResult = FinanceResult<FinancialOperationDto>.Failure(
                "operation_version_conflict",
                "Поступление уже изменено другим пользователем.")
        });

        var result = await controller.UpdateIncome(
            operationId,
            new CreateIncomeOperationRequest(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new DateOnly(2026, 9, 11),
                new DateOnly(2026, 9, 1),
                350m,
                null,
                null,
                ExpectedVersion: Guid.NewGuid()),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        Assert.Equal("operation_version_conflict", Assert.IsType<ProblemDetails>(conflict.Value).Title);
    }

    [Fact]
    public async Task CreateExpense_ReturnsConflictForDuplicateOperation()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CreateExpenseResult = FinanceResult<FinancialOperationDto>.Failure("operation_duplicate", "Операция уже внесена.")
        });

        var result = await controller.CreateExpense(
            new CreateExpenseOperationRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 6, 19), new DateOnly(2026, 6, 1), 100m, "1", null),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("operation_duplicate", problem.Title);
    }

    [Fact]
    public async Task CreateExpense_ReturnsConflictWhenBankAmountIsInsufficient()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CreateExpenseResult = FinanceResult<FinancialOperationDto>.Failure("bank_amount_insufficient", "Недостаточно денег на банковском счете.")
        });

        var result = await controller.CreateExpense(
            new CreateExpenseOperationRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 6, 19), new DateOnly(2026, 6, 1), 100m, "1", null),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("bank_amount_insufficient", problem.Title);
    }

    [Fact]
    public async Task CreateExpense_ReturnsConflictWhenCashAmountIsInsufficient()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CreateExpenseResult = FinanceResult<FinancialOperationDto>.Failure("cash_amount_insufficient", "Недостаточно денег в кассе.")
        });

        var result = await controller.CreateExpense(
            new CreateExpenseOperationRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 6, 19), new DateOnly(2026, 6, 1), 100m, "1", null),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("cash_amount_insufficient", problem.Title);
    }

    [Fact]
    public async Task UpdateExpense_ReturnsOkAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var operationId = Guid.NewGuid();
        var service = new FakeFinanceService
        {
            UpdateExpenseResult = FinanceResult<FinancialOperationDto>.Success(CreateOperation("expense", operationId, amount: 700m))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.UpdateExpense(
            operationId,
            new CreateExpenseOperationRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 6, 21), new DateOnly(2026, 6, 1), 700m, "EXP-21", "Исправили выплату"),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<FinancialOperationDto>(ok.Value);
        Assert.Equal(operationId, dto.Id);
        Assert.Equal("expense", dto.OperationKind);
        Assert.Equal(700m, dto.Amount);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(operationId, service.LastUpdatedOperationId);
    }

    [Fact]
    public async Task CreateStaffPayment_PassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var operation = CreateOperation("expense");
        var request = new CreateStaffPaymentRequest(Guid.NewGuid(), new DateOnly(2026, 6, 25), new DateOnly(2026, 6, 1), 25000m, "PAY-1", "Аванс");
        var service = new FakeFinanceService
        {
            CreateStaffPaymentResult = FinanceResult<FinancialOperationDto>.Success(operation)
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateStaffPayment(request, CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Same(request, service.LastStaffPaymentRequest);
    }

    [Fact]
    public async Task UpdateStaffPayment_PassesVersionAndActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var operationId = Guid.NewGuid();
        var expectedVersion = Guid.NewGuid();
        var request = new UpdateStaffPaymentRequest(Guid.NewGuid(), new DateOnly(2026, 6, 26), new DateOnly(2026, 6, 1), 23000m, "PAY-1", "Исправлено", expectedVersion);
        var service = new FakeFinanceService
        {
            UpdateStaffPaymentResult = FinanceResult<FinancialOperationDto>.Success(CreateOperation("expense", operationId, amount: 23000m))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.UpdateStaffPayment(operationId, request, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(operationId, service.LastUpdatedOperationId);
        Assert.Same(request, service.LastUpdatedStaffPaymentRequest);
        Assert.Equal(expectedVersion, service.LastUpdatedStaffPaymentRequest!.ExpectedVersion);
    }

    [Fact]
    public async Task UpdateStaffPayment_ReturnsForbiddenWhenAdministratorDisabledEditing()
    {
        var service = new FakeFinanceService
        {
            UpdateStaffPaymentResult = FinanceResult<FinancialOperationDto>.Failure(
                "payout_editing_disabled",
                "Редактирование выплат отключено администратором.")
        };
        var controller = CreateController(service, Guid.NewGuid());

        var result = await controller.UpdateStaffPayment(
            Guid.NewGuid(),
            new UpdateStaffPaymentRequest(Guid.NewGuid(), new DateOnly(2026, 6, 26), new DateOnly(2026, 6, 1), 23000m, null, null, Guid.NewGuid()),
            CancellationToken.None);

        var forbidden = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task CreateStaffSalaryAdjustment_ReturnsCreatedAndPassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var staffMemberId = Guid.NewGuid();
        var month = new DateOnly(2026, 6, 1);
        var request = new CreateStaffSalaryAdjustmentRequest(staffMemberId, month, "bonus", 5000m, "PR-1", "За качественную работу");
        var adjustment = new StaffSalaryAdjustmentDto(
            Guid.NewGuid(),
            staffMemberId,
            "Петрова Ольга",
            month,
            "bonus",
            5000m,
            "PR-1",
            "За качественную работу");
        var service = new FakeFinanceService
        {
            CreateStaffSalaryAdjustmentResult = FinanceResult<StaffSalaryAdjustmentDto>.Success(adjustment)
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateStaffSalaryAdjustment(request, CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(nameof(FinanceController.GetExpenseWorksheet), created.ActionName);
        Assert.Same(adjustment, created.Value);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Same(request, service.LastStaffSalaryAdjustmentRequest);
    }

    [Theory]
    [InlineData("staff_member_not_found", 404)]
    [InlineData("staff_penalty_exceeds_available", 409)]
    [InlineData("staff_salary_adjustment_type_invalid", 400)]
    public async Task CreateStaffSalaryAdjustment_MapsServiceErrors(string errorCode, int expectedStatus)
    {
        var controller = CreateController(new FakeFinanceService
        {
            CreateStaffSalaryAdjustmentResult = FinanceResult<StaffSalaryAdjustmentDto>.Failure(errorCode, "Ошибка")
        });

        var result = await controller.CreateStaffSalaryAdjustment(
            new CreateStaffSalaryAdjustmentRequest(Guid.NewGuid(), new DateOnly(2026, 6, 1), "bonus", 100m, null, "Основание"),
            CancellationToken.None);

        var problemResult = Assert.IsAssignableFrom<ObjectResult>(result.Result);
        Assert.Equal(expectedStatus, problemResult.StatusCode);
        Assert.Equal(errorCode, Assert.IsType<ProblemDetails>(problemResult.Value).Title);
    }

    [Fact]
    public async Task UpdateStaffSalaryAdjustment_ReturnsUpdatedRecord()
    {
        var adjustmentId = Guid.NewGuid();
        var version = Guid.NewGuid();
        var request = new UpdateStaffSalaryAdjustmentRequest(Guid.NewGuid(), new DateOnly(2026, 6, 1), "bonus", 500m, null, "Основание", version);
        var adjustment = new StaffSalaryAdjustmentDto(adjustmentId, request.StaffMemberId, "Петрова Ольга", request.AccountingMonth, "bonus", 500m, null, "Основание", Version: Guid.NewGuid());
        var controller = CreateController(new FakeFinanceService
        {
            UpdateStaffSalaryAdjustmentResult = FinanceResult<StaffSalaryAdjustmentDto>.Success(adjustment)
        });

        var result = await controller.UpdateStaffSalaryAdjustment(adjustmentId, request, CancellationToken.None);

        Assert.Same(adjustment, Assert.IsType<OkObjectResult>(result.Result).Value);
    }

    [Fact]
    public async Task CancelStaffSalaryAdjustment_MapsVersionConflict()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CancelStaffSalaryAdjustmentResult = FinanceResult<StaffSalaryAdjustmentDto>.Failure("staff_salary_adjustment_version_conflict", "Конфликт")
        });

        var result = await controller.CancelStaffSalaryAdjustment(
            Guid.NewGuid(),
            new CancelStaffSalaryAdjustmentRequest("Ошибка", Guid.NewGuid()),
            CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result.Result);
    }

    [Fact]
    public async Task RestoreStaffSalaryAdjustment_MapsMissingRecord()
    {
        var controller = CreateController(new FakeFinanceService
        {
            RestoreStaffSalaryAdjustmentResult = FinanceResult<StaffSalaryAdjustmentDto>.Failure("staff_salary_adjustment_not_found", "Не найдено")
        });

        var result = await controller.RestoreStaffSalaryAdjustment(
            Guid.NewGuid(),
            new RestoreStaffSalaryAdjustmentRequest(Guid.NewGuid()),
            CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result.Result);
    }

    [Fact]
    public async Task CreateCashBankTransfer_ReturnsCreatedAndPassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var request = new CreateCashBankTransferRequest(new DateOnly(2026, 6, 15), 3000m, "Инкассация");
        var transfer = new CashBankTransferDto(
            Guid.NewGuid(),
            request.TransferDate,
            request.Amount,
            request.Comment,
            DateTimeOffset.UtcNow);
        var service = new FakeFinanceService
        {
            CreateCashBankTransferResult = FinanceResult<CashBankTransferDto>.Success(transfer)
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateCashBankTransfer(request, CancellationToken.None);

        var created = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        Assert.Same(transfer, created.Value);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Same(request, service.LastCashBankTransferRequest);
    }

    [Theory]
    [InlineData("cash_bank_transfer_date_required", 400)]
    [InlineData("cash_amount_insufficient", 409)]
    public async Task CreateCashBankTransfer_MapsServiceErrors(string errorCode, int expectedStatus)
    {
        var controller = CreateController(new FakeFinanceService
        {
            CreateCashBankTransferResult = FinanceResult<CashBankTransferDto>.Failure(errorCode, "Ошибка")
        });

        var result = await controller.CreateCashBankTransfer(
            new CreateCashBankTransferRequest(new DateOnly(2026, 6, 15), 100m, null),
            CancellationToken.None);

        var problemResult = Assert.IsAssignableFrom<ObjectResult>(result.Result);
        Assert.Equal(expectedStatus, problemResult.StatusCode);
        Assert.Equal(errorCode, Assert.IsType<ProblemDetails>(problemResult.Value).Title);
    }

    [Fact]
    public async Task CancelOperation_PassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var operation = CreateOperation("income");
        var service = new FakeFinanceService
        {
            CancelOperationResult = FinanceResult<FinancialOperationDto>.Success(operation)
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CancelOperation(operation.Id, new CancelFinanceEntryRequest("Ошибка документа"), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(operation, ok.Value);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(operation.Id, service.LastCanceledOperationId);
        Assert.Equal("Ошибка документа", service.LastCancelRequest?.Reason);
    }

    [Fact]
    public async Task CancelOperation_ReturnsConflictForAlreadyCanceledOperation()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CancelOperationResult = FinanceResult<FinancialOperationDto>.Failure("operation_already_canceled", "Операция уже отменена.")
        });

        var result = await controller.CancelOperation(Guid.NewGuid(), new CancelFinanceEntryRequest("Повторная отмена"), CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("operation_already_canceled", problem.Title);
    }

    [Fact]
    public async Task CancelOperation_ReturnsNotFoundForMissingOperation()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CancelOperationResult = FinanceResult<FinancialOperationDto>.Failure("operation_not_found", "Операция не найдена.")
        });

        var result = await controller.CancelOperation(Guid.NewGuid(), new CancelFinanceEntryRequest("Нет операции"), CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("operation_not_found", problem.Title);
    }

    [Fact]
    public async Task CancelOperation_ReturnsBadRequestForMissingCancelBody()
    {
        var service = new FakeFinanceService();
        var controller = CreateController(service);

        var result = await controller.CancelOperation(Guid.NewGuid(), null, CancellationToken.None);

        AssertCancelReasonBadRequest(result, "operation_cancel_reason_required");
        Assert.Null(service.LastCancelRequest);
        Assert.Null(service.LastCanceledOperationId);
    }

    [Fact]
    public async Task RestoreOperation_PassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var operation = CreateOperation("income") with { IsCanceled = false };
        var service = new FakeFinanceService
        {
            RestoreOperationResult = FinanceResult<FinancialOperationDto>.Success(operation)
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.RestoreOperation(operation.Id, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(operation, ok.Value);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(operation.Id, service.LastRestoredOperationId);
    }

    [Fact]
    public async Task RestoreOperation_ReturnsConflictForActiveOperation()
    {
        var controller = CreateController(new FakeFinanceService
        {
            RestoreOperationResult = FinanceResult<FinancialOperationDto>.Failure("operation_not_canceled", "Операция уже активна.")
        });

        var result = await controller.RestoreOperation(Guid.NewGuid(), CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("operation_not_canceled", problem.Title);
    }

    [Fact]
    public async Task RestoreOperation_ReturnsNotFoundForMissingOperation()
    {
        var controller = CreateController(new FakeFinanceService
        {
            RestoreOperationResult = FinanceResult<FinancialOperationDto>.Failure("operation_not_found", "Операция не найдена.")
        });

        var result = await controller.RestoreOperation(Guid.NewGuid(), CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("operation_not_found", problem.Title);
    }

    [Fact]
    public async Task CreateIncome_ReturnsNotFoundForMissingGarage()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CreateIncomeResult = FinanceResult<FinancialOperationDto>.Failure("garage_not_found", "Гараж не найден.")
        });

        var result = await controller.CreateIncome(
            new CreateIncomeOperationRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 6, 19), new DateOnly(2026, 6, 1), 100m, null, null),
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("garage_not_found", problem.Title);
    }

    [Fact]
    public async Task CreateAccrual_ReturnsConflictForDuplicateAccrual()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CreateAccrualResult = FinanceResult<AccrualDto>.Failure("accrual_duplicate", "Начисление уже внесено.")
        });

        var result = await controller.CreateAccrual(
            new CreateAccrualRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 6, 1), 100m, "regular", null),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("accrual_duplicate", problem.Title);
    }

    [Fact]
    public async Task CreateAccrual_PassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var service = new FakeFinanceService
        {
            CreateAccrualResult = FinanceResult<AccrualDto>.Success(CreateAccrual())
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateAccrual(
            new CreateAccrualRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 6, 1), 100m, "regular", null),
            CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task CreateIncome_ReturnsConflictForReceiptBatchReuse()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CreateIncomeResult = FinanceResult<FinancialOperationDto>.Failure("receipt_batch_conflict", "Пакет уже используется.")
        });

        var result = await controller.CreateIncome(
            new CreateIncomeOperationRequest(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new DateOnly(2026, 6, 19),
                new DateOnly(2026, 6, 1),
                100m,
                null,
                null,
                Guid.NewGuid()),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("receipt_batch_conflict", problem.Title);
    }

    [Fact]
    public async Task CreateIrregularAccrual_PassesActorAndRequestToService()
    {
        var actorUserId = Guid.NewGuid();
        var request = new CreateIrregularAccrualRequest(Guid.NewGuid(), Guid.NewGuid(), "Новая карта", 750m, new DateOnly(2026, 8, 1), "Новая карта");
        var service = new FakeFinanceService
        {
            CreateIrregularAccrualResult = FinanceResult<AccrualDto>.Success(CreateAccrual())
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateIrregularAccrual(request, CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Same(request, service.LastIrregularAccrualRequest);
    }

    [Fact]
    public async Task CreateIrregularAccrual_ReturnsNotFoundForUnavailableTemplate()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CreateIrregularAccrualResult = FinanceResult<AccrualDto>.Failure("irregular_payment_not_found", "Платёж не найден.")
        });

        var result = await controller.CreateIrregularAccrual(
            new CreateIrregularAccrualRequest(Guid.NewGuid(), Guid.NewGuid(), "Новая карта", 750m, new DateOnly(2026, 8, 1), null),
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        Assert.Equal("irregular_payment_not_found", Assert.IsType<ProblemDetails>(notFound.Value).Title);
    }

    [Fact]
    public async Task CreateDebtTransfer_PassesActorUserIdAndRequestToService()
    {
        var actorUserId = Guid.NewGuid();
        var request = new CreateDebtTransferRequest(Guid.NewGuid(), new DateOnly(2026, 6, 1), new DateOnly(2026, 7, 1), 1700m, "Перенос по заявке");
        var service = new FakeFinanceService
        {
            CreateDebtTransferResult = FinanceResult<AccrualDto>.Success(CreateAccrual())
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateDebtTransfer(request, CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Same(request, service.LastDebtTransferRequest);
    }

    [Fact]
    public async Task CancelAccrual_PassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var accrual = CreateAccrual();
        var service = new FakeFinanceService
        {
            CancelAccrualResult = FinanceResult<AccrualDto>.Success(accrual)
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CancelAccrual(accrual.Id, new CancelFinanceEntryRequest("Ошибка начисления"), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(accrual, ok.Value);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(accrual.Id, service.LastCanceledAccrualId);
        Assert.Equal("Ошибка начисления", service.LastCancelRequest?.Reason);
    }

    [Fact]
    public async Task CancelAccrual_ReturnsConflictForAlreadyCanceledAccrual()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CancelAccrualResult = FinanceResult<AccrualDto>.Failure("accrual_already_canceled", "Начисление уже отменено.")
        });

        var result = await controller.CancelAccrual(Guid.NewGuid(), new CancelFinanceEntryRequest("Повторная отмена"), CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("accrual_already_canceled", problem.Title);
    }

    [Fact]
    public async Task UpdateAccrual_ReturnsOkAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var accrual = CreateAccrual(amount: 250m);
        var service = new FakeFinanceService
        {
            UpdateAccrualResult = FinanceResult<AccrualDto>.Success(accrual)
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.UpdateAccrual(
            accrual.Id,
            new CreateAccrualRequest(accrual.GarageId, accrual.IncomeTypeId, accrual.AccountingMonth, accrual.Amount, accrual.Source, "Recalculation"),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(accrual, ok.Value);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(accrual.Id, service.LastUpdatedAccrualId);
    }

    [Fact]
    public async Task CancelAccrual_ReturnsBadRequestForBlankCancelReason()
    {
        var service = new FakeFinanceService();
        var controller = CreateController(service);

        var result = await controller.CancelAccrual(Guid.NewGuid(), new CancelFinanceEntryRequest("   "), CancellationToken.None);

        AssertCancelReasonBadRequest(result, "accrual_cancel_reason_required");
        Assert.Null(service.LastCancelRequest);
        Assert.Null(service.LastCanceledAccrualId);
    }

    [Fact]
    public async Task RestoreAccrual_PassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var accrual = CreateAccrual(isCanceled: false);
        var service = new FakeFinanceService
        {
            RestoreAccrualResult = FinanceResult<AccrualDto>.Success(accrual)
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.RestoreAccrual(accrual.Id, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(accrual, ok.Value);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(accrual.Id, service.LastRestoredAccrualId);
    }

    [Fact]
    public async Task RestoreAccrual_ReturnsConflictForActiveAccrual()
    {
        var controller = CreateController(new FakeFinanceService
        {
            RestoreAccrualResult = FinanceResult<AccrualDto>.Failure("accrual_not_canceled", "Начисление уже активно.")
        });

        var result = await controller.RestoreAccrual(Guid.NewGuid(), CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("accrual_not_canceled", problem.Title);
    }

    [Fact]
    public async Task CreateSupplierAccrual_ReturnsConflictForDuplicateAccrual()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CreateSupplierAccrualResult = FinanceResult<SupplierAccrualDto>.Failure("supplier_accrual_duplicate", "Начисление поставщику уже внесено.")
        });

        var result = await controller.CreateSupplierAccrual(
            new CreateSupplierAccrualRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 6, 1), 100m, "regular", "INV-1", null),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("supplier_accrual_duplicate", problem.Title);
    }

    [Fact]
    public async Task CreateSupplierAccrual_PassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var service = new FakeFinanceService
        {
            CreateSupplierAccrualResult = FinanceResult<SupplierAccrualDto>.Success(CreateSupplierAccrual())
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateSupplierAccrual(
            new CreateSupplierAccrualRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 6, 1), 100m, "regular", "INV-1", null),
            CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task CancelSupplierAccrual_PassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var accrual = CreateSupplierAccrual();
        var service = new FakeFinanceService
        {
            CancelSupplierAccrualResult = FinanceResult<SupplierAccrualDto>.Success(accrual)
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CancelSupplierAccrual(accrual.Id, new CancelFinanceEntryRequest("Ошибка счета"), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(accrual, ok.Value);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(accrual.Id, service.LastCanceledSupplierAccrualId);
    }

    [Fact]
    public async Task UpdateSupplierAccrual_ReturnsOkAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var accrual = CreateSupplierAccrual(amount: 320m);
        var service = new FakeFinanceService
        {
            UpdateSupplierAccrualResult = FinanceResult<SupplierAccrualDto>.Success(accrual)
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.UpdateSupplierAccrual(
            accrual.Id,
            new CreateSupplierAccrualRequest(accrual.SupplierId, accrual.ExpenseTypeId, accrual.AccountingMonth, accrual.Amount, accrual.Source, accrual.DocumentNumber, "Invoice recalculation"),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(accrual, ok.Value);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(accrual.Id, service.LastUpdatedSupplierAccrualId);
    }

    [Fact]
    public async Task CancelSupplierAccrual_ReturnsBadRequestForBlankCancelReason()
    {
        var service = new FakeFinanceService();
        var controller = CreateController(service);

        var result = await controller.CancelSupplierAccrual(Guid.NewGuid(), new CancelFinanceEntryRequest("   "), CancellationToken.None);

        AssertCancelReasonBadRequest(result, "supplier_accrual_cancel_reason_required");
        Assert.Null(service.LastCancelRequest);
        Assert.Null(service.LastCanceledSupplierAccrualId);
    }

    [Fact]
    public async Task RestoreSupplierAccrual_PassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var accrual = CreateSupplierAccrual(isCanceled: false);
        var service = new FakeFinanceService
        {
            RestoreSupplierAccrualResult = FinanceResult<SupplierAccrualDto>.Success(accrual)
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.RestoreSupplierAccrual(accrual.Id, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(accrual, ok.Value);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(accrual.Id, service.LastRestoredSupplierAccrualId);
    }

    [Fact]
    public async Task RestoreSupplierAccrual_ReturnsConflictForActiveAccrual()
    {
        var controller = CreateController(new FakeFinanceService
        {
            RestoreSupplierAccrualResult = FinanceResult<SupplierAccrualDto>.Failure("supplier_accrual_not_canceled", "Начисление поставщику уже активно.")
        });

        var result = await controller.RestoreSupplierAccrual(Guid.NewGuid(), CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("supplier_accrual_not_canceled", problem.Title);
    }

    [Fact]
    public async Task GenerateRegularAccruals_ReturnsConflictWhenNothingCreated()
    {
        var controller = CreateController(new FakeFinanceService
        {
            GenerateRegularAccrualsResult = FinanceResult<RegularAccrualGenerationResultDto>.Failure("regular_accruals_empty", "Начисления не созданы.")
        });

        var result = await controller.GenerateRegularAccruals(
            new GenerateRegularAccrualsRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 6, 1), null),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("regular_accruals_empty", problem.Title);
    }

    [Fact]
    public async Task GenerateRegularAccruals_PassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var service = new FakeFinanceService
        {
            GenerateRegularAccrualsResult = FinanceResult<RegularAccrualGenerationResultDto>.Success(CreateGenerationResult())
        };
        var controller = CreateController(service, actorUserId);
        var request = new GenerateRegularAccrualsRequest(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 6, 1), null);

        var result = await controller.GenerateRegularAccruals(request, CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Same(request, service.LastRegularAccrualGenerationRequest);
    }

    [Fact]
    public async Task GenerateRegularCatalogAccruals_PassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var service = new FakeFinanceService
        {
            GenerateRegularCatalogAccrualsResult = FinanceResult<RegularCatalogAccrualGenerationResultDto>.Success(CreateCatalogGenerationResult())
        };
        var controller = CreateController(service, actorUserId);
        var request = new GenerateRegularCatalogAccrualsRequest(new DateOnly(2026, 6, 1), "Каталог");

        var result = await controller.GenerateRegularCatalogAccruals(request, CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Same(request, service.LastRegularCatalogAccrualGenerationRequest);
    }

    [Fact]
    public async Task GenerateFeeCampaignAccruals_PassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var service = new FakeFinanceService
        {
            GenerateFeeCampaignAccrualsResult = FinanceResult<FeeCampaignAccrualGenerationResultDto>.Success(CreateFeeCampaignGenerationResult())
        };
        var controller = CreateController(service, actorUserId);
        var request = new GenerateFeeCampaignAccrualsRequest(Guid.NewGuid(), new DateOnly(2026, 6, 1), "Сбор");

        var result = await controller.GenerateFeeCampaignAccruals(request, CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Same(request, service.LastFeeCampaignAccrualGenerationRequest);
    }

    [Fact]
    public async Task GenerateSupplierGroupSalaryAccruals_PassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var service = new FakeFinanceService
        {
            GenerateSupplierGroupSalaryAccrualsResult = FinanceResult<SupplierGroupSalaryAccrualGenerationResultDto>.Success(CreateSalaryGenerationResult())
        };
        var controller = CreateController(service, actorUserId);
        var request = new GenerateSupplierGroupSalaryAccrualsRequest(Guid.NewGuid(), new DateOnly(2026, 6, 1), 7000m, "PAY-06", null);

        var result = await controller.GenerateSupplierGroupSalaryAccruals(request, CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Same(request, service.LastSupplierGroupSalaryAccrualGenerationRequest);
    }

    [Fact]
    public async Task GenerateSupplierGroupSalaryAccruals_ReturnsConflictWhenNothingCreated()
    {
        var service = new FakeFinanceService
        {
            GenerateSupplierGroupSalaryAccrualsResult = FinanceResult<SupplierGroupSalaryAccrualGenerationResultDto>.Failure("salary_accruals_empty", "Зарплата уже начислена.")
        };
        var controller = CreateController(service, Guid.NewGuid());

        var result = await controller.GenerateSupplierGroupSalaryAccruals(
            new GenerateSupplierGroupSalaryAccrualsRequest(Guid.NewGuid(), new DateOnly(2026, 6, 1), 7000m, null, null),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("salary_accruals_empty", problem.Title);
    }

    [Fact]
    public async Task CreateMeterReading_ReturnsConflictForDuplicateReading()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CreateMeterReadingResult = FinanceResult<MeterReadingDto>.Failure("meter_reading_duplicate", "Показание уже внесено.")
        }, businessDate: new DateOnly(2026, 6, 20));

        var result = await controller.CreateMeterReading(
            new CreateMeterReadingRequest(Guid.NewGuid(), "water", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 20), 10m, null),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("meter_reading_duplicate", problem.Title);
    }

    [Fact]
    public async Task CreateMeterReading_ReturnsForbidForAnotherMonthWithoutDedicatedPermission()
    {
        var service = new FakeFinanceService
        {
            CreateMeterReadingResult = FinanceResult<MeterReadingDto>.Success(CreateMeterReading())
        };
        var controller = CreateController(service, businessDate: new DateOnly(2026, 7, 20));

        var result = await controller.CreateMeterReading(
            new CreateMeterReadingRequest(Guid.NewGuid(), "water", new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 20), 10m, null),
            CancellationToken.None);

        Assert.IsType<ForbidResult>(result.Result);
        Assert.Null(service.LastActorUserId);
    }

    [Fact]
    public async Task CreateMeterReading_AllowsAnotherMonthWithDedicatedPermission()
    {
        var service = new FakeFinanceService
        {
            CreateMeterReadingResult = FinanceResult<MeterReadingDto>.Success(CreateMeterReading())
        };
        var controller = CreateController(
            service,
            businessDate: new DateOnly(2026, 7, 20),
            permissions: [SystemPermissions.HistoricalMeterReadingsCorrect]);

        var result = await controller.CreateMeterReading(
            new CreateMeterReadingRequest(
                Guid.NewGuid(),
                "water",
                new DateOnly(2026, 8, 1),
                new DateOnly(2026, 8, 20),
                10m,
                null,
                PeriodOverrideReason: "Плановый ввод"),
            CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
    }

    [Fact]
    public async Task CreateMeterReading_AllowsAnotherMonthWithoutReason()
    {
        var service = new FakeFinanceService
        {
            CreateMeterReadingResult = FinanceResult<MeterReadingDto>.Success(CreateMeterReading())
        };
        var controller = CreateController(
            service,
            businessDate: new DateOnly(2026, 7, 20),
            permissions: [SystemPermissions.HistoricalMeterReadingsCorrect]);

        var result = await controller.CreateMeterReading(
            new CreateMeterReadingRequest(Guid.NewGuid(), "water", new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 20), 10m, null),
            CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
    }

    [Fact]
    public async Task CreateMeterReading_PassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var service = new FakeFinanceService
        {
            CreateMeterReadingResult = FinanceResult<MeterReadingDto>.Success(CreateMeterReading())
        };
        var controller = CreateController(service, actorUserId, new DateOnly(2026, 6, 20));

        var result = await controller.CreateMeterReading(
            new CreateMeterReadingRequest(Guid.NewGuid(), "water", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 20), 10m, null),
            CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task UpdateMeterReading_ReturnsOkAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var meterReadingId = Guid.NewGuid();
        var service = new FakeFinanceService
        {
            UpdateMeterReadingResult = FinanceResult<MeterReadingDto>.Success(CreateMeterReading(id: meterReadingId, currentValue: 18m, consumption: 3m))
        };
        var controller = CreateController(service, actorUserId, new DateOnly(2026, 6, 20));

        var result = await controller.UpdateMeterReading(
            meterReadingId,
            new CreateMeterReadingRequest(Guid.NewGuid(), "water", new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 20), 18m, "Исправили после сверки"),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<MeterReadingDto>(ok.Value);
        Assert.Equal(meterReadingId, dto.Id);
        Assert.Equal(18m, dto.CurrentValue);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(meterReadingId, service.LastUpdatedMeterReadingId);
    }

    [Fact]
    public async Task UpdateMeterReading_AllowsAnotherMonthWithoutReason()
    {
        var meterReadingId = Guid.NewGuid();
        var service = new FakeFinanceService
        {
            UpdateMeterReadingResult = FinanceResult<MeterReadingDto>.Success(CreateMeterReading(id: meterReadingId))
        };
        var controller = CreateController(
            service,
            businessDate: new DateOnly(2026, 7, 17),
            permissions: [SystemPermissions.HistoricalMeterReadingsCorrect]);

        var result = await controller.UpdateMeterReading(
            meterReadingId,
            new CreateMeterReadingRequest(
                Guid.NewGuid(),
                MeterKinds.Water,
                new DateOnly(2026, 6, 1),
                new DateOnly(2026, 6, 30),
                18m,
                null),
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(meterReadingId, service.LastUpdatedMeterReadingId);
    }

    [Fact]
    public async Task CorrectHistoricalMeterReading_ReturnsOkAndPassesReasonAndActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var meterReadingId = Guid.NewGuid();
        var request = new CorrectHistoricalMeterReadingRequest(
            new DateOnly(2026, 6, 21),
            18m,
            "После сверки",
            "Сверка с бумажным журналом",
            Guid.NewGuid());
        var service = new FakeFinanceService
        {
            CorrectHistoricalMeterReadingResult = FinanceResult<MeterReadingDto>.Success(
                CreateMeterReading(id: meterReadingId, currentValue: 18m, consumption: 8m))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CorrectHistoricalMeterReading(meterReadingId, request, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(meterReadingId, service.LastCorrectedHistoricalMeterReadingId);
        Assert.Equal(request, service.LastHistoricalMeterReadingCorrectionRequest);
    }

    [Fact]
    public async Task CorrectHistoricalMeterReading_ReturnsConflictForCurrentMonth()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CorrectHistoricalMeterReadingResult = FinanceResult<MeterReadingDto>.Failure(
                "meter_reading_historical_month_required",
                "Корректировка доступна только для прошлого месяца.")
        });

        var result = await controller.CorrectHistoricalMeterReading(
            Guid.NewGuid(),
            new CorrectHistoricalMeterReadingRequest(
                new DateOnly(2026, 7, 17),
                18m,
                null,
                "Причина",
                Guid.NewGuid()),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("meter_reading_historical_month_required", problem.Title);
    }

    [Fact]
    public async Task SavePaymentFormMeterReading_ReturnsOkAndPassesVersionAndActorToService()
    {
        var actorUserId = Guid.NewGuid();
        var meterReadingId = Guid.NewGuid();
        var version = Guid.NewGuid();
        var request = new SavePaymentFormMeterReadingRequest(
            Guid.NewGuid(),
            "water",
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 20),
            18m,
            null,
            meterReadingId,
            version);
        var service = new FakeFinanceService
        {
            SavePaymentFormMeterReadingResult = FinanceResult<MeterReadingDto>.Success(
                CreateMeterReading(id: meterReadingId, currentValue: 18m, consumption: 8m))
        };
        var controller = CreateController(service, actorUserId, new DateOnly(2026, 6, 20));

        var result = await controller.SavePaymentFormMeterReading(request, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(request, service.LastSavePaymentFormMeterReadingRequest);
    }

    [Fact]
    public async Task SavePaymentFormMeterReading_AllowsAnotherMonthWithoutReason()
    {
        var service = new FakeFinanceService
        {
            SavePaymentFormMeterReadingResult = FinanceResult<MeterReadingDto>.Success(CreateMeterReading())
        };
        var controller = CreateController(
            service,
            businessDate: new DateOnly(2026, 7, 17),
            permissions: [SystemPermissions.HistoricalMeterReadingsCorrect]);
        var request = new SavePaymentFormMeterReadingRequest(
            Guid.NewGuid(),
            MeterKinds.Water,
            new DateOnly(2026, 8, 1),
            new DateOnly(2026, 8, 31),
            18m,
            null);

        var result = await controller.SavePaymentFormMeterReading(request, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(request, service.LastSavePaymentFormMeterReadingRequest);
    }

    [Fact]
    public async Task SavePaymentFormMeterReading_ReturnsConflictForStaleVersion()
    {
        var controller = CreateController(new FakeFinanceService
        {
            SavePaymentFormMeterReadingResult = FinanceResult<MeterReadingDto>.Failure(
                "meter_reading_conflict",
                "Показание уже изменено другим пользователем.")
        }, businessDate: new DateOnly(2026, 6, 20));

        var result = await controller.SavePaymentFormMeterReading(
            new SavePaymentFormMeterReadingRequest(
                Guid.NewGuid(),
                "water",
                new DateOnly(2026, 6, 1),
                new DateOnly(2026, 6, 20),
                18m,
                null),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("meter_reading_conflict", problem.Title);
    }

    [Fact]
    public async Task SavePaymentFormMeterReading_ReturnsBadRequestWhenManualValueIsMissing()
    {
        var service = new FakeFinanceService
        {
            SavePaymentFormMeterReadingResult = FinanceResult<MeterReadingDto>.Failure(
                "meter_reading_value_required",
                "Введите показание счетчика вручную.")
        };
        var controller = CreateController(service, businessDate: new DateOnly(2026, 7, 17));
        var request = new SavePaymentFormMeterReadingRequest(
            Guid.NewGuid(),
            MeterKinds.Water,
            new DateOnly(2026, 7, 1),
            new DateOnly(2026, 7, 17),
            null,
            null);

        var result = await controller.SavePaymentFormMeterReading(request, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
        Assert.Equal("meter_reading_value_required", problem.Title);
        Assert.Same(request, service.LastSavePaymentFormMeterReadingRequest);
    }

    [Fact]
    public async Task SavePaymentFormMeterReading_ReturnsConflictForPaidLinkedAccrual()
    {
        var controller = CreateController(new FakeFinanceService
        {
            SavePaymentFormMeterReadingResult = FinanceResult<MeterReadingDto>.Failure(
                "meter_reading_accrual_paid",
                "Связанное начисление уже полностью или частично оплачено.")
        }, businessDate: new DateOnly(2026, 6, 20));

        var result = await controller.SavePaymentFormMeterReading(
            new SavePaymentFormMeterReadingRequest(
                Guid.NewGuid(),
                "water",
                new DateOnly(2026, 6, 1),
                new DateOnly(2026, 6, 20),
                18m,
                null),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("meter_reading_accrual_paid", problem.Title);
    }

    [Fact]
    public async Task CancelMeterReading_ReturnsNotFoundForMissingReading()
    {
        var controller = CreateController(new FakeFinanceService
        {
            CancelMeterReadingResult = FinanceResult<MeterReadingDto>.Failure("meter_reading_not_found", "Показание не найдено.")
        });

        var result = await controller.CancelMeterReading(Guid.NewGuid(), new CancelFinanceEntryRequest("Нет показания"), CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("meter_reading_not_found", problem.Title);
    }

    [Fact]
    public async Task CancelMeterReading_ReturnsOkAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var meterReadingId = Guid.NewGuid();
        var service = new FakeFinanceService
        {
            CancelMeterReadingResult = FinanceResult<MeterReadingDto>.Success(CreateMeterReading(id: meterReadingId, isCanceled: true))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CancelMeterReading(meterReadingId, new CancelFinanceEntryRequest("Ошибочное показание"), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<MeterReadingDto>(ok.Value);
        Assert.Equal(meterReadingId, dto.Id);
        Assert.True(dto.IsCanceled);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(meterReadingId, service.LastCanceledMeterReadingId);
        Assert.Equal("Ошибочное показание", service.LastCancelRequest?.Reason);
    }

    [Fact]
    public async Task CancelMeterReading_ReturnsBadRequestForBlankCancelReason()
    {
        var service = new FakeFinanceService();
        var controller = CreateController(service);

        var result = await controller.CancelMeterReading(Guid.NewGuid(), new CancelFinanceEntryRequest("   "), CancellationToken.None);

        AssertCancelReasonBadRequest(result, "meter_reading_cancel_reason_required");
        Assert.Null(service.LastCancelRequest);
        Assert.Null(service.LastCanceledMeterReadingId);
    }

    [Fact]
    public async Task RestoreMeterReading_ReturnsNotFoundForMissingReading()
    {
        var controller = CreateController(new FakeFinanceService
        {
            RestoreMeterReadingResult = FinanceResult<MeterReadingDto>.Failure("meter_reading_not_found", "Показание не найдено.")
        });

        var result = await controller.RestoreMeterReading(Guid.NewGuid(), CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("meter_reading_not_found", problem.Title);
    }

    [Fact]
    public async Task RestoreMeterReading_ReturnsConflictForActiveReading()
    {
        var controller = CreateController(new FakeFinanceService
        {
            RestoreMeterReadingResult = FinanceResult<MeterReadingDto>.Failure("meter_reading_not_canceled", "Показание уже активно.")
        });

        var result = await controller.RestoreMeterReading(Guid.NewGuid(), CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("meter_reading_not_canceled", problem.Title);
    }

    [Fact]
    public async Task RestoreMeterReading_ReturnsOkAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var meterReadingId = Guid.NewGuid();
        var service = new FakeFinanceService
        {
            RestoreMeterReadingResult = FinanceResult<MeterReadingDto>.Success(CreateMeterReading(id: meterReadingId, isCanceled: false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.RestoreMeterReading(meterReadingId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<MeterReadingDto>(ok.Value);
        Assert.Equal(meterReadingId, dto.Id);
        Assert.False(dto.IsCanceled);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(meterReadingId, service.LastRestoredMeterReadingId);
    }

    private static FinanceController CreateController(
        FakeFinanceService service,
        Guid? actorUserId = null,
        DateOnly? businessDate = null,
        IReadOnlyCollection<string>? permissions = null)
    {
        var controller = new FinanceController(service, new FakeBusinessDateProvider(businessDate ?? new DateOnly(2026, 2, 20)));
        var claims = new List<Claim>();
        if (actorUserId.HasValue)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, actorUserId.Value.ToString()));
        }

        claims.AddRange((permissions ?? []).Select(permission => new Claim("permission", permission)));
        controller.ControllerContext.HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"))
        };
        return controller;
    }

    private sealed class FakeBusinessDateProvider(DateOnly today) : IBusinessDateProvider
    {
        public DateOnly Today { get; } = today;

        public DateOnly SystemDate => Today;

        public DateOnly? OverrideDate => null;

        public void SetOverride(DateOnly? value)
        {
        }
    }

    private static void AssertCancelReasonBadRequest<T>(ActionResult<T> result, string errorCode)
    {
        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
        Assert.Equal(errorCode, problem.Title);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.Status);
    }

    private static FinancialOperationDto CreateOperation(string kind, Guid? id = null, decimal amount = 100m)
    {
        return new FinancialOperationDto(
            id ?? Guid.NewGuid(),
            kind,
            new DateOnly(2026, 6, 19),
            new DateOnly(2026, 6, 1),
            amount,
            "1",
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            [],
            false,
            DateTimeOffset.UnixEpoch);
    }

    private static AccrualDto CreateAccrual(Guid? id = null, decimal amount = 100m, bool isCanceled = false)
    {
        return new AccrualDto(
            id ?? Guid.NewGuid(),
            Guid.NewGuid(),
            "12",
            "Иванов Иван",
            Guid.NewGuid(),
            "Членский взнос",
            new DateOnly(2026, 6, 1),
            2026,
            amount,
            "regular",
            null,
            isCanceled,
            new DateOnly(2026, 7, 31),
            new DateOnly(2026, 8, 31));
    }

    private static MeterReadingDto CreateMeterReading(Guid? id = null, decimal currentValue = 15m, decimal previousValue = 10m, decimal consumption = 5m, bool isCanceled = false)
    {
        return new MeterReadingDto(
            id ?? Guid.NewGuid(),
            Guid.NewGuid(),
            "12",
            "Иванов Иван",
            "water",
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 6, 20),
            currentValue,
            previousValue,
            consumption,
            false,
            null,
            isCanceled,
            Guid.NewGuid());
    }

    private static MeterDeviceDto CreateMeterDevice()
    {
        return new MeterDeviceDto(
            Guid.NewGuid(),
            Guid.NewGuid(),
            MeterKinds.Water,
            "В-2",
            new DateOnly(2026, 2, 14),
            null,
            0m,
            null,
            Guid.NewGuid());
    }

    private static SupplierAccrualDto CreateSupplierAccrual(Guid? id = null, decimal amount = 100m, bool isCanceled = false)
    {
        return new SupplierAccrualDto(
            id ?? Guid.NewGuid(),
            Guid.NewGuid(),
            "Водоканал",
            Guid.NewGuid(),
            "Вода",
            new DateOnly(2026, 6, 1),
            amount,
            "regular",
            "INV-1",
            null,
            isCanceled);
    }

    private static RegularAccrualGenerationResultDto CreateGenerationResult()
    {
        var accrual = CreateAccrual();
        return new RegularAccrualGenerationResultDto(
            new DateOnly(2026, 6, 1),
            accrual.IncomeTypeId,
            accrual.IncomeTypeName,
            Guid.NewGuid(),
            "Членский тариф",
            "fixed",
            1,
            0,
            accrual.Amount,
            [accrual],
            []);
    }

    private static RegularCatalogAccrualGenerationResultDto CreateCatalogGenerationResult()
    {
        var serviceResult = CreateGenerationResult();
        return new RegularCatalogAccrualGenerationResultDto(
            serviceResult.AccountingMonth,
            1,
            serviceResult.CreatedCount,
            serviceResult.SkippedCount,
            serviceResult.TotalAmount,
            [serviceResult],
            []);
    }

    private static FeeCampaignAccrualGenerationResultDto CreateFeeCampaignGenerationResult()
    {
        var accrual = CreateAccrual();
        return new FeeCampaignAccrualGenerationResultDto(
            new DateOnly(2026, 6, 1),
            Guid.NewGuid(),
            "Сбор на ворота",
            accrual.IncomeTypeId,
            accrual.IncomeTypeName,
            accrual.Amount,
            1,
            0,
            accrual.Amount,
            [accrual],
            []);
    }

    private static SupplierGroupSalaryAccrualGenerationResultDto CreateSalaryGenerationResult()
    {
        var accrual = CreateSupplierAccrual();
        return new SupplierGroupSalaryAccrualGenerationResultDto(
            new DateOnly(2026, 6, 1),
            Guid.NewGuid(),
            "Персонал",
            accrual.ExpenseTypeId,
            accrual.ExpenseTypeName,
            1,
            0,
            accrual.Amount,
            [accrual],
            []);
    }

    private static GarageBalanceHistoryDto CreateGarageBalanceHistory(Guid garageId)
    {
        return new GarageBalanceHistoryDto(
            garageId,
            "12",
            "Иванов Иван",
            new DateOnly(2026, 6, 1),
            new DateOnly(2026, 7, 1),
            100m,
            1200m,
            500m,
            800m,
            [
                new GarageBalanceHistoryRowDto(new DateOnly(2026, 6, 1), 100m, 500m, 200m, 400m),
                new GarageBalanceHistoryRowDto(new DateOnly(2026, 7, 1), 400m, 700m, 300m, 800m)
            ]);
    }

    private sealed class FakeFinanceService : IFinanceService
    {
        public Guid? LastActorUserId { get; private set; }
        public Guid? LastCanceledOperationId { get; private set; }
        public Guid? LastRestoredOperationId { get; private set; }
        public Guid? LastUpdatedOperationId { get; private set; }
        public Guid? LastUpdatedAccrualId { get; private set; }
        public Guid? LastCanceledAccrualId { get; private set; }
        public Guid? LastRestoredAccrualId { get; private set; }
        public Guid? LastUpdatedSupplierAccrualId { get; private set; }
        public Guid? LastCanceledSupplierAccrualId { get; private set; }
        public Guid? LastRestoredSupplierAccrualId { get; private set; }
        public Guid? LastUpdatedMeterReadingId { get; private set; }
        public Guid? LastCorrectedHistoricalMeterReadingId { get; private set; }
        public Guid? LastCanceledMeterReadingId { get; private set; }
        public Guid? LastRestoredMeterReadingId { get; private set; }
        public SavePaymentFormMeterReadingRequest? LastSavePaymentFormMeterReadingRequest { get; private set; }
        public CorrectHistoricalMeterReadingRequest? LastHistoricalMeterReadingCorrectionRequest { get; private set; }
        public Guid? LastGarageBalanceHistoryGarageId { get; private set; }
        public Guid? LastGarageOverdueDebtGarageId { get; private set; }
        public Guid? LastGarageIncomeWorksheetGarageId { get; private set; }
        public Guid? LastSupplierOpeningBalanceSupplierId { get; private set; }
        public CancelFinanceEntryRequest? LastCancelRequest { get; private set; }
        public FinancialOperationListRequest? LastFinancialOperationListRequest { get; private set; }
        public CreateStaffPaymentRequest? LastStaffPaymentRequest { get; private set; }
        public UpdateStaffPaymentRequest? LastUpdatedStaffPaymentRequest { get; private set; }
        public CreateStaffSalaryAdjustmentRequest? LastStaffSalaryAdjustmentRequest { get; private set; }
        public CreateCashBankTransferRequest? LastCashBankTransferRequest { get; private set; }
        public CreateDebtTransferRequest? LastDebtTransferRequest { get; private set; }
        public AccrualListRequest? LastAccrualListRequest { get; private set; }
        public (int? Offset, int? Limit)? LastAccrualDueDateReviewRequest { get; private set; }
        public SupplierAccrualListRequest? LastSupplierAccrualListRequest { get; private set; }
        public MeterReadingListRequest? LastMeterReadingListRequest { get; private set; }
        public MeterReadingYearRequest? LastMeterReadingYearRequest { get; private set; }
        public MissingMeterReadingListRequest? LastMissingMeterReadingListRequest { get; private set; }
        public GarageBalanceHistoryRequest? LastGarageBalanceHistoryRequest { get; private set; }
        public GarageIncomeWorksheetRequest? LastGarageIncomeWorksheetRequest { get; private set; }
        public Guid? LastGarageIncomeWorksheetActorUserId { get; private set; }
        public Guid? LastGarageAnnualPaymentsGarageId { get; private set; }
        public int? LastGarageAnnualPaymentsYear { get; private set; }
        public Guid? LastGarageAnnualPaymentsActorUserId { get; private set; }
        public GarageAnnualPaymentPreviewRequest? LastGarageAnnualPaymentPreviewRequest { get; private set; }
        public Guid? LastGarageFullPaymentQuoteGarageId { get; private set; }
        public ExpenseWorksheetRequest? LastExpenseWorksheetRequest { get; private set; }
        public ExpenseWorksheetSupplierBreakdownRequest? LastExpenseWorksheetSupplierBreakdownRequest { get; private set; }
        public ExpenseWorksheetStaffBreakdownRequest? LastExpenseWorksheetStaffBreakdownRequest { get; private set; }
        public SupplierOpeningBalanceRequest? LastSupplierOpeningBalanceRequest { get; private set; }
        public FinancialReportPeriodRequest? LastFinancialReportPeriodRequest { get; private set; }
        public FinancialOperationListRequest? LastSummaryRequest { get; private set; }
        public CreateGarageDebtPaymentRequest? LastGarageDebtPaymentRequest { get; private set; }
        public CreateFullGaragePaymentRequest? LastFullGaragePaymentRequest { get; private set; }
        public IncomePaymentWarningRequest? LastIncomePaymentWarningRequest { get; private set; }
        public GenerateRegularAccrualsRequest? LastRegularAccrualGenerationRequest { get; private set; }
        public GenerateRegularCatalogAccrualsRequest? LastRegularCatalogAccrualGenerationRequest { get; private set; }
        public GenerateFeeCampaignAccrualsRequest? LastFeeCampaignAccrualGenerationRequest { get; private set; }
        public GenerateSupplierGroupSalaryAccrualsRequest? LastSupplierGroupSalaryAccrualGenerationRequest { get; private set; }
        public CreateIrregularAccrualRequest? LastIrregularAccrualRequest { get; private set; }
        public FinanceResult<GarageBalanceHistoryDto> GarageBalanceHistoryResult { get; init; } = FinanceResult<GarageBalanceHistoryDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<GarageOverdueDebtDto> GarageOverdueDebtResult { get; init; } = FinanceResult<GarageOverdueDebtDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<GarageFullPaymentQuoteDto> GarageFullPaymentQuoteResult { get; init; } = FinanceResult<GarageFullPaymentQuoteDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<GarageIncomeWorksheetDto> GarageIncomeWorksheetResult { get; init; } = FinanceResult<GarageIncomeWorksheetDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<GarageAnnualPaymentsDto> GarageAnnualPaymentsResult { get; init; } = FinanceResult<GarageAnnualPaymentsDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<GarageAnnualPaymentPreviewDto> GarageAnnualPaymentPreviewResult { get; init; } = FinanceResult<GarageAnnualPaymentPreviewDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<ExpenseWorksheetDto> ExpenseWorksheetResult { get; init; } = FinanceResult<ExpenseWorksheetDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<ExpenseWorksheetSupplierBreakdownDto> ExpenseWorksheetSupplierBreakdownResult { get; init; } = FinanceResult<ExpenseWorksheetSupplierBreakdownDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<ExpenseWorksheetStaffBreakdownDto> ExpenseWorksheetStaffBreakdownResult { get; init; } = FinanceResult<ExpenseWorksheetStaffBreakdownDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<SupplierOpeningBalanceDto> SupplierOpeningBalanceResult { get; init; } = FinanceResult<SupplierOpeningBalanceDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<FinancialReportPeriodDto> FinancialReportPeriodResult { get; init; } = FinanceResult<FinancialReportPeriodDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<FinancialOperationDto> CreateIncomeResult { get; init; } = FinanceResult<FinancialOperationDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<FullGaragePaymentDto> CreateFullGaragePaymentResult { get; init; } = FinanceResult<FullGaragePaymentDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<IncomePaymentWarningDto> IncomePaymentWarningResult { get; init; } = FinanceResult<IncomePaymentWarningDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<FinancialOperationDto> CreateGarageDebtPaymentResult { get; init; } = FinanceResult<FinancialOperationDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<FinancialOperationDto> UpdateIncomeResult { get; init; } = FinanceResult<FinancialOperationDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<FinancialOperationDto> CreateExpenseResult { get; init; } = FinanceResult<FinancialOperationDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<FinancialOperationDto> CreateStaffPaymentResult { get; init; } = FinanceResult<FinancialOperationDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<FinancialOperationDto> UpdateStaffPaymentResult { get; init; } = FinanceResult<FinancialOperationDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<StaffSalaryAdjustmentDto> CreateStaffSalaryAdjustmentResult { get; init; } = FinanceResult<StaffSalaryAdjustmentDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<StaffSalaryAdjustmentDto> UpdateStaffSalaryAdjustmentResult { get; init; } = FinanceResult<StaffSalaryAdjustmentDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<StaffSalaryAdjustmentDto> CancelStaffSalaryAdjustmentResult { get; init; } = FinanceResult<StaffSalaryAdjustmentDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<StaffSalaryAdjustmentDto> RestoreStaffSalaryAdjustmentResult { get; init; } = FinanceResult<StaffSalaryAdjustmentDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<CashBankTransferDto> CreateCashBankTransferResult { get; init; } = FinanceResult<CashBankTransferDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<FinancialOperationDto> UpdateExpenseResult { get; init; } = FinanceResult<FinancialOperationDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<FinancialOperationDto> CancelOperationResult { get; init; } = FinanceResult<FinancialOperationDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<FinancialOperationDto> RestoreOperationResult { get; init; } = FinanceResult<FinancialOperationDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<AccrualDto> CreateAccrualResult { get; init; } = FinanceResult<AccrualDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<AccrualDto> CreateIrregularAccrualResult { get; init; } = FinanceResult<AccrualDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<AccrualDto> CreateDebtTransferResult { get; init; } = FinanceResult<AccrualDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<AccrualDto> UpdateAccrualResult { get; init; } = FinanceResult<AccrualDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<AccrualDto> CancelAccrualResult { get; init; } = FinanceResult<AccrualDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<AccrualDto> RestoreAccrualResult { get; init; } = FinanceResult<AccrualDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<SupplierAccrualDto> CreateSupplierAccrualResult { get; init; } = FinanceResult<SupplierAccrualDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<SupplierAccrualDto> UpdateSupplierAccrualResult { get; init; } = FinanceResult<SupplierAccrualDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<SupplierAccrualDto> CancelSupplierAccrualResult { get; init; } = FinanceResult<SupplierAccrualDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<SupplierAccrualDto> RestoreSupplierAccrualResult { get; init; } = FinanceResult<SupplierAccrualDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<RegularAccrualGenerationResultDto> GenerateRegularAccrualsResult { get; init; } = FinanceResult<RegularAccrualGenerationResultDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<RegularCatalogAccrualGenerationResultDto> GenerateRegularCatalogAccrualsResult { get; init; } = FinanceResult<RegularCatalogAccrualGenerationResultDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<RegularAccrualRecalculationPreviewDto> RegularAccrualRecalculationResult { get; init; } = FinanceResult<RegularAccrualRecalculationPreviewDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<FeeCampaignAccrualGenerationResultDto> GenerateFeeCampaignAccrualsResult { get; init; } = FinanceResult<FeeCampaignAccrualGenerationResultDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<SupplierGroupSalaryAccrualGenerationResultDto> GenerateSupplierGroupSalaryAccrualsResult { get; init; } = FinanceResult<SupplierGroupSalaryAccrualGenerationResultDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<MeterReadingDto> CreateMeterReadingResult { get; init; } = FinanceResult<MeterReadingDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<MeterReadingDto> SavePaymentFormMeterReadingResult { get; init; } = FinanceResult<MeterReadingDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<MeterReadingDto> UpdateMeterReadingResult { get; init; } = FinanceResult<MeterReadingDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<MeterReadingDto> CorrectHistoricalMeterReadingResult { get; init; } = FinanceResult<MeterReadingDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<MeterReadingDto> CancelMeterReadingResult { get; init; } = FinanceResult<MeterReadingDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<MeterReadingDto> RestoreMeterReadingResult { get; init; } = FinanceResult<MeterReadingDto>.Failure("not_configured", "Not configured.");
        public FinanceResult<MeterDeviceReplacementDto> ReplaceMeterDeviceResult { get; init; } = FinanceResult<MeterDeviceReplacementDto>.Failure("not_configured", "Not configured.");
        public IReadOnlyList<MeterDeviceDto> MeterDevices { get; init; } = [];
        public Guid? LastMeterDevicesGarageId { get; private set; }
        public string? LastMeterDevicesKind { get; private set; }
        public ReplaceMeterDeviceRequest? LastReplaceMeterDeviceRequest { get; private set; }
        public FinanceResult<MeterReadingYearPageDto> MeterReadingYearPageResult { get; init; } = FinanceResult<MeterReadingYearPageDto>.Failure("not_configured", "Not configured.");
        public FinanceSummaryDto SummaryResult { get; init; } = new(0, 0, 0, 0, 0, 0, 0, 0);

        public Task<IReadOnlyList<FinancialOperationDto>> GetOperationsAsync(FinancialOperationListRequest request, CancellationToken cancellationToken)
        {
            LastFinancialOperationListRequest = request;
            return Task.FromResult<IReadOnlyList<FinancialOperationDto>>([]);
        }

        public Task<FinancePagedResult<FinancialOperationDto>> GetOperationsPageAsync(FinancialOperationListRequest request, CancellationToken cancellationToken)
        {
            LastFinancialOperationListRequest = request;
            return Task.FromResult(new FinancePagedResult<FinancialOperationDto>([], 0, request.Offset ?? 0, request.Limit ?? 50));
        }

        public Task<IReadOnlyList<AccrualDto>> GetAccrualsAsync(AccrualListRequest request, CancellationToken cancellationToken)
        {
            LastAccrualListRequest = request;
            return Task.FromResult<IReadOnlyList<AccrualDto>>([]);
        }

        public Task<FinancePagedResult<AccrualDto>> GetAccrualsPageAsync(AccrualListRequest request, CancellationToken cancellationToken)
        {
            LastAccrualListRequest = request;
            return Task.FromResult(new FinancePagedResult<AccrualDto>([], 0, request.Offset ?? 0, request.Limit ?? 50));
        }

        public Task<FinancePagedResult<AccrualDueDateReviewDto>> GetAccrualDueDateReviewPageAsync(int? offset, int? limit, CancellationToken cancellationToken)
        {
            LastAccrualDueDateReviewRequest = (offset, limit);
            return Task.FromResult(new FinancePagedResult<AccrualDueDateReviewDto>([], 0, offset ?? 0, limit ?? 50));
        }

        public Task<IReadOnlyList<SupplierAccrualDto>> GetSupplierAccrualsAsync(SupplierAccrualListRequest request, CancellationToken cancellationToken)
        {
            LastSupplierAccrualListRequest = request;
            return Task.FromResult<IReadOnlyList<SupplierAccrualDto>>([]);
        }

        public Task<FinancePagedResult<SupplierAccrualDto>> GetSupplierAccrualsPageAsync(SupplierAccrualListRequest request, CancellationToken cancellationToken)
        {
            LastSupplierAccrualListRequest = request;
            return Task.FromResult(new FinancePagedResult<SupplierAccrualDto>([], 0, request.Offset ?? 0, request.Limit ?? 50));
        }

        public Task<IReadOnlyList<MeterReadingDto>> GetMeterReadingsAsync(MeterReadingListRequest request, CancellationToken cancellationToken)
        {
            LastMeterReadingListRequest = request;
            return Task.FromResult<IReadOnlyList<MeterReadingDto>>([]);
        }

        public Task<FinancePagedResult<MeterReadingDto>> GetMeterReadingsPageAsync(MeterReadingListRequest request, CancellationToken cancellationToken)
        {
            LastMeterReadingListRequest = request;
            return Task.FromResult(new FinancePagedResult<MeterReadingDto>([], 0, request.Offset ?? 0, request.Limit ?? 50));
        }

        public Task<FinanceResult<MeterReadingYearPageDto>> GetMeterReadingYearPageAsync(MeterReadingYearRequest request, CancellationToken cancellationToken)
        {
            LastMeterReadingYearRequest = request;
            return Task.FromResult(MeterReadingYearPageResult);
        }

        public Task<IReadOnlyList<MissingMeterReadingDto>> GetMissingMeterReadingsAsync(MissingMeterReadingListRequest request, CancellationToken cancellationToken)
        {
            LastMissingMeterReadingListRequest = request;
            return Task.FromResult<IReadOnlyList<MissingMeterReadingDto>>([]);
        }

        public Task<FinanceResult<GarageBalanceHistoryDto>> GetGarageBalanceHistoryAsync(Guid garageId, GarageBalanceHistoryRequest request, CancellationToken cancellationToken)
        {
            LastGarageBalanceHistoryGarageId = garageId;
            LastGarageBalanceHistoryRequest = request;
            return Task.FromResult(GarageBalanceHistoryResult);
        }

        public Task<FinanceResult<GarageOverdueDebtDto>> GetGarageOverdueDebtAsync(Guid garageId, CancellationToken cancellationToken)
        {
            LastGarageOverdueDebtGarageId = garageId;
            return Task.FromResult(GarageOverdueDebtResult);
        }

        public Task<FinanceResult<GarageFullPaymentQuoteDto>> GetGarageFullPaymentQuoteAsync(Guid garageId, CancellationToken cancellationToken)
        {
            LastGarageFullPaymentQuoteGarageId = garageId;
            return Task.FromResult(GarageFullPaymentQuoteResult);
        }

        public Task<FinanceResult<GarageIncomeWorksheetDto>> GetGarageIncomeWorksheetAsync(Guid garageId, GarageIncomeWorksheetRequest request, CancellationToken cancellationToken)
        {
            LastGarageIncomeWorksheetGarageId = garageId;
            LastGarageIncomeWorksheetRequest = request;
            return Task.FromResult(GarageIncomeWorksheetResult);
        }

        public Task<FinanceResult<GarageIncomeWorksheetDto>> CalculateGarageIncomeWorksheetAsync(
            Guid garageId,
            GarageIncomeWorksheetRequest request,
            Guid? actorUserId,
            CancellationToken cancellationToken)
        {
            LastGarageIncomeWorksheetGarageId = garageId;
            LastGarageIncomeWorksheetRequest = request;
            LastGarageIncomeWorksheetActorUserId = actorUserId;
            return Task.FromResult(GarageIncomeWorksheetResult);
        }

        public Task<FinanceResult<GarageAnnualPaymentsDto>> GetGarageAnnualPaymentsAsync(
            Guid garageId,
            int year,
            CancellationToken cancellationToken)
        {
            LastGarageAnnualPaymentsGarageId = garageId;
            LastGarageAnnualPaymentsYear = year;
            return Task.FromResult(GarageAnnualPaymentsResult);
        }

        public Task<FinanceResult<GarageAnnualPaymentsDto>> CalculateGarageAnnualPaymentsAsync(
            Guid garageId,
            int year,
            Guid? actorUserId,
            CancellationToken cancellationToken)
        {
            LastGarageAnnualPaymentsGarageId = garageId;
            LastGarageAnnualPaymentsYear = year;
            LastGarageAnnualPaymentsActorUserId = actorUserId;
            return Task.FromResult(GarageAnnualPaymentsResult);
        }

        public Task<FinanceResult<GarageAnnualPaymentPreviewDto>> PreviewGarageAnnualPaymentsAsync(
            GarageAnnualPaymentPreviewRequest request,
            CancellationToken cancellationToken)
        {
            LastGarageAnnualPaymentPreviewRequest = request;
            return Task.FromResult(GarageAnnualPaymentPreviewResult);
        }

        public Task<FinanceResult<ExpenseWorksheetDto>> GetExpenseWorksheetAsync(ExpenseWorksheetRequest request, CancellationToken cancellationToken)
        {
            LastExpenseWorksheetRequest = request;
            return Task.FromResult(ExpenseWorksheetResult);
        }

        public Task<FinanceResult<ExpenseWorksheetSupplierBreakdownDto>> GetExpenseWorksheetSupplierBreakdownAsync(
            ExpenseWorksheetSupplierBreakdownRequest request,
            CancellationToken cancellationToken)
        {
            LastExpenseWorksheetSupplierBreakdownRequest = request;
            return Task.FromResult(ExpenseWorksheetSupplierBreakdownResult);
        }

        public Task<FinanceResult<decimal>> UpdateStaffSalaryAccrualAsync(Guid staffMemberId, UpdateStaffSalaryAccrualRequest request, Guid? actorUserId, CancellationToken cancellationToken) =>
            Task.FromResult(FinanceResult<decimal>.Success(request.Amount));

        public Task<FinanceResult<ExpenseWorksheetStaffBreakdownDto>> GetExpenseWorksheetStaffBreakdownAsync(
            ExpenseWorksheetStaffBreakdownRequest request,
            CancellationToken cancellationToken)
        {
            LastExpenseWorksheetStaffBreakdownRequest = request;
            return Task.FromResult(ExpenseWorksheetStaffBreakdownResult);
        }

        public Task<FinanceResult<SupplierOpeningBalanceDto>> GetSupplierOpeningBalanceAsync(Guid supplierId, SupplierOpeningBalanceRequest request, CancellationToken cancellationToken)
        {
            LastSupplierOpeningBalanceSupplierId = supplierId;
            LastSupplierOpeningBalanceRequest = request;
            return Task.FromResult(SupplierOpeningBalanceResult);
        }

        public Task<FinanceResult<FinancialReportPeriodDto>> GetFinancialReportPeriodAsync(FinancialReportPeriodRequest request, CancellationToken cancellationToken)
        {
            LastFinancialReportPeriodRequest = request;
            return Task.FromResult(FinancialReportPeriodResult);
        }

        public Task<FinanceSummaryDto> GetSummaryAsync(FinancialOperationListRequest request, CancellationToken cancellationToken)
        {
            LastSummaryRequest = request;
            return Task.FromResult(SummaryResult);
        }

        public Task<FinanceResult<IncomePaymentWarningDto>> GetIncomePaymentWarningAsync(
            IncomePaymentWarningRequest request,
            CancellationToken cancellationToken)
        {
            LastIncomePaymentWarningRequest = request;
            return Task.FromResult(IncomePaymentWarningResult);
        }

        public Task<FinanceResult<FinancialOperationDto>> CreateIncomeAsync(CreateIncomeOperationRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(CreateIncomeResult);
        }

        public Task<FinanceResult<FullGaragePaymentDto>> CreateFullGaragePaymentAsync(CreateFullGaragePaymentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastFullGaragePaymentRequest = request;
            return Task.FromResult(CreateFullGaragePaymentResult);
        }

        public Task<FinanceResult<FinancialOperationDto>> CreateGarageDebtPaymentAsync(CreateGarageDebtPaymentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastGarageDebtPaymentRequest = request;
            return Task.FromResult(CreateGarageDebtPaymentResult);
        }

        public Task<FinanceResult<FinancialOperationDto>> UpdateIncomeAsync(Guid operationId, CreateIncomeOperationRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastUpdatedOperationId = operationId;
            return Task.FromResult(UpdateIncomeResult);
        }

        public Task<FinanceResult<FinancialOperationDto>> CreateExpenseAsync(CreateExpenseOperationRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(CreateExpenseResult);
        }

        public Task<FinanceResult<FinancialOperationDto>> CreateStaffPaymentAsync(CreateStaffPaymentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastStaffPaymentRequest = request;
            return Task.FromResult(CreateStaffPaymentResult);
        }

        public Task<FinanceResult<FinancialOperationDto>> UpdateStaffPaymentAsync(Guid operationId, UpdateStaffPaymentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastUpdatedOperationId = operationId;
            LastUpdatedStaffPaymentRequest = request;
            return Task.FromResult(UpdateStaffPaymentResult);
        }

        public Task<FinanceResult<StaffSalaryAdjustmentDto>> CreateStaffSalaryAdjustmentAsync(CreateStaffSalaryAdjustmentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastStaffSalaryAdjustmentRequest = request;
            return Task.FromResult(CreateStaffSalaryAdjustmentResult);
        }

        public Task<FinanceResult<StaffSalaryAdjustmentDto>> UpdateStaffSalaryAdjustmentAsync(Guid adjustmentId, UpdateStaffSalaryAdjustmentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(UpdateStaffSalaryAdjustmentResult);
        }

        public Task<FinanceResult<StaffSalaryAdjustmentDto>> CancelStaffSalaryAdjustmentAsync(Guid adjustmentId, CancelStaffSalaryAdjustmentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(CancelStaffSalaryAdjustmentResult);
        }

        public Task<FinanceResult<StaffSalaryAdjustmentDto>> RestoreStaffSalaryAdjustmentAsync(Guid adjustmentId, RestoreStaffSalaryAdjustmentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(RestoreStaffSalaryAdjustmentResult);
        }

        public Task<FinanceResult<CashBankTransferDto>> CreateCashBankTransferAsync(CreateCashBankTransferRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastCashBankTransferRequest = request;
            return Task.FromResult(CreateCashBankTransferResult);
        }

        public Task<FinanceResult<FinancialOperationDto>> UpdateExpenseAsync(Guid operationId, CreateExpenseOperationRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastUpdatedOperationId = operationId;
            return Task.FromResult(UpdateExpenseResult);
        }

        public Task<FinanceResult<FinancialOperationDto>> CancelOperationAsync(Guid operationId, CancelFinanceEntryRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastCanceledOperationId = operationId;
            LastCancelRequest = request;
            return Task.FromResult(CancelOperationResult);
        }

        public Task<FinanceResult<FinancialOperationDto>> RestoreOperationAsync(Guid operationId, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastRestoredOperationId = operationId;
            return Task.FromResult(RestoreOperationResult);
        }

        public Task<FinanceResult<AccrualDto>> CreateAccrualAsync(CreateAccrualRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(CreateAccrualResult);
        }

        public Task<FinanceResult<AccrualDto>> CreateIrregularAccrualAsync(CreateIrregularAccrualRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastIrregularAccrualRequest = request;
            return Task.FromResult(CreateIrregularAccrualResult);
        }

        public Task<FinanceResult<AccrualDto>> CreateDebtTransferAsync(CreateDebtTransferRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastDebtTransferRequest = request;
            return Task.FromResult(CreateDebtTransferResult);
        }

        public Task<FinanceResult<AccrualDto>> UpdateAccrualAsync(Guid accrualId, CreateAccrualRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastUpdatedAccrualId = accrualId;
            return Task.FromResult(UpdateAccrualResult);
        }

        public Task<FinanceResult<AccrualDto>> CancelAccrualAsync(Guid accrualId, CancelFinanceEntryRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastCanceledAccrualId = accrualId;
            LastCancelRequest = request;
            return Task.FromResult(CancelAccrualResult);
        }

        public Task<FinanceResult<AccrualDto>> RestoreAccrualAsync(Guid accrualId, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastRestoredAccrualId = accrualId;
            return Task.FromResult(RestoreAccrualResult);
        }

        public Task<FinanceResult<SupplierAccrualDto>> CreateSupplierAccrualAsync(CreateSupplierAccrualRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(CreateSupplierAccrualResult);
        }

        public Task<FinanceResult<SupplierAccrualDto>> UpdateSupplierAccrualAsync(Guid supplierAccrualId, CreateSupplierAccrualRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastUpdatedSupplierAccrualId = supplierAccrualId;
            return Task.FromResult(UpdateSupplierAccrualResult);
        }

        public Task<FinanceResult<SupplierAccrualDto>> CancelSupplierAccrualAsync(Guid supplierAccrualId, CancelFinanceEntryRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastCanceledSupplierAccrualId = supplierAccrualId;
            LastCancelRequest = request;
            return Task.FromResult(CancelSupplierAccrualResult);
        }

        public Task<FinanceResult<SupplierAccrualDto>> RestoreSupplierAccrualAsync(Guid supplierAccrualId, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastRestoredSupplierAccrualId = supplierAccrualId;
            return Task.FromResult(RestoreSupplierAccrualResult);
        }

        public Task<FinanceResult<RegularAccrualGenerationResultDto>> GenerateRegularAccrualsAsync(GenerateRegularAccrualsRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastRegularAccrualGenerationRequest = request;
            return Task.FromResult(GenerateRegularAccrualsResult);
        }

        public Task<FinanceResult<RegularCatalogAccrualGenerationResultDto>> GenerateRegularCatalogAccrualsAsync(GenerateRegularCatalogAccrualsRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastRegularCatalogAccrualGenerationRequest = request;
            return Task.FromResult(GenerateRegularCatalogAccrualsResult);
        }

        public Task<FinanceResult<RegularAccrualRecalculationPreviewDto>> PreviewRegularAccrualRecalculationAsync(
            PreviewRegularAccrualRecalculationRequest request,
            CancellationToken cancellationToken) =>
            Task.FromResult(RegularAccrualRecalculationResult);

        public Task<FinanceResult<RegularAccrualRecalculationPreviewDto>> ApplyRegularAccrualRecalculationAsync(
            ApplyRegularAccrualRecalculationRequest request,
            Guid? actorUserId,
            CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(RegularAccrualRecalculationResult);
        }

        public Task<RegularAccrualAutomationPreviewDto> PreviewRegularAccrualAutomationAsync(
            DateOnly businessDate,
            CancellationToken cancellationToken) =>
            Task.FromResult(new RegularAccrualAutomationPreviewDto(
                new DateOnly(businessDate.Year, businessDate.Month, 1),
                0,
                0,
                0,
                0,
                0,
                []));

        public Task<FinanceResult<FeeCampaignAccrualGenerationResultDto>> GenerateFeeCampaignAccrualsAsync(GenerateFeeCampaignAccrualsRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastFeeCampaignAccrualGenerationRequest = request;
            return Task.FromResult(GenerateFeeCampaignAccrualsResult);
        }

        public Task<FinanceResult<ActiveFeeCampaignAccrualGenerationResultDto>> GenerateActiveFeeCampaignAccrualsAsync(GenerateActiveFeeCampaignAccrualsRequest request, Guid? actorUserId, CancellationToken cancellationToken) =>
            Task.FromResult(FinanceResult<ActiveFeeCampaignAccrualGenerationResultDto>.Success(
                new ActiveFeeCampaignAccrualGenerationResultDto(
                    request.AccountingMonth,
                    0,
                    0,
                    0,
                    0m,
                    [],
                    [],
                    [])));

        public Task<FinanceResult<SupplierGroupSalaryAccrualGenerationResultDto>> GenerateSupplierGroupSalaryAccrualsAsync(GenerateSupplierGroupSalaryAccrualsRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastSupplierGroupSalaryAccrualGenerationRequest = request;
            return Task.FromResult(GenerateSupplierGroupSalaryAccrualsResult);
        }

        public Task<FinanceResult<MeterReadingDto>> CreateMeterReadingAsync(CreateMeterReadingRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(CreateMeterReadingResult);
        }

        public Task<FinanceResult<MeterReadingDto>> SavePaymentFormMeterReadingAsync(SavePaymentFormMeterReadingRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastSavePaymentFormMeterReadingRequest = request;
            return Task.FromResult(SavePaymentFormMeterReadingResult);
        }

        public Task<FinanceResult<MeterReadingDto>> UpdateMeterReadingAsync(Guid meterReadingId, CreateMeterReadingRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastUpdatedMeterReadingId = meterReadingId;
            return Task.FromResult(UpdateMeterReadingResult);
        }

        public Task<FinanceResult<MeterReadingDto>> CorrectHistoricalMeterReadingAsync(Guid meterReadingId, CorrectHistoricalMeterReadingRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastCorrectedHistoricalMeterReadingId = meterReadingId;
            LastHistoricalMeterReadingCorrectionRequest = request;
            return Task.FromResult(CorrectHistoricalMeterReadingResult);
        }

        public Task<FinanceResult<MeterReadingDto>> CancelMeterReadingAsync(Guid meterReadingId, CancelFinanceEntryRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastCanceledMeterReadingId = meterReadingId;
            LastCancelRequest = request;
            return Task.FromResult(CancelMeterReadingResult);
        }

        public Task<FinanceResult<MeterReadingDto>> RestoreMeterReadingAsync(Guid meterReadingId, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastRestoredMeterReadingId = meterReadingId;
            return Task.FromResult(RestoreMeterReadingResult);
        }

        public Task<IReadOnlyList<MeterDeviceDto>> GetMeterDevicesAsync(Guid garageId, string meterKind, CancellationToken cancellationToken)
        {
            LastMeterDevicesGarageId = garageId;
            LastMeterDevicesKind = meterKind;
            return Task.FromResult(MeterDevices);
        }

        public FinanceResult<MeterDeviceReplacementCancellationDto> CancelReplacementResult { get; init; } =
            FinanceResult<MeterDeviceReplacementCancellationDto>.Failure("not_configured", "Not configured.");
        public CancelMeterDeviceReplacementRequest? LastCancelReplacementRequest { get; private set; }
        public Guid? LastCanceledDeviceId { get; private set; }
        public FinanceResult<MeterDeviceReplacementDetailsDto> ReplacementDetailsResult { get; set; } = FinanceResult<MeterDeviceReplacementDetailsDto>.Failure("meter_device_not_found", "Не найдено");
        public UpdateMeterDeviceReplacementRequest? LastUpdateReplacementRequest { get; private set; }
        public Task<FinanceResult<MeterDeviceReplacementDetailsDto>> GetMeterDeviceReplacementAsync(Guid deviceId, CancellationToken cancellationToken) => Task.FromResult(ReplacementDetailsResult);
        public Task<FinanceResult<MeterDeviceReplacementDetailsDto>> UpdateMeterDeviceReplacementAsync(Guid deviceId, UpdateMeterDeviceReplacementRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastUpdateReplacementRequest = request;
            LastActorUserId = actorUserId;
            return Task.FromResult(ReplacementDetailsResult);
        }
        public (Guid GarageId, string? Kind, int Offset, int Limit)? LastDeviceHistoryRequest { get; private set; }

        public Task<FinancePagedResult<MeterDeviceDto>> GetMeterDeviceHistoryAsync(Guid garageId, string? meterKind, int offset, int limit, CancellationToken cancellationToken)
        {
            LastDeviceHistoryRequest = (garageId, meterKind, offset, limit);
            return Task.FromResult(new FinancePagedResult<MeterDeviceDto>(MeterDevices, MeterDevices.Count, offset, limit));
        }

        public Task<FinanceResult<MeterDeviceReplacementCancellationDto>> CancelMeterDeviceReplacementAsync(Guid deviceId, CancelMeterDeviceReplacementRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastCanceledDeviceId = deviceId;
            LastCancelReplacementRequest = request;
            LastActorUserId = actorUserId;
            return Task.FromResult(CancelReplacementResult);
        }

        public Task<FinanceResult<MeterDeviceReplacementDto>> ReplaceMeterDeviceAsync(ReplaceMeterDeviceRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastReplaceMeterDeviceRequest = request;
            return Task.FromResult(ReplaceMeterDeviceResult);
        }
    }
}
