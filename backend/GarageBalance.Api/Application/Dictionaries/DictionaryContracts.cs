using System.ComponentModel.DataAnnotations;
using GarageBalance.Api.Application.Finance;
using GarageBalance.Api.Application.Settings;

namespace GarageBalance.Api.Application.Dictionaries;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Offset, int Limit);

public sealed record OwnerDto(
    Guid Id,
    string LastName,
    string FirstName,
    string? MiddleName,
    string FullName,
    string? Phone,
    string? Address,
    string? MeterNotes,
    bool IsArchived)
{
    public IReadOnlyList<string> GarageNumbers { get; init; } = [];
    public IReadOnlyList<string> Phones { get; init; } = [];
}

public sealed record UpsertOwnerRequest(
    [Required, MaxLength(120)] string LastName,
    [Required, MaxLength(120)] string FirstName,
    [MaxLength(120)] string? MiddleName,
    [MaxLength(80)] string? Phone,
    [MaxLength(500)] string? Address,
    [MaxLength(1000)] string? MeterNotes)
{
    [MaxLength(10)]
    public IReadOnlyList<string>? Phones { get; init; }
}

public sealed record ArchiveDictionaryEntryRequest(
    [ActionComment, MaxLength(1000)] string Reason);

public sealed record GarageDto(
    Guid Id,
    string Number,
    int PeopleCount,
    int FloorCount,
    Guid? OwnerId,
    string? OwnerName,
    decimal StartingBalance,
    decimal? InitialWaterMeterValue,
    decimal? InitialElectricityMeterValue,
    string? Comment,
    bool IsArchived,
    decimal Balance = 0,
    decimal OverdueDebt = 0,
    string? OwnerPhone = null,
    Guid Version = default,
    decimal StartingOverdueDebt = 0,
    DateOnly? AccountingStartMonth = null);

public sealed record UpsertGarageRequest(
    [Required, MaxLength(80)] string Number,
    [Range(0, 1000)] int PeopleCount,
    [Range(0, 100)] int FloorCount,
    Guid? OwnerId,
    decimal StartingBalance,
    [Range(0, 999999999)] decimal? InitialWaterMeterValue,
    [Range(0, 999999999)] decimal? InitialElectricityMeterValue,
    [MaxLength(1000)] string? Comment,
    Guid? Version = null,
    [Range(0, 999999999)] decimal? StartingOverdueDebt = null,
    [MaxLength(50)] IReadOnlyList<UpsertGarageMeterStartValueRequest>? MeterStartValues = null,
    DateOnly? AccountingStartMonth = null,
    [MaxLength(1000)] string? AccountingStartReason = null);

public sealed record InitialGarageAnnualPaymentRequest(
    Guid IncomeTypeId,
    [Range(0.01, 999999999)] decimal Amount);

public sealed record CreateGarageWithAnnualPaymentsRequest(
    [Required] UpsertGarageRequest Garage,
    [Range(2000, 9999)] int AccountingYear,
    [Required, MinLength(1), MaxLength(50)] IReadOnlyList<InitialGarageAnnualPaymentRequest> AnnualPayments);

public sealed record UpdateGarageWithAnnualPaymentsRequest(
    [Required] UpsertGarageRequest Garage,
    [Range(2000, 9999)] int AccountingYear,
    [Required, MinLength(1), MaxLength(50)] IReadOnlyList<InitialGarageAnnualPaymentRequest> AnnualPayments);

public sealed record SupplierGroupDto(Guid Id, string Name, bool IsSystem, bool IsArchived);

public sealed record UpsertSupplierGroupRequest([Required, MaxLength(200)] string Name);

public sealed record SupplierDto(
    Guid Id,
    string Name,
    Guid GroupId,
    string GroupName,
    string? Inn,
    string? LegalAddress,
    string? ContactPerson,
    string? Phone,
    string? Email,
    decimal StartingBalance,
    string? Comment,
    bool IsArchived,
    decimal Debt = 0,
    Guid? SupplierServiceId = null,
    string? SupplierServiceName = null,
    Guid Version = default,
    Guid? ExpenseTypeId = null,
    string? ExpenseTypeName = null,
    Guid? ExpenseFundId = null,
    string? ExpenseFundName = null,
    decimal? ExpenseFundBalance = null,
    decimal StartingDebt = 0);

