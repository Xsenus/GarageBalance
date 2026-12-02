namespace GarageBalance.Api.Application.Finance;

public interface IFinanceService
{
    Task<IReadOnlyList<FinancialOperationDto>> GetOperationsAsync(FinancialOperationListRequest request, CancellationToken cancellationToken);

    Task<FinancePagedResult<FinancialOperationDto>> GetOperationsPageAsync(FinancialOperationListRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<AccrualDto>> GetAccrualsAsync(AccrualListRequest request, CancellationToken cancellationToken);

    Task<FinancePagedResult<AccrualDto>> GetAccrualsPageAsync(AccrualListRequest request, CancellationToken cancellationToken);

    Task<FinancePagedResult<AccrualDueDateReviewDto>> GetAccrualDueDateReviewPageAsync(int? offset, int? limit, CancellationToken cancellationToken);

    Task<IReadOnlyList<SupplierAccrualDto>> GetSupplierAccrualsAsync(SupplierAccrualListRequest request, CancellationToken cancellationToken);

    Task<FinancePagedResult<SupplierAccrualDto>> GetSupplierAccrualsPageAsync(SupplierAccrualListRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<MeterReadingDto>> GetMeterReadingsAsync(MeterReadingListRequest request, CancellationToken cancellationToken);

    Task<FinancePagedResult<MeterReadingDto>> GetMeterReadingsPageAsync(MeterReadingListRequest request, CancellationToken cancellationToken);

    Task<FinanceResult<MeterReadingYearPageDto>> GetMeterReadingYearPageAsync(MeterReadingYearRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<MissingMeterReadingDto>> GetMissingMeterReadingsAsync(MissingMeterReadingListRequest request, CancellationToken cancellationToken);

    Task<FinanceResult<GarageBalanceHistoryDto>> GetGarageBalanceHistoryAsync(Guid garageId, GarageBalanceHistoryRequest request, CancellationToken cancellationToken);

    Task<FinanceResult<GarageOverdueDebtDto>> GetGarageOverdueDebtAsync(Guid garageId, CancellationToken cancellationToken);
    Task<FinanceResult<GarageFullPaymentQuoteDto>> GetGarageFullPaymentQuoteAsync(Guid garageId, CancellationToken cancellationToken);

    Task<FinanceResult<GarageIncomeWorksheetDto>> GetGarageIncomeWorksheetAsync(Guid garageId, GarageIncomeWorksheetRequest request, CancellationToken cancellationToken);

    Task<FinanceResult<GarageIncomeWorksheetDto>> CalculateGarageIncomeWorksheetAsync(
        Guid garageId,
        GarageIncomeWorksheetRequest request,
        Guid? actorUserId,
        CancellationToken cancellationToken);

    Task<FinanceResult<GarageAnnualPaymentsDto>> GetGarageAnnualPaymentsAsync(
        Guid garageId,
        int year,
        CancellationToken cancellationToken);

    Task<FinanceResult<GarageAnnualPaymentsDto>> CalculateGarageAnnualPaymentsAsync(
        Guid garageId,
        int year,
        Guid? actorUserId,
        CancellationToken cancellationToken);

    Task<FinanceResult<GarageAnnualPaymentPreviewDto>> PreviewGarageAnnualPaymentsAsync(
        GarageAnnualPaymentPreviewRequest request,
        CancellationToken cancellationToken);

    Task<FinanceResult<ExpenseWorksheetDto>> GetExpenseWorksheetAsync(ExpenseWorksheetRequest request, CancellationToken cancellationToken);

    Task<FinanceResult<ExpenseWorksheetSupplierBreakdownDto>> GetExpenseWorksheetSupplierBreakdownAsync(
        ExpenseWorksheetSupplierBreakdownRequest request,
        CancellationToken cancellationToken);

    Task<FinanceResult<ExpenseWorksheetStaffBreakdownDto>> GetExpenseWorksheetStaffBreakdownAsync(
        ExpenseWorksheetStaffBreakdownRequest request,
        CancellationToken cancellationToken);

    Task<FinanceResult<SupplierOpeningBalanceDto>> GetSupplierOpeningBalanceAsync(Guid supplierId, SupplierOpeningBalanceRequest request, CancellationToken cancellationToken);

    Task<FinanceResult<FinancialReportPeriodDto>> GetFinancialReportPeriodAsync(FinancialReportPeriodRequest request, CancellationToken cancellationToken);

    Task<FinanceSummaryDto> GetSummaryAsync(FinancialOperationListRequest request, CancellationToken cancellationToken);

    Task<FinanceResult<IncomePaymentWarningDto>> GetIncomePaymentWarningAsync(IncomePaymentWarningRequest request, CancellationToken cancellationToken);

    Task<FinanceResult<FinancialOperationDto>> CreateIncomeAsync(CreateIncomeOperationRequest request, Guid? actorUserId, CancellationToken cancellationToken);
    Task<FinanceResult<FullGaragePaymentDto>> CreateFullGaragePaymentAsync(CreateFullGaragePaymentRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<FinancialOperationDto>> CreateGarageDebtPaymentAsync(CreateGarageDebtPaymentRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<FinancialOperationDto>> UpdateIncomeAsync(Guid operationId, CreateIncomeOperationRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<FinancialOperationDto>> CreateExpenseAsync(CreateExpenseOperationRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<decimal>> UpdateStaffSalaryAccrualAsync(Guid staffMemberId, UpdateStaffSalaryAccrualRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<FinancialOperationDto>> CreateStaffPaymentAsync(CreateStaffPaymentRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<FinancialOperationDto>> UpdateStaffPaymentAsync(Guid operationId, UpdateStaffPaymentRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<StaffSalaryAdjustmentDto>> CreateStaffSalaryAdjustmentAsync(CreateStaffSalaryAdjustmentRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<StaffSalaryAdjustmentDto>> UpdateStaffSalaryAdjustmentAsync(Guid adjustmentId, UpdateStaffSalaryAdjustmentRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<StaffSalaryAdjustmentDto>> CancelStaffSalaryAdjustmentAsync(Guid adjustmentId, CancelStaffSalaryAdjustmentRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<StaffSalaryAdjustmentDto>> RestoreStaffSalaryAdjustmentAsync(Guid adjustmentId, RestoreStaffSalaryAdjustmentRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<CashBankTransferDto>> CreateCashBankTransferAsync(CreateCashBankTransferRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<FinancialOperationDto>> UpdateExpenseAsync(Guid operationId, CreateExpenseOperationRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<FinancialOperationDto>> CancelOperationAsync(Guid operationId, CancelFinanceEntryRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<FinancialOperationDto>> RestoreOperationAsync(Guid operationId, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<AccrualDto>> CreateAccrualAsync(CreateAccrualRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<AccrualDto>> CreateIrregularAccrualAsync(CreateIrregularAccrualRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<AccrualDto>> CreateDebtTransferAsync(CreateDebtTransferRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<AccrualDto>> UpdateAccrualAsync(Guid accrualId, CreateAccrualRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<AccrualDto>> CancelAccrualAsync(Guid accrualId, CancelFinanceEntryRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<AccrualDto>> RestoreAccrualAsync(Guid accrualId, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<SupplierAccrualDto>> CreateSupplierAccrualAsync(CreateSupplierAccrualRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<SupplierAccrualDto>> UpdateSupplierAccrualAsync(Guid supplierAccrualId, CreateSupplierAccrualRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<SupplierAccrualDto>> CancelSupplierAccrualAsync(Guid supplierAccrualId, CancelFinanceEntryRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<SupplierAccrualDto>> RestoreSupplierAccrualAsync(Guid supplierAccrualId, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<RegularAccrualGenerationResultDto>> GenerateRegularAccrualsAsync(GenerateRegularAccrualsRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<RegularCatalogAccrualGenerationResultDto>> GenerateRegularCatalogAccrualsAsync(GenerateRegularCatalogAccrualsRequest request, Guid? actorUserId, CancellationToken cancellationToken);
    Task<FinanceResult<RegularAccrualRecalculationPreviewDto>> PreviewRegularAccrualRecalculationAsync(PreviewRegularAccrualRecalculationRequest request, CancellationToken cancellationToken);
    Task<FinanceResult<RegularAccrualRecalculationPreviewDto>> ApplyRegularAccrualRecalculationAsync(ApplyRegularAccrualRecalculationRequest request, Guid? actorUserId, CancellationToken cancellationToken);
    Task<RegularAccrualAutomationPreviewDto> PreviewRegularAccrualAutomationAsync(DateOnly businessDate, CancellationToken cancellationToken);

    Task<FinanceResult<FeeCampaignAccrualGenerationResultDto>> GenerateFeeCampaignAccrualsAsync(GenerateFeeCampaignAccrualsRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<ActiveFeeCampaignAccrualGenerationResultDto>> GenerateActiveFeeCampaignAccrualsAsync(GenerateActiveFeeCampaignAccrualsRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<SupplierGroupSalaryAccrualGenerationResultDto>> GenerateSupplierGroupSalaryAccrualsAsync(GenerateSupplierGroupSalaryAccrualsRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<MeterReadingDto>> CreateMeterReadingAsync(CreateMeterReadingRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<MeterReadingDto>> SavePaymentFormMeterReadingAsync(SavePaymentFormMeterReadingRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<MeterReadingDto>> UpdateMeterReadingAsync(Guid meterReadingId, CreateMeterReadingRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<MeterReadingDto>> CorrectHistoricalMeterReadingAsync(Guid meterReadingId, CorrectHistoricalMeterReadingRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<MeterReadingDto>> CancelMeterReadingAsync(Guid meterReadingId, CancelFinanceEntryRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<MeterReadingDto>> RestoreMeterReadingAsync(Guid meterReadingId, Guid? actorUserId, CancellationToken cancellationToken);

    Task<IReadOnlyList<MeterDeviceDto>> GetMeterDevicesAsync(Guid garageId, string meterKind, CancellationToken cancellationToken);
    Task<FinancePagedResult<MeterDeviceDto>> GetMeterDeviceHistoryAsync(Guid garageId, string? meterKind, int offset, int limit, CancellationToken cancellationToken);
    Task<FinanceResult<MeterDeviceReplacementDetailsDto>> GetMeterDeviceReplacementAsync(Guid deviceId, CancellationToken cancellationToken);
    Task<FinanceResult<MeterDeviceReplacementDetailsDto>> UpdateMeterDeviceReplacementAsync(Guid deviceId, UpdateMeterDeviceReplacementRequest request, Guid? actorUserId, CancellationToken cancellationToken);
    Task<FinanceResult<MeterDeviceReplacementCancellationDto>> CancelMeterDeviceReplacementAsync(Guid deviceId, CancelMeterDeviceReplacementRequest request, Guid? actorUserId, CancellationToken cancellationToken);

    Task<FinanceResult<MeterDeviceReplacementDto>> ReplaceMeterDeviceAsync(ReplaceMeterDeviceRequest request, Guid? actorUserId, CancellationToken cancellationToken);
}
