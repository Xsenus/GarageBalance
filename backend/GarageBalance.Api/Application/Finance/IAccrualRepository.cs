using GarageBalance.Api.Domain.Finance;

namespace GarageBalance.Api.Application.Finance;

internal static class RegularAccrualRecalculationAuditActions
{
    public const string CanceledWithoutTariff = "finance.regular_accrual_canceled_without_tariff";
    public const string SafelyRecalculated = "finance.regular_accrual_safely_recalculated";
    public const string ManuallyCanceled = "finance.accrual_canceled";
    public const string ManuallyRestored = "finance.accrual_restored";
}

public interface IAccrualRepository
{
    Task<IReadOnlyList<Accrual>> GetListAsync(
        DateOnly? monthFrom,
        DateOnly? monthTo,
        string? normalizedSearch,
        int limit,
        CancellationToken cancellationToken);

    Task<AccrualPageData> GetPageAsync(
        DateOnly? monthFrom,
        DateOnly? monthTo,
        string? normalizedSearch,
        int offset,
        int limit,
        CancellationToken cancellationToken,
        bool includeCanceled = false,
        Guid? garageId = null,
        Guid? incomeTypeId = null,
        Guid? irregularPaymentId = null,
        Guid? feeCampaignId = null,
        Guid? accrualId = null);

    Task<AccrualPageData> GetDueDateReviewPageAsync(int offset, int limit, CancellationToken cancellationToken);

    Task<decimal> GetTotalBeforeMonthAsync(Guid garageId, DateOnly accountingMonth, CancellationToken cancellationToken);
    Task<IReadOnlyList<OverdueAccrualDebtData>> GetOverdueDebtDetailsAsync(Guid garageId, DateOnly asOfDate, CancellationToken cancellationToken);
    Task<IReadOnlyList<OutstandingAccrualDebtData>> GetOutstandingDebtDetailsAsync(
        Guid garageId,
        DateOnly accountingMonthThrough,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<AccrualBucketData>> GetMonthlyBucketsAsync(Guid garageId, DateOnly? monthFrom, DateOnly monthTo, CancellationToken cancellationToken);
    Task<Accrual?> FindForUpdateAsync(Guid id, CancellationToken cancellationToken);
    Task<Guid?> GetGarageIdAsync(Guid id, CancellationToken cancellationToken);
    Task<Guid?> GetFeeCampaignIdAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<RegularAccrualCancellation>> GetManualRegularCancellationsAsync(
        Guid? garageId,
        Guid? incomeTypeId,
        DateOnly monthFrom,
        DateOnly monthTo,
        CancellationToken cancellationToken);
    Task<Accrual?> FindActiveForUpdateAsync(Guid garageId, Guid incomeTypeId, DateOnly accountingMonth, string source, CancellationToken cancellationToken);
    Task<IReadOnlyList<Accrual>> GetActiveRegularForGarageForUpdateAsync(
        Guid garageId,
        DateOnly monthFrom,
        DateOnly monthTo,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<Accrual>> GetActiveRegularForRecalculationAsync(
        Guid incomeTypeId,
        DateOnly accountingMonth,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<DateOnly>> GetActiveRegularMonthsForRecalculationAsync(
        Guid incomeTypeId,
        DateOnly monthFrom,
        CancellationToken cancellationToken);
    Task<IReadOnlySet<Guid>> GetActiveRegularIncomeTypeIdsAsync(
        Guid garageId,
        DateOnly monthFrom,
        DateOnly monthTo,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<Accrual>> GetActiveMeteredForUpdateAsync(
        Guid garageId,
        DateOnly accountingMonth,
        string meterKind,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<Accrual>> GetActiveMeteredFromForUpdateAsync(
        Guid garageId,
        DateOnly accountingMonth,
        string meterKind,
        CancellationToken cancellationToken);
    Task<int> CountActiveForGenerationAsync(Guid incomeTypeId, DateOnly accountingMonth, string source, CancellationToken cancellationToken);
    Task<IReadOnlySet<Guid>> GetActiveGarageIdsAsync(Guid incomeTypeId, DateOnly accountingMonth, string source, CancellationToken cancellationToken);
    Task<IReadOnlySet<Guid>> GetActiveFeeCampaignGarageIdsAsync(Guid feeCampaignId, CancellationToken cancellationToken);
    Task<IReadOnlySet<Guid>> GetFullyPaidFeeCampaignGarageIdsBeforeMonthAsync(Guid feeCampaignId, DateOnly accountingMonth, CancellationToken cancellationToken);
    Task<int> CountActiveAnnualRegularForGenerationAsync(Guid incomeTypeId, int accountingYear, CancellationToken cancellationToken);
    Task<IReadOnlySet<Guid>> GetActiveAnnualRegularGarageIdsAsync(Guid incomeTypeId, int accountingYear, CancellationToken cancellationToken);
    Task<RegularAccrualGenerationState> GetRegularGenerationStateAsync(
        Guid incomeTypeId, DateOnly accountingMonth, int? accountingYear, CancellationToken cancellationToken);
    Task<bool> ActiveDuplicateExistsAsync(Guid? ignoredId, Guid garageId, Guid incomeTypeId, DateOnly accountingMonth, int? accountingYear, string source, CancellationToken cancellationToken);
    Task<bool> ActiveIrregularDuplicateExistsAsync(Guid? ignoredId, Guid garageId, Guid irregularPaymentId, DateOnly accountingMonth, CancellationToken cancellationToken);
    Task<bool> ActiveFeeCampaignDuplicateExistsAsync(Guid? ignoredId, Guid garageId, Guid feeCampaignId, CancellationToken cancellationToken);
    Task<IrregularAccrualPaymentState?> GetIrregularPaymentStateAsync(
        Guid garageId,
        Guid irregularPaymentId,
        DateOnly accountingMonth,
        CancellationToken cancellationToken);
    Task<decimal> GetTotalThroughMonthAsync(Guid garageId, DateOnly accountingMonth, CancellationToken cancellationToken);
    void Add(Accrual accrual);
}

public sealed record AccrualPageData(IReadOnlyList<Accrual> Items, int TotalCount);
public sealed record RegularAccrualGenerationState(IReadOnlySet<Guid> ExistingGarageIds, IReadOnlySet<Guid> CanceledGarageIds);
public sealed record RegularAccrualCancellation(Guid GarageId, Guid IncomeTypeId, DateOnly AccountingMonth, int? AccountingYear);
public sealed record AccrualBucketData(DateOnly AccountingMonth, decimal Amount);
public sealed record OverdueAccrualDebtData(
    Guid AccrualId,
    Guid IncomeTypeId,
    string IncomeTypeName,
    DateOnly AccountingMonth,
    DateOnly DueDate,
    DateOnly OverdueFromDate,
    decimal Amount,
    decimal PaidAmount,
    decimal OutstandingAmount,
    string? ChargeName = null);
public sealed record OutstandingAccrualDebtData(
    Guid AccrualId,
    Guid IncomeTypeId,
    string IncomeTypeName,
    DateOnly AccountingMonth,
    DateOnly DueDate,
    decimal Amount,
    decimal PaidAmount,
    decimal OutstandingAmount,
    decimal ExcessPaidAmount,
    Guid? FeeCampaignId,
    Guid? IrregularPaymentId);
public sealed record IrregularAccrualPaymentState(
    bool IsAvailable,
    decimal Amount,
    decimal PaidAmount,
    decimal OutstandingAmount);