public sealed record UpsertSupplierRequest(
    [Required, MaxLength(240)] string Name,
    Guid GroupId,
    [MaxLength(20)] string? Inn,
    [MaxLength(500)] string? LegalAddress,
    [MaxLength(200)] string? ContactPerson,
    [MaxLength(80)] string? Phone,
    [EmailAddress, MaxLength(320)] string? Email,
    decimal StartingBalance,
    [MaxLength(1000)] string? Comment,
    Guid? SupplierServiceId = null,
    Guid? Version = null,
    Guid? ExpenseTypeId = null,
    Guid? ExpenseFundId = null,
    [Range(0, 999999999)] decimal? StartingDebt = null,
    [MaxLength(20)] IReadOnlyList<SupplierServiceAssignmentRequest>? AdditionalServices = null);

public sealed record SupplierServiceAssignmentRequest(Guid SupplierServiceId, Guid ExpenseFundId);

public sealed record SupplierServiceAssignmentDto(
    Guid SupplierServiceId, string ServiceName, Guid ExpenseTypeId, Guid ExpenseFundId, string FundName,
    decimal FundBalance, bool IsActive);

public sealed record CreateOpeningBalanceAdjustmentRequest(
    DateOnly EffectiveDate,
    [Range(-999999999, 999999999)] decimal NewAmount,
    [ActionComment, MaxLength(1000)] string Reason,
    [Range(0, 999999999)] decimal? NewOverdueDebt = null);

public sealed record OpeningBalanceAdjustmentDto(
    Guid Id,
    string TargetKind,
    Guid TargetId,
    DateOnly EffectiveDate,
    decimal PreviousAmount,
    decimal NewAmount,
    string Reason,
    Guid? CreatedByUserId,
    DateTimeOffset CreatedAtUtc,
    decimal? PreviousOverdueDebt = null,
    decimal? NewOverdueDebt = null);

public sealed record SupplierContactDto(
    Guid Id,
    Guid SupplierId,
    string SupplierName,
    string FullName,
    string? Position,
    string? Phone,
    string? Email,
    string Status,
    string? Comment,
    bool IsArchived);

public sealed record UpsertSupplierContactRequest(
    Guid SupplierId,
    [Required, MaxLength(200)] string FullName,
    [MaxLength(160)] string? Position,
    [MaxLength(80)] string? Phone,
    [EmailAddress, MaxLength(320)] string? Email,
    [Required, MaxLength(40)] string Status,
    [MaxLength(1000)] string? Comment);

public sealed record StaffDepartmentDto(Guid Id, string Name, bool IsArchived);

public sealed record StaffDepartmentSalaryFundDto(
    Guid DepartmentId,
    string DepartmentName,
    int StaffCount,
    decimal TotalRate);

public sealed record UpsertStaffDepartmentRequest([Required, MaxLength(200)] string Name);

public sealed record StaffMemberDto(
    Guid Id,
    string FullName,
    Guid DepartmentId,
    string DepartmentName,
    decimal Rate,
    bool IsArchived,
    DateOnly? EmploymentStartDate = null,
    DateOnly? EmploymentEndDate = null);

public sealed record UpsertStaffMemberRequest(
    [Required, MaxLength(200)] string FullName,
    Guid DepartmentId,
    [Range(0, 999999999)] decimal Rate,
    DateOnly? EmploymentStartDate = null,
    DateOnly? EmploymentEndDate = null,
    DateOnly? RateEffectiveFrom = null);

public sealed record AccountingTypeDto(
    Guid Id,
    string Name,
    string? Code,
    bool IsSystem,
    bool IsArchived,
    Guid? DestinationFundId = null,
    string? DestinationFundName = null);

public sealed record UpsertAccountingTypeRequest(
    [Required, MaxLength(200)] string Name,
    [MaxLength(80)] string? Code);

public sealed record MeasurementUnitDto(Guid Id, string Name, bool IsArchived);

