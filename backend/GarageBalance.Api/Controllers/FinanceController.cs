using System.Security.Claims;
using GarageBalance.Api.Application.Finance;
using GarageBalance.Api.Application.Settings;
using GarageBalance.Api.Domain.Finance;
using GarageBalance.Api.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GarageBalance.Api.Controllers;

[ApiController]
[Authorize(Policy = SystemPermissions.PaymentsRead)]
[Route("api/finance")]
public sealed class FinanceController(
    IFinanceService financeService,
    IBusinessDateProvider businessDateProvider) : ControllerBase
{
    [HttpGet("operations")]
    [ProducesResponseType<IReadOnlyList<FinancialOperationDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FinancialOperationDto>>> GetOperations(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? operationKind,
        [FromQuery] string? search,
        [FromQuery] int? limit,
        [FromQuery] Guid? garageId,
        [FromQuery] Guid? supplierId,
        [FromQuery] Guid? staffMemberId,
        CancellationToken cancellationToken)
    {
        return Ok(await financeService.GetOperationsAsync(new FinancialOperationListRequest(dateFrom, dateTo, operationKind, search, limit, null, garageId, supplierId, staffMemberId), cancellationToken));
    }

    [HttpGet("operations/page")]
    [ProducesResponseType<FinancePagedResult<FinancialOperationDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FinancePagedResult<FinancialOperationDto>>> GetOperationsPage(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? operationKind,
        [FromQuery] string? search,
        [FromQuery] int? offset,
        [FromQuery] int? limit,
        [FromQuery] Guid? garageId,
        [FromQuery] Guid? supplierId,
        [FromQuery] Guid? staffMemberId,
        CancellationToken cancellationToken)
    {
        return Ok(await financeService.GetOperationsPageAsync(new FinancialOperationListRequest(dateFrom, dateTo, operationKind, search, limit, offset, garageId, supplierId, staffMemberId), cancellationToken));
    }

    [HttpGet("accruals")]
    [ProducesResponseType<IReadOnlyList<AccrualDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AccrualDto>>> GetAccruals(
        [FromQuery] DateOnly? monthFrom,
        [FromQuery] DateOnly? monthTo,
        [FromQuery] string? search,
        [FromQuery] int? limit,
        CancellationToken cancellationToken)
    {
        return Ok(await financeService.GetAccrualsAsync(new AccrualListRequest(monthFrom, monthTo, search, limit), cancellationToken));
    }

    [HttpGet("accruals/page")]
    [ProducesResponseType<FinancePagedResult<AccrualDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FinancePagedResult<AccrualDto>>> GetAccrualsPage(
        [FromQuery] DateOnly? monthFrom,
        [FromQuery] DateOnly? monthTo,
        [FromQuery] string? search,
        [FromQuery] int? offset,
        [FromQuery] int? limit,
        CancellationToken cancellationToken,
        [FromQuery] bool includeCanceled = false,
        [FromQuery] Guid? garageId = null,
        [FromQuery] Guid? incomeTypeId = null,
        [FromQuery] Guid? irregularPaymentId = null,
        [FromQuery] Guid? feeCampaignId = null,
        [FromQuery] Guid? accrualId = null)
    {
        return Ok(await financeService.GetAccrualsPageAsync(new AccrualListRequest(monthFrom, monthTo, search, limit, offset, includeCanceled, garageId, incomeTypeId, irregularPaymentId, feeCampaignId, accrualId), cancellationToken));
    }

    [HttpGet("accruals/due-date-review")]
    [ProducesResponseType<FinancePagedResult<AccrualDueDateReviewDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FinancePagedResult<AccrualDueDateReviewDto>>> GetAccrualDueDateReviewPage(
        [FromQuery] int? offset,
        [FromQuery] int? limit,
        CancellationToken cancellationToken)
    {
        return Ok(await financeService.GetAccrualDueDateReviewPageAsync(offset, limit, cancellationToken));
    }

    [HttpGet("supplier-accruals")]
    [ProducesResponseType<IReadOnlyList<SupplierAccrualDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SupplierAccrualDto>>> GetSupplierAccruals(
        [FromQuery] DateOnly? monthFrom,
        [FromQuery] DateOnly? monthTo,
        [FromQuery] string? search,
        [FromQuery] int? limit,
        [FromQuery] Guid? supplierId,
        CancellationToken cancellationToken)
    {
        return Ok(await financeService.GetSupplierAccrualsAsync(new SupplierAccrualListRequest(monthFrom, monthTo, search, limit, null, supplierId), cancellationToken));
    }

    [HttpGet("supplier-accruals/page")]
    [ProducesResponseType<FinancePagedResult<SupplierAccrualDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FinancePagedResult<SupplierAccrualDto>>> GetSupplierAccrualsPage(
        [FromQuery] DateOnly? monthFrom,
        [FromQuery] DateOnly? monthTo,
        [FromQuery] string? search,
        [FromQuery] int? offset,
        [FromQuery] int? limit,
        [FromQuery] Guid? supplierId,
        CancellationToken cancellationToken)
    {
        return Ok(await financeService.GetSupplierAccrualsPageAsync(new SupplierAccrualListRequest(monthFrom, monthTo, search, limit, offset, supplierId), cancellationToken));
    }

    [HttpGet("meter-readings")]
    [ProducesResponseType<IReadOnlyList<MeterReadingDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MeterReadingDto>>> GetMeterReadings(
        [FromQuery] DateOnly? monthFrom,
        [FromQuery] DateOnly? monthTo,
        [FromQuery] string? meterKind,
        [FromQuery] string? search,
        [FromQuery] int? limit,
        CancellationToken cancellationToken)
    {
        return Ok(await financeService.GetMeterReadingsAsync(new MeterReadingListRequest(monthFrom, monthTo, meterKind, search, limit), cancellationToken));
    }

    [HttpGet("meter-devices")]
    [ProducesResponseType<IReadOnlyList<MeterDeviceDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MeterDeviceDto>>> GetMeterDevices(
        Guid garageId,
        string meterKind,
        CancellationToken cancellationToken)
    {
        return Ok(await financeService.GetMeterDevicesAsync(garageId, meterKind, cancellationToken));
    }

    [HttpGet("meter-devices/history")]
    [ProducesResponseType<FinancePagedResult<MeterDeviceDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FinancePagedResult<MeterDeviceDto>>> GetMeterDeviceHistory(
        Guid garageId, string? meterKind, int offset = 0, int limit = 25, CancellationToken cancellationToken = default)
    {
        return Ok(await financeService.GetMeterDeviceHistoryAsync(garageId, meterKind, offset, limit, cancellationToken));
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("meter-devices/{deviceId:guid}/cancel-replacement")]
    [ProducesResponseType<MeterDeviceReplacementCancellationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MeterDeviceReplacementCancellationDto>> CancelMeterDeviceReplacement(
        Guid deviceId, [FromBody] CancelMeterDeviceReplacementRequest request, CancellationToken cancellationToken)
    {
        if (!CanManageMeterReadingMonth(request.AccountingMonth)) return Forbid();
        var result = await financeService.CancelMeterDeviceReplacementAsync(deviceId, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("meter-devices/{deviceId:guid}/replacement")]
    public async Task<ActionResult<MeterDeviceReplacementDetailsDto>> GetMeterDeviceReplacement(Guid deviceId, CancellationToken cancellationToken)
    {
        var result = await financeService.GetMeterDeviceReplacementAsync(deviceId, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPut("meter-devices/{deviceId:guid}/replacement")]
    public async Task<ActionResult<MeterDeviceReplacementDetailsDto>> UpdateMeterDeviceReplacement(
        Guid deviceId, [FromBody] UpdateMeterDeviceReplacementRequest request, CancellationToken cancellationToken)
    {
        if (!CanManageMeterReadingMonth(request.AccountingMonth)) return Forbid();
        var result = await financeService.UpdateMeterDeviceReplacementAsync(deviceId, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("meter-readings/page")]
    [ProducesResponseType<FinancePagedResult<MeterReadingDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FinancePagedResult<MeterReadingDto>>> GetMeterReadingsPage(
        [FromQuery] DateOnly? monthFrom,
        [FromQuery] DateOnly? monthTo,
        [FromQuery] string? meterKind,
        [FromQuery] string? search,
        [FromQuery] int? offset,
        [FromQuery] int? limit,
        CancellationToken cancellationToken)
    {
        return Ok(await financeService.GetMeterReadingsPageAsync(new MeterReadingListRequest(monthFrom, monthTo, meterKind, search, limit, offset), cancellationToken));
    }

    [HttpGet("meter-readings/year")]
    [ProducesResponseType<MeterReadingYearPageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MeterReadingYearPageDto>> GetMeterReadingYearPage(
        [FromQuery] int year,
        [FromQuery] string? meterKind,
        [FromQuery] int? offset,
        [FromQuery] int? limit,
        CancellationToken cancellationToken)
    {
        var result = await financeService.GetMeterReadingYearPageAsync(
            new MeterReadingYearRequest(year, meterKind, limit, offset),
            cancellationToken);
        return result.Succeeded
            ? Ok(result.Value)
            : Problem(statusCode: StatusCodes.Status400BadRequest, title: result.ErrorMessage, extensions: new Dictionary<string, object?> { ["code"] = result.ErrorCode });
    }

    [HttpGet("meter-readings/missing")]
    [ProducesResponseType<IReadOnlyList<MissingMeterReadingDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MissingMeterReadingDto>>> GetMissingMeterReadings(
        [FromQuery] DateOnly? accountingMonth,
        [FromQuery] string? meterKind,
        [FromQuery] string? search,
        [FromQuery] int? limit,
        CancellationToken cancellationToken)
    {
        return Ok(await financeService.GetMissingMeterReadingsAsync(new MissingMeterReadingListRequest(accountingMonth, meterKind, search, limit), cancellationToken));
    }

    [HttpGet("garages/{garageId:guid}/balance-history")]
    [ProducesResponseType<GarageBalanceHistoryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GarageBalanceHistoryDto>> GetGarageBalanceHistory(
        Guid garageId,
        [FromQuery] DateOnly? monthFrom,
        [FromQuery] DateOnly? monthTo,
        CancellationToken cancellationToken)
    {
        var result = await financeService.GetGarageBalanceHistoryAsync(garageId, new GarageBalanceHistoryRequest(monthFrom, monthTo), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("garages/{garageId:guid}/overdue-debt")]
    [ProducesResponseType<GarageOverdueDebtDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GarageOverdueDebtDto>> GetGarageOverdueDebt(
        Guid garageId,
        CancellationToken cancellationToken)
    {
        var result = await financeService.GetGarageOverdueDebtAsync(garageId, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("garages/{garageId:guid}/full-payment-quote")]
    [ProducesResponseType<GarageFullPaymentQuoteDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GarageFullPaymentQuoteDto>> GetGarageFullPaymentQuote(
        Guid garageId,
        CancellationToken cancellationToken)
    {
        var result = await financeService.GetGarageFullPaymentQuoteAsync(garageId, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("garages/{garageId:guid}/income-worksheet")]
    [ProducesResponseType<GarageIncomeWorksheetDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GarageIncomeWorksheetDto>> GetGarageIncomeWorksheet(
        Guid garageId,
        [FromQuery] DateOnly? monthFrom,
        [FromQuery] DateOnly? monthTo,
        CancellationToken cancellationToken,
        [FromQuery] bool refreshOnly = false)
    {
        var result = await financeService.GetGarageIncomeWorksheetAsync(garageId, new GarageIncomeWorksheetRequest(monthFrom, monthTo, refreshOnly), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("garages/{garageId:guid}/annual-payments")]
    [ProducesResponseType<GarageAnnualPaymentsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GarageAnnualPaymentsDto>> GetGarageAnnualPayments(
        Guid garageId,
        [FromQuery] int year,
        CancellationToken cancellationToken)
    {
        var result = await financeService.GetGarageAnnualPaymentsAsync(garageId, year, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("garage-annual-payments/preview")]
    [ProducesResponseType<GarageAnnualPaymentPreviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<GarageAnnualPaymentPreviewDto>> PreviewGarageAnnualPayments(
        [FromQuery] GarageAnnualPaymentPreviewRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financeService.PreviewGarageAnnualPaymentsAsync(request, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("expenses-worksheet")]
    [ProducesResponseType<ExpenseWorksheetDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ExpenseWorksheetDto>> GetExpenseWorksheet(
        [FromQuery] DateOnly? accountingMonth,
        CancellationToken cancellationToken,
        [FromQuery] DateOnly? monthFrom = null,
        [FromQuery] DateOnly? monthTo = null)
    {
        var result = await financeService.GetExpenseWorksheetAsync(
            new ExpenseWorksheetRequest(accountingMonth, monthFrom, monthTo),
            cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("summary")]
    [ProducesResponseType<FinanceSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FinanceSummaryDto>> GetSummary(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? operationKind,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        return Ok(await financeService.GetSummaryAsync(new FinancialOperationListRequest(dateFrom, dateTo, operationKind, search), cancellationToken));
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("income/payment-warning")]
    [ProducesResponseType<IncomePaymentWarningDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IncomePaymentWarningDto>> GetIncomePaymentWarning(
        IncomePaymentWarningRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financeService.GetIncomePaymentWarningAsync(request, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("expenses-worksheet/supplier-breakdown")]
    [ProducesResponseType<ExpenseWorksheetSupplierBreakdownDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ExpenseWorksheetSupplierBreakdownDto>> GetExpenseWorksheetSupplierBreakdown(
        [FromQuery] Guid supplierId,
        [FromQuery] Guid expenseTypeId,
        [FromQuery] DateOnly? monthFrom,
        [FromQuery] DateOnly? monthTo,
        [FromQuery] int? offset,
        [FromQuery] int? limit,
        CancellationToken cancellationToken)
    {
        var result = await financeService.GetExpenseWorksheetSupplierBreakdownAsync(
            new ExpenseWorksheetSupplierBreakdownRequest(
                supplierId,
                expenseTypeId,
                monthFrom,
                monthTo,
                offset,
                limit),
            cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("expenses-worksheet/staff-breakdown")]
    [ProducesResponseType<ExpenseWorksheetStaffBreakdownDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ExpenseWorksheetStaffBreakdownDto>> GetExpenseWorksheetStaffBreakdown(
        [FromQuery] Guid staffMemberId,
        [FromQuery] Guid? expenseTypeId,
        [FromQuery] DateOnly? monthFrom,
        [FromQuery] DateOnly? monthTo,
        [FromQuery] int? offset,
        [FromQuery] int? limit,
        CancellationToken cancellationToken)
    {
        var result = await financeService.GetExpenseWorksheetStaffBreakdownAsync(
            new ExpenseWorksheetStaffBreakdownRequest(
                staffMemberId,
                expenseTypeId,
                monthFrom,
                monthTo,
                offset,
                limit),
            cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("garages/{garageId:guid}/income-worksheet/calculate")]
    [ProducesResponseType<GarageIncomeWorksheetDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GarageIncomeWorksheetDto>> CalculateGarageIncomeWorksheet(
        Guid garageId,
        GarageIncomeWorksheetRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financeService.CalculateGarageIncomeWorksheetAsync(
            garageId,
            request,
            GetActorUserId(),
            cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("garages/{garageId:guid}/annual-payments/calculate")]
    [ProducesResponseType<GarageAnnualPaymentsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GarageAnnualPaymentsDto>> CalculateGarageAnnualPayments(
        Guid garageId,
        [FromQuery] int year,
        CancellationToken cancellationToken)
    {
        var result = await financeService.CalculateGarageAnnualPaymentsAsync(
            garageId,
            year,
            GetActorUserId(),
            cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("suppliers/{supplierId:guid}/opening-balance")]
    [ProducesResponseType<SupplierOpeningBalanceDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SupplierOpeningBalanceDto>> GetSupplierOpeningBalance(
        Guid supplierId,
        [FromQuery] DateOnly? monthFrom,
        CancellationToken cancellationToken)
    {
        var result = await financeService.GetSupplierOpeningBalanceAsync(
            supplierId,
            new SupplierOpeningBalanceRequest(monthFrom),
            cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("financial-report-period")]
    [ProducesResponseType<FinancialReportPeriodDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FinancialReportPeriodDto>> GetFinancialReportPeriod(
        [FromQuery] Guid? garageId,
        [FromQuery] Guid? supplierId,
        [FromQuery] Guid? staffMemberId,
        CancellationToken cancellationToken)
    {
        var result = await financeService.GetFinancialReportPeriodAsync(
            new FinancialReportPeriodRequest(garageId, supplierId, staffMemberId),
            cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("income")]
    [ProducesResponseType<FinancialOperationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialOperationDto>> CreateIncome(CreateIncomeOperationRequest request, CancellationToken cancellationToken)
    {
        var result = await financeService.CreateIncomeAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetOperations), new { operationKind = result.Value!.OperationKind }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("income/debt-payment")]
    [ProducesResponseType<FinancialOperationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialOperationDto>> CreateGarageDebtPayment(CreateGarageDebtPaymentRequest request, CancellationToken cancellationToken)
    {
        var result = await financeService.CreateGarageDebtPaymentAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetOperations), new { operationKind = result.Value!.OperationKind }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPut("operations/{operationId:guid}/income")]
    [RequireConcurrencyVersion("request.ExpectedVersion")]
    [ProducesResponseType<FinancialOperationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialOperationDto>> UpdateIncome(Guid operationId, CreateIncomeOperationRequest request, CancellationToken cancellationToken)
    {
        var result = await financeService.UpdateIncomeAsync(operationId, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("expense")]
    [ProducesResponseType<FinancialOperationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialOperationDto>> CreateExpense(CreateExpenseOperationRequest request, CancellationToken cancellationToken)
    {
        var result = await financeService.CreateExpenseAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetOperations), new { operationKind = result.Value!.OperationKind }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("staff-payments")]
    [ProducesResponseType<FinancialOperationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialOperationDto>> CreateStaffPayment(CreateStaffPaymentRequest request, CancellationToken cancellationToken)
    {
        var result = await financeService.CreateStaffPaymentAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetOperations), new { operationKind = result.Value!.OperationKind }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPut("operations/{operationId:guid}/expense")]
    [ProducesResponseType<FinancialOperationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialOperationDto>> UpdateExpense(Guid operationId, CreateExpenseOperationRequest request, CancellationToken cancellationToken)
    {
        var result = await financeService.UpdateExpenseAsync(operationId, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("operations/{operationId:guid}/cancel")]
    [RequireConcurrencyVersion("request.ExpectedVersion")]
    [ProducesResponseType<FinancialOperationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialOperationDto>> CancelOperation(Guid operationId, [FromBody] CancelFinanceEntryRequest? request, CancellationToken cancellationToken)
    {
        var requestError = ValidateCancelRequest<FinancialOperationDto>(request, "operation_cancel_reason_required", "Для отмены операции нужна причина.");
        if (requestError is not null)
        {
            return requestError;
        }

        var result = await financeService.CancelOperationAsync(operationId, request!, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("operations/{operationId:guid}/restore")]
    [ProducesResponseType<FinancialOperationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialOperationDto>> RestoreOperation(Guid operationId, CancellationToken cancellationToken)
    {
        var result = await financeService.RestoreOperationAsync(operationId, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("accruals")]
    [ProducesResponseType<AccrualDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccrualDto>> CreateAccrual(CreateAccrualRequest request, CancellationToken cancellationToken)
    {
        var result = await financeService.CreateAccrualAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetAccruals), new { search = result.Value!.GarageNumber }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("accruals/debt-transfer")]
    [ProducesResponseType<AccrualDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccrualDto>> CreateDebtTransfer(CreateDebtTransferRequest request, CancellationToken cancellationToken)
    {
        var result = await financeService.CreateDebtTransferAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetAccruals), new { search = result.Value!.GarageNumber }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPut("accruals/{accrualId:guid}")]
    [ProducesResponseType<AccrualDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccrualDto>> UpdateAccrual(Guid accrualId, CreateAccrualRequest request, CancellationToken cancellationToken)
    {
        var result = await financeService.UpdateAccrualAsync(accrualId, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("accruals/{accrualId:guid}/cancel")]
    [ProducesResponseType<AccrualDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccrualDto>> CancelAccrual(Guid accrualId, [FromBody] CancelFinanceEntryRequest? request, CancellationToken cancellationToken)
    {
        var requestError = ValidateCancelRequest<AccrualDto>(request, "accrual_cancel_reason_required", "Для отмены начисления нужна причина.");
        if (requestError is not null)
        {
            return requestError;
        }

        var result = await financeService.CancelAccrualAsync(accrualId, request!, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("accruals/{accrualId:guid}/restore")]
    [ProducesResponseType<AccrualDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccrualDto>> RestoreAccrual(Guid accrualId, CancellationToken cancellationToken)
    {
        var result = await financeService.RestoreAccrualAsync(accrualId, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("supplier-accruals")]
    [ProducesResponseType<SupplierAccrualDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SupplierAccrualDto>> CreateSupplierAccrual(CreateSupplierAccrualRequest request, CancellationToken cancellationToken)
    {
        var result = await financeService.CreateSupplierAccrualAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetSupplierAccruals), new { search = result.Value!.SupplierName }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPut("supplier-accruals/{supplierAccrualId:guid}")]
    [ProducesResponseType<SupplierAccrualDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SupplierAccrualDto>> UpdateSupplierAccrual(Guid supplierAccrualId, CreateSupplierAccrualRequest request, CancellationToken cancellationToken)
    {
        var result = await financeService.UpdateSupplierAccrualAsync(supplierAccrualId, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("supplier-accruals/{supplierAccrualId:guid}/cancel")]
    [ProducesResponseType<SupplierAccrualDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SupplierAccrualDto>> CancelSupplierAccrual(Guid supplierAccrualId, [FromBody] CancelFinanceEntryRequest? request, CancellationToken cancellationToken)
    {
        var requestError = ValidateCancelRequest<SupplierAccrualDto>(request, "supplier_accrual_cancel_reason_required", "Для отмены начисления поставщику нужна причина.");
        if (requestError is not null)
        {
            return requestError;
        }

        var result = await financeService.CancelSupplierAccrualAsync(supplierAccrualId, request!, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("supplier-accruals/{supplierAccrualId:guid}/restore")]
    [ProducesResponseType<SupplierAccrualDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SupplierAccrualDto>> RestoreSupplierAccrual(Guid supplierAccrualId, CancellationToken cancellationToken)
    {
        var result = await financeService.RestoreSupplierAccrualAsync(supplierAccrualId, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("accruals/generate-regular")]
    [ProducesResponseType<RegularAccrualGenerationResultDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RegularAccrualGenerationResultDto>> GenerateRegularAccruals(GenerateRegularAccrualsRequest request, CancellationToken cancellationToken)
    {
        var result = await financeService.GenerateRegularAccrualsAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetAccruals), new { monthFrom = result.Value!.AccountingMonth, monthTo = result.Value.AccountingMonth }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("accruals/generate-regular-catalog")]
    [ProducesResponseType<RegularCatalogAccrualGenerationResultDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RegularCatalogAccrualGenerationResultDto>> GenerateRegularCatalogAccruals(GenerateRegularCatalogAccrualsRequest request, CancellationToken cancellationToken)
    {
        var result = await financeService.GenerateRegularCatalogAccrualsAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetAccruals), new { monthFrom = result.Value!.AccountingMonth, monthTo = result.Value.AccountingMonth }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("accruals/generate-fee-campaign")]
    [ProducesResponseType<FeeCampaignAccrualGenerationResultDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FeeCampaignAccrualGenerationResultDto>> GenerateFeeCampaignAccruals(GenerateFeeCampaignAccrualsRequest request, CancellationToken cancellationToken)
    {
        var result = await financeService.GenerateFeeCampaignAccrualsAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetAccruals), new { monthFrom = result.Value!.AccountingMonth, monthTo = result.Value.AccountingMonth }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("supplier-accruals/generate-salary")]
    [ProducesResponseType<SupplierGroupSalaryAccrualGenerationResultDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SupplierGroupSalaryAccrualGenerationResultDto>> GenerateSupplierGroupSalaryAccruals(GenerateSupplierGroupSalaryAccrualsRequest request, CancellationToken cancellationToken)
    {
        var result = await financeService.GenerateSupplierGroupSalaryAccrualsAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetSupplierAccruals), new { monthFrom = result.Value!.AccountingMonth, monthTo = result.Value.AccountingMonth }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("meter-readings")]
    [ProducesResponseType<MeterReadingDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MeterReadingDto>> CreateMeterReading(CreateMeterReadingRequest request, CancellationToken cancellationToken)
    {
        if (!CanManageMeterReadingMonth(request.AccountingMonth))
        {
            return Forbid();
        }
        var result = await financeService.CreateMeterReadingAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetMeterReadings), new { meterKind = result.Value!.MeterKind, search = result.Value.GarageNumber }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPut("staff-payments/{operationId:guid}")]
    [ProducesResponseType<FinancialOperationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FinancialOperationDto>> UpdateStaffPayment(
        Guid operationId,
        UpdateStaffPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financeService.UpdateStaffPaymentAsync(operationId, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPut("staff-salary-accruals/{staffMemberId:guid}")]
    [ProducesResponseType<decimal>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<decimal>> UpdateStaffSalaryAccrual(
        Guid staffMemberId, UpdateStaffSalaryAccrualRequest request, CancellationToken cancellationToken)
    {
        var result = await financeService.UpdateStaffSalaryAccrualAsync(staffMemberId, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("accruals/recalculation-preview")]
    [ProducesResponseType<RegularAccrualRecalculationPreviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RegularAccrualRecalculationPreviewDto>> PreviewRegularAccrualRecalculation(
        PreviewRegularAccrualRecalculationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financeService.PreviewRegularAccrualRecalculationAsync(request, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("accruals/recalculate-unpaid")]
    [ProducesResponseType<RegularAccrualRecalculationPreviewDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RegularAccrualRecalculationPreviewDto>> ApplyRegularAccrualRecalculation(
        ApplyRegularAccrualRecalculationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financeService.ApplyRegularAccrualRecalculationAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("income/full-payment")]
    [ProducesResponseType<FullGaragePaymentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FullGaragePaymentDto>> CreateFullGaragePayment(
        CreateFullGaragePaymentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financeService.CreateFullGaragePaymentAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetOperations), new { operationKind = FinancialOperationKinds.Income }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("meter-devices/replace")]
    [ProducesResponseType<MeterDeviceReplacementDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MeterDeviceReplacementDto>> ReplaceMeterDevice(
        ReplaceMeterDeviceRequest request,
        CancellationToken cancellationToken)
    {
        if (!CanManageMeterReadingMonth(request.AccountingMonth))
        {
            return Forbid();
        }

        var result = await financeService.ReplaceMeterDeviceAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("cash-bank-transfers")]
    [ProducesResponseType<CashBankTransferDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CashBankTransferDto>> CreateCashBankTransfer(
        CreateCashBankTransferRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financeService.CreateCashBankTransferAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? StatusCode(StatusCodes.Status201Created, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("staff-salary-adjustments")]
    [ProducesResponseType<StaffSalaryAdjustmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StaffSalaryAdjustmentDto>> CreateStaffSalaryAdjustment(
        CreateStaffSalaryAdjustmentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financeService.CreateStaffSalaryAdjustmentAsync(
            request,
            GetActorUserId(),
            cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetExpenseWorksheet), new { accountingMonth = result.Value!.AccountingMonth }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPut("staff-salary-adjustments/{adjustmentId:guid}")]
    [ProducesResponseType<StaffSalaryAdjustmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StaffSalaryAdjustmentDto>> UpdateStaffSalaryAdjustment(
        Guid adjustmentId,
        UpdateStaffSalaryAdjustmentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financeService.UpdateStaffSalaryAdjustmentAsync(adjustmentId, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("staff-salary-adjustments/{adjustmentId:guid}/cancel")]
    [ProducesResponseType<StaffSalaryAdjustmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StaffSalaryAdjustmentDto>> CancelStaffSalaryAdjustment(
        Guid adjustmentId,
        [FromBody] CancelStaffSalaryAdjustmentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financeService.CancelStaffSalaryAdjustmentAsync(adjustmentId, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("staff-salary-adjustments/{adjustmentId:guid}/restore")]
    [ProducesResponseType<StaffSalaryAdjustmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StaffSalaryAdjustmentDto>> RestoreStaffSalaryAdjustment(
        Guid adjustmentId,
        RestoreStaffSalaryAdjustmentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financeService.RestoreStaffSalaryAdjustmentAsync(adjustmentId, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("accruals/irregular")]
    [ProducesResponseType<AccrualDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccrualDto>> CreateIrregularAccrual(
        CreateIrregularAccrualRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financeService.CreateIrregularAccrualAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetAccruals), new { search = result.Value!.GarageNumber }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPut("payment-form/meter-reading")]
    [ProducesResponseType<MeterReadingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MeterReadingDto>> SavePaymentFormMeterReading(
        SavePaymentFormMeterReadingRequest request,
        CancellationToken cancellationToken)
    {
        if (!CanManageMeterReadingMonth(request.AccountingMonth))
        {
            return Forbid();
        }
        var result = await financeService.SavePaymentFormMeterReadingAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPut("meter-readings/{meterReadingId:guid}")]
    [ProducesResponseType<MeterReadingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MeterReadingDto>> UpdateMeterReading(Guid meterReadingId, CreateMeterReadingRequest request, CancellationToken cancellationToken)
    {
        if (!CanManageMeterReadingMonth(request.AccountingMonth))
        {
            return Forbid();
        }
        var result = await financeService.UpdateMeterReadingAsync(meterReadingId, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [Authorize(Policy = SystemPermissions.HistoricalMeterReadingsCorrect)]
    [HttpPut("meter-readings/{meterReadingId:guid}/historical-correction")]
    [ProducesResponseType<MeterReadingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MeterReadingDto>> CorrectHistoricalMeterReading(
        Guid meterReadingId,
        CorrectHistoricalMeterReadingRequest request,
        CancellationToken cancellationToken)
    {
        var result = await financeService.CorrectHistoricalMeterReadingAsync(
            meterReadingId,
            request,
            GetActorUserId(),
            cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    private bool CanManageMeterReadingMonth(DateOnly accountingMonth)
    {
        var currentMonth = new DateOnly(businessDateProvider.Today.Year, businessDateProvider.Today.Month, 1);
        return new DateOnly(accountingMonth.Year, accountingMonth.Month, 1) == currentMonth ||
            User.HasClaim("permission", SystemPermissions.HistoricalMeterReadingsCorrect);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("meter-readings/{meterReadingId:guid}/cancel")]
    [ProducesResponseType<MeterReadingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MeterReadingDto>> CancelMeterReading(Guid meterReadingId, [FromBody] CancelFinanceEntryRequest? request, CancellationToken cancellationToken)
    {
        var requestError = ValidateCancelRequest<MeterReadingDto>(request, "meter_reading_cancel_reason_required", "Для отмены показания счетчика нужна причина.");
        if (requestError is not null)
        {
            return requestError;
        }

        var result = await financeService.CancelMeterReadingAsync(meterReadingId, request!, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("meter-readings/{meterReadingId:guid}/restore")]
    [ProducesResponseType<MeterReadingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MeterReadingDto>> RestoreMeterReading(Guid meterReadingId, CancellationToken cancellationToken)
    {
        var result = await financeService.RestoreMeterReadingAsync(meterReadingId, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    private ActionResult<T>? ValidateCancelRequest<T>(CancelFinanceEntryRequest? request, string errorCode, string message)
    {
        if (request is null)
        {
            return BadRequest(ApiProblemDetails.Create(errorCode, "Передайте параметры действия.", StatusCodes.Status400BadRequest));
        }

        if (ActionCommentRequirementContext.IsRequired && string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest(ApiProblemDetails.Create(errorCode, message, StatusCodes.Status400BadRequest));
        }

        return null;
    }

    private Guid? GetActorUserId()
    {
        return Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : null;
    }

    private ActionResult<T> ToError<T>(FinanceResult<T> result)
    {
        return result.ErrorCode switch
        {
            "meter_device_not_found" => NotFound(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status404NotFound)),
            "meter_device_already_canceled" or "meter_device_later_replacement" or "meter_device_later_readings" or "meter_device_replacement_canceled" => Conflict(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status409Conflict)),
            "garage_not_found" or "income_type_not_found" or "irregular_payment_not_found" or "supplier_not_found" or "expense_type_not_found" or "staff_member_not_found" or "tariff_not_found" or "operation_not_found" or "accrual_not_found" or "supplier_accrual_not_found" or "meter_reading_not_found" or "financial_report_target_not_found" or "staff_salary_adjustment_not_found" or "staff_salary_accrual_not_found" => NotFound(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status404NotFound)),
            "operation_duplicate" or "receipt_batch_conflict" or "operation_already_canceled" or "operation_not_canceled" or "operation_kind_mismatch" or "operation_version_conflict" or "accrual_duplicate" or "accrual_already_canceled" or "accrual_not_canceled" or "supplier_accrual_duplicate" or "supplier_accrual_already_canceled" or "supplier_accrual_not_canceled" or "meter_reading_duplicate" or "meter_reading_conflict" or "meter_device_conflict" or "meter_device_serial_duplicate" or "meter_device_replacement_reading_cancel_forbidden" or "meter_reading_accrual_paid" or "meter_reading_current_month_required" or "meter_reading_historical_month_required" or "historical_meter_reading_correction_disabled" or "meter_reading_already_canceled" or "meter_reading_not_canceled" or "meter_reading_sequence_invalid" or "regular_accruals_empty" or "salary_accruals_empty" or "staff_payment_amount_exceeds_available" or "staff_penalty_exceeds_available" or "bank_amount_insufficient" or "cash_amount_insufficient" or "staff_salary_adjustment_version_conflict" or "staff_salary_adjustment_canceled" or "staff_salary_adjustment_already_canceled" or "staff_salary_adjustment_not_canceled" or "staff_salary_adjustment_change_exceeds_available" or "staff_salary_adjustment_cancel_exceeds_available" or "annual_payment_already_paid" or "annual_payment_amount_exceeds_remaining" => Conflict(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status409Conflict)),
            "payout_editing_disabled" or "payout_deletion_disabled" => StatusCode(StatusCodes.Status403Forbidden, ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status403Forbidden)),
            _ => BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest))
        };
    }
}
