using System.Security.Claims;
using GarageBalance.Api.Application.Reports;
using GarageBalance.Api.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GarageBalance.Api.Controllers;

[ApiController]
[Authorize(Policy = SystemPermissions.ReportsRead)]
[Route("api/reports")]
public sealed class ReportsController(IReportService reportService) : ControllerBase
{
    [HttpGet("consolidated")]
    [ProducesResponseType<ConsolidatedReportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ConsolidatedReportDto>> GetConsolidatedReport(
        [FromQuery] DateOnly? monthFrom,
        [FromQuery] DateOnly? monthTo,
        [FromQuery] string? search,
        [FromQuery] int? limit,
        CancellationToken cancellationToken,
        [FromQuery] int? offset = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null)
    {
        var result = await reportService.GetConsolidatedReportAsync(new ConsolidatedReportRequest(monthFrom, monthTo, search, limit, GetActorUserId(), offset, sortBy, sortDirection), cancellationToken);
        return result.Succeeded
            ? Ok(result.Value)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpGet("garages")]
    [ProducesResponseType<GarageDetailReportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<GarageDetailReportDto>> GetGarageReport(
        [FromQuery] DateOnly? monthFrom,
        [FromQuery] DateOnly? monthTo,
        [FromQuery] string? search,
        [FromQuery] bool groupAccruals,
        [FromQuery] int? limit,
        [FromQuery] int? offset,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] Guid[]? garageIds = null,
        [FromQuery] Guid[]? ownerIds = null,
        [FromQuery] Guid[]? incomeTypeIds = null)
    {
        var result = await reportService.GetGarageReportAsync(
            new GarageReportRequest(monthFrom, monthTo, search, groupAccruals, limit, offset, GetActorUserId(), sortBy, sortDirection, garageIds ?? [], ownerIds ?? [], incomeTypeIds ?? []),
            cancellationToken);
        return result.Succeeded
            ? Ok(result.Value)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpPost("garages/export/xlsx")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportGarageReportXlsx(
        [FromQuery] DateOnly? monthFrom,
        [FromQuery] DateOnly? monthTo,
        [FromQuery] string? search,
        [FromQuery] bool groupAccruals,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] Guid[]? garageIds = null,
        [FromQuery] Guid[]? ownerIds = null,
        [FromQuery] Guid[]? incomeTypeIds = null)
    {
        var result = await reportService.ExportGarageReportXlsxAsync(
            new GarageReportRequest(monthFrom, monthTo, search, groupAccruals, ActorUserId: GetActorUserId(), SortBy: sortBy, SortDirection: sortDirection, GarageIds: garageIds ?? [], OwnerIds: ownerIds ?? [], IncomeTypeIds: incomeTypeIds ?? []),
            cancellationToken);
        return result.Succeeded
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpPost("garages/export/pdf")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportGarageReportPdf(
        [FromQuery] DateOnly? monthFrom,
        [FromQuery] DateOnly? monthTo,
        [FromQuery] string? search,
        [FromQuery] bool groupAccruals,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] Guid[]? garageIds = null,
        [FromQuery] Guid[]? ownerIds = null,
        [FromQuery] Guid[]? incomeTypeIds = null)
    {
        var result = await reportService.ExportGarageReportPdfAsync(
            new GarageReportRequest(monthFrom, monthTo, search, groupAccruals, ActorUserId: GetActorUserId(), SortBy: sortBy, SortDirection: sortDirection, GarageIds: garageIds ?? [], OwnerIds: ownerIds ?? [], IncomeTypeIds: incomeTypeIds ?? []),
            cancellationToken);
        return result.Succeeded
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpPost("garages/query")]
    [ProducesResponseType<GarageDetailReportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<ActionResult<GarageDetailReportDto>> QueryGarageReport(
        [FromBody] GarageReportFilterRequest filter, CancellationToken cancellationToken) =>
        GetGarageReport(filter.MonthFrom, filter.MonthTo, filter.Search, filter.GroupAccruals,
            filter.Limit, filter.Offset, cancellationToken, filter.SortBy, filter.SortDirection,
            filter.GarageIds?.ToArray(), filter.OwnerIds?.ToArray(), filter.IncomeTypeIds?.ToArray());

    [HttpPost("garages/query/export/xlsx")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IActionResult> ExportGarageReportQueryXlsx(
        [FromBody] GarageReportFilterRequest filter, CancellationToken cancellationToken) =>
        ExportGarageReportXlsx(filter.MonthFrom, filter.MonthTo, filter.Search, filter.GroupAccruals,
            cancellationToken, filter.SortBy, filter.SortDirection,
            filter.GarageIds?.ToArray(), filter.OwnerIds?.ToArray(), filter.IncomeTypeIds?.ToArray());

    [HttpPost("garages/query/export/pdf")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IActionResult> ExportGarageReportQueryPdf(
        [FromBody] GarageReportFilterRequest filter, CancellationToken cancellationToken) =>
        ExportGarageReportPdf(filter.MonthFrom, filter.MonthTo, filter.Search, filter.GroupAccruals,
            cancellationToken, filter.SortBy, filter.SortDirection,
            filter.GarageIds?.ToArray(), filter.OwnerIds?.ToArray(), filter.IncomeTypeIds?.ToArray());

    [HttpPost("consolidated/export/xlsx")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportConsolidatedReportXlsx(
        [FromQuery] DateOnly? monthFrom,
        [FromQuery] DateOnly? monthTo,
        [FromQuery] string? search,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null)
    {
        var result = await reportService.ExportConsolidatedReportXlsxAsync(new ConsolidatedReportRequest(monthFrom, monthTo, search, ActorUserId: GetActorUserId(), SortBy: sortBy, SortDirection: sortDirection), cancellationToken);
        return result.Succeeded
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpPost("consolidated/export/pdf")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportConsolidatedReportPdf(
        [FromQuery] DateOnly? monthFrom,
        [FromQuery] DateOnly? monthTo,
        [FromQuery] string? search,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null)
    {
        var result = await reportService.ExportConsolidatedReportPdfAsync(new ConsolidatedReportRequest(monthFrom, monthTo, search, ActorUserId: GetActorUserId(), SortBy: sortBy, SortDirection: sortDirection), cancellationToken);
        return result.Succeeded
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpGet("income")]
    [ProducesResponseType<IncomeReportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IncomeReportDto>> GetIncomeReport(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? search,
        [FromQuery] Guid[]? garageIds,
        [FromQuery] Guid[]? ownerIds,
        [FromQuery] Guid[]? incomeTypeIds,
        [FromQuery] string? rowMode,
        [FromQuery] int? limit,
        [FromQuery] int? offset,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] bool groupPayments = false)
    {
        var result = await reportService.GetIncomeReportAsync(
            new IncomeReportRequest(
                dateFrom,
                dateTo,
                search,
                garageIds ?? [],
                ownerIds ?? [],
                incomeTypeIds ?? [],
                rowMode,
                limit,
                offset,
                GetActorUserId(),
                sortBy,
                sortDirection,
                groupPayments),
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpPost("income/export/xlsx")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportIncomeReportXlsx(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? search,
        [FromQuery] Guid[]? garageIds,
        [FromQuery] Guid[]? ownerIds,
        [FromQuery] Guid[]? incomeTypeIds,
        [FromQuery] string? rowMode,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] bool groupPayments = false)
    {
        var result = await reportService.ExportIncomeReportXlsxAsync(
            new IncomeReportRequest(
                dateFrom,
                dateTo,
                search,
                garageIds ?? [],
                ownerIds ?? [],
                incomeTypeIds ?? [],
                rowMode,
                ActorUserId: GetActorUserId(),
                SortBy: sortBy,
                SortDirection: sortDirection,
                GroupPayments: groupPayments),
            cancellationToken);

        return result.Succeeded
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpPost("income/export/pdf")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportIncomeReportPdf(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? search,
        [FromQuery] Guid[]? garageIds,
        [FromQuery] Guid[]? ownerIds,
        [FromQuery] Guid[]? incomeTypeIds,
        [FromQuery] string? rowMode,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] bool groupPayments = false)
    {
        var result = await reportService.ExportIncomeReportPdfAsync(
            new IncomeReportRequest(
                dateFrom,
                dateTo,
                search,
                garageIds ?? [],
                ownerIds ?? [],
                incomeTypeIds ?? [],
                rowMode,
                ActorUserId: GetActorUserId(),
                SortBy: sortBy,
                SortDirection: sortDirection,
                GroupPayments: groupPayments),
            cancellationToken);

        return result.Succeeded
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpGet("expense")]
    [ProducesResponseType<ExpenseReportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ExpenseReportDto>> GetExpenseReport(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? search,
        [FromQuery] Guid[]? supplierIds,
        [FromQuery] Guid[]? expenseTypeIds,
        [FromQuery] string? rowMode,
        [FromQuery] int? limit,
        [FromQuery] int? offset,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] Guid[]? staffMemberIds = null)
    {
        var result = await reportService.GetExpenseReportAsync(
            new ExpenseReportRequest(
                dateFrom,
                dateTo,
                search,
                supplierIds ?? [],
                expenseTypeIds ?? [],
                rowMode,
                limit,
                offset,
                GetActorUserId(),
                sortBy,
                sortDirection,
                staffMemberIds ?? []),
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpGet("fund-changes")]
    [ProducesResponseType<FundChangeReportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FundChangeReportDto>> GetFundChangeReport(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? search,
        [FromQuery] int? limit,
        [FromQuery] int? offset,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] Guid[]? fundIds = null,
        [FromQuery] bool manualOnly = false)
    {
        var result = await reportService.GetFundChangeReportAsync(
            new FundChangeReportRequest(dateFrom, dateTo, search, limit, offset, GetActorUserId(), sortBy, sortDirection, fundIds, manualOnly),
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpPost("fund-changes/export/xlsx")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportFundChangeReportXlsx(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? search,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] Guid[]? fundIds = null,
        [FromQuery] bool manualOnly = false)
    {
        var result = await reportService.ExportFundChangeReportXlsxAsync(
            new FundChangeReportRequest(dateFrom, dateTo, search, ActorUserId: GetActorUserId(), SortBy: sortBy, SortDirection: sortDirection, FundIds: fundIds, ManualOnly: manualOnly),
            cancellationToken);

        return result.Succeeded
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpPost("fund-changes/export/pdf")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportFundChangeReportPdf(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? search,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] Guid[]? fundIds = null,
        [FromQuery] bool manualOnly = false)
    {
        var result = await reportService.ExportFundChangeReportPdfAsync(
            new FundChangeReportRequest(dateFrom, dateTo, search, ActorUserId: GetActorUserId(), SortBy: sortBy, SortDirection: sortDirection, FundIds: fundIds, ManualOnly: manualOnly),
            cancellationToken);

        return result.Succeeded
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpGet("cash-payments")]
    [ProducesResponseType<CashPaymentReportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CashPaymentReportDto>> GetCashPaymentReport(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? search,
        [FromQuery] int? limit,
        [FromQuery] int? offset,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null)
    {
        var result = await reportService.GetCashPaymentReportAsync(
            new CashPaymentReportRequest(dateFrom, dateTo, search, limit, offset, GetActorUserId(), sortBy, sortDirection),
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpPost("cash-payments/export/xlsx")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportCashPaymentReportXlsx(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? search,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null)
    {
        var result = await reportService.ExportCashPaymentReportXlsxAsync(
            new CashPaymentReportRequest(dateFrom, dateTo, search, ActorUserId: GetActorUserId(), SortBy: sortBy, SortDirection: sortDirection),
            cancellationToken);

        return result.Succeeded
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpPost("cash-payments/export/pdf")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportCashPaymentReportPdf(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? search,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null)
    {
        var result = await reportService.ExportCashPaymentReportPdfAsync(
            new CashPaymentReportRequest(dateFrom, dateTo, search, ActorUserId: GetActorUserId(), SortBy: sortBy, SortDirection: sortDirection),
            cancellationToken);

        return result.Succeeded
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpGet("bank-deposits")]
    [ProducesResponseType<BankDepositReportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BankDepositReportDto>> GetBankDepositReport(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? search,
        [FromQuery] int? limit,
        [FromQuery] int? offset,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null)
    {
        var result = await reportService.GetBankDepositReportAsync(
            new BankDepositReportRequest(dateFrom, dateTo, search, limit, offset, GetActorUserId(), sortBy, sortDirection),
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpPost("bank-deposits/export/xlsx")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportBankDepositReportXlsx(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? search,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null)
    {
        var result = await reportService.ExportBankDepositReportXlsxAsync(
            new BankDepositReportRequest(dateFrom, dateTo, search, ActorUserId: GetActorUserId(), SortBy: sortBy, SortDirection: sortDirection),
            cancellationToken);

        return result.Succeeded
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpPost("bank-deposits/export/pdf")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportBankDepositReportPdf(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? search,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null)
    {
        var result = await reportService.ExportBankDepositReportPdfAsync(
            new BankDepositReportRequest(dateFrom, dateTo, search, ActorUserId: GetActorUserId(), SortBy: sortBy, SortDirection: sortDirection),
            cancellationToken);

        return result.Succeeded
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpGet("fees")]
    [ProducesResponseType<FeeReportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FeeReportDto>> GetFeeReport(
        [FromQuery] string? variation,
        [FromQuery] int? limit,
        CancellationToken cancellationToken,
        [FromQuery] int? offset = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] Guid[]? feeEntryIds = null)
    {
        var result = await reportService.GetFeeReportAsync(
            new FeeReportRequest(variation, limit, GetActorUserId(), offset, sortBy, sortDirection, feeEntryIds),
            cancellationToken);

        return result.Succeeded
            ? Ok(result.Value)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpPost("fees/export/xlsx")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportFeeReportXlsx(
        [FromQuery] string? variation,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] Guid[]? feeEntryIds = null)
    {
        var result = await reportService.ExportFeeReportXlsxAsync(
            new FeeReportRequest(variation, ActorUserId: GetActorUserId(), SortBy: sortBy, SortDirection: sortDirection, FeeEntryIds: feeEntryIds),
            cancellationToken);

        return result.Succeeded
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpPost("fees/export/pdf")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportFeeReportPdf(
        [FromQuery] string? variation,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] Guid[]? feeEntryIds = null)
    {
        var result = await reportService.ExportFeeReportPdfAsync(
            new FeeReportRequest(variation, ActorUserId: GetActorUserId(), SortBy: sortBy, SortDirection: sortDirection, FeeEntryIds: feeEntryIds),
            cancellationToken);

        return result.Succeeded
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpPost("expense/export/xlsx")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportExpenseReportXlsx(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? search,
        [FromQuery] Guid[]? supplierIds,
        [FromQuery] Guid[]? expenseTypeIds,
        [FromQuery] string? rowMode,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] Guid[]? staffMemberIds = null)
    {
        var result = await reportService.ExportExpenseReportXlsxAsync(
            new ExpenseReportRequest(
                dateFrom,
                dateTo,
                search,
                supplierIds ?? [],
                expenseTypeIds ?? [],
                rowMode,
                ActorUserId: GetActorUserId(),
                SortBy: sortBy,
                SortDirection: sortDirection,
                StaffMemberIds: staffMemberIds ?? []),
            cancellationToken);

        return result.Succeeded
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    [HttpPost("expense/export/pdf")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportExpenseReportPdf(
        [FromQuery] DateOnly? dateFrom,
        [FromQuery] DateOnly? dateTo,
        [FromQuery] string? search,
        [FromQuery] Guid[]? supplierIds,
        [FromQuery] Guid[]? expenseTypeIds,
        [FromQuery] string? rowMode,
        CancellationToken cancellationToken,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] Guid[]? staffMemberIds = null)
    {
        var result = await reportService.ExportExpenseReportPdfAsync(
            new ExpenseReportRequest(
                dateFrom,
                dateTo,
                search,
                supplierIds ?? [],
                expenseTypeIds ?? [],
                rowMode,
                ActorUserId: GetActorUserId(),
                SortBy: sortBy,
                SortDirection: sortDirection,
                StaffMemberIds: staffMemberIds ?? []),
            cancellationToken);

        return result.Succeeded
            ? File(result.Value!.Content, result.Value.ContentType, result.Value.FileName)
            : BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest));
    }

    private Guid? GetActorUserId()
    {
        var principal = HttpContext?.User;
        return principal is not null && Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : null;
    }
}