public sealed record UpsertMeasurementUnitRequest([Required, MaxLength(40)] string Name);

public sealed record TariffDto(
    Guid Id,
    string Name,
    string CalculationBase,
    decimal Rate,
    DateOnly EffectiveFrom,
    string? Comment,
    bool IsArchived,
    decimal? ElectricityFirstThreshold = null,
    decimal? ElectricitySecondThreshold = null,
    string? ElectricityFirstTierName = null,
    string? ElectricitySecondTierName = null,
    string? ElectricityThirdTierName = null,
    decimal? ElectricityFirstRate = null,
    decimal? ElectricitySecondRate = null,
    decimal? ElectricityThirdRate = null,
    IReadOnlyList<ElectricityTariffTierDto>? ElectricityTiers = null,
    Guid Version = default);

public sealed record ElectricityTariffTierDto(
    Guid Id,
    string Name,
    decimal? UpperBound,
    decimal Rate,
    bool IsCustom);

public sealed record UpsertElectricityTariffTierRequest(
    Guid? Id,
    [Required, MaxLength(120)] string Name,
    [Range(0.0001, 999999999)] decimal? UpperBound,
    [Range(0.0001, 999999999)] decimal Rate);

public sealed record UpsertTariffRequest(
    [Required, MaxLength(200)] string Name,
    [Required, MaxLength(80)] string CalculationBase,
    [Range(0.0001, 999999999)] decimal Rate,
    DateOnly EffectiveFrom,
    [MaxLength(1000)] string? Comment,
    [Range(0.0001, 999999999)] decimal? ElectricityFirstThreshold = null,
    [Range(0.0001, 999999999)] decimal? ElectricitySecondThreshold = null,
    [MaxLength(120)] string? ElectricityFirstTierName = null,
    [MaxLength(120)] string? ElectricitySecondTierName = null,
    [MaxLength(120)] string? ElectricityThirdTierName = null,
    [Range(0.0001, 999999999)] decimal? ElectricityFirstRate = null,
    [Range(0.0001, 999999999)] decimal? ElectricitySecondRate = null,
    [Range(0.0001, 999999999)] decimal? ElectricityThirdRate = null,
    IReadOnlyList<UpsertElectricityTariffTierRequest>? ElectricityTiers = null,
    [MaxLength(1000)] string? ElectricityTierChangeReason = null,
    Guid? Version = null);

public sealed record ChargeServiceSettingDto(
    Guid Id,
    string Name,
    bool IsRegular,
    int? PeriodicityMonths,
    int? AccrualStartMonth,
    int? PaymentDueDay,
    int? PaymentDueMonth,
    int OverdueGraceDays,
    Guid? IncomeTypeId,
    Guid? TariffId,
    bool IsMetered,
    bool HasTieredTariff,
    string? UnitName,
    bool IsArchived,
    string? TariffCalculationBase = null,
    Guid Version = default,
    string? MeterKind = null,
    bool AppliesToSelectedGarages = false,
    IReadOnlyList<Guid>? GarageIds = null);

public sealed record UpsertChargeServiceSettingRequest(
    [Required, MaxLength(200)] string Name,
    bool IsRegular,
    [Range(1, 120)] int? PeriodicityMonths,
    [Range(1, 12)] int? AccrualStartMonth,
    [Range(1, 31)] int? PaymentDueDay,
    [Range(1, 12)] int? PaymentDueMonth,
    [Range(0, 366)] int OverdueGraceDays,
    bool IsMetered,
    bool HasTieredTariff,
    [MaxLength(40)] string? UnitName,
    Guid? IncomeTypeId = null,
    Guid? TariffId = null,
    Guid? Version = null,
    bool AppliesToSelectedGarages = false,
    IReadOnlyList<Guid>? GarageIds = null);

public sealed record CreateChargeServiceWithTariffRequest(
    [Required] UpsertChargeServiceSettingRequest Service,
    [Range(0.0001, 999999999)] decimal Rate,
    DateOnly EffectiveFrom,
    Guid? IncomeFundId = null,
    [MaxLength(40)] string? TariffMode = null,
    IReadOnlyList<UpsertElectricityTariffTierRequest>? ElectricityTiers = null,
    [MaxLength(80)] string? CalculationBase = null);

public sealed record CreatedChargeServiceWithTariffDto(
    ChargeServiceSettingDto Service,
    TariffDto Tariff);

public sealed record UpdateChargeServiceWithTariffRequest(
    [Required] UpsertChargeServiceSettingRequest Service,
    [Range(0.0001, 999999999)] decimal Rate,
    [MaxLength(40)] string? TariffMode = null,
    DateOnly? EffectiveFrom = null,
    IReadOnlyList<UpsertElectricityTariffTierRequest>? ElectricityTiers = null,
    [MaxLength(1000)] string? ChangeReason = null,
    [MaxLength(80)] string? CalculationBase = null,
    Guid? TariffVersion = null,
    Guid? IncomeFundId = null);

public sealed record UpdatedChargeServiceWithTariffDto(
    ChargeServiceSettingDto Service,
    TariffDto Tariff);

public sealed record ChargeServiceTariffPeriodDto(
    Guid TariffId,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    decimal Rate,
    Guid TariffVersion,
    IReadOnlyList<ElectricityTariffTierDto>? ElectricityTiers = null);

public sealed record UpsertChargeServiceTariffPeriodRequest(
    Guid? TariffId,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    [Range(0.0001, 999999999)] decimal Rate,
    Guid? TariffVersion = null,
    [MaxLength(20)] IReadOnlyList<UpsertElectricityTariffTierRequest>? ElectricityTiers = null);

public sealed record UpsertChargeServiceTariffScheduleRequest(
    [Required, MinLength(1), MaxLength(120)] IReadOnlyList<UpsertChargeServiceTariffPeriodRequest> Periods,
    bool AllowGaps,
    [MaxLength(1000)] string? ChangeReason,
    Guid ServiceVersion,
    UpsertChargeServiceSettingRequest? Service = null,
    Guid? IncomeFundId = null);

public sealed record UpdatedChargeServiceTariffScheduleDto(
    ChargeServiceSettingDto Service,
    TariffDto Tariff,
    IReadOnlyList<ChargeServiceTariffPeriodDto> Periods);

public sealed record IrregularPaymentDto(
    Guid Id,
    string Name,
    decimal Amount,
    bool IsActive,
    bool IsArchived,
    bool IsUsed);

public sealed record UpsertIrregularPaymentRequest(
    [Required, MaxLength(200)] string Name,
    [Range(0, 999999999)] decimal Amount,
    bool IsActive = true);

public sealed record UpdateIrregularPaymentStatusRequest(
    bool IsActive,
    [ActionComment, MaxLength(1000)] string? Reason);

public sealed record FeeCampaignDto(
    Guid Id,
    string Name,
    Guid IncomeTypeId,
    string IncomeTypeName,
    string? Goal,
    decimal ContributionAmount,
    decimal TargetAmount,
    DateOnly StartsOn,
    DateOnly? EndsOn,
    bool AppliesToAllGarages,
    IReadOnlyList<Guid> ParticipantGarageIds,
    int OverdueGraceDays,
    bool IsArchived,
    DateTimeOffset? ClosedAtUtc = null,
    bool IsClosedEarly = false,
    string? ClosureComment = null,
    decimal CollectedAmount = 0m,
    Guid? DestinationFundId = null,
    string? DestinationFundName = null);

public sealed record CloseFeeCampaignRequest(
    [MaxLength(1000)] string? Comment,
    Guid? Version = null);

public static class FeeCampaignAmountCalculationModes
{
    public const string Contribution = "contribution";
    public const string Target = "target";
}

public sealed record UpsertFeeCampaignRequest(
    [Required, MaxLength(200)] string Name,
    Guid IncomeTypeId,
    [MaxLength(500)] string? Goal,
    [Range(0, 999999999)] decimal ContributionAmount,
    decimal TargetAmount,
    DateOnly StartsOn,
    DateOnly? EndsOn,
    bool AppliesToAllGarages,
    [Range(0, 366)] int OverdueGraceDays,
    IReadOnlyList<Guid>? ParticipantGarageIds = null,
    string? AmountCalculationMode = null);
