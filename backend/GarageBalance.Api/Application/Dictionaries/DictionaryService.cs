using System.Globalization;
using System.Text.Json;
using GarageBalance.Api.Application.Audit;
using GarageBalance.Api.Application.Common;
using GarageBalance.Api.Application.Finance;
using GarageBalance.Api.Application.Funds;
using GarageBalance.Api.Application.Settings;
using GarageBalance.Api.Domain.Dictionaries;
using GarageBalance.Api.Domain.Finance;

namespace GarageBalance.Api.Application.Dictionaries;

public sealed class DictionaryService(
    IOwnerRepository ownerRepository,
    IGarageRepository garageRepository,
    ISupplierGroupRepository supplierGroupRepository,
    ISupplierRepository supplierRepository,
    ISupplierServiceRepository supplierServiceRepository,
    ISupplierContactRepository supplierContactRepository,
    IStaffDepartmentRepository staffDepartmentRepository,
    IStaffMemberRepository staffMemberRepository,
    IIncomeTypeRepository incomeTypeRepository,
    IExpenseTypeRepository expenseTypeRepository,
    IMeasurementUnitRepository measurementUnitRepository,
    ITariffRepository tariffRepository,
    IIrregularPaymentRepository irregularPaymentRepository,
    IChargeServiceSettingRepository chargeServiceSettingRepository,
    IFeeCampaignRepository feeCampaignRepository,
    IFundRepository fundRepository,
    IOpeningBalanceAdjustmentRepository openingBalanceAdjustmentRepository,
    IAccrualPaymentAllocationRepository accrualPaymentAllocationRepository,
    ITariffAccrualRecalculationService tariffAccrualRecalculationService,
    IGarageMeterBaselineService garageMeterBaselineService,
    IGarageAccountingStartService garageAccountingStartService,
    IApplicationUnitOfWork unitOfWork,
    IAuditEventWriter auditEventWriter,
    IBusinessDateProvider businessDateProvider) : IDictionaryService
{
    private static readonly JsonSerializerOptions PersistedJsonOptions = new(JsonSerializerDefaults.Web);
    private const string ServiceIncomeTypeCodePrefix = "service_";
    private const string SupplierServiceExpenseTypeCodePrefix = "supplier_service_";
    private static readonly DateOnly OpenTariffScheduleStart = new(1900, 1, 1);
    private static readonly IReadOnlyDictionary<string, string> DictionaryFieldLabels = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["lastName"] = "Фамилия",
        ["firstName"] = "Имя",
        ["middleName"] = "Отчество",
        ["phone"] = "Телефон",
        ["address"] = "Адрес",
        ["meterNotes"] = "Счетчики",
        ["number"] = "Номер",
        ["accountingMonth"] = "Учитывать с",
        ["initialMeterReadingMonth"] = "Месяц стартовых показаний",
        ["peopleCount"] = "Количество людей",
        ["peopleCountEffectiveFrom"] = "Число людей действует с",
        ["floorCount"] = "Количество этажей",
        ["owner"] = "Владелец",
        ["startingBalance"] = "Стартовый баланс",
        ["startingOverdueDebt"] = "Начальная просрочка",
        ["initialWaterMeterValue"] = "Стартовое показание воды",
        ["initialElectricityMeterValue"] = "Стартовое показание электроэнергии",
        ["comment"] = "Комментарий",
        ["name"] = "Наименование",
        ["group"] = "Группа",
        ["service"] = "Услуга",
        ["expenseFund"] = "Фонд расходования",
        ["inn"] = "ИНН",
        ["legalAddress"] = "Юр. адрес",
        ["contactPerson"] = "Контактное лицо",
        ["email"] = "Почта",
        ["fullName"] = "ФИО",
        ["position"] = "Должность",
        ["status"] = "Статус",
        ["department"] = "Отдел",
        ["employmentStartDate"] = "Дата принятия",
        ["employmentEndDate"] = "Дата увольнения",
        ["code"] = "Код",
        ["calculationBase"] = "База расчета",
        ["rate"] = "Ставка",
        ["effectiveFrom"] = "Дата начала",
        ["electricityFirstThreshold"] = "Порог 1",
        ["electricitySecondThreshold"] = "Порог 2",
        ["electricityFirstTierName"] = "Наименование порога 1",
        ["electricitySecondTierName"] = "Наименование порога 2",
        ["electricityThirdTierName"] = "Наименование порога 3",
        ["electricityFirstRate"] = "Цена за ед. порога 1",
        ["electricitySecondRate"] = "Цена за ед. порога 2",
        ["electricityThirdRate"] = "Цена сверх порога 2",
        ["electricityTiers"] = "Ступени тарифа электроэнергии",
        ["isRegular"] = "Регулярные платежи",
        ["appliesToSelectedGarages"] = "Только выбранные гаражи",
        ["garageIds"] = "Гаражи тарифа",
        ["periodicityMonths"] = "Периодичность",
        ["accrualStartMonth"] = "Учитывать платеж с",
        ["paymentDueDay"] = "День оплаты",
        ["paymentDueMonth"] = "Месяц оплаты",
        ["overdueGraceDays"] = "Перенос долга в просроченный",
        ["isMetered"] = "По счетчику",
        ["hasTieredTariff"] = "Пороговая тарификация",
        ["incomeTypeId"] = "Вид поступления",
        ["tariffId"] = "Тариф",
        ["unitName"] = "Единица измерения",
        ["amount"] = "Сумма",
        ["goal"] = "Цель",
        ["contributionAmount"] = "Сумма взноса",
        ["targetAmount"] = "Сумма сбора",
        ["startsOn"] = "Дата начала",
        ["endsOn"] = "Дата окончания",
        ["appliesToAllGarages"] = "Участники",
        ["isActive"] = "Статус"
    };

    public async Task<IReadOnlyList<OwnerDto>> GetOwnersAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var owners = await ownerRepository.GetListAsync(normalizedSearch, includeArchived, NormalizeListLimit(limit), cancellationToken);
        return owners.Select(ToOwnerDto).ToList();
    }

    public async Task<PagedResult<OwnerDto>> GetOwnersPageAsync(string? search, int? offset, int? limit, CancellationToken cancellationToken, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var normalizedOffset = NormalizeListOffset(offset);
        var normalizedLimit = NormalizeListLimit(limit);
        var page = await ownerRepository.GetPageAsync(normalizedSearch, includeArchived, normalizedOffset, normalizedLimit, cancellationToken);
        return new PagedResult<OwnerDto>(page.Items.Select(ToOwnerDto).ToList(), page.TotalCount, normalizedOffset, normalizedLimit);
    }

    public async Task<DictionaryResult<OwnerDto>> CreateOwnerAsync(UpsertOwnerRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (request.Phones is { Count: > 10 })
        {
            return OwnerPhoneLimitExceeded<OwnerDto>();
        }
        if (!TryNormalizeOwnerPhones(request, out var phones))
        {
            return InvalidPhone<OwnerDto>();
        }

        var owner = new Owner
        {
            LastName = request.LastName.Trim(),
            FirstName = request.FirstName.Trim(),
            MiddleName = NormalizeOptional(request.MiddleName),
            Phone = phones.FirstOrDefault(),
            Address = NormalizeOptional(request.Address),
            MeterNotes = NormalizeOptional(request.MeterNotes)
        };
        SyncOwnerAdditionalPhones(owner, phones.Skip(1));

        ownerRepository.Add(owner);
        AddAudit(actorUserId, "dictionary.owner_created", "owner", owner.Id, $"Создан владелец {owner.FullName}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<OwnerDto>.Success(ToOwnerDto(owner));
    }

    public async Task<DictionaryResult<OwnerDto>> UpdateOwnerAsync(Guid id, UpsertOwnerRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var owner = await ownerRepository.FindActiveAsync(id, cancellationToken);
        if (owner is null)
        {
            return DictionaryResult<OwnerDto>.Failure("owner_not_found", "Владелец не найден.");
        }

        var lastName = request.LastName.Trim();
        var firstName = request.FirstName.Trim();
        var middleName = NormalizeOptional(request.MiddleName);
        if (request.Phones is { Count: > 10 })
        {
            return OwnerPhoneLimitExceeded<OwnerDto>();
        }
        if (!TryNormalizeOwnerPhones(request, out var phones))
        {
            return InvalidPhone<OwnerDto>();
        }
        var address = NormalizeOptional(request.Address);
        var meterNotes = NormalizeOptional(request.MeterNotes);
        if (OwnerMatches(owner, lastName, firstName, middleName, phones, address, meterNotes))
        {
            return DictionaryResult<OwnerDto>.Success(ToOwnerDto(owner));
        }

        var oldValues = new Dictionary<string, object?>
        {
            ["lastName"] = owner.LastName,
            ["firstName"] = owner.FirstName,
            ["middleName"] = owner.MiddleName,
            ["phones"] = string.Join(", ", owner.AllPhones),
            ["address"] = owner.Address,
            ["meterNotes"] = owner.MeterNotes
        };
        var newValues = new Dictionary<string, object?>
        {
            ["lastName"] = lastName,
            ["firstName"] = firstName,
            ["middleName"] = middleName,
            ["phones"] = string.Join(", ", phones),
            ["address"] = address,
            ["meterNotes"] = meterNotes
        };

        owner.LastName = lastName;
        owner.FirstName = firstName;
        owner.MiddleName = middleName;
        owner.Phone = phones.FirstOrDefault();
        var desiredAdditionalPhones = phones.Skip(1).ToList();
        var removedAdditionalPhones = owner.AdditionalPhones
            .Where(phone => !phone.IsArchived && !desiredAdditionalPhones.Contains(phone.Phone, StringComparer.Ordinal))
            .ToList();
        foreach (var removedPhone in removedAdditionalPhones)
        {
            removedPhone.IsArchived = true;
        }
        var addedAdditionalPhones = SyncOwnerAdditionalPhones(owner, desiredAdditionalPhones);
        ownerRepository.AddAdditionalPhones(addedAdditionalPhones);
        owner.Address = address;
        owner.MeterNotes = meterNotes;
        owner.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.owner_updated", "owner", owner.Id, $"Обновлен владелец {owner.FullName}.", oldValues: oldValues, newValues: newValues);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<OwnerDto>.Success(ToOwnerDto(owner));
    }

    public async Task<DictionaryResult<OwnerDto>> ArchiveOwnerAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateArchiveReason<OwnerDto>(reason, out var archiveReason) is { } reasonError)
        {
            return reasonError;
        }

        var owner = await ownerRepository.FindActiveAsync(id, cancellationToken);
        if (owner is null)
        {
            return DictionaryResult<OwnerDto>.Failure("owner_not_found", "Владелец не найден.");
        }

        if (await ownerRepository.HasActiveGaragesAsync(id, cancellationToken))
        {
            return DictionaryResult<OwnerDto>.Failure(
                "owner_has_active_garages",
                "Сначала архивируйте все гаражи этого владельца.");
        }

        owner.IsArchived = true;
        owner.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.owner_archived", "owner", owner.Id, $"Архивирован владелец {owner.FullName}.", archiveReason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<OwnerDto>.Success(ToOwnerDto(owner));
    }

    public async Task<DictionaryResult<OwnerDto>> RestoreOwnerAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var owner = await ownerRepository.FindArchivedWithGaragesAsync(id, cancellationToken);
        if (owner is null)
        {
            return DictionaryResult<OwnerDto>.Failure("owner_not_found", "Владелец не найден в архиве.");
        }

        owner.IsArchived = false;
        owner.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.owner_restored", "owner", owner.Id, $"Восстановлен владелец {owner.FullName}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<OwnerDto>.Success(ToOwnerDto(owner));
    }

    public async Task<IReadOnlyList<GarageDto>> GetGaragesAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var normalizedLimit = NormalizeListLimit(limit);
        var garages = await garageRepository.GetListAsync(normalizedSearch, includeArchived, normalizedLimit, cancellationToken);
        return await ToGarageDtosWithBalancesAsync(garages, cancellationToken);
    }

    public async Task<PagedResult<GarageDto>> GetGaragesPageAsync(string? search, int? offset, int? limit, string? sortBy, string? sortDirection, CancellationToken cancellationToken, bool includeArchived = false, bool debtorsOnly = false, string? number = null, int? peopleCountMin = null, int? peopleCountMax = null, int? floorCountMin = null, int? floorCountMax = null)
    {
        var normalizedSearch = NormalizeSearch(search);
        var normalizedOffset = NormalizeListOffset(offset);
        var normalizedLimit = NormalizeListLimit(limit);
        var normalizedSortBy = sortBy?.Trim() switch { "peopleCount" => "peopleCount", "floorCount" => "floorCount", "owner" => "owner", "phone" => "phone", "overdueDebt" => "overdueDebt", _ => "number" };
        var sortDescending = string.Equals(sortDirection?.Trim(), "desc", StringComparison.OrdinalIgnoreCase);
        var filters = new GarageColumnFilters(NormalizeSearch(number), peopleCountMin, peopleCountMax, floorCountMin, floorCountMax);
        var page = await garageRepository.GetPageAsync(normalizedSearch, filters, includeArchived, debtorsOnly, normalizedOffset, normalizedLimit, normalizedSortBy, sortDescending, cancellationToken);
        return new PagedResult<GarageDto>(await ToGarageDtosWithBalancesAsync(page.Items, cancellationToken), page.TotalCount, normalizedOffset, normalizedLimit);
    }

    private async Task<GarageDto> ToGarageDtoWithBalanceAsync(Garage garage, CancellationToken cancellationToken)
    {
        var totals = await garageRepository.GetBalanceTotalsAsync([garage.Id], cancellationToken);
        var balance = garage.StartingBalance +
            totals.AccrualTotals.GetValueOrDefault(garage.Id) -
            totals.IncomeTotals.GetValueOrDefault(garage.Id);
        balance = Math.Round(balance, 2, MidpointRounding.AwayFromZero);
        var unallocatedIncome = totals.IncomeTotals.GetValueOrDefault(garage.Id) -
            totals.AllocatedIncomeTotals.GetValueOrDefault(garage.Id);
        var overdueDebt = GetStartingOverdueDebt(garage.StartingBalance, garage.StartingOverdueDebt) +
            totals.OverdueAccrualTotals.GetValueOrDefault(garage.Id) -
            unallocatedIncome;
        overdueDebt = Math.Round(Math.Max(overdueDebt, 0m), 2, MidpointRounding.AwayFromZero);
        return ToGarageDto(garage, balance, overdueDebt);
    }

    private async Task<IReadOnlyList<GarageDto>> ToGarageDtosWithBalancesAsync(IReadOnlyList<GarageListItemData> garages, CancellationToken cancellationToken)
    {
        if (garages.Count == 0)
        {
            return [];
        }

        var garageIds = garages.Select(garage => garage.Id).ToArray();
        var totals = await garageRepository.GetBalanceTotalsAsync(garageIds, cancellationToken);

        return garages
            .Select(garage =>
            {
                var balance = garage.StartingBalance +
                    totals.AccrualTotals.GetValueOrDefault(garage.Id) -
                    totals.IncomeTotals.GetValueOrDefault(garage.Id);
                balance = Math.Round(balance, 2, MidpointRounding.AwayFromZero);
                var unallocatedIncome = totals.IncomeTotals.GetValueOrDefault(garage.Id) -
                    totals.AllocatedIncomeTotals.GetValueOrDefault(garage.Id);
                var overdueDebt = GetStartingOverdueDebt(garage.StartingBalance, garage.StartingOverdueDebt) +
                    totals.OverdueAccrualTotals.GetValueOrDefault(garage.Id) -
                    unallocatedIncome;
                overdueDebt = Math.Round(Math.Max(overdueDebt, 0m), 2, MidpointRounding.AwayFromZero);
                return ToGarageDto(garage, balance, overdueDebt);
            })
            .ToList();
    }

    private static AccountingTypeDto ToAccountingTypeDto(IncomeType item) =>
        new(
            item.Id,
            item.Name,
            item.Code,
            item.IsSystem,
            item.IsArchived,
            item.DestinationFundId,
            item.DestinationFund?.Name);

    private static AccountingTypeDto ToAccountingTypeDto(ExpenseType item) =>
        new(item.Id, item.Name, item.Code, item.IsSystem, item.IsArchived);

    public async Task<DictionaryResult<GarageDto>> CreateGarageAsync(UpsertGarageRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateGarageAccountingStart(request) is { } accountingValidation) return accountingValidation;
        if (ValidateGarageMeterStartValues(request.MeterStartValues) is { } meterValidation)
        {
            return meterValidation;
        }

        var number = request.Number.Trim();
        if (await garageRepository.ActiveNumberExistsAsync(null, number, cancellationToken))
        {
            return DictionaryResult<GarageDto>.Failure("garage_number_duplicate", "Гараж с таким номером уже существует.");
        }

        var owner = await FindOwnerOrNullAsync(request.OwnerId, cancellationToken);
        if (request.OwnerId is not null && owner is null)
        {
            return DictionaryResult<GarageDto>.Failure("owner_not_found", "Владелец гаража не найден.");
        }

        var requestedStartingBalance = MoneyMath.RoundMoney(request.StartingBalance);
        var startingOverdueDebt = request.StartingOverdueDebt.HasValue
            ? MoneyMath.RoundMoney(request.StartingOverdueDebt.Value)
            : Math.Max(requestedStartingBalance, 0m);
        var startingBalance = NormalizeGarageStartingBalance(requestedStartingBalance, startingOverdueDebt);
        if (startingOverdueDebt < 0m || startingOverdueDebt > Math.Max(startingBalance, 0m))
        {
            return DictionaryResult<GarageDto>.Failure(
                "garage_starting_overdue_debt_invalid",
                "Начальная просроченная задолженность не может превышать общую начальную задолженность.");
        }

        var registeredOn = businessDateProvider.Today;
        var listedWater = request.MeterStartValues?.FirstOrDefault(item => item.MeterKind.Trim() == MeterKinds.Water);
        var listedElectricity = request.MeterStartValues?.FirstOrDefault(item => item.MeterKind.Trim() == MeterKinds.Electricity);
        var garage = new Garage
        {
            Number = number,
            PeopleCount = request.PeopleCount,
            FloorCount = request.FloorCount,
            StartingBalance = startingBalance,
            StartingOverdueDebt = startingOverdueDebt,
            OwnerId = request.OwnerId,
            Owner = owner,
            InitialWaterMeterValue = listedWater is null ? MoneyMath.RoundMeterValue(request.InitialWaterMeterValue) : null,
            InitialElectricityMeterValue = listedElectricity is null ? MoneyMath.RoundMeterValue(request.InitialElectricityMeterValue) : null,
            InitialMeterReadingMonth = (request.AccountingStartMonth ?? MonthPeriod.Normalize(registeredOn)).AddMonths(-1),
            RegisteredOn = registeredOn,
            Comment = NormalizeOptional(request.Comment)
        };

        garageRepository.Add(garage);
        garageRepository.AddPeopleCountPeriod(new GaragePeopleCountPeriod
        {
            GarageId = garage.Id,
            EffectiveFrom = request.AccountingStartMonth ?? MonthPeriod.Normalize(registeredOn),
            PeopleCount = garage.PeopleCount
        });
        AddAudit(actorUserId, "dictionary.garage_created", "garage", garage.Id, $"Создан гараж N {garage.Number}.");
        var serviceStartValues = (request.MeterStartValues ?? [])
            .Where(item => item.Value.HasValue || item.ConnectedOn.HasValue)
            .Select(item => item with { MeterKind = item.MeterKind.Trim() })
            .ToList();
        GarageMeterStartValueApplyResult? meterStart = null;
        GarageAccountingStartChange? accountingStart = null;
        try
        {
            if (request.AccountingStartMonth is { } startMonth)
            {
                var appliedStart = await garageAccountingStartService.BeginAsync(garage, startMonth, null, true, actorUserId, cancellationToken);
                if (!appliedStart.Succeeded) return DictionaryResult<GarageDto>.Failure(appliedStart.ErrorCode!, appliedStart.ErrorMessage!);
                accountingStart = appliedStart.Value;
                AddAudit(actorUserId, "dictionary.garage_accounting_start_set", "garage", garage.Id,
                    "Установлен месяц начала учёта гаража.",
                    oldValues: new Dictionary<string, object?> { ["accountingMonth"] = MonthPeriod.Normalize(registeredOn) },
                    newValues: new Dictionary<string, object?> { ["accountingMonth"] = startMonth });
            }
            if (serviceStartValues.Count > 0)
            {
                var applied = await garageMeterBaselineService.ApplyStartValuesAsync(garage, serviceStartValues, actorUserId, cancellationToken);
                if (!applied.Succeeded)
                {
                    return DictionaryResult<GarageDto>.Failure(applied.ErrorCode!, applied.ErrorMessage!);
                }

                meterStart = applied.Value;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            if (accountingStart is not null)
            {
                var completed = await accountingStart.CompleteAsync(cancellationToken);
                if (!completed.Succeeded) return DictionaryResult<GarageDto>.Failure(completed.ErrorCode!, completed.ErrorMessage!);
            }
            return DictionaryResult<GarageDto>.Success(await ToGarageDtoWithBalanceAsync(garage, cancellationToken));
        }
        finally
        {
            if (meterStart is not null)
            {
                await meterStart.DisposeAsync();
            }
            if (accountingStart is not null) await accountingStart.DisposeAsync();
        }
    }

    public async Task<DictionaryResult<GarageDto>> UpdateGarageAsync(Guid id, UpsertGarageRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateGarageAccountingStart(request) is { } accountingValidation) return accountingValidation;
        if (ValidateGarageMeterStartValues(request.MeterStartValues) is { } meterValidation)
        {
            return meterValidation;
        }

        var garage = await garageRepository.FindActiveWithOwnerAsync(id, cancellationToken);
        if (garage is null)
        {
            return DictionaryResult<GarageDto>.Failure("garage_not_found", "Гараж не найден.");
        }

        OptimisticConcurrencyGuard.EnsureCurrent(request.Version, garage);

        var oldAccountingStartMonth = GarageAccountingPeriod.ResolveStartMonth(garage.AccountingStartMonth, garage.RegisteredOn ?? businessDateProvider.ToBusinessDate(garage.CreatedAtUtc));
        var oldInitialMeterReadingMonth = garage.InitialMeterReadingMonth;
        var accountingStartChanged = request.AccountingStartMonth.HasValue && request.AccountingStartMonth != oldAccountingStartMonth;
        if (accountingStartChanged && string.IsNullOrWhiteSpace(request.AccountingStartReason))
            return DictionaryResult<GarageDto>.Failure("garage_accounting_start_reason_required", "Укажите причину исправления месяца начала учёта.");

        var number = request.Number.Trim();
        if (await garageRepository.ActiveNumberExistsAsync(id, number, cancellationToken))
        {
            return DictionaryResult<GarageDto>.Failure("garage_number_duplicate", "Гараж с таким номером уже существует.");
        }

        var owner = await FindOwnerOrNullAsync(request.OwnerId, cancellationToken);
        if (request.OwnerId is not null && owner is null)
        {
            return DictionaryResult<GarageDto>.Failure("owner_not_found", "Владелец гаража не найден.");
        }

        var requestedStartingBalance = MoneyMath.RoundMoney(request.StartingBalance);
        var startingOverdueDebt = request.StartingOverdueDebt.HasValue
            ? MoneyMath.RoundMoney(request.StartingOverdueDebt.Value)
            : GetStartingOverdueDebt(garage.StartingBalance, garage.StartingOverdueDebt);
        var startingBalance = NormalizeGarageStartingBalance(requestedStartingBalance, startingOverdueDebt);
        if (startingOverdueDebt < 0m || startingOverdueDebt > Math.Max(startingBalance, 0m))
        {
            return DictionaryResult<GarageDto>.Failure(
                "garage_starting_overdue_debt_invalid",
                "Начальная просроченная задолженность не может превышать общую начальную задолженность.");
        }
        var requestedWaterMeterValue = MoneyMath.RoundMeterValue(request.InitialWaterMeterValue);
        var requestedElectricityMeterValue = MoneyMath.RoundMeterValue(request.InitialElectricityMeterValue);
        var initialWaterMeterValue = requestedWaterMeterValue;
        var initialElectricityMeterValue = requestedElectricityMeterValue;
        var comment = NormalizeOptional(request.Comment);
        var openingDataLock = await garageRepository.GetOpeningDataLockAsync(garage.Id, cancellationToken);
        if ((garage.StartingBalance != startingBalance || GetStartingOverdueDebt(garage.StartingBalance, garage.StartingOverdueDebt) != startingOverdueDebt) && openingDataLock.HasFinancialHistory)
        {
            return DictionaryResult<GarageDto>.Failure(
                "garage_starting_balance_locked",
                "Стартовый баланс нельзя менять после появления начислений или платежей. Оформите отдельную финансовую корректировку.");
        }

        var oldInitialWaterMeterValue = garage.InitialWaterMeterValue;
        var oldInitialElectricityMeterValue = garage.InitialElectricityMeterValue;
        var meterStartRequests = BuildMeterStartValueRequests(garage, initialWaterMeterValue, initialElectricityMeterValue, request.MeterStartValues);
        if (accountingStartChanged)
        {
            // Connected meters keep their start value at the end of the month before the
            // garage's "Учитывать с" month, so they move together with the corrected start.
            foreach (var current in await garageMeterBaselineService.GetStartValuesAsync(garage, cancellationToken))
            {
                if (current.ConnectedOn.HasValue && meterStartRequests.All(item => item.MeterKind != current.MeterKind))
                {
                    meterStartRequests.Add(new UpsertGarageMeterStartValueRequest(
                        current.MeterKind, current.Value, Reason: request.AccountingStartReason?.Trim()));
                }
            }
        }
        GarageMeterStartValueApplyResult? meterStart = null;
        GarageAccountingStartChange? accountingStart = null;
        try
        {
            if (accountingStartChanged)
            {
                var appliedStart = await garageAccountingStartService.BeginAsync(garage, request.AccountingStartMonth!.Value, request.Version, false, actorUserId, cancellationToken);
                if (!appliedStart.Succeeded) return DictionaryResult<GarageDto>.Failure(appliedStart.ErrorCode!, appliedStart.ErrorMessage!);
                accountingStart = appliedStart.Value;
            }
            if (meterStartRequests.Count > 0)
            {
                // A corrected "Учитывать с" (which requires opening-data rights) moves connected meters with it.
                var applied = await garageMeterBaselineService.ApplyStartValuesAsync(
                    garage, meterStartRequests, actorUserId, cancellationToken, alignConnectionsToGarageStart: accountingStartChanged);
                if (!applied.Succeeded)
                {
                    return DictionaryResult<GarageDto>.Failure(applied.ErrorCode!, applied.ErrorMessage!);
                }

                meterStart = applied.Value;
            }

            var meterStartChanges = meterStart?.Changes ?? [];
            if (!accountingStartChanged && meterStartChanges.Count == 0 &&
                oldInitialWaterMeterValue == garage.InitialWaterMeterValue &&
                oldInitialElectricityMeterValue == garage.InitialElectricityMeterValue &&
                GarageMatches(garage, number, request.PeopleCount, request.FloorCount, request.OwnerId, startingBalance, startingOverdueDebt, garage.InitialWaterMeterValue, garage.InitialElectricityMeterValue, comment))
            {
                return DictionaryResult<GarageDto>.Success(await ToGarageDtoWithBalanceAsync(garage, cancellationToken));
            }

            var peopleCountChanged = garage.PeopleCount != request.PeopleCount;
            var peopleEffectiveFrom = businessDateProvider.Today;
            if (peopleCountChanged)
            {
                var latestPeriod = await garageRepository.FindLatestPeopleCountPeriodAsync(garage.Id, cancellationToken);
                if (latestPeriod is not null && latestPeriod.EffectiveFrom > peopleEffectiveFrom)
                {
                    return DictionaryResult<GarageDto>.Failure(
                        "garage_people_count_date_before_history",
                        "Рабочая дата раньше последнего изменения числа людей. Установите дату не раньше последнего изменения, чтобы сохранить историю расчётов.");
                }

                if (latestPeriod is null && peopleEffectiveFrom > DateOnly.MinValue)
                {
                    garageRepository.AddPeopleCountPeriod(new GaragePeopleCountPeriod
                    {
                        GarageId = garage.Id,
                        EffectiveFrom = DateOnly.MinValue,
                        PeopleCount = garage.PeopleCount
                    });
                }

                if (latestPeriod?.EffectiveFrom == peopleEffectiveFrom)
                {
                    latestPeriod.PeopleCount = request.PeopleCount;
                }
                else
                {
                    garageRepository.AddPeopleCountPeriod(new GaragePeopleCountPeriod
                    {
                        GarageId = garage.Id,
                        EffectiveFrom = peopleEffectiveFrom,
                        PeopleCount = request.PeopleCount
                    });
                }
            }

            var oldValues = new Dictionary<string, object?>
            {
                ["number"] = garage.Number,
                ["peopleCount"] = garage.PeopleCount,
                ["floorCount"] = garage.FloorCount,
                ["owner"] = garage.Owner?.FullName,
                ["startingBalance"] = garage.StartingBalance,
                ["startingOverdueDebt"] = garage.StartingOverdueDebt,
                ["initialWaterMeterValue"] = oldInitialWaterMeterValue,
                ["initialElectricityMeterValue"] = oldInitialElectricityMeterValue,
                ["comment"] = garage.Comment
            };
            var newValues = new Dictionary<string, object?>
            {
                ["number"] = number,
                ["peopleCount"] = request.PeopleCount,
                ["floorCount"] = request.FloorCount,
                ["owner"] = owner?.FullName,
                ["startingBalance"] = startingBalance,
                ["startingOverdueDebt"] = startingOverdueDebt,
                ["initialWaterMeterValue"] = garage.InitialWaterMeterValue,
                ["initialElectricityMeterValue"] = garage.InitialElectricityMeterValue,
                ["comment"] = comment
            };
            foreach (var change in meterStartChanges)
            {
                oldValues[$"meterStartValue:{change.Label}"] = change.OldValue;
                newValues[$"meterStartValue:{change.Label}"] = change.NewValue;
                oldValues[$"meterConnectedOn:{change.Label}"] = change.OldConnectedOn;
                newValues[$"meterConnectedOn:{change.Label}"] = change.NewConnectedOn;
            }

            if (accountingStartChanged)
            {
                oldValues["accountingMonth"] = oldAccountingStartMonth;
                newValues["accountingMonth"] = request.AccountingStartMonth;
                oldValues["initialMeterReadingMonth"] = oldInitialMeterReadingMonth?.ToString("MM.yyyy");
                newValues["initialMeterReadingMonth"] = garage.InitialMeterReadingMonth?.ToString("MM.yyyy");
            }

            garage.Number = number;
            if (peopleCountChanged)
            {
                newValues["peopleCountEffectiveFrom"] = peopleEffectiveFrom;
            }
            garage.PeopleCount = request.PeopleCount;
            garage.FloorCount = request.FloorCount;
            garage.StartingBalance = startingBalance;
            garage.StartingOverdueDebt = startingOverdueDebt;
            garage.OwnerId = request.OwnerId;
            garage.Owner = owner;
            garage.Comment = comment;
            garage.UpdatedAtUtc = DateTimeOffset.UtcNow;

            AddAudit(actorUserId, "dictionary.garage_updated", "garage", garage.Id, $"Обновлен гараж N {garage.Number}.", reason: accountingStartChanged ? request.AccountingStartReason : null, oldValues: oldValues, newValues: newValues);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            if (accountingStart is not null)
            {
                var completed = await accountingStart.CompleteAsync(cancellationToken);
                if (!completed.Succeeded) return DictionaryResult<GarageDto>.Failure(completed.ErrorCode!, completed.ErrorMessage!);
            }
            return DictionaryResult<GarageDto>.Success(await ToGarageDtoWithBalanceAsync(garage, cancellationToken));
        }
        finally
        {
            if (meterStart is not null)
            {
                await meterStart.DisposeAsync();
            }
            if (accountingStart is not null) await accountingStart.DisposeAsync();
        }
    }

    private static DictionaryResult<GarageDto>? ValidateGarageAccountingStart(UpsertGarageRequest request)
    {
        if (request.AccountingStartMonth is { } month && !GarageAccountingPeriod.IsValidStartMonth(month))
            return DictionaryResult<GarageDto>.Failure("garage_accounting_start_invalid", "Выберите месяц начала учёта не раньше января 1900 года.");
        if (request.AccountingStartReason?.Trim().Length > 1000)
            return DictionaryResult<GarageDto>.Failure("garage_accounting_start_reason_invalid", "Причина исправления не должна превышать 1000 символов.");
        return null;
    }

    public Task<IReadOnlyList<GarageMeterStartValueDto>> GetMeterStartServicesForNewGarageAsync(CancellationToken cancellationToken) =>
        garageMeterBaselineService.GetStartServicesForNewGarageAsync(cancellationToken);

    public async Task<DictionaryResult<IReadOnlyList<GarageMeterStartValueDto>>> GetGarageMeterStartValuesAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var garage = await garageRepository.FindActiveWithOwnerAsync(id, cancellationToken);
        if (garage is null)
        {
            return DictionaryResult<IReadOnlyList<GarageMeterStartValueDto>>.Failure("garage_not_found", "Гараж не найден.");
        }

        return DictionaryResult<IReadOnlyList<GarageMeterStartValueDto>>.Success(
            await garageMeterBaselineService.GetStartValuesAsync(garage, cancellationToken));
    }

    private static DictionaryResult<GarageDto>? ValidateGarageMeterStartValues(
        IReadOnlyList<UpsertGarageMeterStartValueRequest>? values)
    {
        var kinds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in values ?? [])
        {
            var kind = item?.MeterKind?.Trim();
            if (item is null || !MeterKinds.IsValid(kind))
            {
                return DictionaryResult<GarageDto>.Failure("meter_kind_invalid", "Выберите действующую услугу по счётчику.");
            }

            if (!kinds.Add(kind!))
            {
                return DictionaryResult<GarageDto>.Failure("meter_start_kind_duplicate", "Стартовое значение одного счётчика указано дважды.");
            }

            if (item.Value is < 0m or > 999999999m)
            {
                return DictionaryResult<GarageDto>.Failure("meter_start_value_invalid", "Стартовое показание должно быть числом от 0 до 999 999 999.");
            }
        }

        return null;
    }

    private static List<UpsertGarageMeterStartValueRequest> BuildMeterStartValueRequests(
        Garage garage,
        decimal? water,
        decimal? electricity,
        IReadOnlyList<UpsertGarageMeterStartValueRequest>? listed)
    {
        var requests = (listed ?? []).Select(item => item with { MeterKind = item.MeterKind.Trim() }).ToList();
        if (garage.InitialWaterMeterValue != water && requests.All(item => item.MeterKind != MeterKinds.Water))
        {
            requests.Add(new UpsertGarageMeterStartValueRequest(MeterKinds.Water, water));
        }

        if (garage.InitialElectricityMeterValue != electricity && requests.All(item => item.MeterKind != MeterKinds.Electricity))
        {
            requests.Add(new UpsertGarageMeterStartValueRequest(MeterKinds.Electricity, electricity));
        }

        return requests;
    }

    public async Task<DictionaryResult<GarageDto>> ArchiveGarageAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateArchiveReason<GarageDto>(reason, out var archiveReason) is { } reasonError)
        {
            return reasonError;
        }

        var garage = await garageRepository.FindActiveWithOwnerAsync(id, cancellationToken);
        if (garage is null)
        {
            return DictionaryResult<GarageDto>.Failure("garage_not_found", "Гараж не найден.");
        }

        garage.IsArchived = true;
        garage.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.garage_archived", "garage", garage.Id, $"Архивирован гараж N {garage.Number}.", archiveReason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<GarageDto>.Success(await ToGarageDtoWithBalanceAsync(garage, cancellationToken));
    }

    public async Task<DictionaryResult<GarageDto>> RestoreGarageAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var garage = await garageRepository.FindArchivedWithOwnerAsync(id, cancellationToken);
        if (garage is null)
        {
            return DictionaryResult<GarageDto>.Failure("garage_not_found", "Гараж не найден в архиве.");
        }

        if (await garageRepository.ActiveNumberExistsAsync(id, garage.Number, cancellationToken))
        {
            return DictionaryResult<GarageDto>.Failure("garage_number_duplicate", "Активный гараж с таким номером уже существует.");
        }

        garage.IsArchived = false;
        garage.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.garage_restored", "garage", garage.Id, $"Восстановлен гараж N {garage.Number}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<GarageDto>.Success(await ToGarageDtoWithBalanceAsync(garage, cancellationToken));
    }

    public Task<IReadOnlyList<OpeningBalanceAdjustmentDto>> GetGarageOpeningBalanceAdjustmentsAsync(Guid id, CancellationToken cancellationToken) =>
        GetOpeningBalanceAdjustmentsAsync(OpeningBalanceAdjustmentTargetKinds.Garage, id, cancellationToken);

    public async Task<DictionaryResult<OpeningBalanceAdjustmentDto>> AdjustGarageOpeningBalanceAsync(
        Guid id,
        CreateOpeningBalanceAdjustmentRequest request,
        Guid? actorUserId,
        CancellationToken cancellationToken)
    {
        var validation = ValidateOpeningBalanceAdjustment(request);
        if (validation is not null)
        {
            return validation;
        }

        await using var updateLock = await openingBalanceAdjustmentRepository.AcquireUpdateLockAsync(
            OpeningBalanceAdjustmentTargetKinds.Garage, id, cancellationToken);
        var garage = await garageRepository.FindActiveWithOwnerAsync(id, cancellationToken);
        if (garage is null)
        {
            return DictionaryResult<OpeningBalanceAdjustmentDto>.Failure("garage_not_found", "Гараж не найден.");
        }

        return await SaveOpeningBalanceAdjustmentAsync(
            OpeningBalanceAdjustmentTargetKinds.Garage,
            garage.Id,
            garage.Number,
            garage.StartingBalance,
            GetStartingOverdueDebt(garage.StartingBalance, garage.StartingOverdueDebt),
            request,
            actorUserId,
            (amount, overdueDebt) =>
            {
                garage.StartingBalance = amount;
                garage.StartingOverdueDebt = overdueDebt;
            },
            () => garage.UpdatedAtUtc = DateTimeOffset.UtcNow,
            cancellationToken);
    }

    public async Task<IReadOnlyList<SupplierGroupDto>> GetSupplierGroupsAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var normalizedLimit = NormalizeListLimit(limit);
        var groups = await supplierGroupRepository.GetListAsync(normalizedSearch, includeArchived, normalizedLimit, cancellationToken);
        return groups.Select(ToSupplierGroupDto).ToList();
    }

    public async Task<PagedResult<SupplierGroupDto>> GetSupplierGroupsPageAsync(string? search, int? offset, int? limit, CancellationToken cancellationToken, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var normalizedOffset = NormalizeListOffset(offset);
        var normalizedLimit = NormalizeListLimit(limit);
        var page = await supplierGroupRepository.GetPageAsync(normalizedSearch, includeArchived, normalizedOffset, normalizedLimit, cancellationToken);
        return new PagedResult<SupplierGroupDto>(page.Items.Select(ToSupplierGroupDto).ToList(), page.TotalCount, normalizedOffset, normalizedLimit);
    }

    public async Task<DictionaryResult<SupplierGroupDto>> CreateSupplierGroupAsync(UpsertSupplierGroupRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (await supplierGroupRepository.ActiveDuplicateExistsAsync(null, name, cancellationToken))
        {
            return DictionaryResult<SupplierGroupDto>.Failure("supplier_group_duplicate", "Группа поставщиков с таким названием уже существует.");
        }

        var group = new SupplierGroup { Name = name };
        supplierGroupRepository.Add(group);
        AddAudit(actorUserId, "dictionary.supplier_group_created", "supplier_group", group.Id, $"Создана группа поставщиков {group.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<SupplierGroupDto>.Success(new SupplierGroupDto(group.Id, group.Name, group.IsSystem, group.IsArchived));
    }

    public async Task<DictionaryResult<SupplierGroupDto>> UpdateSupplierGroupAsync(Guid id, UpsertSupplierGroupRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var group = await supplierGroupRepository.FindActiveAsync(id, cancellationToken);
        if (group is null)
        {
            return DictionaryResult<SupplierGroupDto>.Failure("supplier_group_not_found", "Группа поставщиков не найдена.");
        }

        if (group.IsSystem)
        {
            return DictionaryResult<SupplierGroupDto>.Failure("supplier_group_system", "Системную группу поставщиков нельзя изменять.");
        }

        var name = request.Name.Trim();
        if (await supplierGroupRepository.ActiveDuplicateExistsAsync(id, name, cancellationToken))
        {
            return DictionaryResult<SupplierGroupDto>.Failure("supplier_group_duplicate", "Группа поставщиков с таким названием уже существует.");
        }

        if (StringEquals(group.Name, name))
        {
            return DictionaryResult<SupplierGroupDto>.Success(new SupplierGroupDto(group.Id, group.Name, group.IsSystem, group.IsArchived));
        }

        var oldValues = new Dictionary<string, object?>
        {
            ["name"] = group.Name
        };
        var newValues = new Dictionary<string, object?>
        {
            ["name"] = name
        };

        group.Name = name;
        group.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.supplier_group_updated", "supplier_group", group.Id, $"Обновлена группа поставщиков {group.Name}.", oldValues: oldValues, newValues: newValues);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<SupplierGroupDto>.Success(new SupplierGroupDto(group.Id, group.Name, group.IsSystem, group.IsArchived));
    }

    public async Task<DictionaryResult<SupplierGroupDto>> ArchiveSupplierGroupAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateArchiveReason<SupplierGroupDto>(reason, out var archiveReason) is { } reasonError)
        {
            return reasonError;
        }

        var group = await supplierGroupRepository.FindActiveAsync(id, cancellationToken);
        if (group is null)
        {
            return DictionaryResult<SupplierGroupDto>.Failure("supplier_group_not_found", "Группа поставщиков не найдена.");
        }

        if (group.IsSystem)
        {
            return DictionaryResult<SupplierGroupDto>.Failure("supplier_group_system", "Системную группу поставщиков нельзя архивировать.");
        }

        if (await supplierGroupRepository.HasActiveSuppliersAsync(id, cancellationToken))
        {
            return DictionaryResult<SupplierGroupDto>.Failure(
                "supplier_group_has_active_suppliers",
                "Сначала архивируйте всех поставщиков этой группы.");
        }

        group.IsArchived = true;
        group.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.supplier_group_archived", "supplier_group", group.Id, $"Архивирована группа поставщиков {group.Name}.", archiveReason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<SupplierGroupDto>.Success(new SupplierGroupDto(group.Id, group.Name, group.IsSystem, group.IsArchived));
    }

    public async Task<DictionaryResult<SupplierGroupDto>> RestoreSupplierGroupAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var group = await supplierGroupRepository.FindArchivedAsync(id, cancellationToken);
        if (group is null)
        {
            return DictionaryResult<SupplierGroupDto>.Failure("supplier_group_not_found", "Группа поставщиков не найдена в архиве.");
        }

        if (await supplierGroupRepository.ActiveDuplicateExistsAsync(id, group.Name, cancellationToken))
        {
            return DictionaryResult<SupplierGroupDto>.Failure("supplier_group_duplicate", "Активная группа поставщиков с таким названием уже существует.");
        }

        group.IsArchived = false;
        group.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.supplier_group_restored", "supplier_group", group.Id, $"Восстановлена группа поставщиков {group.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<SupplierGroupDto>.Success(new SupplierGroupDto(group.Id, group.Name, group.IsSystem, group.IsArchived));
    }

    public async Task<IReadOnlyList<SupplierDto>> GetSuppliersAsync(Guid? groupId, string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var data = await supplierRepository.GetListAsync(groupId, normalizedSearch, includeArchived, NormalizeListLimit(limit), cancellationToken);
        return data.Items
            .Select(item => ToSupplierDto(item, debt: data.DebtTotals.GetValueOrDefault(item.Id, item.StartingBalance)))
            .ToList();
    }

    public async Task<PagedResult<SupplierDto>> GetSuppliersPageAsync(Guid? groupId, string? search, int? offset, int? limit, string? sortBy, string? sortDirection, CancellationToken cancellationToken, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var normalizedOffset = NormalizeListOffset(offset);
        var normalizedLimit = NormalizeListLimit(limit);
        var normalizedSortBy = sortBy?.Trim() switch
        {
            "name" => "name",
            "debt" => "debt",
            "contactPerson" => "contactPerson",
            "phone" => "phone",
            "email" => "email",
            _ => "service"
        };
        var sortDescending = string.Equals(sortDirection?.Trim(), "desc", StringComparison.OrdinalIgnoreCase);
        var page = await supplierRepository.GetPageAsync(groupId, normalizedSearch, includeArchived, normalizedOffset, normalizedLimit, normalizedSortBy, sortDescending, cancellationToken);
        return new PagedResult<SupplierDto>(page.Items.Select(item => ToSupplierDto(item.Supplier, item.PrimaryContact, item.DebtTotal)).ToList(), page.TotalCount, normalizedOffset, normalizedLimit);
    }

    public async Task<DictionaryResult<IReadOnlyList<SupplierServiceAssignmentDto>>> GetSupplierServicesAsync(
        Guid supplierId, CancellationToken cancellationToken)
    {
        var supplier = await supplierRepository.FindActiveWithGroupAsync(supplierId, cancellationToken);
        if (supplier is null)
        {
            return DictionaryResult<IReadOnlyList<SupplierServiceAssignmentDto>>.Failure("supplier_not_found", "Поставщик не найден.");
        }

        return DictionaryResult<IReadOnlyList<SupplierServiceAssignmentDto>>.Success(
            supplier.AdditionalServices.Where(item => !item.IsArchived).OrderBy(item => item.SupplierService.Name)
                .Select(item => new SupplierServiceAssignmentDto(
                    item.SupplierServiceId, item.SupplierService.Name, item.ExpenseTypeId, item.ExpenseFundId,
                    item.ExpenseFund.Name, item.ExpenseFund.Balance, !item.SupplierService.IsArchived && !item.ExpenseType.IsArchived && !item.ExpenseFund.IsArchived))
                .ToList());
    }

    private async Task<DictionaryResult<IReadOnlyList<SupplierServiceAssignment>>> ResolveAdditionalSupplierServicesAsync(
        IReadOnlyList<SupplierServiceAssignmentRequest> requested, Guid? primaryServiceId, Guid? primaryExpenseTypeId,
        Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (requested.Count > 0 && !primaryServiceId.HasValue)
        {
            return DictionaryResult<IReadOnlyList<SupplierServiceAssignment>>.Failure(
                "supplier_primary_service_required", "Сначала выберите основную услугу поставщика.");
        }

        if (requested.Count > 20 || requested.Select(item => item.SupplierServiceId).Distinct().Count() != requested.Count ||
            requested.Any(item => item.SupplierServiceId == primaryServiceId))
        {
            return DictionaryResult<IReadOnlyList<SupplierServiceAssignment>>.Failure(
                "supplier_service_assignments_invalid", "Услуги не должны повторяться. Можно добавить до 20 дополнительных услуг.");
        }

        var result = new List<SupplierServiceAssignment>();
        foreach (var item in requested)
        {
            var service = await supplierServiceRepository.FindActiveAsync(item.SupplierServiceId, cancellationToken);
            var fund = await fundRepository.FindFundForUpdateAsync(item.ExpenseFundId, cancellationToken);
            if (service is null || fund is null || fund.IsArchived)
            {
                return DictionaryResult<IReadOnlyList<SupplierServiceAssignment>>.Failure(
                    "supplier_service_assignment_invalid", "Для каждой услуги выберите действующую услугу и её фонд расходования.");
            }

            var typeResult = await ResolveSupplierExpenseTypeAsync(service, null, null, actorUserId, cancellationToken);
            if (!typeResult.Succeeded || typeResult.Value is not { } type)
            {
                return DictionaryResult<IReadOnlyList<SupplierServiceAssignment>>.Failure(
                    typeResult.ErrorCode ?? "supplier_service_assignment_invalid", typeResult.ErrorMessage ?? "Учётная услуга недоступна.");
            }
            if (type.Id == primaryExpenseTypeId || result.Any(existing => existing.ExpenseTypeId == type.Id))
            {
                return DictionaryResult<IReadOnlyList<SupplierServiceAssignment>>.Failure(
                    "supplier_service_assignments_invalid", "Каждая услуга поставщика должна иметь отдельный вид выплаты.");
            }

            result.Add(new SupplierServiceAssignment
            {
                SupplierService = service,
                SupplierServiceId = service.Id,
                ExpenseType = type,
                ExpenseTypeId = type.Id,
                ExpenseFund = fund,
                ExpenseFundId = fund.Id
            });
        }

        return DictionaryResult<IReadOnlyList<SupplierServiceAssignment>>.Success(result);
    }

    public async Task<DictionaryResult<SupplierDto>> CreateSupplierAsync(UpsertSupplierRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (!PhoneNumberNormalizer.TryNormalize(request.Phone, out var phone))
        {
            return InvalidPhone<SupplierDto>();
        }

        await using var allocationLock = await fundRepository.AcquireAllocationLockAsync(cancellationToken);

        var group = await supplierGroupRepository.FindActiveAsync(request.GroupId, cancellationToken);
        if (group is null)
        {
            return DictionaryResult<SupplierDto>.Failure("supplier_group_not_found", "Группа поставщика не найдена.");
        }

        var supplierService = request.SupplierServiceId.HasValue
            ? await supplierServiceRepository.FindActiveAsync(request.SupplierServiceId.Value, cancellationToken)
            : null;
        if (request.SupplierServiceId.HasValue && supplierService is null)
        {
            return DictionaryResult<SupplierDto>.Failure("supplier_service_not_found", "Услуга поставщика не найдена или недоступна.");
        }
        var expenseFund = request.ExpenseFundId.HasValue
            ? await fundRepository.FindFundForUpdateAsync(request.ExpenseFundId.Value, cancellationToken)
            : null;
        if (request.ExpenseFundId.HasValue && expenseFund is null)
        {
            return DictionaryResult<SupplierDto>.Failure(
                "supplier_expense_fund_not_found",
                "Фонд расходования поставщика не найден или недоступен.");
        }
        if (supplierService is not null && expenseFund is null)
        {
            return DictionaryResult<SupplierDto>.Failure(
                "supplier_expense_configuration_required",
                "Для поставщика с услугой выберите фонд расходования.");
        }

        var name = request.Name.Trim();
        if (await supplierRepository.ActiveDuplicateExistsAsync(null, group.Id, name, cancellationToken))
        {
            return DictionaryResult<SupplierDto>.Failure("supplier_duplicate", "Активный поставщик с таким названием уже существует в выбранной группе.");
        }

        var expenseTypeResult = await ResolveSupplierExpenseTypeAsync(
            supplierService,
            request.ExpenseTypeId,
            currentExpenseType: null,
            actorUserId,
            cancellationToken);
        if (!expenseTypeResult.Succeeded)
        {
            return DictionaryResult<SupplierDto>.Failure(expenseTypeResult.ErrorCode!, expenseTypeResult.ErrorMessage!);
        }
        var expenseType = expenseTypeResult.Value;

        var requestedStartingBalance = MoneyMath.RoundMoney(request.StartingBalance);
        var startingDebt = request.StartingDebt.HasValue
            ? MoneyMath.RoundMoney(request.StartingDebt.Value)
            : Math.Max(requestedStartingBalance, 0m);
        var startingBalance = NormalizeSupplierStartingBalance(requestedStartingBalance, startingDebt);
        if (startingDebt < 0m || startingDebt != Math.Max(startingBalance, 0m))
        {
            return DictionaryResult<SupplierDto>.Failure(
                "supplier_starting_debt_invalid",
                "Начальная задолженность должна быть равна общему начальному долгу. При авансе задолженность должна быть нулевой.");
        }

        var supplier = new Supplier
        {
            Name = name,
            GroupId = group.Id,
            Group = group,
            SupplierServiceId = supplierService?.Id,
            SupplierService = supplierService,
            ExpenseTypeId = expenseType?.Id,
            ExpenseType = expenseType,
            ExpenseFundId = expenseFund?.Id,
            ExpenseFund = expenseFund,
            Inn = NormalizeOptional(request.Inn),
            LegalAddress = NormalizeOptional(request.LegalAddress),
            ContactPerson = NormalizeOptional(request.ContactPerson),
            Phone = phone,
            Email = NormalizeOptional(request.Email),
            StartingBalance = startingBalance,
            StartingDebt = startingDebt,
            Comment = NormalizeOptional(request.Comment)
        };

        if (request.AdditionalServices is { Count: > 0 } requested)
        {
            var assignments = await ResolveAdditionalSupplierServicesAsync(requested, supplier.SupplierServiceId, supplier.ExpenseTypeId, actorUserId, cancellationToken);
            if (!assignments.Succeeded)
            {
                return DictionaryResult<SupplierDto>.Failure(assignments.ErrorCode!, assignments.ErrorMessage!);
            }
            foreach (var assignment in assignments.Value!)
            {
                supplier.AdditionalServices.Add(assignment);
            }
        }

        supplierRepository.Add(supplier);
        AddAudit(actorUserId, "dictionary.supplier_created", "supplier", supplier.Id, $"Создан поставщик {supplier.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<SupplierDto>.Success(ToSupplierDto(supplier));
    }

    public async Task<DictionaryResult<SupplierDto>> UpdateSupplierAsync(Guid id, UpsertSupplierRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        await using var allocationLock = await fundRepository.AcquireAllocationLockAsync(cancellationToken);
        var supplier = await supplierRepository.FindActiveWithGroupAsync(id, cancellationToken);
        if (supplier is null)
        {
            return DictionaryResult<SupplierDto>.Failure("supplier_not_found", "Поставщик не найден.");
        }

        OptimisticConcurrencyGuard.EnsureCurrent(request.Version, supplier);

        var group = await supplierGroupRepository.FindActiveAsync(request.GroupId, cancellationToken);
        if (group is null)
        {
            return DictionaryResult<SupplierDto>.Failure("supplier_group_not_found", "Группа поставщика не найдена.");
        }

        var supplierService = request.SupplierServiceId == supplier.SupplierServiceId
            ? supplier.SupplierService
            : request.SupplierServiceId.HasValue
                ? await supplierServiceRepository.FindActiveAsync(request.SupplierServiceId.Value, cancellationToken)
                : null;
        if (request.SupplierServiceId.HasValue && supplierService is null)
        {
            return DictionaryResult<SupplierDto>.Failure("supplier_service_not_found", "Услуга поставщика не найдена или недоступна.");
        }
        var expenseFund = request.ExpenseFundId == supplier.ExpenseFundId
            ? supplier.ExpenseFund
            : request.ExpenseFundId.HasValue
                ? await fundRepository.FindFundForUpdateAsync(request.ExpenseFundId.Value, cancellationToken)
                : null;
        if (request.ExpenseFundId.HasValue && expenseFund is null)
        {
            return DictionaryResult<SupplierDto>.Failure(
                "supplier_expense_fund_not_found",
                "Фонд расходования поставщика не найден или недоступен.");
        }
        if (supplierService is not null && expenseFund is null)
        {
            return DictionaryResult<SupplierDto>.Failure(
                "supplier_expense_configuration_required",
                "Для поставщика с услугой выберите фонд расходования.");
        }

        var name = request.Name.Trim();
        var inn = NormalizeOptional(request.Inn);
        var legalAddress = NormalizeOptional(request.LegalAddress);
        var contactPerson = NormalizeOptional(request.ContactPerson);
        if (!PhoneNumberNormalizer.TryNormalize(request.Phone, out var phone))
        {
            return InvalidPhone<SupplierDto>();
        }
        var email = NormalizeOptional(request.Email);
        var requestedStartingBalance = MoneyMath.RoundMoney(request.StartingBalance);
        var startingDebt = request.StartingDebt.HasValue
            ? MoneyMath.RoundMoney(request.StartingDebt.Value)
            : GetSupplierStartingDebt(supplier.StartingBalance, supplier.StartingDebt);
        var startingBalance = NormalizeSupplierStartingBalance(requestedStartingBalance, startingDebt);
        var comment = NormalizeOptional(request.Comment);
        if (startingDebt < 0m || startingDebt != Math.Max(startingBalance, 0m))
        {
            return DictionaryResult<SupplierDto>.Failure(
                "supplier_starting_debt_invalid",
                "Начальная задолженность должна быть равна общему начальному долгу. При авансе задолженность должна быть нулевой.");
        }
        if (supplier.StartingBalance != startingBalance || GetSupplierStartingDebt(supplier.StartingBalance, supplier.StartingDebt) != startingDebt)
        {
            return DictionaryResult<SupplierDto>.Failure(
                "supplier_starting_balance_locked",
                "Начальный баланс и задолженность поставщика нельзя менять после создания. Оформите отдельную финансовую корректировку.");
        }

        if (await supplierRepository.ActiveDuplicateExistsAsync(id, group.Id, name, cancellationToken))
        {
            return DictionaryResult<SupplierDto>.Failure("supplier_duplicate", "Активный поставщик с таким названием уже существует в выбранной группе.");
        }

        var expenseTypeResult = await ResolveSupplierExpenseTypeAsync(
            supplierService,
            request.ExpenseTypeId,
            supplier.SupplierServiceId == supplierService?.Id ? supplier.ExpenseType : null,
            actorUserId,
            cancellationToken);
        if (!expenseTypeResult.Succeeded)
        {
            return DictionaryResult<SupplierDto>.Failure(expenseTypeResult.ErrorCode!, expenseTypeResult.ErrorMessage!);
        }
        var expenseType = expenseTypeResult.Value;

        var servicesChanged = false;
        var oldAdditionalServices = string.Join(", ", supplier.AdditionalServices.Where(item => !item.IsArchived).OrderBy(item => item.SupplierService.Name)
            .Select(item => $"{item.SupplierService.Name} ({item.ExpenseFund.Name})"));
        if (request.AdditionalServices is null && supplier.AdditionalServices.Any(item => !item.IsArchived &&
                (supplierService is null || item.SupplierServiceId == supplierService.Id || item.ExpenseTypeId == expenseType?.Id)))
        {
            return DictionaryResult<SupplierDto>.Failure(
                "supplier_service_assignments_invalid", "Уточните дополнительные услуги при изменении основной услуги поставщика.");
        }
        if (request.AdditionalServices is { } requested)
        {
            var assignments = await ResolveAdditionalSupplierServicesAsync(requested, supplierService?.Id, expenseType?.Id, actorUserId, cancellationToken);
            if (!assignments.Succeeded)
            {
                return DictionaryResult<SupplierDto>.Failure(assignments.ErrorCode!, assignments.ErrorMessage!);
            }
            var byService = assignments.Value!.ToDictionary(item => item.SupplierServiceId);
            foreach (var existing in supplier.AdditionalServices.ToArray())
            {
                if (!byService.Remove(existing.SupplierServiceId, out var updated))
                {
                    if (!existing.IsArchived)
                    {
                        existing.IsArchived = true;
                        servicesChanged = true;
                    }
                }
                else if (existing.IsArchived || existing.ExpenseFundId != updated.ExpenseFundId || existing.ExpenseTypeId != updated.ExpenseTypeId)
                {
                    existing.IsArchived = false;
                    existing.ExpenseFund = updated.ExpenseFund;
                    existing.ExpenseFundId = updated.ExpenseFundId;
                    existing.ExpenseType = updated.ExpenseType;
                    existing.ExpenseTypeId = updated.ExpenseTypeId;
                    servicesChanged = true;
                }
            }
            foreach (var assignment in byService.Values)
            {
                supplier.AdditionalServices.Add(assignment);
                servicesChanged = true;
            }
        }
        else if (supplier.AdditionalServices.Any(item => !item.IsArchived && (item.SupplierServiceId == supplierService?.Id || item.ExpenseTypeId == expenseType?.Id)))
        {
            return DictionaryResult<SupplierDto>.Failure("supplier_service_assignments_invalid", "Основная услуга уже добавлена в список дополнительных.");
        }

        if (!servicesChanged && SupplierMatches(supplier, name, group.Id, supplierService?.Id, expenseType?.Id, expenseFund?.Id, inn, legalAddress, contactPerson, phone, email, startingBalance, startingDebt, comment))
        {
            return DictionaryResult<SupplierDto>.Success(await ToSupplierDtoWithDebtAsync(supplier, cancellationToken));
        }

        var oldValues = new Dictionary<string, object?>
        {
            ["name"] = supplier.Name,
            ["group"] = supplier.Group.Name,
            ["service"] = supplier.SupplierService?.Name,
            ["expenseType"] = supplier.ExpenseType?.Name,
            ["expenseFund"] = supplier.ExpenseFund?.Name,
            ["inn"] = supplier.Inn,
            ["legalAddress"] = supplier.LegalAddress,
            ["contactPerson"] = supplier.ContactPerson,
            ["phone"] = supplier.Phone,
            ["email"] = supplier.Email,
            ["startingBalance"] = supplier.StartingBalance,
            ["startingDebt"] = supplier.StartingDebt,
            ["comment"] = supplier.Comment
        };
        var newValues = new Dictionary<string, object?>
        {
            ["name"] = name,
            ["group"] = group.Name,
            ["service"] = supplierService?.Name,
            ["expenseType"] = expenseType?.Name,
            ["expenseFund"] = expenseFund?.Name,
            ["inn"] = inn,
            ["legalAddress"] = legalAddress,
            ["contactPerson"] = contactPerson,
            ["phone"] = phone,
            ["email"] = email,
            ["startingBalance"] = startingBalance,
            ["startingDebt"] = startingDebt,
            ["comment"] = comment
        };

        if (servicesChanged)
        {
            oldValues["additionalServices"] = oldAdditionalServices;
            newValues["additionalServices"] = string.Join(", ", supplier.AdditionalServices.Where(item => !item.IsArchived).OrderBy(item => item.SupplierService.Name)
                .Select(item => $"{item.SupplierService.Name} ({item.ExpenseFund.Name})"));
        }

        supplier.Name = name;
        supplier.GroupId = group.Id;
        supplier.Group = group;
        supplier.SupplierServiceId = supplierService?.Id;
        supplier.SupplierService = supplierService;
        supplier.ExpenseTypeId = expenseType?.Id;
        supplier.ExpenseType = expenseType;
        supplier.ExpenseFundId = expenseFund?.Id;
        supplier.ExpenseFund = expenseFund;
        supplier.Inn = inn;
        supplier.LegalAddress = legalAddress;
        supplier.ContactPerson = contactPerson;
        supplier.Phone = phone;
        supplier.Email = email;
        supplier.StartingBalance = startingBalance;
        supplier.StartingDebt = startingDebt;
        supplier.Comment = comment;
        supplier.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.supplier_updated", "supplier", supplier.Id, $"Обновлен поставщик {supplier.Name}.", oldValues: oldValues, newValues: newValues);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<SupplierDto>.Success(await ToSupplierDtoWithDebtAsync(supplier, cancellationToken));
    }

    public async Task<DictionaryResult<SupplierDto>> ArchiveSupplierAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateArchiveReason<SupplierDto>(reason, out var archiveReason) is { } reasonError)
        {
            return reasonError;
        }

        var supplier = await supplierRepository.FindActiveWithGroupAsync(id, cancellationToken);
        if (supplier is null)
        {
            return DictionaryResult<SupplierDto>.Failure("supplier_not_found", "Поставщик не найден.");
        }

        supplier.IsArchived = true;
        supplier.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.supplier_archived", "supplier", supplier.Id, $"Архивирован поставщик {supplier.Name}.", archiveReason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<SupplierDto>.Success(ToSupplierDto(supplier));
    }

    public async Task<DictionaryResult<SupplierDto>> RestoreSupplierAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var supplier = await supplierRepository.FindArchivedWithGroupAsync(id, cancellationToken);
        if (supplier is null)
        {
            return DictionaryResult<SupplierDto>.Failure("supplier_not_found", "Поставщик не найден в архиве.");
        }

        if (supplier.Group.IsArchived)
        {
            return DictionaryResult<SupplierDto>.Failure("supplier_group_not_found", "Сначала восстановите группу поставщика.");
        }

        if (await supplierRepository.ActiveDuplicateExistsAsync(id, supplier.GroupId, supplier.Name, cancellationToken))
        {
            return DictionaryResult<SupplierDto>.Failure("supplier_duplicate", "Активный поставщик с таким названием уже существует в выбранной группе.");
        }

        supplier.IsArchived = false;
        supplier.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.supplier_restored", "supplier", supplier.Id, $"Восстановлен поставщик {supplier.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<SupplierDto>.Success(ToSupplierDto(supplier));
    }

    public Task<IReadOnlyList<OpeningBalanceAdjustmentDto>> GetSupplierOpeningBalanceAdjustmentsAsync(Guid id, CancellationToken cancellationToken) =>
        GetOpeningBalanceAdjustmentsAsync(OpeningBalanceAdjustmentTargetKinds.Supplier, id, cancellationToken);

    public async Task<DictionaryResult<OpeningBalanceAdjustmentDto>> AdjustSupplierOpeningBalanceAsync(
        Guid id,
        CreateOpeningBalanceAdjustmentRequest request,
        Guid? actorUserId,
        CancellationToken cancellationToken)
    {
        var validation = ValidateOpeningBalanceAdjustment(request);
        if (validation is not null)
        {
            return validation;
        }

        await using var updateLock = await openingBalanceAdjustmentRepository.AcquireUpdateLockAsync(
            OpeningBalanceAdjustmentTargetKinds.Supplier, id, cancellationToken);
        var supplier = await supplierRepository.FindActiveWithGroupAsync(id, cancellationToken);
        if (supplier is null)
        {
            return DictionaryResult<OpeningBalanceAdjustmentDto>.Failure("supplier_not_found", "Поставщик не найден.");
        }

        return await SaveOpeningBalanceAdjustmentAsync(
            OpeningBalanceAdjustmentTargetKinds.Supplier,
            supplier.Id,
            supplier.Name,
            supplier.StartingBalance,
            null,
            request,
            actorUserId,
            (amount, _) =>
            {
                supplier.StartingBalance = amount;
                supplier.StartingDebt = Math.Max(amount, 0m);
            },
            () => supplier.UpdatedAtUtc = DateTimeOffset.UtcNow,
            cancellationToken);
    }

    public async Task<IReadOnlyList<SupplierContactDto>> GetSupplierContactsAsync(Guid? supplierId, string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var contacts = await supplierContactRepository.GetListAsync(supplierId, normalizedSearch, includeArchived, NormalizeListLimit(limit), cancellationToken);
        return contacts.Select(ToSupplierContactDto).ToList();
    }

    public async Task<PagedResult<SupplierContactDto>> GetSupplierContactsPageAsync(Guid? supplierId, string? search, int? offset, int? limit, string? sortBy, string? sortDirection, CancellationToken cancellationToken, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var normalizedOffset = NormalizeListOffset(offset);
        var normalizedLimit = NormalizeListLimit(limit);
        var normalizedSortBy = sortBy?.Trim() switch
        {
            "supplier" => "supplier",
            "position" => "position",
            "status" => "status",
            _ => "fullName"
        };
        var sortDescending = string.Equals(sortDirection?.Trim(), "desc", StringComparison.OrdinalIgnoreCase);
        var page = await supplierContactRepository.GetPageAsync(supplierId, normalizedSearch, includeArchived, normalizedOffset, normalizedLimit, normalizedSortBy, sortDescending, cancellationToken);
        return new PagedResult<SupplierContactDto>(page.Items.Select(ToSupplierContactDto).ToList(), page.TotalCount, normalizedOffset, normalizedLimit);
    }

    public async Task<DictionaryResult<SupplierContactDto>> CreateSupplierContactAsync(UpsertSupplierContactRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (!PhoneNumberNormalizer.TryNormalize(request.Phone, out var phone))
        {
            return InvalidPhone<SupplierContactDto>();
        }

        var supplier = await supplierRepository.FindActiveWithGroupAsync(request.SupplierId, cancellationToken);
        if (supplier is null)
        {
            return DictionaryResult<SupplierContactDto>.Failure("supplier_not_found", "Поставщик не найден.");
        }

        var contact = new SupplierContact { FullName = request.FullName.Trim(), SupplierId = supplier.Id, Supplier = supplier };
        ApplySupplierContact(contact, request, phone);
        supplierContactRepository.Add(contact);
        AddAudit(actorUserId, "dictionary.supplier_contact_created", "supplier_contact", contact.Id, $"Создан контакт {contact.FullName} поставщика {supplier.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<SupplierContactDto>.Success(ToSupplierContactDto(contact));
    }

    public async Task<DictionaryResult<SupplierContactDto>> UpdateSupplierContactAsync(Guid id, UpsertSupplierContactRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (!PhoneNumberNormalizer.TryNormalize(request.Phone, out var phone))
        {
            return InvalidPhone<SupplierContactDto>();
        }

        var contact = await supplierContactRepository.FindActiveWithSupplierAsync(id, cancellationToken);
        if (contact is null)
        {
            return DictionaryResult<SupplierContactDto>.Failure("supplier_contact_not_found", "Контакт поставщика не найден.");
        }

        var supplier = await supplierRepository.FindActiveWithGroupAsync(request.SupplierId, cancellationToken);
        if (supplier is null)
        {
            return DictionaryResult<SupplierContactDto>.Failure("supplier_not_found", "Поставщик не найден.");
        }

        if (SupplierContactMatches(contact, request, supplier.Id, phone))
        {
            return DictionaryResult<SupplierContactDto>.Success(ToSupplierContactDto(contact));
        }

        var oldValues = ToSupplierContactAuditValues(contact);
        contact.SupplierId = supplier.Id;
        contact.Supplier = supplier;
        ApplySupplierContact(contact, request, phone);
        contact.UpdatedAtUtc = DateTimeOffset.UtcNow;
        var newValues = ToSupplierContactAuditValues(contact);

        AddAudit(actorUserId, "dictionary.supplier_contact_updated", "supplier_contact", contact.Id, $"Обновлен контакт {contact.FullName} поставщика {supplier.Name}.", oldValues: oldValues, newValues: newValues);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<SupplierContactDto>.Success(ToSupplierContactDto(contact));
    }

    public async Task<DictionaryResult<SupplierContactDto>> ArchiveSupplierContactAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateArchiveReason<SupplierContactDto>(reason, out var archiveReason) is { } reasonError)
        {
            return reasonError;
        }

        var contact = await supplierContactRepository.FindActiveWithSupplierAsync(id, cancellationToken);
        if (contact is null)
        {
            return DictionaryResult<SupplierContactDto>.Failure("supplier_contact_not_found", "Контакт поставщика не найден.");
        }

        contact.IsArchived = true;
        contact.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.supplier_contact_archived", "supplier_contact", contact.Id, $"Архивирован контакт {contact.FullName} поставщика {contact.Supplier.Name}.", archiveReason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<SupplierContactDto>.Success(ToSupplierContactDto(contact));
    }

    public async Task<DictionaryResult<SupplierContactDto>> RestoreSupplierContactAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var contact = await supplierContactRepository.FindArchivedWithSupplierGroupAsync(id, cancellationToken);
        if (contact is null)
        {
            return DictionaryResult<SupplierContactDto>.Failure("supplier_contact_not_found", "Контакт поставщика не найден в архиве.");
        }

        if (contact.Supplier.IsArchived)
        {
            if (contact.Supplier.Group.IsArchived)
            {
                return DictionaryResult<SupplierContactDto>.Failure("supplier_group_not_found", "Сначала восстановите группу поставщика.");
            }

            if (await supplierRepository.ActiveDuplicateExistsAsync(contact.Supplier.Id, contact.Supplier.GroupId, contact.Supplier.Name, cancellationToken))
            {
                return DictionaryResult<SupplierContactDto>.Failure("supplier_duplicate", "Активный поставщик с таким названием уже существует в выбранной группе.");
            }

            contact.Supplier.IsArchived = false;
            contact.Supplier.UpdatedAtUtc = DateTimeOffset.UtcNow;
            AddAudit(actorUserId, "dictionary.supplier_restored", "supplier", contact.Supplier.Id, $"Восстановлен поставщик {contact.Supplier.Name} при восстановлении контакта.");
        }

        contact.IsArchived = false;
        contact.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.supplier_contact_restored", "supplier_contact", contact.Id, $"Восстановлен контакт {contact.FullName} поставщика {contact.Supplier.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<SupplierContactDto>.Success(ToSupplierContactDto(contact));
    }

    public async Task<IReadOnlyList<StaffDepartmentDto>> GetStaffDepartmentsAsync(CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
    {
        var departments = await staffDepartmentRepository.GetListAsync(includeArchived, NormalizeListLimit(limit), cancellationToken);
        return departments.Select(ToStaffDepartmentDto).ToList();
    }

    public Task<IReadOnlyList<StaffDepartmentSalaryFundDto>> GetStaffDepartmentSalaryFundAsync(CancellationToken cancellationToken) =>
        staffDepartmentRepository.GetSalaryFundAsync(cancellationToken);

    public async Task<DictionaryResult<StaffDepartmentDto>> CreateStaffDepartmentAsync(UpsertStaffDepartmentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (await staffDepartmentRepository.ActiveDuplicateExistsAsync(null, name, cancellationToken))
        {
            return DictionaryResult<StaffDepartmentDto>.Failure("staff_department_duplicate", "Отдел с таким названием уже существует.");
        }

        var department = new StaffDepartment { Name = name };
        staffDepartmentRepository.Add(department);
        AddAudit(actorUserId, "dictionary.staff_department_created", "staff_department", department.Id, $"Создан отдел {department.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<StaffDepartmentDto>.Success(new StaffDepartmentDto(department.Id, department.Name, department.IsArchived));
    }

    public async Task<DictionaryResult<StaffDepartmentDto>> UpdateStaffDepartmentAsync(Guid id, UpsertStaffDepartmentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var department = await staffDepartmentRepository.FindActiveAsync(id, cancellationToken);
        if (department is null)
        {
            return DictionaryResult<StaffDepartmentDto>.Failure("staff_department_not_found", "Отдел не найден.");
        }

        var name = request.Name.Trim();
        if (await staffDepartmentRepository.ActiveDuplicateExistsAsync(id, name, cancellationToken))
        {
            return DictionaryResult<StaffDepartmentDto>.Failure("staff_department_duplicate", "Отдел с таким названием уже существует.");
        }

        if (StringEquals(department.Name, name))
        {
            return DictionaryResult<StaffDepartmentDto>.Success(new StaffDepartmentDto(department.Id, department.Name, department.IsArchived));
        }

        var oldValues = new Dictionary<string, object?> { ["name"] = department.Name };
        var newValues = new Dictionary<string, object?> { ["name"] = name };
        department.Name = name;
        department.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.staff_department_updated", "staff_department", department.Id, $"Обновлен отдел {department.Name}.", oldValues: oldValues, newValues: newValues);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<StaffDepartmentDto>.Success(new StaffDepartmentDto(department.Id, department.Name, department.IsArchived));
    }

    public async Task<DictionaryResult<StaffDepartmentDto>> ArchiveStaffDepartmentAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateArchiveReason<StaffDepartmentDto>(reason, out var archiveReason) is { } reasonError)
        {
            return reasonError;
        }

        var department = await staffDepartmentRepository.FindActiveAsync(id, cancellationToken);
        if (department is null)
        {
            return DictionaryResult<StaffDepartmentDto>.Failure("staff_department_not_found", "Отдел не найден.");
        }

        if (await staffDepartmentRepository.HasActiveMembersAsync(id, cancellationToken))
        {
            return DictionaryResult<StaffDepartmentDto>.Failure("staff_department_used", "В отделе есть активные сотрудники.");
        }

        department.IsArchived = true;
        department.UpdatedAtUtc = DateTimeOffset.UtcNow;
        AddAudit(actorUserId, "dictionary.staff_department_archived", "staff_department", department.Id, $"Архивирован отдел {department.Name}.", archiveReason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<StaffDepartmentDto>.Success(new StaffDepartmentDto(department.Id, department.Name, department.IsArchived));
    }

    public async Task<DictionaryResult<StaffDepartmentDto>> RestoreStaffDepartmentAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var department = await staffDepartmentRepository.FindArchivedAsync(id, cancellationToken);
        if (department is null)
        {
            return DictionaryResult<StaffDepartmentDto>.Failure("staff_department_not_found", "Отдел не найден в архиве.");
        }

        if (await staffDepartmentRepository.ActiveDuplicateExistsAsync(id, department.Name, cancellationToken))
        {
            return DictionaryResult<StaffDepartmentDto>.Failure("staff_department_duplicate", "Активный отдел с таким названием уже существует.");
        }

        department.IsArchived = false;
        department.UpdatedAtUtc = DateTimeOffset.UtcNow;
        AddAudit(actorUserId, "dictionary.staff_department_restored", "staff_department", department.Id, $"Восстановлен отдел {department.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<StaffDepartmentDto>.Success(new StaffDepartmentDto(department.Id, department.Name, department.IsArchived));
    }

    public async Task<IReadOnlyList<StaffMemberDto>> GetStaffMembersAsync(Guid? departmentId, string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var members = await staffMemberRepository.GetListAsync(departmentId, normalizedSearch, includeArchived, NormalizeListLimit(limit), cancellationToken);
        return members.Select(ToStaffMemberDto).ToList();
    }

    public async Task<PagedResult<StaffMemberDto>> GetStaffMembersPageAsync(Guid? departmentId, string? search, int? offset, int? limit, string? sortBy, string? sortDirection, CancellationToken cancellationToken, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var normalizedOffset = NormalizeListOffset(offset);
        var normalizedLimit = NormalizeListLimit(limit);
        var normalizedSortBy = sortBy?.Trim() switch
        {
            "department" => "department",
            "rate" => "rate",
            _ => "fullName"
        };
        var sortDescending = string.Equals(sortDirection?.Trim(), "desc", StringComparison.OrdinalIgnoreCase);
        var page = await staffMemberRepository.GetPageAsync(departmentId, normalizedSearch, includeArchived, normalizedOffset, normalizedLimit, normalizedSortBy, sortDescending, cancellationToken);
        return new PagedResult<StaffMemberDto>(page.Items.Select(ToStaffMemberDto).ToList(), page.TotalCount, normalizedOffset, normalizedLimit);
    }

    public async Task<DictionaryResult<StaffMemberDto>> CreateStaffMemberAsync(UpsertStaffMemberRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var employmentStartDate = request.EmploymentStartDate ?? MonthPeriod.Normalize(businessDateProvider.Today);
        if (request.EmploymentEndDate < employmentStartDate)
        {
            return DictionaryResult<StaffMemberDto>.Failure("staff_employment_period_invalid", "Дата увольнения не может быть раньше даты принятия.");
        }

        var department = await staffDepartmentRepository.FindActiveAsync(request.DepartmentId, cancellationToken);
        if (department is null)
        {
            return DictionaryResult<StaffMemberDto>.Failure("staff_department_not_found", "Отдел не найден.");
        }

        var member = new StaffMember
        {
            FullName = request.FullName.Trim(),
            DepartmentId = department.Id,
            Department = department,
            Rate = MoneyMath.RoundMoney(request.Rate)
        };

        staffMemberRepository.Add(member);
        var currentMonth = MonthPeriod.Normalize(employmentStartDate);
        staffMemberRepository.AddSalaryRatePeriod(new StaffSalaryRatePeriod
        {
            StaffMember = member,
            EffectiveFrom = currentMonth,
            Rate = member.Rate
        });
        staffMemberRepository.AddEmploymentPeriod(new StaffEmploymentPeriod
        {
            StaffMember = member,
            EffectiveFrom = employmentStartDate,
            EffectiveTo = request.EmploymentEndDate
        });
        AddAudit(actorUserId, "dictionary.staff_member_created", "staff_member", member.Id, $"Создан сотрудник {member.FullName}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<StaffMemberDto>.Success(ToStaffMemberDto(member));
    }

    public async Task<DictionaryResult<StaffMemberDto>> UpdateStaffMemberAsync(Guid id, UpsertStaffMemberRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var member = await staffMemberRepository.FindActiveAsync(id, cancellationToken);
        if (member is null)
        {
            return DictionaryResult<StaffMemberDto>.Failure("staff_member_not_found", "Сотрудник не найден.");
        }

        var department = await staffDepartmentRepository.FindActiveAsync(request.DepartmentId, cancellationToken);
        if (department is null)
        {
            return DictionaryResult<StaffMemberDto>.Failure("staff_department_not_found", "Отдел не найден.");
        }

        var fullName = request.FullName.Trim();
        var rate = MoneyMath.RoundMoney(request.Rate);
        var employmentPeriod = member.EmploymentPeriods.OrderByDescending(period => period.EffectiveFrom).FirstOrDefault();
        var employmentDatesSupplied = request.EmploymentStartDate.HasValue;
        var employmentStartDate = request.EmploymentStartDate ?? employmentPeriod?.EffectiveFrom ?? businessDateProvider.ToBusinessDate(member.CreatedAtUtc);
        var employmentEndDate = employmentDatesSupplied ? request.EmploymentEndDate : employmentPeriod?.EffectiveTo;
        if (employmentEndDate < employmentStartDate)
        {
            return DictionaryResult<StaffMemberDto>.Failure("staff_employment_period_invalid", "Дата увольнения не может быть раньше даты принятия.");
        }

        var effectiveFrom = MonthPeriod.Normalize(request.RateEffectiveFrom ?? businessDateProvider.Today);
        var employmentStartMonth = MonthPeriod.Normalize(employmentStartDate);
        if (request.RateEffectiveFrom.HasValue &&
            (effectiveFrom < employmentStartMonth ||
                (employmentEndDate.HasValue && effectiveFrom > MonthPeriod.Normalize(employmentEndDate.Value))))
        {
            return DictionaryResult<StaffMemberDto>.Failure("staff_salary_rate_month_invalid", "Месяц ставки должен входить в период работы сотрудника.");
        }

        var ratePeriod = member.SalaryRatePeriods.SingleOrDefault(period => period.EffectiveFrom == effectiveFrom);
        var rateChanged = request.RateEffectiveFrom.HasValue ? ratePeriod?.Rate != rate : member.Rate != rate;
        var latestPeriod = member.SalaryRatePeriods.MaxBy(period => period.EffectiveFrom);
        var latestRate = rateChanged && (latestPeriod is null || latestPeriod.EffectiveFrom <= effectiveFrom) ? rate : member.Rate;
        if (StringEquals(member.FullName, fullName) && member.DepartmentId == department.Id && !rateChanged &&
            employmentPeriod?.EffectiveFrom == employmentStartDate && employmentPeriod?.EffectiveTo == employmentEndDate)
        {
            return DictionaryResult<StaffMemberDto>.Success(ToStaffMemberDto(member));
        }

        var oldValues = new Dictionary<string, object?>
        {
            ["fullName"] = member.FullName,
            ["department"] = member.Department.Name,
            ["rate"] = member.Rate,
            ["employmentStartDate"] = employmentPeriod?.EffectiveFrom,
            ["employmentEndDate"] = employmentPeriod?.EffectiveTo
        };
        var newValues = new Dictionary<string, object?>
        {
            ["fullName"] = fullName,
            ["department"] = department.Name,
            ["rate"] = latestRate,
            ["employmentStartDate"] = employmentStartDate,
            ["employmentEndDate"] = employmentEndDate
        };

        member.FullName = fullName;
        member.DepartmentId = department.Id;
        member.Department = department;
        member.Rate = latestRate;
        member.UpdatedAtUtc = DateTimeOffset.UtcNow;

        if (employmentPeriod is null)
        {
            employmentPeriod = new StaffEmploymentPeriod
            {
                StaffMemberId = member.Id,
                EffectiveFrom = employmentStartDate,
                EffectiveTo = employmentEndDate
            };
            staffMemberRepository.AddEmploymentPeriod(employmentPeriod);
        }
        else
        {
            employmentPeriod.EffectiveFrom = employmentStartDate;
            employmentPeriod.EffectiveTo = employmentEndDate;
        }

        if (rateChanged)
        {
            oldValues["rateEffectiveFrom"] = ratePeriod?.EffectiveFrom;
            oldValues["periodRate"] = ratePeriod?.Rate;
            newValues["rateEffectiveFrom"] = effectiveFrom;
            newValues["periodRate"] = rate;
            if (ratePeriod is null)
            {
                staffMemberRepository.AddSalaryRatePeriod(new StaffSalaryRatePeriod
                {
                    StaffMemberId = member.Id,
                    EffectiveFrom = effectiveFrom,
                    Rate = rate
                });
            }
            else
            {
                ratePeriod.Rate = rate;
            }
        }

        AddAudit(actorUserId, "dictionary.staff_member_updated", "staff_member", member.Id, $"Обновлен сотрудник {member.FullName}.", oldValues: oldValues, newValues: newValues);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<StaffMemberDto>.Success(ToStaffMemberDto(member));
    }

    public async Task<DictionaryResult<StaffMemberDto>> ArchiveStaffMemberAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateArchiveReason<StaffMemberDto>(reason, out var archiveReason) is { } reasonError)
        {
            return reasonError;
        }

        var member = await staffMemberRepository.FindActiveAsync(id, cancellationToken);
        if (member is null)
        {
            return DictionaryResult<StaffMemberDto>.Failure("staff_member_not_found", "Сотрудник не найден.");
        }

        member.IsArchived = true;
        member.UpdatedAtUtc = DateTimeOffset.UtcNow;
        var employmentPeriod = await staffMemberRepository.FindOpenEmploymentPeriodAsync(member.Id, cancellationToken);
        if (employmentPeriod is null)
        {
            employmentPeriod = new StaffEmploymentPeriod
            {
                StaffMemberId = member.Id,
                EffectiveFrom = MonthPeriod.Normalize(businessDateProvider.ToBusinessDate(member.CreatedAtUtc))
            };
            staffMemberRepository.AddEmploymentPeriod(employmentPeriod);
        }
        var archiveDate = businessDateProvider.Today;
        employmentPeriod.EffectiveTo = archiveDate < employmentPeriod.EffectiveFrom ? employmentPeriod.EffectiveFrom : archiveDate;
        AddAudit(actorUserId, "dictionary.staff_member_archived", "staff_member", member.Id, $"Архивирован сотрудник {member.FullName}.", archiveReason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<StaffMemberDto>.Success(ToStaffMemberDto(member));
    }

    public async Task<DictionaryResult<StaffMemberDto>> RestoreStaffMemberAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var member = await staffMemberRepository.FindArchivedAsync(id, cancellationToken);
        if (member is null)
        {
            return DictionaryResult<StaffMemberDto>.Failure("staff_member_not_found", "Сотрудник не найден в архиве.");
        }

        if (member.Department.IsArchived)
        {
            return DictionaryResult<StaffMemberDto>.Failure("staff_department_not_found", "Сначала восстановите отдел сотрудника.");
        }

        member.IsArchived = false;
        member.UpdatedAtUtc = DateTimeOffset.UtcNow;
        var restoreDate = businessDateProvider.Today;
        var latestEmploymentPeriod = await staffMemberRepository.FindLatestEmploymentPeriodAsync(member.Id, cancellationToken);
        if (latestEmploymentPeriod?.EffectiveTo is not null &&
            MonthPeriod.Normalize(latestEmploymentPeriod.EffectiveTo.Value) == MonthPeriod.Normalize(restoreDate))
        {
            latestEmploymentPeriod.EffectiveTo = null;
        }
        else if (latestEmploymentPeriod?.EffectiveTo is null)
        {
            // Backward-compatible data may already contain an open interval.
        }
        else
        {
            staffMemberRepository.AddEmploymentPeriod(new StaffEmploymentPeriod
            {
                StaffMemberId = member.Id,
                EffectiveFrom = restoreDate
            });
        }
        AddAudit(actorUserId, "dictionary.staff_member_restored", "staff_member", member.Id, $"Восстановлен сотрудник {member.FullName}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<StaffMemberDto>.Success(ToStaffMemberDto(member));
    }

    public async Task<IReadOnlyList<AccountingTypeDto>> GetIncomeTypesAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var incomeTypes = await incomeTypeRepository.GetListAsync(normalizedSearch, includeArchived, NormalizeListLimit(limit), cancellationToken);
        return incomeTypes.Select(ToAccountingTypeDto).ToList();
    }

    public async Task<PagedResult<AccountingTypeDto>> GetIncomeTypesPageAsync(string? search, int? offset, int? limit, CancellationToken cancellationToken, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var normalizedOffset = NormalizeListOffset(offset);
        var normalizedLimit = NormalizeListLimit(limit);
        var page = await incomeTypeRepository.GetPageAsync(normalizedSearch, includeArchived, normalizedOffset, normalizedLimit, cancellationToken);
        return new PagedResult<AccountingTypeDto>(page.Items.Select(ToAccountingTypeDto).ToList(), page.TotalCount, normalizedOffset, normalizedLimit);
    }

    public async Task<DictionaryResult<AccountingTypeDto>> CreateIncomeTypeAsync(UpsertAccountingTypeRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var code = AccountingTypeCodePolicy.Normalize(request.Code);
        if (!AccountingTypeCodePolicy.IsValid(code))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_code_invalid", "Код вида поступления должен начинаться с латинской буквы и содержать только строчные латинские буквы, цифры и знак подчёркивания.");
        }

        if (code is not null && AccountingTypeCodePolicy.IsReservedIncomeCode(code))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_code_reserved", "Этот код зарезервирован для системного вида поступления.");
        }

        if (await incomeTypeRepository.ActiveDuplicateExistsAsync(null, name, cancellationToken))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_duplicate", "Вид поступления с таким названием уже существует.");
        }

        var incomeType = new IncomeType
        {
            Name = name,
            Code = code
        };

        if (code is not null && await incomeTypeRepository.ActiveCodeExistsAsync(null, code, cancellationToken))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_code_duplicate", "Активный вид поступления с таким кодом уже существует.");
        }

        var defaultFund = (await fundRepository.GetFundsAsync(cancellationToken))
            .FirstOrDefault(fund => fund.AllowOperations && fund.NormalizedName == "ПРОЧЕЕ");
        if (defaultFund is not null)
        {
            incomeType.DestinationFundId = defaultFund.Id;
        }

        incomeTypeRepository.Add(incomeType);
        AddAudit(actorUserId, "dictionary.income_type_created", "income_type", incomeType.Id, $"Создан вид поступления {incomeType.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var createdDto = ToAccountingTypeDto(incomeType) with
        {
            DestinationFundName = defaultFund?.Name
        };
        return DictionaryResult<AccountingTypeDto>.Success(createdDto);
    }

    public async Task<DictionaryResult<AccountingTypeDto>> UpdateIncomeTypeAsync(Guid id, UpsertAccountingTypeRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var incomeType = await incomeTypeRepository.FindActiveAsync(id, cancellationToken);
        if (incomeType is null)
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_not_found", "Вид поступления не найден.");
        }

        if (incomeType.IsSystem)
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_system", "Системный вид поступления нельзя изменять.");
        }

        var name = request.Name.Trim();
        if (await incomeTypeRepository.ActiveDuplicateExistsAsync(id, name, cancellationToken))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_duplicate", "Вид поступления с таким названием уже существует.");
        }

        var code = AccountingTypeCodePolicy.Normalize(request.Code);
        if (!AccountingTypeCodePolicy.IsValid(code))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_code_invalid", "Код вида поступления должен начинаться с латинской буквы и содержать только строчные латинские буквы, цифры и знак подчёркивания.");
        }

        if (code is not null && AccountingTypeCodePolicy.IsReservedIncomeCode(code))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_code_reserved", "Этот код зарезервирован для системного вида поступления.");
        }

        if (code is not null && await incomeTypeRepository.ActiveCodeExistsAsync(id, code, cancellationToken))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_code_duplicate", "Активный вид поступления с таким кодом уже существует.");
        }

        if (AccountingTypeMatches(incomeType, name, code))
        {
            return DictionaryResult<AccountingTypeDto>.Success(ToAccountingTypeDto(incomeType));
        }

        var oldValues = new Dictionary<string, object?>
        {
            ["name"] = incomeType.Name,
            ["code"] = incomeType.Code
        };
        var newValues = new Dictionary<string, object?>
        {
            ["name"] = name,
            ["code"] = code
        };

        incomeType.Name = name;
        incomeType.Code = code;
        incomeType.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.income_type_updated", "income_type", incomeType.Id, $"Обновлен вид поступления {incomeType.Name}.", oldValues: oldValues, newValues: newValues);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<AccountingTypeDto>.Success(ToAccountingTypeDto(incomeType));
    }

    public async Task<DictionaryResult<AccountingTypeDto>> ArchiveIncomeTypeAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateArchiveReason<AccountingTypeDto>(reason, out var archiveReason) is { } reasonError)
        {
            return reasonError;
        }

        var incomeType = await incomeTypeRepository.FindActiveAsync(id, cancellationToken);
        if (incomeType is null)
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_not_found", "Вид поступления не найден.");
        }

        if (incomeType.IsSystem)
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_system", "Системный вид поступления нельзя архивировать.");
        }

        if (await incomeTypeRepository.HasActiveServiceAssignmentsAsync(id, cancellationToken))
        {
            return DictionaryResult<AccountingTypeDto>.Failure(
                "income_type_has_active_services",
                "Сначала назначьте услугам другой вид поступления или архивируйте эти услуги.");
        }

        incomeType.IsArchived = true;
        incomeType.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.income_type_archived", "income_type", incomeType.Id, $"Архивирован вид поступления {incomeType.Name}.", archiveReason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<AccountingTypeDto>.Success(ToAccountingTypeDto(incomeType));
    }

    public async Task<DictionaryResult<AccountingTypeDto>> RestoreIncomeTypeAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var incomeType = await incomeTypeRepository.FindArchivedAsync(id, cancellationToken);
        if (incomeType is null)
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_not_found", "Вид поступления не найден в архиве.");
        }

        if (await incomeTypeRepository.ActiveDuplicateExistsAsync(id, incomeType.Name, cancellationToken))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_duplicate", "Активный вид поступления с таким названием уже существует.");
        }

        var code = AccountingTypeCodePolicy.Normalize(incomeType.Code);
        if (!AccountingTypeCodePolicy.IsValid(code))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_code_invalid", "Исправьте код архивного вида поступления перед восстановлением.");
        }

        if (!incomeType.IsSystem && code is not null && AccountingTypeCodePolicy.IsReservedIncomeCode(code))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_code_reserved", "Этот код зарезервирован для системного вида поступления.");
        }

        if (code is not null && await incomeTypeRepository.ActiveCodeExistsAsync(id, code, cancellationToken))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("income_type_code_duplicate", "Активный вид поступления с таким кодом уже существует.");
        }

        incomeType.Code = code;
        incomeType.IsArchived = false;
        incomeType.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.income_type_restored", "income_type", incomeType.Id, $"Восстановлен вид поступления {incomeType.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<AccountingTypeDto>.Success(ToAccountingTypeDto(incomeType));
    }

    public async Task<IReadOnlyList<AccountingTypeDto>> GetExpenseTypesAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var expenseTypes = await expenseTypeRepository.GetListAsync(normalizedSearch, includeArchived, NormalizeListLimit(limit), cancellationToken);
        return expenseTypes.Select(ToAccountingTypeDto).ToList();
    }

    public async Task<PagedResult<AccountingTypeDto>> GetExpenseTypesPageAsync(string? search, int? offset, int? limit, CancellationToken cancellationToken, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var normalizedOffset = NormalizeListOffset(offset);
        var normalizedLimit = NormalizeListLimit(limit);
        var page = await expenseTypeRepository.GetPageAsync(normalizedSearch, includeArchived, normalizedOffset, normalizedLimit, cancellationToken);
        return new PagedResult<AccountingTypeDto>(page.Items.Select(ToAccountingTypeDto).ToList(), page.TotalCount, normalizedOffset, normalizedLimit);
    }

    public async Task<DictionaryResult<AccountingTypeDto>> CreateExpenseTypeAsync(UpsertAccountingTypeRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var code = AccountingTypeCodePolicy.Normalize(request.Code);
        if (!AccountingTypeCodePolicy.IsValid(code))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_code_invalid", "Код статьи расхода должен начинаться с латинской буквы и содержать только строчные латинские буквы, цифры и знак подчёркивания.");
        }

        if (code is not null && AccountingTypeCodePolicy.IsReservedExpenseCode(code))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_code_reserved", "Этот код зарезервирован для системной статьи расхода.");
        }

        if (await expenseTypeRepository.ActiveDuplicateExistsAsync(null, name, cancellationToken))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_duplicate", "Статья расхода с таким названием уже существует.");
        }

        var expenseType = new ExpenseType
        {
            Name = name,
            Code = code
        };

        if (code is not null && await expenseTypeRepository.ActiveCodeExistsAsync(null, code, cancellationToken))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_code_duplicate", "Активная статья расхода с таким кодом уже существует.");
        }

        expenseTypeRepository.Add(expenseType);
        AddAudit(actorUserId, "dictionary.expense_type_created", "expense_type", expenseType.Id, $"Создана статья расхода {expenseType.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<AccountingTypeDto>.Success(new AccountingTypeDto(expenseType.Id, expenseType.Name, expenseType.Code, expenseType.IsSystem, expenseType.IsArchived));
    }

    public async Task<DictionaryResult<AccountingTypeDto>> UpdateExpenseTypeAsync(Guid id, UpsertAccountingTypeRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var expenseType = await expenseTypeRepository.FindActiveAsync(id, cancellationToken);
        if (expenseType is null)
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_not_found", "Статья расхода не найдена.");
        }

        if (expenseType.IsSystem)
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_system", "Системную статью расхода нельзя изменять.");
        }

        var name = request.Name.Trim();
        if (await expenseTypeRepository.ActiveDuplicateExistsAsync(id, name, cancellationToken))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_duplicate", "Статья расхода с таким названием уже существует.");
        }

        var code = AccountingTypeCodePolicy.Normalize(request.Code);
        if (!AccountingTypeCodePolicy.IsValid(code))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_code_invalid", "Код статьи расхода должен начинаться с латинской буквы и содержать только строчные латинские буквы, цифры и знак подчёркивания.");
        }

        if (code is not null && AccountingTypeCodePolicy.IsReservedExpenseCode(code))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_code_reserved", "Этот код зарезервирован для системной статьи расхода.");
        }

        if (code is not null && await expenseTypeRepository.ActiveCodeExistsAsync(id, code, cancellationToken))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_code_duplicate", "Активная статья расхода с таким кодом уже существует.");
        }

        if (AccountingTypeMatches(expenseType, name, code))
        {
            return DictionaryResult<AccountingTypeDto>.Success(new AccountingTypeDto(expenseType.Id, expenseType.Name, expenseType.Code, expenseType.IsSystem, expenseType.IsArchived));
        }

        var oldValues = new Dictionary<string, object?>
        {
            ["name"] = expenseType.Name,
            ["code"] = expenseType.Code
        };
        var newValues = new Dictionary<string, object?>
        {
            ["name"] = name,
            ["code"] = code
        };

        expenseType.Name = name;
        expenseType.Code = code;
        expenseType.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.expense_type_updated", "expense_type", expenseType.Id, $"Обновлена статья расхода {expenseType.Name}.", oldValues: oldValues, newValues: newValues);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<AccountingTypeDto>.Success(new AccountingTypeDto(expenseType.Id, expenseType.Name, expenseType.Code, expenseType.IsSystem, expenseType.IsArchived));
    }

    public async Task<DictionaryResult<AccountingTypeDto>> ArchiveExpenseTypeAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateArchiveReason<AccountingTypeDto>(reason, out var archiveReason) is { } reasonError)
        {
            return reasonError;
        }

        var expenseType = await expenseTypeRepository.FindActiveAsync(id, cancellationToken);
        if (expenseType is null)
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_not_found", "Статья расхода не найдена.");
        }

        if (expenseType.IsSystem)
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_system", "Системную статью расхода нельзя архивировать.");
        }

        if (await expenseTypeRepository.HasActiveServiceAssignmentsAsync(id, cancellationToken))
        {
            return DictionaryResult<AccountingTypeDto>.Failure(
                "expense_type_has_active_services",
                "Сначала назначьте услугам другую статью расхода или архивируйте эти услуги.");
        }

        expenseType.IsArchived = true;
        expenseType.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.expense_type_archived", "expense_type", expenseType.Id, $"Архивирована статья расхода {expenseType.Name}.", archiveReason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<AccountingTypeDto>.Success(new AccountingTypeDto(expenseType.Id, expenseType.Name, expenseType.Code, expenseType.IsSystem, expenseType.IsArchived));
    }

    public async Task<DictionaryResult<AccountingTypeDto>> RestoreExpenseTypeAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var expenseType = await expenseTypeRepository.FindArchivedAsync(id, cancellationToken);
        if (expenseType is null)
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_not_found", "Статья расхода не найдена в архиве.");
        }

        if (await expenseTypeRepository.ActiveDuplicateExistsAsync(id, expenseType.Name, cancellationToken))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_duplicate", "Активная статья расхода с таким названием уже существует.");
        }

        var code = AccountingTypeCodePolicy.Normalize(expenseType.Code);
        if (!AccountingTypeCodePolicy.IsValid(code))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_code_invalid", "Исправьте код архивной статьи расхода перед восстановлением.");
        }

        if (!expenseType.IsSystem && code is not null && AccountingTypeCodePolicy.IsReservedExpenseCode(code))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_code_reserved", "Этот код зарезервирован для системной статьи расхода.");
        }

        if (code is not null && await expenseTypeRepository.ActiveCodeExistsAsync(id, code, cancellationToken))
        {
            return DictionaryResult<AccountingTypeDto>.Failure("expense_type_code_duplicate", "Активная статья расхода с таким кодом уже существует.");
        }

        expenseType.Code = code;
        expenseType.IsArchived = false;
        expenseType.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.expense_type_restored", "expense_type", expenseType.Id, $"Восстановлена статья расхода {expenseType.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<AccountingTypeDto>.Success(new AccountingTypeDto(expenseType.Id, expenseType.Name, expenseType.Code, expenseType.IsSystem, expenseType.IsArchived));
    }

    public async Task<IReadOnlyList<MeasurementUnitDto>> GetMeasurementUnitsAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
    {
        var units = await measurementUnitRepository.GetListAsync(NormalizeSearch(search), includeArchived, NormalizeListLimit(limit), cancellationToken);
        return units.Select(ToMeasurementUnitDto).ToList();
    }

    public async Task<PagedResult<MeasurementUnitDto>> GetMeasurementUnitsPageAsync(string? search, int? offset, int? limit, CancellationToken cancellationToken, bool includeArchived = false)
    {
        var normalizedOffset = NormalizeListOffset(offset);
        var normalizedLimit = NormalizeListLimit(limit);
        var page = await measurementUnitRepository.GetPageAsync(NormalizeSearch(search), includeArchived, normalizedOffset, normalizedLimit, cancellationToken);
        return new PagedResult<MeasurementUnitDto>(page.Items.Select(ToMeasurementUnitDto).ToList(), page.TotalCount, normalizedOffset, normalizedLimit);
    }

    public async Task<DictionaryResult<MeasurementUnitDto>> CreateMeasurementUnitAsync(UpsertMeasurementUnitRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var nameValidation = ValidateMeasurementUnitName(request.Name);
        if (!nameValidation.Succeeded)
        {
            return DictionaryResult<MeasurementUnitDto>.Failure(nameValidation.ErrorCode!, nameValidation.ErrorMessage!);
        }

        var name = nameValidation.Value!;
        if (await measurementUnitRepository.ActiveDuplicateExistsAsync(null, name, cancellationToken))
        {
            return DictionaryResult<MeasurementUnitDto>.Failure("measurement_unit_duplicate", "Единица измерения с таким обозначением уже существует.");
        }

        var unit = new MeasurementUnit { Name = name };
        measurementUnitRepository.Add(unit);
        AddAudit(actorUserId, "dictionary.measurement_unit_created", "measurement_unit", unit.Id, $"Создана единица измерения {unit.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<MeasurementUnitDto>.Success(ToMeasurementUnitDto(unit));
    }

    public async Task<DictionaryResult<MeasurementUnitDto>> UpdateMeasurementUnitAsync(Guid id, UpsertMeasurementUnitRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var unit = await measurementUnitRepository.FindActiveAsync(id, cancellationToken);
        if (unit is null)
        {
            return DictionaryResult<MeasurementUnitDto>.Failure("measurement_unit_not_found", "Единица измерения не найдена.");
        }

        var nameValidation = ValidateMeasurementUnitName(request.Name);
        if (!nameValidation.Succeeded)
        {
            return DictionaryResult<MeasurementUnitDto>.Failure(nameValidation.ErrorCode!, nameValidation.ErrorMessage!);
        }

        var name = nameValidation.Value!;
        if (await measurementUnitRepository.ActiveDuplicateExistsAsync(id, name, cancellationToken))
        {
            return DictionaryResult<MeasurementUnitDto>.Failure("measurement_unit_duplicate", "Единица измерения с таким обозначением уже существует.");
        }

        if (string.Equals(unit.Name, name, StringComparison.Ordinal))
        {
            return DictionaryResult<MeasurementUnitDto>.Success(ToMeasurementUnitDto(unit));
        }

        var previousName = unit.Name;
        await measurementUnitRepository.RenameServiceAssignmentsAsync(previousName, name, cancellationToken);
        unit.Name = name;
        unit.UpdatedAtUtc = DateTimeOffset.UtcNow;
        AddAudit(
            actorUserId,
            "dictionary.measurement_unit_updated",
            "measurement_unit",
            unit.Id,
            $"Изменена единица измерения {unit.Name}.",
            oldValues: new Dictionary<string, object?> { ["name"] = previousName },
            newValues: new Dictionary<string, object?> { ["name"] = name });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<MeasurementUnitDto>.Success(ToMeasurementUnitDto(unit));
    }

    public async Task<DictionaryResult<MeasurementUnitDto>> ArchiveMeasurementUnitAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateArchiveReason<MeasurementUnitDto>(reason, out var archiveReason) is { } reasonError)
        {
            return reasonError;
        }

        var unit = await measurementUnitRepository.FindActiveAsync(id, cancellationToken);
        if (unit is null)
        {
            return DictionaryResult<MeasurementUnitDto>.Failure("measurement_unit_not_found", "Единица измерения не найдена.");
        }

        if (await measurementUnitRepository.HasActiveServiceAssignmentsAsync(unit.Name, cancellationToken))
        {
            return DictionaryResult<MeasurementUnitDto>.Failure("measurement_unit_in_use", "Единица используется действующими услугами. Сначала выберите для них другое обозначение.");
        }

        unit.IsArchived = true;
        unit.UpdatedAtUtc = DateTimeOffset.UtcNow;
        AddAudit(actorUserId, "dictionary.measurement_unit_archived", "measurement_unit", unit.Id, $"Архивирована единица измерения {unit.Name}.", archiveReason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<MeasurementUnitDto>.Success(ToMeasurementUnitDto(unit));
    }

    public async Task<DictionaryResult<MeasurementUnitDto>> RestoreMeasurementUnitAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var unit = await measurementUnitRepository.FindArchivedAsync(id, cancellationToken);
        if (unit is null)
        {
            return DictionaryResult<MeasurementUnitDto>.Failure("measurement_unit_not_found", "Единица измерения не найдена в архиве.");
        }

        if (await measurementUnitRepository.ActiveDuplicateExistsAsync(id, unit.Name, cancellationToken))
        {
            return DictionaryResult<MeasurementUnitDto>.Failure("measurement_unit_duplicate", "Единица измерения с таким обозначением уже существует.");
        }

        unit.IsArchived = false;
        unit.UpdatedAtUtc = DateTimeOffset.UtcNow;
        AddAudit(actorUserId, "dictionary.measurement_unit_restored", "measurement_unit", unit.Id, $"Восстановлена единица измерения {unit.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<MeasurementUnitDto>.Success(ToMeasurementUnitDto(unit));
    }

    public async Task<IReadOnlyList<TariffDto>> GetTariffsAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var tariffs = await tariffRepository.GetListAsync(normalizedSearch, includeArchived, NormalizeListLimit(limit), cancellationToken);
        return tariffs.Select(ToTariffDto).ToList();
    }

    public async Task<PagedResult<TariffDto>> GetTariffsPageAsync(string? search, int? offset, int? limit, CancellationToken cancellationToken, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var normalizedOffset = NormalizeListOffset(offset);
        var normalizedLimit = NormalizeListLimit(limit);
        var page = await tariffRepository.GetPageAsync(normalizedSearch, includeArchived, normalizedOffset, normalizedLimit, cancellationToken);
        return new PagedResult<TariffDto>(page.Items.Select(ToTariffDto).ToList(), page.TotalCount, normalizedOffset, normalizedLimit);
    }

    private static int NormalizeListLimit(int? limit)
    {
        return QueryLimits.NormalizeListSize(limit);
    }

    private static int NormalizeListOffset(int? offset)
    {
        if (offset is null or < 0)
        {
            return 0;
        }

        return offset.Value;
    }

    public async Task<DictionaryResult<TariffDto>> CreateTariffAsync(UpsertTariffRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var calculationBase = request.CalculationBase.Trim();
        if (!TariffCalculationBases.IsSupported(calculationBase))
        {
            return DictionaryResult<TariffDto>.Failure("tariff_calculation_base_invalid", "База расчета тарифа должна быть fixed, people, meter_water или meter_electricity.");
        }

        var electricityTiers = ValidateElectricityTiers(calculationBase, request);
        if (!electricityTiers.Succeeded)
        {
            return DictionaryResult<TariffDto>.Failure(electricityTiers.ErrorCode!, electricityTiers.ErrorMessage!);
        }

        if (await tariffRepository.ActiveDuplicateExistsAsync(null, name, request.EffectiveFrom, cancellationToken))
        {
            return DictionaryResult<TariffDto>.Failure("tariff_duplicate", "Тариф с таким названием и датой действия уже существует.");
        }

        var tariff = new Tariff
        {
            Name = name,
            CalculationBase = calculationBase,
            Rate = MoneyMath.RoundRate(request.Rate),
            EffectiveFrom = request.EffectiveFrom,
            Comment = NormalizeOptional(request.Comment),
        };
        ApplyElectricityTiers(tariff, electricityTiers.Value);

        tariffRepository.Add(tariff);
        AddAudit(actorUserId, "dictionary.tariff_created", "tariff", tariff.Id, $"Создан тариф {FormatTariffAuditDetails(tariff)}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<TariffDto>.Success(ToTariffDto(tariff));
    }

    public async Task<DictionaryResult<TariffDto>> UpdateTariffAsync(Guid id, UpsertTariffRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        await using var allocationLock = await fundRepository.AcquireAllocationLockAsync(cancellationToken);
        var tariff = await tariffRepository.FindActiveAsync(id, cancellationToken);
        if (tariff is null)
        {
            return DictionaryResult<TariffDto>.Failure("tariff_not_found", "Тариф не найден.");
        }

        OptimisticConcurrencyGuard.EnsureCurrent(request.Version, tariff);

        var name = request.Name.Trim();
        var calculationBase = request.CalculationBase.Trim();
        if (!TariffCalculationBases.IsSupported(calculationBase))
        {
            return DictionaryResult<TariffDto>.Failure("tariff_calculation_base_invalid", "База расчета тарифа должна быть fixed, people, meter_water или meter_electricity.");
        }

        var electricityTiers = ValidateElectricityTiers(calculationBase, request, tariff);
        if (!electricityTiers.Succeeded)
        {
            return DictionaryResult<TariffDto>.Failure(electricityTiers.ErrorCode!, electricityTiers.ErrorMessage!);
        }

        if (await tariffRepository.ActiveDuplicateExistsAsync(id, name, request.EffectiveFrom, cancellationToken))
        {
            return DictionaryResult<TariffDto>.Failure("tariff_duplicate", "Тариф с таким названием и датой действия уже существует.");
        }

        if (request.EffectiveFrom > tariff.EffectiveFrom)
        {
            var earliestAccrualMonth = await tariffRepository.GetEarliestRegularAccrualMonthAsync(tariff.Id, cancellationToken);
            if (earliestAccrualMonth is not null && request.EffectiveFrom > earliestAccrualMonth.Value)
            {
                return DictionaryResult<TariffDto>.Failure(
                    "tariff_effective_from_after_accrual",
                    $"Дата начала тарифа не может быть позже уже созданного начисления за {earliestAccrualMonth.Value:MM.yyyy}.");
            }
        }

        var rate = MoneyMath.RoundRate(request.Rate);
        var comment = NormalizeOptional(request.Comment);
        if (TariffMatches(tariff, name, calculationBase, rate, request.EffectiveFrom, comment, electricityTiers.Value))
        {
            return DictionaryResult<TariffDto>.Success(ToTariffDto(tariff));
        }

        var financialTermsChanged = !TariffMatches(
            tariff,
            tariff.Name,
            calculationBase,
            rate,
            request.EffectiveFrom,
            tariff.Comment,
            electricityTiers.Value);
        if (financialTermsChanged && (await chargeServiceSettingRepository.HasTariffVersionAsync(tariff.Id, cancellationToken)
            || calculationBase != tariff.CalculationBase && await tariffRepository.HasActiveServiceAssignmentsAsync(tariff.Id, cancellationToken)))
        {
            return DictionaryResult<TariffDto>.Failure(
                "tariff_history_version_required",
                "Этот тариф уже используется услугой. Измените ставку, режим или пороги в разделе «Тарифы и сборы» и укажите дату начала новой версии.");
        }

        var oldElectricityTiers = ReadElectricityTiers(tariff);
        var oldValues = new Dictionary<string, object?>
        {
            ["name"] = tariff.Name,
            ["calculationBase"] = tariff.CalculationBase,
            ["rate"] = tariff.Rate,
            ["effectiveFrom"] = tariff.EffectiveFrom,
            ["comment"] = tariff.Comment,
            ["electricityFirstThreshold"] = tariff.ElectricityFirstThreshold,
            ["electricitySecondThreshold"] = tariff.ElectricitySecondThreshold,
            ["electricityFirstTierName"] = tariff.ElectricityFirstTierName,
            ["electricitySecondTierName"] = tariff.ElectricitySecondTierName,
            ["electricityThirdTierName"] = tariff.ElectricityThirdTierName,
            ["electricityFirstRate"] = tariff.ElectricityFirstRate,
            ["electricitySecondRate"] = tariff.ElectricitySecondRate,
            ["electricityThirdRate"] = tariff.ElectricityThirdRate,
            ["electricityTiers"] = oldElectricityTiers.Count == 0 ? null : oldElectricityTiers
        };
        var newValues = new Dictionary<string, object?>
        {
            ["name"] = name,
            ["calculationBase"] = calculationBase,
            ["rate"] = rate,
            ["effectiveFrom"] = request.EffectiveFrom,
            ["comment"] = comment,
            ["electricityFirstThreshold"] = electricityTiers.Value?.FirstThreshold,
            ["electricitySecondThreshold"] = electricityTiers.Value?.SecondThreshold,
            ["electricityFirstTierName"] = electricityTiers.Value?.FirstTierName,
            ["electricitySecondTierName"] = electricityTiers.Value?.SecondTierName,
            ["electricityThirdTierName"] = electricityTiers.Value?.ThirdTierName,
            ["electricityFirstRate"] = electricityTiers.Value?.FirstRate,
            ["electricitySecondRate"] = electricityTiers.Value?.SecondRate,
            ["electricityThirdRate"] = electricityTiers.Value?.ThirdRate,
            ["electricityTiers"] = electricityTiers.Value?.Items
        };

        tariff.Name = name;
        tariff.CalculationBase = calculationBase;
        tariff.Rate = rate;
        tariff.EffectiveFrom = request.EffectiveFrom;
        tariff.Comment = comment;
        tariff.UpdatedAtUtc = DateTimeOffset.UtcNow;
        ApplyElectricityTiers(tariff, electricityTiers.Value);

        AddAudit(
            actorUserId,
            "dictionary.tariff_updated",
            "tariff",
            tariff.Id,
            $"Изменен тариф {FormatTariffAuditDetails(tariff)}.",
            NormalizeOptional(request.ElectricityTierChangeReason),
            oldValues,
            newValues);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<TariffDto>.Success(ToTariffDto(tariff));
    }

    public async Task<DictionaryResult<TariffDto>> ArchiveTariffAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateArchiveReason<TariffDto>(reason, out var archiveReason) is { } reasonError)
        {
            return reasonError;
        }

        var tariff = await tariffRepository.FindActiveAsync(id, cancellationToken);
        if (tariff is null)
        {
            return DictionaryResult<TariffDto>.Failure("tariff_not_found", "Тариф не найден.");
        }

        if (await tariffRepository.HasActiveServiceAssignmentsAsync(id, cancellationToken) ||
            await chargeServiceSettingRepository.HasTariffVersionAsync(id, cancellationToken))
        {
            return DictionaryResult<TariffDto>.Failure(
                "tariff_has_active_services",
                "Тариф входит в историю услуги и нужен для расчётов прошлых периодов. Архивируйте саму услугу, если она больше не используется.");
        }

        tariff.IsArchived = true;
        tariff.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.tariff_archived", "tariff", tariff.Id, $"Архивирован тариф {FormatTariffAuditDetails(tariff)}.", archiveReason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<TariffDto>.Success(ToTariffDto(tariff));
    }

    public async Task<DictionaryResult<TariffDto>> RestoreTariffAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var tariff = await tariffRepository.FindArchivedAsync(id, cancellationToken);
        if (tariff is null)
        {
            return DictionaryResult<TariffDto>.Failure("tariff_not_found", "Тариф не найден в архиве.");
        }

        if (await tariffRepository.ActiveDuplicateExistsAsync(id, tariff.Name, tariff.EffectiveFrom, cancellationToken))
        {
            return DictionaryResult<TariffDto>.Failure("tariff_duplicate", "Активный тариф с таким названием и датой действия уже существует.");
        }

        tariff.IsArchived = false;
        tariff.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.tariff_restored", "tariff", tariff.Id, $"Восстановлен тариф {FormatTariffAuditDetails(tariff)}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<TariffDto>.Success(ToTariffDto(tariff));
    }

    public async Task<IReadOnlyList<ChargeServiceSettingDto>> GetChargeServiceSettingsAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false, bool? isRegular = null, bool? isMetered = null)
    {
        var normalizedSearch = NormalizeSearch(search);
        var settings = await chargeServiceSettingRepository.GetListAsync(
            normalizedSearch,
            includeArchived,
            isRegular,
            isMetered,
            NormalizeListLimit(limit),
            businessDateProvider.Today,
            cancellationToken);
        return settings.Select(ToChargeServiceSettingDto).ToList();
    }

    public async Task<DictionaryResult<CreatedChargeServiceWithTariffDto>> CreateChargeServiceWithTariffAsync(
        CreateChargeServiceWithTariffRequest request,
        Guid? actorUserId,
        CancellationToken cancellationToken)
    {
        if (!request.Service.IsRegular)
        {
            return DictionaryResult<CreatedChargeServiceWithTariffDto>.Failure(
                "charge_service_tariff_regular_required",
                "Тариф со ставкой можно создать только для регулярной услуги.");
        }

        if (request.Rate is < 0.0001m or > 999999999m)
        {
            return DictionaryResult<CreatedChargeServiceWithTariffDto>.Failure(
                "charge_service_rate_invalid",
                "Стоимость услуги должна быть больше 0 и не превышать 999999999.");
        }

        var validation = ValidateChargeServiceSettingRequest(request.Service);
        if (!validation.Succeeded)
        {
            return DictionaryResult<CreatedChargeServiceWithTariffDto>.Failure(validation.ErrorCode!, validation.ErrorMessage!);
        }

        await using var fundAllocationLock = await fundRepository.AcquireAllocationLockAsync(cancellationToken);
        var name = request.Service.Name.Trim();
        if (await chargeServiceSettingRepository.ActiveDuplicateExistsAsync(null, name, cancellationToken))
        {
            return DictionaryResult<CreatedChargeServiceWithTariffDto>.Failure("charge_service_duplicate", "Услуга с таким наименованием уже существует.");
        }

        var setting = new ChargeServiceSetting { Name = name };
        var createdManagedIncomeType = false;
        var incomeType = request.Service.IncomeTypeId.HasValue
            ? await incomeTypeRepository.FindActiveAsync(request.Service.IncomeTypeId.Value, cancellationToken)
            : null;
        if (request.Service.IncomeTypeId.HasValue && incomeType is null)
        {
            return DictionaryResult<CreatedChargeServiceWithTariffDto>.Failure("charge_service_income_type_not_found", "Внутренняя категория поступления услуги не найдена.");
        }
        if (incomeType is null)
        {
            if (!request.IncomeFundId.HasValue || !await fundRepository.ActiveFundExistsAsync(request.IncomeFundId.Value, cancellationToken))
            {
                return DictionaryResult<CreatedChargeServiceWithTariffDto>.Failure("charge_service_fund_required", "Выберите действующий фонд поступления услуги.");
            }

            var managedIncomeTypeName = await ResolveManagedIncomeTypeNameAsync(null, name, cancellationToken);
            incomeType = new IncomeType
            {
                Name = managedIncomeTypeName,
                Code = $"service_{setting.Id:N}",
                DestinationFundId = request.IncomeFundId,
                IsSystem = true
            };
            incomeTypeRepository.Add(incomeType);
            createdManagedIncomeType = true;
            AddAudit(actorUserId, "dictionary.service_income_type_created", "income_type", incomeType.Id, $"Для услуги {name} создана внутренняя категория поступления.");
        }

        var serviceRequest = request.Service with { IncomeTypeId = incomeType.Id };
        var incomeFundUpdate = createdManagedIncomeType
            ? DictionaryResult<bool>.Success(false)
            : await ApplyRequestedIncomeFundAsync(
                incomeType.Id,
                request.IncomeFundId,
                actorUserId,
                cancellationToken);
        if (!incomeFundUpdate.Succeeded)
        {
            return DictionaryResult<CreatedChargeServiceWithTariffDto>.Failure(incomeFundUpdate.ErrorCode!, incomeFundUpdate.ErrorMessage!);
        }

        var templateTariff = serviceRequest.TariffId.HasValue
            ? await tariffRepository.FindActiveAsync(serviceRequest.TariffId.Value, cancellationToken)
            : null;
        if (serviceRequest.TariffId.HasValue && templateTariff is null)
        {
            return DictionaryResult<CreatedChargeServiceWithTariffDto>.Failure("charge_service_tariff_not_found", "Исходный тариф для услуги не найден.");
        }

        var tariffName = CreateServiceTariffName(name);
        if (await tariffRepository.ActiveDuplicateExistsAsync(null, tariffName, request.EffectiveFrom, cancellationToken))
        {
            return DictionaryResult<CreatedChargeServiceWithTariffDto>.Failure(
                "tariff_duplicate",
                "Тариф для услуги с такой датой действия уже существует.");
        }

        var requestedMode = NormalizeOptional(request.TariffMode)
            ?? (request.Service.HasTieredTariff ? "metered_tiered" : request.Service.IsMetered ? "metered" : "regular");
        requestedMode = requestedMode.ToLowerInvariant();
        if (requestedMode is not "regular" and not "metered" and not "metered_tiered")
        {
            return DictionaryResult<CreatedChargeServiceWithTariffDto>.Failure(
                "charge_service_tariff_mode_invalid",
                "Режим тарифа должен быть обычным, по счетчику или по счетчику с порогами.");
        }

        var targetCalculationBase = ResolveTariffModeCalculationBase(
            requestedMode,
            incomeType.Code,
            templateTariff?.CalculationBase ?? NormalizeOptional(request.CalculationBase) ?? TariffCalculationBases.Fixed,
            NormalizeOptional(request.CalculationBase));
        if (targetCalculationBase is null)
        {
            return DictionaryResult<CreatedChargeServiceWithTariffDto>.Failure(
                "charge_service_meter_kind_required",
                "Для расчета по счетчику выберите вид поступления «Вода» или «Электроэнергия».");
        }

        var requestedTiers = requestedMode == "metered_tiered"
            ? BuildTariffModeElectricityTiers(request.ElectricityTiers, templateTariff, MoneyMath.RoundRate(request.Rate))
            : null;
        var tariffValidationRequest = new UpsertTariffRequest(
            tariffName,
            targetCalculationBase,
            MoneyMath.RoundRate(request.Rate),
            request.EffectiveFrom,
            null,
            ElectricityTiers: requestedTiers);
        var tiersValidation = ValidateElectricityTiers(targetCalculationBase, tariffValidationRequest);
        if (!tiersValidation.Succeeded)
        {
            return DictionaryResult<CreatedChargeServiceWithTariffDto>.Failure(tiersValidation.ErrorCode!, tiersValidation.ErrorMessage!);
        }

        var tariff = new Tariff
        {
            Name = tariffName,
            CalculationBase = targetCalculationBase,
            Rate = MoneyMath.RoundRate(request.Rate),
            EffectiveFrom = request.EffectiveFrom,
            Comment = $"Создан вместе с услугой «{name}».",
        };
        ApplyElectricityTiers(tariff, tiersValidation.Value);
        var canonicalUnitName = await EnsureMeasurementUnitExistsAsync(serviceRequest.UnitName, actorUserId, cancellationToken);
        serviceRequest = serviceRequest with { TariffId = tariff.Id, UnitName = canonicalUnitName };
        var targetLinkValidation = await ValidateChargeServiceAccountingLinksAsync(serviceRequest, cancellationToken, tariff, incomeType);
        if (!targetLinkValidation.Succeeded)
        {
            return DictionaryResult<CreatedChargeServiceWithTariffDto>.Failure(targetLinkValidation.ErrorCode!, targetLinkValidation.ErrorMessage!);
        }
        ApplyChargeServiceSetting(setting, serviceRequest);

        tariffRepository.Add(tariff);
        chargeServiceSettingRepository.Add(setting);
        await chargeServiceSettingRepository.SetTariffVersionAsync(setting.Id, tariff.Id, tariff.EffectiveFrom, cancellationToken);
        AddAudit(actorUserId, "dictionary.tariff_created", "tariff", tariff.Id, $"Создан тариф {FormatTariffAuditDetails(tariff)} вместе с услугой {name}.");
        AddAudit(actorUserId, "dictionary.charge_service_created", "charge_service", setting.Id, $"Создана настройка услуги {setting.Name} со ставкой {tariff.Rate.ToString(CultureInfo.InvariantCulture)}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return DictionaryResult<CreatedChargeServiceWithTariffDto>.Success(
            new CreatedChargeServiceWithTariffDto(ToChargeServiceSettingDto(setting), ToTariffDto(tariff)));
    }

    public async Task<DictionaryResult<ChargeServiceSettingDto>> CreateChargeServiceSettingAsync(UpsertChargeServiceSettingRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var validation = ValidateChargeServiceSettingRequest(request);
        if (!validation.Succeeded)
        {
            return DictionaryResult<ChargeServiceSettingDto>.Failure(validation.ErrorCode!, validation.ErrorMessage!);
        }

        await using var fundAllocationLock = await fundRepository.AcquireAllocationLockAsync(cancellationToken);
        var linkValidation = await ValidateChargeServiceAccountingLinksAsync(request, cancellationToken);
        if (!linkValidation.Succeeded)
        {
            return DictionaryResult<ChargeServiceSettingDto>.Failure(linkValidation.ErrorCode!, linkValidation.ErrorMessage!);
        }

        var name = request.Name.Trim();
        if (await chargeServiceSettingRepository.ActiveDuplicateExistsAsync(null, name, cancellationToken))
        {
            return DictionaryResult<ChargeServiceSettingDto>.Failure("charge_service_duplicate", "Услуга с таким наименованием уже существует.");
        }

        request = request with { UnitName = await EnsureMeasurementUnitExistsAsync(request.UnitName, actorUserId, cancellationToken) };
        var setting = new ChargeServiceSetting { Name = name };
        ApplyChargeServiceSetting(setting, request);

        chargeServiceSettingRepository.Add(setting);
        if (setting.TariffId.HasValue)
        {
            var linkedTariff = await tariffRepository.FindActiveAsync(setting.TariffId.Value, cancellationToken);
            if (linkedTariff is not null)
            {
                await chargeServiceSettingRepository.SetTariffVersionAsync(setting.Id, linkedTariff.Id, linkedTariff.EffectiveFrom, cancellationToken);
            }
        }
        AddAudit(actorUserId, "dictionary.charge_service_created", "charge_service", setting.Id, $"Создана настройка услуги {setting.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<ChargeServiceSettingDto>.Success(ToChargeServiceSettingDto(setting));
    }

    public async Task<DictionaryResult<ChargeServiceSettingDto>> UpdateChargeServiceSettingAsync(Guid id, UpsertChargeServiceSettingRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        await using var fundAllocationLock = await fundRepository.AcquireAllocationLockAsync(cancellationToken);
        await using var writeScope = await chargeServiceSettingRepository.BeginTariffWriteAsync(cancellationToken);
        var result = await UpdateChargeServiceSettingCoreAsync(id, request, actorUserId, cancellationToken);
        if (result.Succeeded) await writeScope.CommitAsync(cancellationToken);
        return result;
    }

    private async Task<DictionaryResult<ChargeServiceSettingDto>> UpdateChargeServiceSettingCoreAsync(Guid id, UpsertChargeServiceSettingRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var setting = await chargeServiceSettingRepository.FindActiveAsync(id, cancellationToken);
        if (setting is null)
        {
            return DictionaryResult<ChargeServiceSettingDto>.Failure("charge_service_not_found", "Настройка услуги не найдена.");
        }

        OptimisticConcurrencyGuard.EnsureCurrent(request.Version, setting);
        request = KeepStoredTariffLink(setting, request);

        var validation = ValidateChargeServiceSettingRequest(request);
        if (!validation.Succeeded)
        {
            return DictionaryResult<ChargeServiceSettingDto>.Failure(validation.ErrorCode!, validation.ErrorMessage!);
        }

        var linkValidation = await ValidateChargeServiceAccountingLinksAsync(request, cancellationToken);
        if (!linkValidation.Succeeded)
        {
            return DictionaryResult<ChargeServiceSettingDto>.Failure(linkValidation.ErrorCode!, linkValidation.ErrorMessage!);
        }

        if (setting.IsRegular && (!request.IsRegular || request.TariffId != setting.TariffId))
        {
            var linkedTariff = request.IsRegular && request.TariffId.HasValue
                ? await tariffRepository.FindActiveAsync(request.TariffId.Value, cancellationToken)
                : null;
            var startsOn = linkedTariff?.EffectiveFrom ?? OpenTariffScheduleStart;
            var schedule = await chargeServiceSettingRepository.GetActiveTariffScheduleAsync(id, cancellationToken);
            var exact = schedule.Periods.FirstOrDefault(period => period.EffectiveFrom == startsOn);
            var endsOn = exact is not null ? exact.EffectiveTo : schedule.Periods
                .Where(period => period.EffectiveFrom > startsOn)
                .OrderBy(period => period.EffectiveFrom)
                .FirstOrDefault()?.EffectiveFrom.AddDays(-1);
            if (await chargeServiceSettingRepository.HasIncompatibleIndividualTariffAsync(
                id, linkedTariff?.CalculationBase ?? string.Empty, startsOn,
                request.IsRegular ? endsOn : null, cancellationToken))
            {
                return DictionaryResult<ChargeServiceSettingDto>.Failure(
                    "charge_service_individual_tariff_base_conflict",
                    "Изменение услуги несовместимо с индивидуальными тарифами. Сначала ограничьте или отмените эти назначения.");
            }
        }

        var name = request.Name.Trim();
        if (await chargeServiceSettingRepository.ActiveDuplicateExistsAsync(id, name, cancellationToken))
        {
            return DictionaryResult<ChargeServiceSettingDto>.Failure("charge_service_duplicate", "Услуга с таким наименованием уже существует.");
        }

        request = request with { UnitName = await EnsureMeasurementUnitExistsAsync(request.UnitName, actorUserId, cancellationToken) };
        var managedIncomeTypeChanged = await SynchronizeManagedServiceIncomeTypeAsync(setting, name, null, actorUserId, cancellationToken);
        if (ChargeServiceSettingMatches(setting, request))
        {
            if (managedIncomeTypeChanged)
            {
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
            return DictionaryResult<ChargeServiceSettingDto>.Success(ToChargeServiceSettingDto(setting));
        }

        var previousTariffId = setting.TariffId;
        var oldValues = ToChargeServiceAuditValues(setting);
        ApplyChargeServiceSetting(setting, request);
        setting.UpdatedAtUtc = DateTimeOffset.UtcNow;
        var newValues = ToChargeServiceAuditValues(setting);

        if (setting.TariffId.HasValue && setting.TariffId != previousTariffId)
        {
            var linkedTariff = await tariffRepository.FindActiveAsync(setting.TariffId.Value, cancellationToken);
            if (linkedTariff is not null)
            {
                await chargeServiceSettingRepository.SetTariffVersionAsync(setting.Id, linkedTariff.Id, linkedTariff.EffectiveFrom, cancellationToken);
            }
        }

        AddAudit(actorUserId, "dictionary.charge_service_updated", "charge_service", setting.Id, $"Изменена настройка услуги {setting.Name}.", oldValues: oldValues, newValues: newValues);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<ChargeServiceSettingDto>.Success(ToChargeServiceSettingDto(setting));
    }

    public async Task<DictionaryResult<UpdatedChargeServiceWithTariffDto>> UpdateChargeServiceWithTariffAsync(
        Guid id,
        UpdateChargeServiceWithTariffRequest request,
        Guid? actorUserId,
        CancellationToken cancellationToken)
    {
        await using var fundAllocationLock = await fundRepository.AcquireAllocationLockAsync(cancellationToken);
        await using var writeScope = await chargeServiceSettingRepository.BeginTariffWriteAsync(cancellationToken);
        var result = await UpdateChargeServiceWithTariffCoreAsync(id, request, actorUserId, cancellationToken);
        if (result.Succeeded) await writeScope.CommitAsync(cancellationToken);
        return result;
    }

    private async Task<DictionaryResult<UpdatedChargeServiceWithTariffDto>> UpdateChargeServiceWithTariffCoreAsync(
        Guid id,
        UpdateChargeServiceWithTariffRequest request,
        Guid? actorUserId,
        CancellationToken cancellationToken)
    {
        if (!request.Service.IsRegular)
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(
                "charge_service_tariff_regular_required",
                "Изменить тариф можно только у регулярной услуги с назначенным тарифом.");
        }

        if (request.Rate is < 0.0001m or > 999999999m)
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(
                "charge_service_rate_invalid",
                "Тариф услуги должен быть больше 0 и не превышать 999999999.");
        }

        var setting = await chargeServiceSettingRepository.FindActiveAsync(id, cancellationToken);
        if (setting is null)
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(
                "charge_service_not_found",
                "Настройка услуги не найдена.");
        }

        OptimisticConcurrencyGuard.EnsureCurrent(request.Service.Version, setting);
        request = request with { Service = KeepStoredTariffLink(setting, request.Service) };
        if (!request.Service.TariffId.HasValue)
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(
                "charge_service_tariff_regular_required",
                "Изменить тариф можно только у регулярной услуги с назначенным тарифом.");
        }

        var validation = ValidateChargeServiceSettingRequest(request.Service);
        if (!validation.Succeeded)
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(validation.ErrorCode!, validation.ErrorMessage!);
        }

        var name = request.Service.Name.Trim();
        if (await chargeServiceSettingRepository.ActiveDuplicateExistsAsync(id, name, cancellationToken))
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(
                "charge_service_duplicate",
                "Услуга с таким наименованием уже существует.");
        }

        if (request.EffectiveFrom.HasValue)
        {
            var sourceTariff = !string.IsNullOrWhiteSpace(request.TariffMode)
                ? await FindTariffModeSourceAsync(setting, request.Service.TariffId.Value, cancellationToken)
                : await tariffRepository.FindActiveAsync(request.Service.TariffId.Value, cancellationToken);
            if (sourceTariff is not null && request.EffectiveFrom.Value < sourceTariff.EffectiveFrom)
            {
                var existingPeriod = await chargeServiceSettingRepository.FindApplicableTariffPeriodAsync(
                    setting.Id, request.EffectiveFrom.Value, cancellationToken);
                if (existingPeriod?.EffectiveFrom != request.EffectiveFrom.Value)
                {
                    return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(
                        "charge_service_tariff_date_before_source",
                        $"Дата новой ставки не может быть раньше {sourceTariff.EffectiveFrom:dd.MM.yyyy} — начала исходного тарифа.");
                }
            }
        }

        var incomeFundUpdate = await ApplyRequestedIncomeFundAsync(
            request.Service.IncomeTypeId,
            request.IncomeFundId,
            actorUserId,
            cancellationToken);
        if (!incomeFundUpdate.Succeeded)
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(incomeFundUpdate.ErrorCode!, incomeFundUpdate.ErrorMessage!);
        }
        var managedIncomeTypeChanged = await SynchronizeManagedServiceIncomeTypeAsync(
            setting,
            name,
            request.IncomeFundId,
            actorUserId,
            cancellationToken);

        request = request with
        {
            Service = request.Service with
            {
                UnitName = await EnsureMeasurementUnitExistsAsync(request.Service.UnitName, actorUserId, cancellationToken)
            }
        };

        if (IsInlineTariffRateCorrection(setting, request))
        {
            request = request with { TariffMode = null, EffectiveFrom = null };
        }

        var forceTariffClone = false;
        ChargeServiceTariffVersion? applicablePeriod = null;
        if (!request.EffectiveFrom.HasValue && string.IsNullOrWhiteSpace(request.TariffMode))
        {
            applicablePeriod = await chargeServiceSettingRepository.FindApplicableTariffPeriodAsync(
                setting.Id,
                businessDateProvider.Today,
                cancellationToken);
            if (applicablePeriod is not null)
            {
                request = request with
                {
                    Service = request.Service with { TariffId = applicablePeriod.TariffId },
                    EffectiveFrom = applicablePeriod.EffectiveFrom
                };
                forceTariffClone = await chargeServiceSettingRepository.HasOtherTariffPeriodAsync(
                    setting.Id,
                    applicablePeriod.TariffId,
                    applicablePeriod.EffectiveFrom,
                    cancellationToken);
            }
        }

        if (!string.IsNullOrWhiteSpace(request.TariffMode))
        {
            return await ChangeChargeServiceTariffModeAsync(setting, request, name, actorUserId, cancellationToken);
        }

        var linkValidation = await ValidateChargeServiceAccountingLinksAsync(request.Service, cancellationToken);
        if (!linkValidation.Succeeded)
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(linkValidation.ErrorCode!, linkValidation.ErrorMessage!);
        }

        var tariff = applicablePeriod?.Tariff
            ?? await tariffRepository.FindActiveAsync(request.Service.TariffId!.Value, cancellationToken);
        if (tariff is null)
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(
                "charge_service_tariff_not_found",
                "Тариф для услуги не найден.");
        }

        OptimisticConcurrencyGuard.EnsureCurrent(request.TariffVersion, tariff);

        var roundedRate = MoneyMath.RoundRate(request.Rate);
        if (tariff.Rate != roundedRate
            && await chargeServiceSettingRepository.HasOtherServiceTariffReferenceAsync(setting.Id, tariff.Id, cancellationToken))
        {
            forceTariffClone = true;
            request = request with { EffectiveFrom = request.EffectiveFrom ?? tariff.EffectiveFrom };
        }
        if (tariff.Rate != roundedRate && request.EffectiveFrom.HasValue &&
            (request.EffectiveFrom.Value != tariff.EffectiveFrom || forceTariffClone))
        {
            return await CreateChargeServiceTariffRateVersionAsync(
                setting,
                tariff,
                request,
                name,
                roundedRate,
                actorUserId,
                cancellationToken,
                forceTariffClone);
        }

        var serviceChanged = !ChargeServiceSettingMatches(setting, request.Service);
        var tariffChanged = tariff.Rate != roundedRate;
        if (!serviceChanged && !tariffChanged)
        {
            if (incomeFundUpdate.Value == true || managedIncomeTypeChanged)
            {
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Success(
                new UpdatedChargeServiceWithTariffDto(ToChargeServiceSettingDto(setting), ToTariffDto(tariff)));
        }

        var now = DateTimeOffset.UtcNow;
        if (serviceChanged)
        {
            var oldValues = ToChargeServiceAuditValues(setting);
            ApplyChargeServiceSetting(setting, request.Service);
            setting.UpdatedAtUtc = now;
            var newValues = ToChargeServiceAuditValues(setting);
            AddAudit(
                actorUserId,
                "dictionary.charge_service_updated",
                "charge_service",
                setting.Id,
                $"Изменена настройка услуги {setting.Name}.",
                oldValues: oldValues,
                newValues: newValues);
        }

        if (tariffChanged)
        {
            var oldValues = new Dictionary<string, object?> { ["rate"] = tariff.Rate };
            tariff.Rate = roundedRate;
            tariff.UpdatedAtUtc = now;
            var newValues = new Dictionary<string, object?> { ["rate"] = tariff.Rate };
            AddAudit(
                actorUserId,
                "dictionary.tariff_updated",
                "tariff",
                tariff.Id,
                $"Изменен тариф {FormatTariffAuditDetails(tariff)} вместе с услугой {name}.",
                oldValues: oldValues,
                newValues: newValues);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (tariffChanged && setting.IncomeTypeId.HasValue)
        {
            await tariffAccrualRecalculationService.RecalculateExistingUnpaidAsync(
                setting.Id,
                setting.IncomeTypeId.Value,
                tariff.EffectiveFrom,
                actorUserId,
                $"Автоматический перерасчёт после изменения тарифа услуги «{setting.Name}».",
                cancellationToken);
        }
        return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Success(
            new UpdatedChargeServiceWithTariffDto(ToChargeServiceSettingDto(setting), ToTariffDto(tariff)));
    }

    public async Task<DictionaryResult<IReadOnlyList<ChargeServiceTariffPeriodDto>>> GetChargeServiceTariffScheduleAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var schedule = await chargeServiceSettingRepository.GetActiveTariffScheduleAsync(id, cancellationToken);
        if (!schedule.ServiceExists)
        {
            return DictionaryResult<IReadOnlyList<ChargeServiceTariffPeriodDto>>.Failure(
                "charge_service_not_found",
                "Настройка услуги не найдена.");
        }

        return DictionaryResult<IReadOnlyList<ChargeServiceTariffPeriodDto>>.Success(
            schedule.Periods.Select(ToChargeServiceTariffPeriodDto).ToList());
    }

    public async Task<DictionaryResult<UpdatedChargeServiceTariffScheduleDto>> UpdateChargeServiceTariffScheduleAsync(
        Guid id,
        UpsertChargeServiceTariffScheduleRequest request,
        Guid? actorUserId,
        CancellationToken cancellationToken)
    {
        await using var allocationLock = await fundRepository.AcquireAllocationLockAsync(cancellationToken);
        await using var writeScope = await chargeServiceSettingRepository.BeginTariffWriteAsync(cancellationToken);
        var result = await UpdateChargeServiceTariffScheduleCoreAsync(id, request, actorUserId, cancellationToken);
        if (result.Succeeded) await writeScope.CommitAsync(cancellationToken);
        return result;
    }

    private async Task<DictionaryResult<UpdatedChargeServiceTariffScheduleDto>> UpdateChargeServiceTariffScheduleCoreAsync(
        Guid id,
        UpsertChargeServiceTariffScheduleRequest request,
        Guid? actorUserId,
        CancellationToken cancellationToken)
    {
        var setting = await chargeServiceSettingRepository.FindActiveAsync(id, cancellationToken);
        if (setting is null)
        {
            return DictionaryResult<UpdatedChargeServiceTariffScheduleDto>.Failure(
                "charge_service_not_found",
                "Настройка услуги не найдена.");
        }

        OptimisticConcurrencyGuard.EnsureCurrent(request.ServiceVersion, setting);
        if (!setting.IsRegular || !setting.TariffId.HasValue)
        {
            return DictionaryResult<UpdatedChargeServiceTariffScheduleDto>.Failure(
                "charge_service_tariff_regular_required",
                "Тарифную сетку можно настроить только для регулярной услуги с тарифом.");
        }

        var validation = ValidateTariffSchedule(request.Periods, request.AllowGaps);
        if (!validation.Succeeded)
        {
            return DictionaryResult<UpdatedChargeServiceTariffScheduleDto>.Failure(validation.ErrorCode!, validation.ErrorMessage!);
        }

        if (request.Service is not null)
        {
            request = request with { Service = KeepStoredTariffLink(setting, request.Service) };
            var serviceValidation = ValidateChargeServiceSettingRequest(request.Service);
            if (!serviceValidation.Succeeded)
                return DictionaryResult<UpdatedChargeServiceTariffScheduleDto>.Failure(serviceValidation.ErrorCode!, serviceValidation.ErrorMessage!);
            if (!request.Service.IsRegular || request.Service.IncomeTypeId != setting.IncomeTypeId || !request.Service.TariffId.HasValue ||
                request.Service.TariffId != setting.TariffId &&
                await chargeServiceSettingRepository.FindLinkedTariffAsync(id, request.Service.TariffId.Value, cancellationToken) is null)
                return DictionaryResult<UpdatedChargeServiceTariffScheduleDto>.Failure("charge_service_schedule_mode_conflict", "Изменение способа расчёта выполняется через параметры тарифа.");
            var links = await ValidateChargeServiceAccountingLinksAsync(request.Service, cancellationToken);
            if (!links.Succeeded)
                return DictionaryResult<UpdatedChargeServiceTariffScheduleDto>.Failure(links.ErrorCode!, links.ErrorMessage!);
            if (await chargeServiceSettingRepository.ActiveDuplicateExistsAsync(id, request.Service.Name.Trim(), cancellationToken))
                return DictionaryResult<UpdatedChargeServiceTariffScheduleDto>.Failure("charge_service_duplicate", "Услуга с таким наименованием уже существует.");
        }

        var allExisting = await chargeServiceSettingRepository.GetTrackedTariffPeriodsAsync(id, cancellationToken);
        var existing = allExisting.Where(item => !item.IsArchived).ToList();
        var existingByTariff = existing
            .GroupBy(item => item.TariffId)
            .ToDictionary(group => group.Key, group => group.OrderBy(item => item.EffectiveFrom).ToList());
        var fallbackTariff = existing.LastOrDefault()?.Tariff
            ?? await tariffRepository.FindActiveAsync(setting.TariffId.Value, cancellationToken);
        if (fallbackTariff is null)
        {
            return DictionaryResult<UpdatedChargeServiceTariffScheduleDto>.Failure(
                "charge_service_tariff_not_found",
                "Действующий тариф услуги не найден.");
        }

        // Resolve and validate every period before changing any tracked tariff.
        // A late conflict must not leave an earlier period dirty in the unit of work.
        var planned = new List<(UpsertChargeServiceTariffPeriodRequest Period, DateOnly StartsOn, ChargeServiceTariffVersion? Exact, Tariff Source, ElectricityTierConfig? Tiers)>();
        foreach (var period in request.Periods.OrderBy(item => item.EffectiveFrom ?? OpenTariffScheduleStart))
        {
            var startsOn = period.EffectiveFrom ?? OpenTariffScheduleStart;
            var exactExistingPeriod = allExisting.FirstOrDefault(item =>
                item.EffectiveFrom == startsOn &&
                !item.Tariff.IsArchived);
            var matchingExistingPeriod = period.TariffId.HasValue
                && existingByTariff.TryGetValue(period.TariffId.Value, out var tariffPeriods)
                    ? tariffPeriods.FirstOrDefault(item => item.EffectiveFrom == startsOn) ?? tariffPeriods[0]
                    : null;
            var source = matchingExistingPeriod?.Tariff ?? exactExistingPeriod?.Tariff ?? fallbackTariff;
            if (period.TariffVersion.HasValue)
            {
                OptimisticConcurrencyGuard.EnsureCurrent(period.TariffVersion, source);
            }
            if (await chargeServiceSettingRepository.HasIncompatibleIndividualTariffAsync(
                id, source.CalculationBase, startsOn, period.EffectiveTo, cancellationToken))
                return DictionaryResult<UpdatedChargeServiceTariffScheduleDto>.Failure(
                    "charge_service_individual_tariff_base_conflict",
                    "Тарифная сетка пересекается с индивидуальными назначениями с другой базой расчёта. Сначала ограничьте или отмените эти назначения.");
            ElectricityTierConfig? periodTiers = null;
            if (period.ElectricityTiers is not null)
            {
                if (!setting.HasTieredTariff || !IsMeterCalculationBase(source.CalculationBase))
                    return DictionaryResult<UpdatedChargeServiceTariffScheduleDto>.Failure(
                        "tariff_schedule_tiers_not_supported",
                        "Пороги можно задавать только для услуги с пороговой тарификацией по счётчику.");
                var tiersValidation = ValidateElectricityTiers(
                    source.CalculationBase,
                    new UpsertTariffRequest(setting.Name, source.CalculationBase, period.Rate, startsOn, null, ElectricityTiers: period.ElectricityTiers),
                    source);
                if (!tiersValidation.Succeeded)
                    return DictionaryResult<UpdatedChargeServiceTariffScheduleDto>.Failure(tiersValidation.ErrorCode!, tiersValidation.ErrorMessage!);
                periodTiers = tiersValidation.Value;
            }
            // Snapshot terms now: later reuse must not alter another planned source.
            planned.Add((period, startsOn, exactExistingPeriod,
                CloneTariffForSchedule(source, setting.Name, startsOn, source.Rate, request.ChangeReason), periodTiers));
        }

        if (request.Service is not null)
        {
            var fundUpdate = await ApplyRequestedIncomeFundAsync(setting.IncomeTypeId, request.IncomeFundId, actorUserId, cancellationToken);
            if (!fundUpdate.Succeeded)
                return DictionaryResult<UpdatedChargeServiceTariffScheduleDto>.Failure(fundUpdate.ErrorCode!, fundUpdate.ErrorMessage!);
            var oldValues = ToChargeServiceAuditValues(setting);
            ApplyChargeServiceSetting(setting, request.Service with
            {
                UnitName = await EnsureMeasurementUnitExistsAsync(request.Service.UnitName, actorUserId, cancellationToken)
            });
            await SynchronizeManagedServiceIncomeTypeAsync(setting, setting.Name, request.IncomeFundId, actorUserId, cancellationToken);
            AddAudit(actorUserId, "dictionary.charge_service_updated", "charge_service", setting.Id,
                $"Обновлена настройка услуги {setting.Name}.", oldValues: oldValues, newValues: ToChargeServiceAuditValues(setting));
        }

        var replacements = new List<ChargeServiceTariffVersion>(request.Periods.Count);
        var usedTariffIds = new HashSet<Guid>();
        foreach (var (period, startsOn, exactExistingPeriod, source, periodTiers) in planned)
        {
            var roundedRate = MoneyMath.RoundRate(period.Rate);
            var canReuse = exactExistingPeriod is not null && usedTariffIds.Add(exactExistingPeriod.TariffId)
                && !await chargeServiceSettingRepository.HasOtherServiceTariffReferenceAsync(id, exactExistingPeriod.TariffId, cancellationToken)
                && !await chargeServiceSettingRepository.HasOtherTariffPeriodAsync(id, exactExistingPeriod.TariffId, startsOn, cancellationToken);
            var tariff = canReuse
                ? exactExistingPeriod!.Tariff
                : CloneTariffForSchedule(source, setting.Name, startsOn, roundedRate, request.ChangeReason);
            if (canReuse && tariff.Rate != roundedRate)
            {
                CopyTariffVersionTerms(
                    tariff,
                    source,
                    setting.Name,
                    !string.IsNullOrWhiteSpace(source.ElectricityTiersJson) ? "metered_tiered" :
                        source.CalculationBase is TariffCalculationBases.MeterWater or TariffCalculationBases.MeterElectricity ? "metered" : "regular",
                    roundedRate,
                    startsOn,
                    NormalizeOptional(request.ChangeReason));
            }
            if (periodTiers is not null)
            {
                ApplyElectricityTiers(tariff, periodTiers);
                tariff.Rate = periodTiers.Items[0].Rate;
                tariff.UpdatedAtUtc = DateTimeOffset.UtcNow;
            }
            if (!canReuse)
            {
                usedTariffIds.Add(tariff.Id);
                tariffRepository.Add(tariff);
            }

            replacements.Add(new ChargeServiceTariffVersion
            {
                ChargeServiceSettingId = id,
                TariffId = tariff.Id,
                Tariff = tariff,
                EffectiveFrom = startsOn,
                EffectiveTo = period.EffectiveTo
            });
        }

        chargeServiceSettingRepository.ReplaceTariffPeriods(id, allExisting, replacements);
        var businessDate = businessDateProvider.Today;
        var currentPeriod = replacements
            .Where(item => item.EffectiveFrom <= businessDate && (!item.EffectiveTo.HasValue || item.EffectiveTo.Value >= businessDate))
            .OrderByDescending(item => item.EffectiveFrom)
            .FirstOrDefault();
        // If the user explicitly saved a gap covering the working date, keep the
        // latest configured tariff as the service fallback. Date-aware accrual
        // and list queries still correctly return no tariff for that gap.
        var current = (currentPeriod ?? replacements[^1]).Tariff;
        setting.TariffId = current.Id;
        setting.Tariff = current;
        setting.IsMetered = current.CalculationBase is TariffCalculationBases.MeterWater or TariffCalculationBases.MeterElectricity;
        setting.HasTieredTariff = setting.IsMetered &&
            (!string.IsNullOrWhiteSpace(current.ElectricityTiersJson) ||
             current.ElectricityFirstRate.HasValue && current.ElectricitySecondRate.HasValue);
        setting.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(
            actorUserId,
            "dictionary.charge_service_tariff_schedule_updated",
            "charge_service",
            setting.Id,
            $"Обновлена тарифная сетка услуги {setting.Name}: {replacements.Count} период(ов).",
            NormalizeOptional(request.ChangeReason));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (setting.IncomeTypeId.HasValue)
        {
            var affectedFrom = allExisting
                .Select(period => period.EffectiveFrom)
                .Append(fallbackTariff.EffectiveFrom)
                .Concat(replacements.Select(period => period.EffectiveFrom))
                .Min();
            await tariffAccrualRecalculationService.RecalculateExistingUnpaidAsync(
                setting.Id,
                setting.IncomeTypeId.Value,
                affectedFrom,
                actorUserId,
                $"Автоматический перерасчёт после изменения тарифной сетки услуги «{setting.Name}».",
                cancellationToken);
        }

        return DictionaryResult<UpdatedChargeServiceTariffScheduleDto>.Success(
            new UpdatedChargeServiceTariffScheduleDto(
                ToChargeServiceSettingDto(setting),
                ToTariffDto(current),
                replacements.Select(ToChargeServiceTariffPeriodDto).ToList()));
    }

    private static DictionaryResult<bool> ValidateTariffSchedule(
        IReadOnlyList<UpsertChargeServiceTariffPeriodRequest> periods,
        bool allowGaps)
    {
        if (periods.Count is < 1 or > 120)
        {
            return DictionaryResult<bool>.Failure("tariff_schedule_count_invalid", "Укажите от 1 до 120 периодов тарифа.");
        }

        var ordered = periods.OrderBy(item => item.EffectiveFrom ?? OpenTariffScheduleStart).ToList();
        foreach (var period in ordered)
        {
            if (period.Rate is < 0.0001m or > 999999999m)
            {
                return DictionaryResult<bool>.Failure("tariff_schedule_rate_invalid", "Значение тарифа должно быть больше 0 и не превышать 999999999.");
            }

            if (period.EffectiveFrom.HasValue && period.EffectiveTo.HasValue && period.EffectiveFrom.Value > period.EffectiveTo.Value)
            {
                return DictionaryResult<bool>.Failure("tariff_schedule_range_invalid", "Конечная дата тарифа не может быть раньше начальной.");
            }
        }

        var hasGap = ordered[0].EffectiveFrom.HasValue || ordered[^1].EffectiveTo.HasValue;
        for (var index = 1; index < ordered.Count; index++)
        {
            var previousEnd = ordered[index - 1].EffectiveTo;
            var currentStart = ordered[index].EffectiveFrom ?? OpenTariffScheduleStart;
            if (!previousEnd.HasValue || currentStart <= previousEnd.Value)
            {
                return DictionaryResult<bool>.Failure("tariff_schedule_overlap", "Периоды тарифов пересекаются. Исправьте начальные и конечные даты.");
            }

            hasGap |= currentStart > previousEnd.Value.AddDays(1);
        }

        if (hasGap && !allowGaps)
        {
            return DictionaryResult<bool>.Failure(
                "tariff_schedule_gap",
                "В тарифной сетке есть период без тарифа. Заполните разрыв или явно подтвердите сохранение с разрывами.");
        }

        return DictionaryResult<bool>.Success(true);
    }

    // While the working date falls into a gap of the tariff schedule, the service list
    // shows no current tariff, so the client sends none. The stored link to the latest
    // tariff stays the service's fallback, and an omitted tariff means "unchanged".
    private static UpsertChargeServiceSettingRequest KeepStoredTariffLink(
        ChargeServiceSetting setting,
        UpsertChargeServiceSettingRequest request) =>
        request is { IsRegular: true, TariffId: null, IncomeTypeId: not null } && setting.IsRegular && setting.TariffId.HasValue
            ? request with { TariffId = setting.TariffId }
            : request;

    private static bool IsInlineTariffRateCorrection(
        ChargeServiceSetting setting,
        UpdateChargeServiceWithTariffRequest request) =>
        request.ElectricityTiers is null &&
        string.IsNullOrWhiteSpace(request.ChangeReason) &&
        request.TariffMode?.Trim().ToLowerInvariant() switch
        {
            "regular" => !setting.IsMetered,
            "metered" => setting.IsMetered && !setting.HasTieredTariff,
            _ => false
        };

    private static Tariff CloneTariffForSchedule(
        Tariff source,
        string serviceName,
        DateOnly effectiveFrom,
        decimal rate,
        string? changeReason) => new()
        {
            Name = CreateServiceTariffVersionName(
                serviceName,
                !string.IsNullOrWhiteSpace(source.ElectricityTiersJson) ? "metered_tiered" :
                    source.CalculationBase is TariffCalculationBases.MeterWater or TariffCalculationBases.MeterElectricity ? "metered" : "regular"),
            CalculationBase = source.CalculationBase,
            Rate = rate,
            EffectiveFrom = effectiveFrom,
            Comment = NormalizeOptional(changeReason) ?? $"Период тарифной сетки услуги «{serviceName}».",
            ElectricityFirstThreshold = source.ElectricityFirstThreshold,
            ElectricitySecondThreshold = source.ElectricitySecondThreshold,
            ElectricityFirstTierName = source.ElectricityFirstTierName,
            ElectricitySecondTierName = source.ElectricitySecondTierName,
            ElectricityThirdTierName = source.ElectricityThirdTierName,
            ElectricityFirstRate = source.ElectricityFirstRate,
            ElectricitySecondRate = source.ElectricitySecondRate,
            ElectricityThirdRate = source.ElectricityThirdRate,
            ElectricityTiersJson = source.ElectricityTiersJson
        };

    private static ChargeServiceTariffPeriodDto ToChargeServiceTariffPeriodDto(ChargeServiceTariffVersion period) => new(
        period.TariffId,
        period.EffectiveFrom == OpenTariffScheduleStart ? null : period.EffectiveFrom,
        period.EffectiveTo,
        period.Tariff.Rate,
        period.Tariff.Version,
        period.Tariff.CalculationBase is TariffCalculationBases.MeterWater or TariffCalculationBases.MeterElectricity
            ? ReadElectricityTiers(period.Tariff)
                .Select(tier => new ElectricityTariffTierDto(tier.Id, tier.Name, tier.UpperBound, tier.Rate, tier.IsCustom))
                .ToArray()
            : null);

    private async Task<DictionaryResult<UpdatedChargeServiceWithTariffDto>> CreateChargeServiceTariffRateVersionAsync(
        ChargeServiceSetting setting,
        Tariff sourceTariff,
        UpdateChargeServiceWithTariffRequest request,
        string serviceName,
        decimal roundedRate,
        Guid? actorUserId,
        CancellationToken cancellationToken,
        bool forceClone = false)
    {
        var effectiveFrom = request.EffectiveFrom!.Value;
        var tariff = await chargeServiceSettingRepository.FindTariffVersionAsync(
            setting.Id,
            effectiveFrom,
            cancellationToken);
        if (tariff is not null && (await chargeServiceSettingRepository.HasOtherServiceTariffReferenceAsync(setting.Id, tariff.Id, cancellationToken)
            || await chargeServiceSettingRepository.HasOtherTariffPeriodAsync(setting.Id, tariff.Id, effectiveFrom, cancellationToken)))
        {
            tariff = null;
        }
        var createdTariff = forceClone || tariff is null || tariff.Id == sourceTariff.Id && effectiveFrom != sourceTariff.EffectiveFrom;
        if (createdTariff)
        {
            tariff = new Tariff
            {
                Name = CreateServiceTariffVersionName(
                    serviceName,
                    setting.HasTieredTariff ? "metered_tiered" : setting.IsMetered ? "metered" : "regular"),
                CalculationBase = sourceTariff.CalculationBase,
                Rate = roundedRate,
                EffectiveFrom = effectiveFrom,
                Comment = NormalizeOptional(request.ChangeReason) ?? $"Изменение ставки услуги «{serviceName}».",
                ElectricityFirstThreshold = sourceTariff.ElectricityFirstThreshold,
                ElectricitySecondThreshold = sourceTariff.ElectricitySecondThreshold,
                ElectricityFirstTierName = sourceTariff.ElectricityFirstTierName,
                ElectricitySecondTierName = sourceTariff.ElectricitySecondTierName,
                ElectricityThirdTierName = sourceTariff.ElectricityThirdTierName,
                ElectricityFirstRate = sourceTariff.ElectricityFirstRate,
                ElectricitySecondRate = sourceTariff.ElectricitySecondRate,
                ElectricityThirdRate = sourceTariff.ElectricityThirdRate,
                ElectricityTiersJson = sourceTariff.ElectricityTiersJson,
            };
        }
        ArgumentNullException.ThrowIfNull(tariff);
        CopyTariffVersionTerms(
            tariff,
            sourceTariff,
            serviceName,
            setting.HasTieredTariff ? "metered_tiered" : setting.IsMetered ? "metered" : "regular",
            roundedRate,
            effectiveFrom,
            NormalizeOptional(request.ChangeReason));

        var targetServiceRequest = request.Service with { TariffId = tariff.Id };
        var linkValidation = await ValidateChargeServiceAccountingLinksAsync(targetServiceRequest, cancellationToken, tariff);
        if (!linkValidation.Succeeded)
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(linkValidation.ErrorCode!, linkValidation.ErrorMessage!);
        }

        var becomesCurrent = effectiveFrom >= sourceTariff.EffectiveFrom;
        var serviceRequest = becomesCurrent
            ? targetServiceRequest
            : request.Service with { TariffId = sourceTariff.Id };

        var oldValues = ToChargeServiceAuditValues(setting);
        ApplyChargeServiceSetting(setting, serviceRequest);
        setting.UpdatedAtUtc = DateTimeOffset.UtcNow;
        if (createdTariff)
        {
            tariffRepository.Add(tariff);
        }
        if (sourceTariff.EffectiveFrom != effectiveFrom)
        {
            await chargeServiceSettingRepository.SetTariffVersionAsync(
                setting.Id,
                sourceTariff.Id,
                sourceTariff.EffectiveFrom,
                cancellationToken);
        }
        await chargeServiceSettingRepository.SetTariffVersionAsync(setting.Id, tariff.Id, effectiveFrom, cancellationToken);
        AddAudit(
            actorUserId,
            createdTariff ? "dictionary.tariff_created" : "dictionary.tariff_updated",
            "tariff",
            tariff.Id,
            createdTariff
                ? $"Создана версия ставки {FormatTariffAuditDetails(tariff)} для услуги {serviceName}."
                : $"Обновлена версия ставки {FormatTariffAuditDetails(tariff)} для услуги {serviceName}.",
            NormalizeOptional(request.ChangeReason));
        AddAudit(
            actorUserId,
            "dictionary.charge_service_tariff_version_changed",
            "charge_service",
            setting.Id,
            $"Для услуги {serviceName} добавлена ставка {roundedRate.ToString(CultureInfo.InvariantCulture)} с {effectiveFrom:dd.MM.yyyy}.",
            NormalizeOptional(request.ChangeReason),
            oldValues,
            ToChargeServiceAuditValues(setting));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (setting.IncomeTypeId.HasValue)
        {
            await tariffAccrualRecalculationService.RecalculateExistingUnpaidAsync(
                setting.Id,
                setting.IncomeTypeId.Value,
                effectiveFrom,
                actorUserId,
                $"Автоматический перерасчёт после изменения ставки услуги «{setting.Name}».",
                cancellationToken);
        }

        return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Success(
            new UpdatedChargeServiceWithTariffDto(ToChargeServiceSettingDto(setting), ToTariffDto(tariff)));
    }

    private async Task<Tariff?> FindTariffModeSourceAsync(
        ChargeServiceSetting setting,
        Guid requestedTariffId,
        CancellationToken cancellationToken)
    {
        var sourceTariff = requestedTariffId == setting.TariffId
            ? await tariffRepository.FindActiveAsync(requestedTariffId, cancellationToken)
            : await chargeServiceSettingRepository.FindLinkedTariffAsync(setting.Id, requestedTariffId, cancellationToken);
        if (sourceTariff is null && setting.TariffId.HasValue)
        {
            sourceTariff = await tariffRepository.FindActiveAsync(setting.TariffId.Value, cancellationToken);
        }
        return sourceTariff;
    }

    private async Task<DictionaryResult<UpdatedChargeServiceWithTariffDto>> ChangeChargeServiceTariffModeAsync(
        ChargeServiceSetting setting,
        UpdateChargeServiceWithTariffRequest request,
        string serviceName,
        Guid? actorUserId,
        CancellationToken cancellationToken)
    {
        var mode = request.TariffMode!.Trim().ToLowerInvariant();
        if (mode is not "regular" and not "metered" and not "metered_tiered")
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(
                "charge_service_tariff_mode_invalid",
                "Режим тарифа должен быть обычным, по счетчику или по счетчику с порогами.");
        }

        if (!request.EffectiveFrom.HasValue)
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(
                "charge_service_tariff_mode_date_required",
                "Укажите дату начала действия новой версии тарифа.");
        }

        var sourceTariff = await FindTariffModeSourceAsync(setting, request.Service.TariffId!.Value, cancellationToken);
        if (sourceTariff is null)
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(
                "charge_service_tariff_not_found",
                "Действующий тариф услуги не найден.");
        }

        OptimisticConcurrencyGuard.EnsureCurrent(request.TariffVersion, sourceTariff);

        var incomeType = request.Service.IncomeTypeId.HasValue
            ? await incomeTypeRepository.FindActiveAsync(request.Service.IncomeTypeId.Value, cancellationToken)
            : null;
        if (incomeType is null)
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(
                "charge_service_income_type_not_found",
                "Вид поступления для услуги не найден.");
        }

        var targetCalculationBase = ResolveTariffModeCalculationBase(
            mode,
            incomeType.Code,
            sourceTariff.CalculationBase,
            NormalizeOptional(request.CalculationBase));
        if (targetCalculationBase is null)
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(
                "charge_service_meter_kind_required",
                "Для расчета по счетчику выберите вид поступления «Вода» или «Электроэнергия».");
        }

        var isMetered = mode is "metered" or "metered_tiered";
        var existingSchedule = await chargeServiceSettingRepository.GetActiveTariffScheduleAsync(setting.Id, cancellationToken);
        var startsOn = request.EffectiveFrom.Value;
        var matchingPeriod = existingSchedule.Periods.FirstOrDefault(item => item.EffectiveFrom == startsOn);
        var endsOn = matchingPeriod is not null ? matchingPeriod.EffectiveTo : existingSchedule.Periods
            .Where(item => item.EffectiveFrom > startsOn).OrderBy(item => item.EffectiveFrom)
            .Select(item => (DateOnly?)item.EffectiveFrom.AddDays(-1)).FirstOrDefault();
        if (await chargeServiceSettingRepository.HasIncompatibleIndividualTariffAsync(
            setting.Id, targetCalculationBase, startsOn, endsOn, cancellationToken))
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(
                "charge_service_individual_tariff_base_conflict",
                "В этом периоде гаражам назначены индивидуальные тарифы с другой базой расчёта. Сначала ограничьте или отмените эти назначения, затем измените способ расчёта услуги.");
        }
        var isTiered = mode == "metered_tiered";
        if (isTiered && !IsMeterCalculationBase(targetCalculationBase))
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(
                "charge_service_tiered_meter_required",
                "Пороговый режим доступен только для тарифа по счетчику.");
        }

        if (request.Service.IsMetered != isMetered || request.Service.HasTieredTariff != isTiered)
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(
                "charge_service_tariff_mode_mismatch",
                "Параметры услуги не соответствуют выбранному режиму тарифа. Обновите страницу и повторите действие.");
        }

        var roundedRate = MoneyMath.RoundRate(request.Rate);
        var requestedTiers = isTiered
            ? BuildTariffModeElectricityTiers(request.ElectricityTiers, sourceTariff, roundedRate)
            : null;
        var tariffValidationRequest = new UpsertTariffRequest(
            serviceName,
            targetCalculationBase,
            roundedRate,
            request.EffectiveFrom.Value,
            request.ChangeReason,
            ElectricityTiers: requestedTiers);
        var tiersValidation = ValidateElectricityTiers(targetCalculationBase, tariffValidationRequest);
        if (!tiersValidation.Succeeded)
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(tiersValidation.ErrorCode!, tiersValidation.ErrorMessage!);
        }

        var tariff = await chargeServiceSettingRepository.FindTariffVersionAsync(
            setting.Id,
            request.EffectiveFrom.Value,
            cancellationToken);
        if (tariff is not null && (await chargeServiceSettingRepository.HasOtherServiceTariffReferenceAsync(setting.Id, tariff.Id, cancellationToken)
            || await chargeServiceSettingRepository.HasOtherTariffPeriodAsync(setting.Id, tariff.Id, request.EffectiveFrom.Value, cancellationToken)))
            tariff = null;
        var createdTariff = tariff is null;
        tariff ??= new Tariff
        {
            Name = CreateServiceTariffVersionName(serviceName, mode),
            CalculationBase = targetCalculationBase,
            Rate = roundedRate,
            EffectiveFrom = request.EffectiveFrom.Value,
            Comment = NormalizeOptional(request.ChangeReason) ?? $"Новая версия режима услуги «{serviceName}».",
        };
        tariff.Name = CreateServiceTariffVersionName(serviceName, mode);
        tariff.CalculationBase = targetCalculationBase;
        tariff.Rate = roundedRate;
        tariff.Comment = NormalizeOptional(request.ChangeReason) ?? tariff.Comment;
        tariff.IsArchived = false;
        tariff.UpdatedAtUtc = DateTimeOffset.UtcNow;
        ApplyElectricityTiers(tariff, tiersValidation.Value);

        var targetServiceRequest = request.Service with
        {
            TariffId = tariff.Id,
            IsMetered = isMetered,
            HasTieredTariff = isTiered,
            UnitName = request.Service.UnitName
        };
        var linkValidation = await ValidateChargeServiceAccountingLinksAsync(targetServiceRequest, cancellationToken, tariff);
        if (!linkValidation.Succeeded)
        {
            return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(linkValidation.ErrorCode!, linkValidation.ErrorMessage!);
        }


        var becomesCurrent = tariff.EffectiveFrom >= sourceTariff.EffectiveFrom;
        var serviceRequest = becomesCurrent
            ? targetServiceRequest
            : request.Service with
            {
                TariffId = sourceTariff.Id,
                IsMetered = setting.IsMetered,
                HasTieredTariff = setting.HasTieredTariff,
                UnitName = setting.UnitName
            };

        var oldValues = ToChargeServiceAuditValues(setting);
        ApplyChargeServiceSetting(setting, serviceRequest);
        setting.UpdatedAtUtc = DateTimeOffset.UtcNow;
        if (createdTariff)
        {
            tariffRepository.Add(tariff);
        }
        if (sourceTariff.EffectiveFrom != tariff.EffectiveFrom)
        {
            await chargeServiceSettingRepository.SetTariffVersionAsync(
                setting.Id,
                sourceTariff.Id,
                sourceTariff.EffectiveFrom,
                cancellationToken);
        }
        await chargeServiceSettingRepository.SetTariffVersionAsync(setting.Id, tariff.Id, tariff.EffectiveFrom, cancellationToken);
        AddAudit(
            actorUserId,
            createdTariff ? "dictionary.tariff_created" : "dictionary.tariff_updated",
            "tariff",
            tariff.Id,
            createdTariff
                ? $"Создана версия тарифа {FormatTariffAuditDetails(tariff)} при смене режима услуги {serviceName}."
                : $"Обновлена версия тарифа {FormatTariffAuditDetails(tariff)} при смене режима услуги {serviceName}.",
            NormalizeOptional(request.ChangeReason));
        AddAudit(
            actorUserId,
            "dictionary.charge_service_tariff_mode_changed",
            "charge_service",
            setting.Id,
            $"Режим услуги {serviceName} изменен на {FormatTariffMode(mode)}.",
            NormalizeOptional(request.ChangeReason),
            oldValues,
            ToChargeServiceAuditValues(setting));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        if (setting.IncomeTypeId.HasValue)
        {
            await tariffAccrualRecalculationService.RecalculateExistingUnpaidAsync(
                setting.Id,
                setting.IncomeTypeId.Value,
                tariff.EffectiveFrom,
                actorUserId,
                $"Автоматический перерасчёт после смены режима тарифа услуги «{setting.Name}».",
                cancellationToken);
        }

        return DictionaryResult<UpdatedChargeServiceWithTariffDto>.Success(
            new UpdatedChargeServiceWithTariffDto(ToChargeServiceSettingDto(setting), ToTariffDto(tariff)));
    }

    public async Task<DictionaryResult<ChargeServiceSettingDto>> ArchiveChargeServiceSettingAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateArchiveReason<ChargeServiceSettingDto>(reason, out var archiveReason) is { } reasonError)
        {
            return reasonError;
        }

        var setting = await chargeServiceSettingRepository.FindActiveAsync(id, cancellationToken);
        if (setting is null)
        {
            return DictionaryResult<ChargeServiceSettingDto>.Failure("charge_service_not_found", "Настройка услуги не найдена.");
        }

        setting.IsArchived = true;
        setting.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.charge_service_archived", "charge_service", setting.Id, $"Архивирована настройка услуги {setting.Name}.", archiveReason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<ChargeServiceSettingDto>.Success(ToChargeServiceSettingDto(setting));
    }

    public async Task<DictionaryResult<ChargeServiceSettingDto>> RestoreChargeServiceSettingAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
    {
        await using var fundAllocationLock = await fundRepository.AcquireAllocationLockAsync(cancellationToken);
        var setting = await chargeServiceSettingRepository.FindArchivedAsync(id, cancellationToken);
        if (setting is null)
        {
            return DictionaryResult<ChargeServiceSettingDto>.Failure("charge_service_not_found", "Настройка услуги не найдена в архиве.");
        }

        if (await chargeServiceSettingRepository.ActiveDuplicateExistsAsync(id, setting.Name, cancellationToken))
        {
            return DictionaryResult<ChargeServiceSettingDto>.Failure("charge_service_duplicate", "Активная услуга с таким наименованием уже существует.");
        }

        var fundValidation = await ValidateChargeServiceFundAsync(setting.IncomeTypeId, cancellationToken);
        if (!fundValidation.Succeeded)
        {
            return DictionaryResult<ChargeServiceSettingDto>.Failure(fundValidation.ErrorCode!, fundValidation.ErrorMessage!);
        }
        setting.IsArchived = false;
        setting.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.charge_service_restored", "charge_service", setting.Id, $"Восстановлена настройка услуги {setting.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<ChargeServiceSettingDto>.Success(ToChargeServiceSettingDto(setting));
    }

    public async Task<IReadOnlyList<IrregularPaymentDto>> GetIrregularPaymentsAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var items = await irregularPaymentRepository.GetListAsync(normalizedSearch, includeArchived, NormalizeListLimit(limit), cancellationToken);
        return await ToIrregularPaymentDtosAsync(items, cancellationToken);
    }

    public async Task<DictionaryResult<IrregularPaymentDto>> CreateIrregularPaymentAsync(UpsertIrregularPaymentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (await irregularPaymentRepository.ActiveDuplicateExistsAsync(null, name, cancellationToken))
        {
            return DictionaryResult<IrregularPaymentDto>.Failure("irregular_payment_duplicate", "Нерегулярный платеж с таким наименованием уже существует.");
        }

        var payment = new IrregularPayment
        {
            Name = name,
            Amount = MoneyMath.RoundMoney(request.Amount),
            IsActive = request.IsActive
        };

        irregularPaymentRepository.Add(payment);
        AddAudit(actorUserId, "dictionary.irregular_payment_created", "irregular_payment", payment.Id, $"Создан нерегулярный платеж {payment.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<IrregularPaymentDto>.Success(await ToIrregularPaymentDtoAsync(payment, cancellationToken));
    }

    public async Task<DictionaryResult<IrregularPaymentDto>> UpdateIrregularPaymentAsync(Guid id, UpsertIrregularPaymentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var payment = await irregularPaymentRepository.FindActiveAsync(id, cancellationToken);
        if (payment is null)
        {
            return DictionaryResult<IrregularPaymentDto>.Failure("irregular_payment_not_found", "Нерегулярный платеж не найден.");
        }

        var name = request.Name.Trim();
        if (await irregularPaymentRepository.ActiveDuplicateExistsAsync(id, name, cancellationToken))
        {
            return DictionaryResult<IrregularPaymentDto>.Failure("irregular_payment_duplicate", "Нерегулярный платеж с таким наименованием уже существует.");
        }

        var amount = MoneyMath.RoundMoney(request.Amount);
        if (StringEquals(payment.Name, name) && payment.Amount == amount && payment.IsActive == request.IsActive)
        {
            return DictionaryResult<IrregularPaymentDto>.Success(await ToIrregularPaymentDtoAsync(payment, cancellationToken));
        }

        var oldValues = new Dictionary<string, object?>
        {
            ["name"] = payment.Name,
            ["amount"] = payment.Amount,
            ["isActive"] = payment.IsActive
        };
        var newValues = new Dictionary<string, object?>
        {
            ["name"] = name,
            ["amount"] = amount,
            ["isActive"] = request.IsActive
        };

        payment.Name = name;
        payment.Amount = amount;
        payment.IsActive = request.IsActive;
        payment.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.irregular_payment_updated", "irregular_payment", payment.Id, $"Обновлен нерегулярный платеж {payment.Name}.", oldValues: oldValues, newValues: newValues);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<IrregularPaymentDto>.Success(await ToIrregularPaymentDtoAsync(payment, cancellationToken));
    }

    public async Task<DictionaryResult<IrregularPaymentDto>> SetIrregularPaymentStatusAsync(Guid id, UpdateIrregularPaymentStatusRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var payment = await irregularPaymentRepository.FindActiveAsync(id, cancellationToken);
        if (payment is null)
        {
            return DictionaryResult<IrregularPaymentDto>.Failure("irregular_payment_not_found", "Нерегулярный платеж не найден.");
        }

        if (payment.IsActive == request.IsActive)
        {
            return DictionaryResult<IrregularPaymentDto>.Success(await ToIrregularPaymentDtoAsync(payment, cancellationToken));
        }

        var oldValues = new Dictionary<string, object?> { ["isActive"] = payment.IsActive };
        var newValues = new Dictionary<string, object?> { ["isActive"] = request.IsActive };
        payment.IsActive = request.IsActive;
        payment.UpdatedAtUtc = DateTimeOffset.UtcNow;

        var actionName = request.IsActive ? "активирован" : "деактивирован";
        AddAudit(actorUserId, "dictionary.irregular_payment_status_changed", "irregular_payment", payment.Id, $"Нерегулярный платеж {payment.Name} {actionName}.", NormalizeOptional(request.Reason), oldValues, newValues);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<IrregularPaymentDto>.Success(await ToIrregularPaymentDtoAsync(payment, cancellationToken));
    }

    public async Task<DictionaryResult<IrregularPaymentDto>> ArchiveIrregularPaymentAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateArchiveReason<IrregularPaymentDto>(reason, out var archiveReason) is { } reasonError)
        {
            return reasonError;
        }

        var payment = await irregularPaymentRepository.FindActiveAsync(id, cancellationToken);
        if (payment is null)
        {
            return DictionaryResult<IrregularPaymentDto>.Failure("irregular_payment_not_found", "Нерегулярный платеж не найден.");
        }

        if (await irregularPaymentRepository.IsUsedAsync(payment.Id, cancellationToken))
        {
            return DictionaryResult<IrregularPaymentDto>.Failure("irregular_payment_used", "Удаление недоступно: нерегулярный платеж уже используется в платежах или начислениях.");
        }

        payment.IsArchived = true;
        payment.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.irregular_payment_archived", "irregular_payment", payment.Id, $"Удален нерегулярный платеж {payment.Name}.", archiveReason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<IrregularPaymentDto>.Success(await ToIrregularPaymentDtoAsync(payment, cancellationToken));
    }

    public async Task<DictionaryResult<IrregularPaymentDto>> RestoreIrregularPaymentAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
    {
        var payment = await irregularPaymentRepository.FindArchivedAsync(id, cancellationToken);
        if (payment is null)
        {
            return DictionaryResult<IrregularPaymentDto>.Failure("irregular_payment_not_found", "Нерегулярный платеж не найден в архиве.");
        }

        if (await irregularPaymentRepository.ActiveDuplicateExistsAsync(id, payment.Name, cancellationToken))
        {
            return DictionaryResult<IrregularPaymentDto>.Failure("irregular_payment_duplicate", "Активный нерегулярный платеж с таким наименованием уже существует.");
        }

        payment.IsArchived = false;
        payment.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.irregular_payment_restored", "irregular_payment", payment.Id, $"Восстановлен нерегулярный платеж {payment.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<IrregularPaymentDto>.Success(await ToIrregularPaymentDtoAsync(payment, cancellationToken));
    }

    public async Task<IReadOnlyList<FeeCampaignDto>> GetFeeCampaignsAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
    {
        var normalizedSearch = NormalizeSearch(search);
        var campaigns = await feeCampaignRepository.GetListAsync(normalizedSearch, includeArchived, NormalizeListLimit(limit), cancellationToken);
        var collectedAmounts = await feeCampaignRepository.GetCollectedAmountsAsync(
            campaigns.Select(campaign => campaign.Id).ToArray(),
            cancellationToken);
        return campaigns.Select(campaign => ToFeeCampaignDto(campaign, collectedAmounts.GetValueOrDefault(campaign.Id))).ToList();
    }

    public async Task<DictionaryResult<FeeCampaignDto>> CreateFeeCampaignAsync(UpsertFeeCampaignRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateFeeCampaignRequest(request) is { } validationError)
        {
            return validationError;
        }

        var name = request.Name.Trim();
        if (await feeCampaignRepository.ActiveDuplicateExistsAsync(null, name, cancellationToken))
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_duplicate", "Активный сбор с таким наименованием уже существует.");
        }

        var incomeType = await incomeTypeRepository.FindActiveAsync(request.IncomeTypeId, cancellationToken);
        if (incomeType is null)
        {
            return DictionaryResult<FeeCampaignDto>.Failure(
                "fee_campaign_income_type_not_found",
                "Выбранное назначение поступления не найдено.");
        }
        if (!incomeType.DestinationFundId.HasValue ||
            !await fundRepository.ActiveFundExistsAsync(incomeType.DestinationFundId.Value, cancellationToken))
        {
            return DictionaryResult<FeeCampaignDto>.Failure(
                "fee_campaign_fund_not_found",
                "Для выбранного назначения поступления должен быть настроен действующий фонд.");
        }

        var participants = await ResolveFeeCampaignParticipantsAsync(request, cancellationToken);
        if (!participants.Succeeded)
        {
            return DictionaryResult<FeeCampaignDto>.Failure(participants.ErrorCode!, participants.ErrorMessage!);
        }

        var amounts = await CalculateFeeCampaignAmountsAsync(request, participants.Value!, cancellationToken);
        if (request.AmountCalculationMode == FeeCampaignAmountCalculationModes.Target && amounts.ContributionAmount <= 0m)
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_participants_required", "Для расчёта суммы сбора нужен хотя бы один действующий гараж.");
        }
        var campaign = new FeeCampaign { Name = name };
        ApplyFeeCampaign(campaign, request, incomeType.Id, amounts.ContributionAmount, amounts.TargetAmount);
        campaign.IncomeType = incomeType;
        SyncFeeCampaignParticipants(campaign, participants.Value!);

        feeCampaignRepository.Add(campaign);
        AddAudit(actorUserId, "dictionary.fee_campaign_created", "fee_campaign", campaign.Id, $"Объявлен сбор {campaign.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<FeeCampaignDto>.Success(ToFeeCampaignDto(campaign));
    }

    public async Task<DictionaryResult<FeeCampaignDto>> UpdateFeeCampaignAsync(Guid id, UpsertFeeCampaignRequest request, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateFeeCampaignRequest(request) is { } validationError)
        {
            return validationError;
        }

        await using var campaignLock = await feeCampaignRepository.AcquirePaymentLockAsync(id, cancellationToken);
        var campaign = await feeCampaignRepository.FindActiveWithDetailsAsync(id, cancellationToken);
        if (campaign is null)
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_not_found", "Сбор не найден.");
        }
        if (campaign.ClosedAtUtc.HasValue)
        {
            return DictionaryResult<FeeCampaignDto>.Failure(
                "fee_campaign_closed",
                "Закрытый сбор нельзя изменять: его условия и итог уже зафиксированы.");
        }

        var name = request.Name.Trim();
        if (await feeCampaignRepository.ActiveDuplicateExistsAsync(id, name, cancellationToken))
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_duplicate", "Активный сбор с таким наименованием уже существует.");
        }

        var incomeType = await incomeTypeRepository.FindActiveAsync(request.IncomeTypeId, cancellationToken);
        if (incomeType is null)
        {
            return DictionaryResult<FeeCampaignDto>.Failure(
                "fee_campaign_income_type_not_found",
                "Выбранное назначение поступления не найдено.");
        }
        if (!incomeType.DestinationFundId.HasValue ||
            !await fundRepository.ActiveFundExistsAsync(incomeType.DestinationFundId.Value, cancellationToken))
        {
            return DictionaryResult<FeeCampaignDto>.Failure(
                "fee_campaign_fund_not_found",
                "Для выбранного назначения поступления должен быть настроен действующий фонд.");
        }

        var participants = await ResolveFeeCampaignParticipantsAsync(request, cancellationToken, campaign);
        if (!participants.Succeeded)
        {
            return DictionaryResult<FeeCampaignDto>.Failure(participants.ErrorCode!, participants.ErrorMessage!);
        }

        var amounts = await CalculateFeeCampaignAmountsAsync(request, participants.Value!, cancellationToken);
        if (request.AmountCalculationMode == FeeCampaignAmountCalculationModes.Target && amounts.ContributionAmount <= 0m)
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_participants_required", "Для расчёта суммы сбора нужен хотя бы один действующий гараж.");
        }
        var campaignAccruals = await feeCampaignRepository.GetAccrualsForSettlementAsync(
            campaign.Id,
            cancellationToken);
        var participantGarageIds = campaign.ParticipantGarages
            .Select(participant => participant.GarageId)
            .Concat(participants.Value!.Select(garage => garage.Id))
            .Distinct()
            .ToArray();
        var campaignAllocationKeys = FeeCampaignAccrualSettlement.BuildCampaignWideAllocationKeys(
            campaignAccruals,
            [campaign.IncomeTypeId, incomeType.Id],
            participantGarageIds);
        await using var allocationLock = await accrualPaymentAllocationRepository.AcquireRebuildLockAsync(
            campaignAllocationKeys,
            cancellationToken);
        var collectedAmount = decimal.Round(
            await feeCampaignRepository.GetCollectedAmountAsync(campaign.Id, cancellationToken),
            2,
            MidpointRounding.AwayFromZero);
        if (FeeCampaignMatches(campaign, request, participants.Value!, incomeType.Id, amounts.ContributionAmount, amounts.TargetAmount))
        {
            return DictionaryResult<FeeCampaignDto>.Success(ToFeeCampaignDto(campaign, collectedAmount));
        }

        if (amounts.TargetAmount <= collectedAmount)
        {
            return DictionaryResult<FeeCampaignDto>.Failure(
                "fee_campaign_target_not_above_collected",
                $"Новая плановая сумма должна быть больше уже собранной суммы {collectedAmount:F2}. Для завершения используйте закрытие сбора.");
        }

        var participantsChanged = !FeeCampaignParticipantsMatch(campaign, request, participants.Value!);
        var incomeTypeChanged = campaign.IncomeTypeId != incomeType.Id;
        var hasAccruals = (participantsChanged || incomeTypeChanged) && campaignAccruals.Count > 0;
        if (participantsChanged && hasAccruals)
        {
            return DictionaryResult<FeeCampaignDto>.Failure(
                "fee_campaign_participants_locked",
                "Нельзя изменить состав участников сбора после создания начислений. Исторический состав должен оставаться неизменным.");
        }
        if (incomeTypeChanged && hasAccruals)
        {
            return DictionaryResult<FeeCampaignDto>.Failure(
                "fee_campaign_income_type_locked",
                "Нельзя изменить назначение поступления после создания начислений по сбору. Исторические проводки должны оставаться в прежнем фонде.");
        }

        var oldValues = ToFeeCampaignAuditValues(campaign);
        ApplyFeeCampaign(campaign, request, incomeType.Id, amounts.ContributionAmount, amounts.TargetAmount);
        campaign.IncomeType = incomeType;
        SyncFeeCampaignParticipants(campaign, participants.Value!);
        campaign.UpdatedAtUtc = DateTimeOffset.UtcNow;
        var newValues = ToFeeCampaignAuditValues(campaign);

        AddAudit(actorUserId, "dictionary.fee_campaign_updated", "fee_campaign", campaign.Id, $"Изменен сбор {campaign.Name}.", oldValues: oldValues, newValues: newValues);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<FeeCampaignDto>.Success(ToFeeCampaignDto(campaign, collectedAmount));
    }

    public async Task<DictionaryResult<FeeCampaignDto>> CloseFeeCampaignAsync(
        Guid id,
        CloseFeeCampaignRequest request,
        Guid? actorUserId,
        CancellationToken cancellationToken)
    {
        await using var campaignLock = await feeCampaignRepository.AcquirePaymentLockAsync(id, cancellationToken);
        var campaign = await feeCampaignRepository.FindActiveWithDetailsAsync(id, cancellationToken);
        if (campaign is null)
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_not_found", "Сбор не найден.");
        }

        if (campaign.ClosedAtUtc.HasValue)
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_already_closed", "Сбор уже закрыт.");
        }

        var comment = NormalizeOptional(request.Comment);
        if (comment?.Length > 1000)
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_closure_comment_too_long", "Комментарий не должен превышать 1000 символов.");
        }

        var accruals = await feeCampaignRepository.GetAccrualsForSettlementAsync(id, cancellationToken);
        var settlementKeys = FeeCampaignAccrualSettlement.BuildCampaignWideAllocationKeys(
            accruals,
            [campaign.IncomeTypeId]);
        await using var allocationLock = await accrualPaymentAllocationRepository.AcquireRebuildLockAsync(
            settlementKeys,
            cancellationToken);

        var collectedAmount = decimal.Round(
            await feeCampaignRepository.GetCollectedAmountAsync(id, cancellationToken),
            2,
            MidpointRounding.AwayFromZero);
        var isClosedEarly = collectedAmount < campaign.TargetAmount;
        if (isClosedEarly && comment is null)
        {
            return DictionaryResult<FeeCampaignDto>.Failure(
                "fee_campaign_closure_comment_required",
                "Для досрочного закрытия сбора укажите обязательный комментарий.");
        }

        var paidAmountsByGarage = await feeCampaignRepository.GetPaidAmountsByGarageAsync(id, cancellationToken);
        campaign.ClosedAtUtc = DateTimeOffset.UtcNow;
        campaign.ClosedByUserId = actorUserId;
        campaign.IsClosedEarly = isClosedEarly;
        campaign.ClosureComment = comment;
        campaign.UpdatedAtUtc = campaign.ClosedAtUtc.Value;
        settlementKeys = FeeCampaignAccrualSettlement.SettleClosedCampaign(
                accruals,
                paidAmountsByGarage,
                campaign.ClosedAtUtc.Value)
            .ToArray();
        await accrualPaymentAllocationRepository.RebuildAsync(settlementKeys, cancellationToken);

        AddAudit(
            actorUserId,
            "dictionary.fee_campaign_closed",
            "fee_campaign",
            campaign.Id,
            isClosedEarly
                ? $"Досрочно закрыт сбор {campaign.Name}. Собрано {collectedAmount:F2} из {campaign.TargetAmount:F2}."
                : $"Закрыт сбор {campaign.Name}. План {campaign.TargetAmount:F2} выполнен.",
            comment,
            newValues: ToFeeCampaignAuditValues(campaign));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<FeeCampaignDto>.Success(ToFeeCampaignDto(campaign, collectedAmount));
    }

    public async Task<DictionaryResult<FeeCampaignDto>> ArchiveFeeCampaignAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (ValidateArchiveReason<FeeCampaignDto>(reason, out var archiveReason) is { } reasonError)
        {
            return reasonError;
        }

        await using var campaignLock = await feeCampaignRepository.AcquirePaymentLockAsync(id, cancellationToken);
        var campaign = await feeCampaignRepository.FindActiveWithDetailsAsync(id, cancellationToken);
        if (campaign is null)
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_not_found", "Сбор не найден.");
        }
        if (!campaign.ClosedAtUtc.HasValue)
        {
            return DictionaryResult<FeeCampaignDto>.Failure(
                "fee_campaign_must_be_closed_before_archive",
                "Открытый сбор нельзя архивировать. Сначала закройте сбор, чтобы зафиксировать расчёты участников.");
        }

        var collectedAmount = decimal.Round(
            await feeCampaignRepository.GetCollectedAmountAsync(id, cancellationToken),
            2,
            MidpointRounding.AwayFromZero);

        campaign.IsArchived = true;
        campaign.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.fee_campaign_archived", "fee_campaign", campaign.Id, $"Архивирован сбор {campaign.Name}.", archiveReason);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<FeeCampaignDto>.Success(ToFeeCampaignDto(campaign, collectedAmount));
    }

    public async Task<DictionaryResult<FeeCampaignDto>> RestoreFeeCampaignAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
    {
        await using var campaignLock = await feeCampaignRepository.AcquirePaymentLockAsync(id, cancellationToken);
        var campaign = await feeCampaignRepository.FindArchivedWithDetailsAsync(id, cancellationToken);
        if (campaign is null)
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_not_found", "Сбор не найден в архиве.");
        }

        if (await feeCampaignRepository.ActiveDuplicateExistsAsync(id, campaign.Name, cancellationToken))
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_duplicate", "Активный сбор с таким наименованием уже существует.");
        }

        var collectedAmount = decimal.Round(
            await feeCampaignRepository.GetCollectedAmountAsync(id, cancellationToken),
            2,
            MidpointRounding.AwayFromZero);

        campaign.IsArchived = false;
        campaign.UpdatedAtUtc = DateTimeOffset.UtcNow;

        AddAudit(actorUserId, "dictionary.fee_campaign_restored", "fee_campaign", campaign.Id, $"Восстановлен сбор {campaign.Name}.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<FeeCampaignDto>.Success(ToFeeCampaignDto(campaign, collectedAmount));
    }

    private async Task<Owner?> FindOwnerOrNullAsync(Guid? ownerId, CancellationToken cancellationToken)
    {
        return ownerId is null
            ? null
            : await ownerRepository.FindActiveAsync(ownerId.Value, cancellationToken);
    }

    private static DictionaryResult<T>? ValidateArchiveReason<T>(string? reason, out string normalizedReason)
    {
        normalizedReason = reason?.Trim() ?? string.Empty;
        if (ActionCommentRequirementContext.IsRequired && normalizedReason.Length == 0)
        {
            return DictionaryResult<T>.Failure("dictionary_archive_reason_required", "Укажите причину удаления записи.");
        }

        if (normalizedReason.Length > 1000)
        {
            return DictionaryResult<T>.Failure("dictionary_archive_reason_too_long", "Причина удаления не должна быть длиннее 1000 символов.");
        }

        return null;
    }

    private async Task<IReadOnlyList<OpeningBalanceAdjustmentDto>> GetOpeningBalanceAdjustmentsAsync(
        string targetKind,
        Guid targetId,
        CancellationToken cancellationToken)
    {
        var items = await openingBalanceAdjustmentRepository.GetListAsync(targetKind, targetId, cancellationToken);
        return items.Select(ToOpeningBalanceAdjustmentDto).ToList();
    }

    private static DictionaryResult<OpeningBalanceAdjustmentDto>? ValidateOpeningBalanceAdjustment(CreateOpeningBalanceAdjustmentRequest request)
    {
        if (request.EffectiveDate == default)
        {
            return DictionaryResult<OpeningBalanceAdjustmentDto>.Failure("opening_balance_effective_date_required", "Укажите дату корректировки.");
        }

        var reason = request.Reason?.Trim() ?? string.Empty;
        if (ActionCommentRequirementContext.IsRequired && reason.Length == 0)
        {
            return DictionaryResult<OpeningBalanceAdjustmentDto>.Failure("opening_balance_reason_required", "Укажите причину корректировки начального баланса.");
        }

        if (reason.Length > 1000)
        {
            return DictionaryResult<OpeningBalanceAdjustmentDto>.Failure("opening_balance_reason_too_long", "Причина корректировки не должна быть длиннее 1000 символов.");
        }

        return null;
    }

    private async Task<DictionaryResult<OpeningBalanceAdjustmentDto>> SaveOpeningBalanceAdjustmentAsync(
        string targetKind,
        Guid targetId,
        string targetName,
        decimal previousAmount,
        decimal? previousOverdueDebt,
        CreateOpeningBalanceAdjustmentRequest request,
        Guid? actorUserId,
        Action<decimal, decimal?> updateValues,
        Action touchTarget,
        CancellationToken cancellationToken)
    {
        var newAmount = MoneyMath.RoundMoney(request.NewAmount);
        previousAmount = MoneyMath.RoundMoney(previousAmount);
        if (newAmount < -999999999m || newAmount > 999999999m)
        {
            return DictionaryResult<OpeningBalanceAdjustmentDto>.Failure(
                "opening_balance_amount_invalid",
                "Начальный баланс должен быть от -999999999 до 999999999.");
        }

        decimal? newOverdueDebt = targetKind == OpeningBalanceAdjustmentTargetKinds.Garage
            ? MoneyMath.RoundMoney(request.NewOverdueDebt ?? Math.Max(newAmount, 0m))
            : null;
        if (newOverdueDebt.HasValue)
        {
            newAmount = NormalizeGarageStartingBalance(newAmount, newOverdueDebt.Value);
            if (newOverdueDebt.Value < 0m || newOverdueDebt.Value > 999999999m || newOverdueDebt.Value > Math.Max(newAmount, 0m))
            {
                return DictionaryResult<OpeningBalanceAdjustmentDto>.Failure(
                    "garage_starting_overdue_debt_invalid",
                    "Начальная просроченная задолженность должна быть от 0 до 999999999 и не может превышать общую начальную задолженность.");
            }
        }

        var reason = request.Reason?.Trim() ?? string.Empty;
        if (newAmount == previousAmount && newOverdueDebt == previousOverdueDebt)
        {
            return DictionaryResult<OpeningBalanceAdjustmentDto>.Failure("opening_balance_unchanged", "Новые начальные значения совпадают с действующими.");
        }

        var adjustment = new OpeningBalanceAdjustment
        {
            TargetKind = targetKind,
            TargetId = targetId,
            EffectiveDate = request.EffectiveDate,
            PreviousAmount = previousAmount,
            NewAmount = newAmount,
            PreviousOverdueDebt = previousOverdueDebt,
            NewOverdueDebt = newOverdueDebt,
            Reason = reason,
            CreatedByUserId = actorUserId
        };
        updateValues(newAmount, newOverdueDebt);
        touchTarget();
        openingBalanceAdjustmentRepository.Add(adjustment);

        var entityLabel = targetKind == OpeningBalanceAdjustmentTargetKinds.Garage ? "гаража" : "поставщика";
        AddAudit(
            actorUserId,
            $"dictionary.{targetKind}_opening_balance_adjusted",
            "opening_balance_adjustment",
            adjustment.Id,
            $"Скорректирован начальный баланс {entityLabel} {targetName}.",
            adjustment.Reason,
            new Dictionary<string, object?>
            {
                ["startingBalance"] = previousAmount,
                ["startingOverdueDebt"] = previousOverdueDebt
            },
            new Dictionary<string, object?>
            {
                ["startingBalance"] = newAmount,
                ["startingOverdueDebt"] = newOverdueDebt
            });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return DictionaryResult<OpeningBalanceAdjustmentDto>.Success(ToOpeningBalanceAdjustmentDto(adjustment));
    }

    private static OpeningBalanceAdjustmentDto ToOpeningBalanceAdjustmentDto(OpeningBalanceAdjustment adjustment) => new(
        adjustment.Id,
        adjustment.TargetKind,
        adjustment.TargetId,
        adjustment.EffectiveDate,
        adjustment.PreviousAmount,
        adjustment.NewAmount,
        adjustment.Reason,
        adjustment.CreatedByUserId,
        adjustment.CreatedAtUtc,
        adjustment.PreviousOverdueDebt,
        adjustment.NewOverdueDebt);

    private static MeasurementUnitDto ToMeasurementUnitDto(MeasurementUnit unit) => new(unit.Id, unit.Name, unit.IsArchived);

    private void AddAudit(
        Guid? actorUserId,
        string action,
        string entityType,
        Guid entityId,
        string summary,
        string? reason = null,
        IReadOnlyDictionary<string, object?>? oldValues = null,
        IReadOnlyDictionary<string, object?>? newValues = null)
    {
        auditEventWriter.Add(new AuditEventWriteRequest(
            actorUserId,
            action,
            entityType,
            entityId.ToString(),
            Summary: summary,
            EntityDisplayName: NormalizeAuditDisplayName(summary),
            Reason: reason,
            OldValues: oldValues,
            NewValues: newValues,
            FieldLabels: oldValues is null || newValues is null ? null : DictionaryFieldLabels,
            Metadata: new Dictionary<string, object?>
            {
                ["dictionaryEntityType"] = entityType
            }));
    }

    private static string NormalizeAuditDisplayName(string summary)
    {
        return summary.Trim().TrimEnd('.');
    }

    private static string FormatTariffAuditDetails(Tariff tariff)
    {
        var baseDetails = $"{tariff.Name} с {tariff.EffectiveFrom:dd.MM.yyyy}, база {tariff.CalculationBase}, ставка {MoneyFormatting.Format(tariff.Rate)}";
        var tiers = ReadElectricityTiers(tariff);
        if (tiers.Count == 0)
        {
            return baseDetails;
        }

        var lowerBound = 0m;
        var tierDetails = string.Join(", ", tiers.Select(tier =>
        {
            var rangeName = FormatElectricityTierRangeName(
                lowerBound,
                tier.UpperBound,
                TariffCalculationBases.GetUnitName(tariff.CalculationBase));
            if (tier.UpperBound.HasValue)
            {
                lowerBound = tier.UpperBound.Value;
            }

            return $"{rangeName} по {MoneyFormatting.Format(tier.Rate)}";
        }));
        return $"{baseDetails}, пороги: {tierDetails}";
    }

    private static DictionaryResult<ElectricityTierConfig?> ValidateElectricityTiers(string calculationBase, UpsertTariffRequest request, Tariff? existingTariff = null)
    {
        if (!IsMeterCalculationBase(calculationBase))
        {
            return DictionaryResult<ElectricityTierConfig?>.Success(null);
        }

        var unitName = TariffCalculationBases.GetUnitName(calculationBase);

        if (request.ElectricityTiers is not null)
        {
            if (request.ElectricityTiers.Count is < 2 or > 20)
            {
                return DictionaryResult<ElectricityTierConfig?>.Failure(
                    "tariff_electricity_tier_count_invalid",
                    "Укажите от 2 до 20 тарифных ступеней: минимум один порог и последнюю ступень без верхней границы.");
            }

            var existingTiers = existingTariff is null
                ? []
                : ReadElectricityTiers(existingTariff);
            var normalized = new List<ElectricityTierConfigItem>(request.ElectricityTiers.Count);
            decimal? previousUpperBound = null;
            for (var index = 0; index < request.ElectricityTiers.Count; index++)
            {
                var requestedTier = request.ElectricityTiers[index];
                var name = $"Ступень {index + 1}";

                var rate = MoneyMath.RoundRate(requestedTier.Rate);
                if (rate <= 0)
                {
                    return DictionaryResult<ElectricityTierConfig?>.Failure(
                        "tariff_electricity_tier_rate_positive_required",
                        $"Ставка ступени «{name}» должна быть больше 0.");
                }

                var isLast = index == request.ElectricityTiers.Count - 1;
                decimal? upperBound = requestedTier.UpperBound.HasValue
                    ? MoneyMath.RoundMeterValue(requestedTier.UpperBound.Value)
                    : null;
                if (!isLast && !upperBound.HasValue)
                {
                    return DictionaryResult<ElectricityTierConfig?>.Failure(
                        "tariff_electricity_tier_upper_bound_required",
                        $"Для ступени «{name}» укажите верхнюю границу.");
                }

                if (isLast && upperBound.HasValue)
                {
                    return DictionaryResult<ElectricityTierConfig?>.Failure(
                        "tariff_electricity_last_tier_unbounded_required",
                        "Последняя ступень тарифа должна применяться без верхней границы.");
                }

                if (upperBound.HasValue && (upperBound <= 0 || previousUpperBound.HasValue && upperBound <= previousUpperBound))
                {
                    return DictionaryResult<ElectricityTierConfig?>.Failure(
                        "tariff_electricity_tier_upper_bound_invalid",
                        "Границы тарифных ступеней должны быть положительными и строго возрастать.");
                }

                name = FormatElectricityTierRangeName(previousUpperBound ?? 0m, upperBound, unitName);

                var existingTier = requestedTier.Id.HasValue
                    ? existingTiers.FirstOrDefault(tier => tier.Id == requestedTier.Id.Value)
                    : null;
                if (existingTariff is not null && requestedTier.Id.HasValue && existingTier is null)
                {
                    return DictionaryResult<ElectricityTierConfig?>.Failure(
                        "tariff_electricity_tier_not_found",
                        "Одна из изменяемых ступеней тарифа не найдена. Обновите страницу и повторите действие.");
                }

                normalized.Add(new ElectricityTierConfigItem(
                    requestedTier.Id ?? Guid.NewGuid(),
                    name,
                    upperBound,
                    rate,
                    existingTier?.IsCustom ?? true));
                previousUpperBound = upperBound;
            }

            return DictionaryResult<ElectricityTierConfig?>.Success(new ElectricityTierConfig(normalized, true));
        }

        var values = new decimal?[]
        {
            request.ElectricityFirstThreshold,
            request.ElectricitySecondThreshold,
            request.ElectricityFirstRate,
            request.ElectricitySecondRate,
            request.ElectricityThirdRate
        };
        var hasAnyTierValue = values.Any(value => value.HasValue);
        if (!hasAnyTierValue)
        {
            return DictionaryResult<ElectricityTierConfig?>.Success(null);
        }

        if (values.Any(value => !value.HasValue))
        {
            return DictionaryResult<ElectricityTierConfig?>.Failure(
                "tariff_electricity_tiers_incomplete",
                "Для трехтарифной электроэнергии нужно заполнить два порога и три ставки.");
        }

        var firstThreshold = MoneyMath.RoundMeterValue(request.ElectricityFirstThreshold!.Value);
        var secondThreshold = MoneyMath.RoundMeterValue(request.ElectricitySecondThreshold!.Value);
        var firstTierName = FormatElectricityTierRangeName(0m, firstThreshold, unitName);
        var secondTierName = FormatElectricityTierRangeName(firstThreshold, secondThreshold, unitName);
        var thirdTierName = FormatElectricityTierRangeName(secondThreshold, null, unitName);
        var firstRate = MoneyMath.RoundRate(request.ElectricityFirstRate!.Value);
        var secondRate = MoneyMath.RoundRate(request.ElectricitySecondRate!.Value);
        var thirdRate = MoneyMath.RoundRate(request.ElectricityThirdRate!.Value);

        if (firstThreshold <= 0 || secondThreshold <= 0 || firstRate <= 0 || secondRate <= 0 || thirdRate <= 0)
        {
            return DictionaryResult<ElectricityTierConfig?>.Failure(
                "tariff_electricity_tiers_positive_required",
                "Пороги и ставки электроэнергии должны быть больше 0.");
        }

        if (secondThreshold <= firstThreshold)
        {
            return DictionaryResult<ElectricityTierConfig?>.Failure(
                "tariff_electricity_second_threshold_invalid",
                "Второй порог электроэнергии должен быть больше первого.");
        }

        return DictionaryResult<ElectricityTierConfig?>.Success(new ElectricityTierConfig(
        [
            new ElectricityTierConfigItem(Guid.Empty, firstTierName, firstThreshold, firstRate, false),
            new ElectricityTierConfigItem(Guid.Empty, secondTierName, secondThreshold, secondRate, false),
            new ElectricityTierConfigItem(Guid.Empty, thirdTierName, null, thirdRate, false)
        ], false));
    }

    private static string FormatElectricityTierRangeName(decimal lowerBound, decimal? upperBound, string unitName = "кВт·ч")
    {
        var lower = lowerBound.ToString("0.####", CultureInfo.InvariantCulture);
        return upperBound.HasValue
            ? $"{lower}–{upperBound.Value.ToString("0.####", CultureInfo.InvariantCulture)} {unitName}"
            : $"{lower}+ {unitName}";
    }

    private static void ApplyElectricityTiers(Tariff tariff, ElectricityTierConfig? tiers)
    {
        tariff.ElectricityTiersJson = tiers?.UsesGenericConfiguration == true
            ? JsonSerializer.Serialize(tiers.Items)
            : null;
        tariff.ElectricityFirstThreshold = tiers?.FirstThreshold;
        tariff.ElectricitySecondThreshold = tiers?.SecondThreshold;
        tariff.ElectricityFirstTierName = tiers?.FirstTierName;
        tariff.ElectricitySecondTierName = tiers?.SecondTierName;
        tariff.ElectricityThirdTierName = tiers?.ThirdTierName;
        tariff.ElectricityFirstRate = tiers?.FirstRate;
        tariff.ElectricitySecondRate = tiers?.SecondRate;
        tariff.ElectricityThirdRate = tiers?.ThirdRate;
    }

    private static void CopyTariffVersionTerms(
        Tariff target,
        Tariff source,
        string serviceName,
        string mode,
        decimal rate,
        DateOnly effectiveFrom,
        string? changeReason)
    {
        target.Name = CreateServiceTariffVersionName(serviceName, mode);
        target.CalculationBase = source.CalculationBase;
        target.Rate = rate;
        target.EffectiveFrom = effectiveFrom;
        target.Comment = changeReason ?? $"Изменение ставки услуги «{serviceName}».";
        target.ElectricityFirstThreshold = source.ElectricityFirstThreshold;
        target.ElectricitySecondThreshold = source.ElectricitySecondThreshold;
        target.ElectricityFirstTierName = source.ElectricityFirstTierName;
        target.ElectricitySecondTierName = source.ElectricitySecondTierName;
        target.ElectricityThirdTierName = source.ElectricityThirdTierName;
        target.ElectricityFirstRate = source.ElectricityFirstRate;
        target.ElectricitySecondRate = source.ElectricitySecondRate;
        target.ElectricityThirdRate = source.ElectricityThirdRate;
        target.ElectricityTiersJson = source.ElectricityTiersJson;
        target.IsArchived = false;
        target.UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    private static IReadOnlyList<ElectricityTierConfigItem> ReadElectricityTiers(Tariff tariff)
    {
        if (!string.IsNullOrWhiteSpace(tariff.ElectricityTiersJson))
        {
            try
            {
                var stored = JsonSerializer.Deserialize<List<ElectricityTierConfigItem>>(
                    tariff.ElectricityTiersJson,
                    PersistedJsonOptions);
                if (stored is { Count: >= 2 })
                {
                    return stored
                        .Select((item, index) => item with
                        {
                            Id = item.Id == Guid.Empty ? CreateLegacyTierId(tariff.Id, index + 1) : item.Id,
                            Name = string.IsNullOrWhiteSpace(item.Name) ? $"Порог {index + 1}" : item.Name
                        })
                        .ToArray();
                }
            }
            catch (JsonException)
            {
                // Старые поля ниже остаются безопасным вариантом чтения поврежденной конфигурации.
            }
        }

        if (!HasElectricityTiers(tariff))
        {
            return [];
        }

        return
        [
            new ElectricityTierConfigItem(CreateLegacyTierId(tariff.Id, 1), tariff.ElectricityFirstTierName ?? "Порог 1", tariff.ElectricityFirstThreshold, tariff.ElectricityFirstRate!.Value, false),
            new ElectricityTierConfigItem(CreateLegacyTierId(tariff.Id, 2), tariff.ElectricitySecondTierName ?? "Порог 2", tariff.ElectricitySecondThreshold, tariff.ElectricitySecondRate!.Value, false),
            new ElectricityTierConfigItem(CreateLegacyTierId(tariff.Id, 3), tariff.ElectricityThirdTierName ?? "Порог 3", null, tariff.ElectricityThirdRate!.Value, false)
        ];
    }

    private static Guid CreateLegacyTierId(Guid tariffId, int tierNumber)
    {
        var bytes = tariffId.ToByteArray();
        bytes[^1] ^= (byte)tierNumber;
        return new Guid(bytes);
    }

    private static DictionaryResult<object> ValidateChargeServiceSettingRequest(UpsertChargeServiceSettingRequest request)
    {
        if (request.AppliesToSelectedGarages && (!request.IsRegular || request.GarageIds is not { Count: > 0 } ||
            request.GarageIds.Any(id => id == Guid.Empty) || request.GarageIds.Distinct().Count() != request.GarageIds.Count))
        {
            return DictionaryResult<object>.Failure("charge_service_garages_invalid", "Выберите хотя бы один гараж для регулярного тарифа без повторений.");
        }
        if (!request.AppliesToSelectedGarages && request.GarageIds is { Count: > 0 })
        {
            return DictionaryResult<object>.Failure("charge_service_garages_invalid", "Для общего тарифа список выбранных гаражей должен быть пустым.");
        }
        var name = request.Name.Trim();
        if (name.Length == 0)
        {
            return DictionaryResult<object>.Failure("charge_service_name_required", "Укажите наименование услуги.");
        }

        if (request.IsRegular)
        {
            if (!request.PeriodicityMonths.HasValue)
            {
                return DictionaryResult<object>.Failure("charge_service_periodicity_required", "Для регулярной услуги укажите периодичность.");
            }

            if (request.PeriodicityMonths.Value is not 1 and not 12)
            {
                return DictionaryResult<object>.Failure("charge_service_periodicity_invalid", "Периодичность регулярной услуги должна быть ежемесячной или ежегодной.");
            }

            if (!request.AccrualStartMonth.HasValue)
            {
                return DictionaryResult<object>.Failure("charge_service_accrual_start_month_required", "Для регулярной услуги укажите месяц начала учета.");
            }

            if (!request.PaymentDueDay.HasValue)
            {
                return DictionaryResult<object>.Failure("charge_service_payment_day_required", "Для регулярной услуги укажите день оплаты.");
            }

            if (request.PeriodicityMonths.Value == 12 && !request.PaymentDueMonth.HasValue)
            {
                return DictionaryResult<object>.Failure("charge_service_annual_payment_month_required", "Для ежегодной услуги укажите месяц оплаты.");
            }
        }

        if (request.AccrualStartMonth is < 1 or > 12 || request.PaymentDueMonth is < 1 or > 12)
        {
            return DictionaryResult<object>.Failure("charge_service_month_invalid", "Месяц должен быть от 1 до 12.");
        }

        if (!request.IsRegular && request.PaymentDueDay.HasValue != request.PaymentDueMonth.HasValue)
        {
            return DictionaryResult<object>.Failure("charge_service_payment_date_incomplete", "Для даты оплаты заполните и день, и месяц.");
        }

        var normalizedPaymentDueMonth = NormalizeChargeServicePaymentDueMonth(request);
        if (request.PaymentDueDay.HasValue)
        {
            var maxDay = normalizedPaymentDueMonth.HasValue
                ? DateTime.DaysInMonth(2026, normalizedPaymentDueMonth.Value)
                : 31;
            if (request.PaymentDueDay.Value < 1 || request.PaymentDueDay.Value > maxDay)
            {
                var message = normalizedPaymentDueMonth.HasValue
                    ? $"В выбранном месяце нельзя указать день больше {maxDay}."
                    : "Для ежемесячной услуги укажите день оплаты от 1 до 31.";
                return DictionaryResult<object>.Failure("charge_service_payment_day_invalid", message);
            }
        }

        if (request.IsRegular && request.HasTieredTariff && !request.IsMetered)
        {
            return DictionaryResult<object>.Failure("charge_service_tiered_requires_meter", "Пороговая тарификация доступна только для услуг по счетчику.");
        }

        return DictionaryResult<object>.Success(new object());
    }

    private async Task<DictionaryResult<object>> ValidateChargeServiceAccountingLinksAsync(
        UpsertChargeServiceSettingRequest request,
        CancellationToken cancellationToken,
        Tariff? tariffOverride = null,
        IncomeType? incomeTypeOverride = null)
    {
        if (request.AppliesToSelectedGarages)
        {
            var garages = await garageRepository.GetActiveByIdsAsync(request.GarageIds ?? [], cancellationToken);
            if (garages.Count != request.GarageIds?.Count)
            {
                return DictionaryResult<object>.Failure("charge_service_garage_not_found", "Один из выбранных гаражей удалён или не найден. Обновите список гаражей.");
            }
        }
        if (!request.IsRegular)
        {
            return DictionaryResult<object>.Success(new object());
        }

        if (request.IncomeTypeId.HasValue != request.TariffId.HasValue)
        {
            return DictionaryResult<object>.Failure("charge_service_regular_link_incomplete", "Для регулярной услуги заполните и вид поступления, и тариф.");
        }

        if (!request.IncomeTypeId.HasValue)
        {
            return DictionaryResult<object>.Success(new object());
        }

        var incomeType = incomeTypeOverride?.Id == request.IncomeTypeId.Value
            ? incomeTypeOverride
            : await incomeTypeRepository.FindActiveAsync(request.IncomeTypeId.Value, cancellationToken);
        if (incomeType is null)
        {
            return DictionaryResult<object>.Failure("charge_service_income_type_not_found", "Вид поступления для услуги не найден.");
        }

        if (!incomeType.DestinationFundId.HasValue)
        {
            return DictionaryResult<object>.Failure(
                "charge_service_fund_required",
                "Для услуги должен быть назначен действующий фонд поступления.");
        }
        if (!await fundRepository.ActiveFundExistsAsync(incomeType.DestinationFundId.Value, cancellationToken))
        {
            return DictionaryResult<object>.Failure(
                "charge_service_fund_not_found",
                "Фонд поступления услуги удалён. Выберите другой фонд.");
        }

        var tariff = tariffOverride ?? await tariffRepository.FindActiveAsync(request.TariffId!.Value, cancellationToken);
        if (tariff is null)
        {
            return DictionaryResult<object>.Failure("charge_service_tariff_not_found", "Тариф для услуги не найден.");
        }

        if (!IsIncomeTypeCompatibleWithTariff(incomeType.Code, tariff.CalculationBase))
        {
            return DictionaryResult<object>.Failure("charge_service_tariff_mismatch", "Выбранный тариф не подходит для вида поступления услуги.");
        }

        var isMeterTariff = tariff.CalculationBase is TariffCalculationBases.MeterWater or TariffCalculationBases.MeterElectricity;
        if (request.IsMetered != isMeterTariff)
        {
            return DictionaryResult<object>.Failure(
                "charge_service_meter_mode_mismatch",
                request.IsMetered
                    ? "Для расчета по счетчику выберите тариф воды или электроэнергии."
                    : "Для тарифа воды или электроэнергии включите расчет по счетчику.");
        }

        if (string.IsNullOrWhiteSpace(request.UnitName))
        {
            return DictionaryResult<object>.Failure(
                "charge_service_unit_required",
                "Укажите единицу измерения услуги.");
        }

        if (request.UnitName.Trim().Length > 40)
        {
            return DictionaryResult<object>.Failure(
                "charge_service_unit_too_long",
                "Единица измерения должна содержать не более 40 символов.");
        }

        return DictionaryResult<object>.Success(new object());
    }

    private static DictionaryResult<string> ValidateMeasurementUnitName(string? value)
    {
        var name = value?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            return DictionaryResult<string>.Failure("measurement_unit_name_required", "Укажите обозначение единицы измерения.");
        }

        return name.Length > 40
            ? DictionaryResult<string>.Failure("measurement_unit_name_too_long", "Обозначение единицы измерения должно содержать не более 40 символов.")
            : DictionaryResult<string>.Success(name);
    }

    private async Task<string?> EnsureMeasurementUnitExistsAsync(string? requestedName, Guid? actorUserId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(requestedName))
        {
            return null;
        }

        var name = requestedName.Trim();
        var existing = await measurementUnitRepository.FindActiveByNameAsync(name, cancellationToken);
        if (existing is not null)
        {
            return existing.Name;
        }

        var unit = new MeasurementUnit { Name = name };
        measurementUnitRepository.Add(unit);
        AddAudit(actorUserId, "dictionary.measurement_unit_created", "measurement_unit", unit.Id, $"Создана единица измерения {unit.Name} из формы услуги.");
        return unit.Name;
    }

    private async Task<DictionaryResult<object>> ValidateChargeServiceFundAsync(
        Guid? incomeTypeId,
        CancellationToken cancellationToken)
    {
        if (!incomeTypeId.HasValue)
        {
            return DictionaryResult<object>.Success(new object());
        }

        var incomeType = await incomeTypeRepository.FindActiveAsync(incomeTypeId.Value, cancellationToken);
        if (incomeType is null || !incomeType.DestinationFundId.HasValue)
        {
            return DictionaryResult<object>.Failure(
                "charge_service_fund_required",
                "Для вида поступления услуги должен быть назначен действующий фонд.");
        }

        if (!await fundRepository.ActiveFundExistsAsync(incomeType.DestinationFundId.Value, cancellationToken))
        {
            return DictionaryResult<object>.Failure(
                "charge_service_fund_not_found",
                "Фонд вида поступления удален. Выберите другой вид поступления.");
        }

        return DictionaryResult<object>.Success(new object());
    }

    private async Task<DictionaryResult<bool>> ApplyRequestedIncomeFundAsync(
        Guid? incomeTypeId,
        Guid? requestedFundId,
        Guid? actorUserId,
        CancellationToken cancellationToken)
    {
        if (!requestedFundId.HasValue)
        {
            return DictionaryResult<bool>.Success(false);
        }

        if (!incomeTypeId.HasValue)
        {
            return DictionaryResult<bool>.Failure(
                "charge_service_income_type_required",
                "Сначала выберите вид поступления услуги.");
        }

        if (!await fundRepository.ActiveFundExistsAsync(requestedFundId.Value, cancellationToken))
        {
            return DictionaryResult<bool>.Failure(
                "charge_service_fund_not_found",
                "Выбранный фонд поступления удалён. Выберите действующий фонд.");
        }

        var incomeType = await incomeTypeRepository.FindActiveAsync(incomeTypeId.Value, cancellationToken);
        if (incomeType is null)
        {
            return DictionaryResult<bool>.Failure(
                "charge_service_income_type_not_found",
                "Вид поступления для услуги не найден.");
        }

        if (incomeType.DestinationFundId == requestedFundId)
        {
            return DictionaryResult<bool>.Success(false);
        }

        var previousFundId = incomeType.DestinationFundId;
        incomeType.DestinationFundId = requestedFundId;
        incomeType.UpdatedAtUtc = DateTimeOffset.UtcNow;
        AddAudit(
            actorUserId,
            "dictionary.income_type_destination_fund_updated",
            "income_type",
            incomeType.Id,
            $"Для вида поступления {incomeType.Name} изменён фонд поступления.",
            oldValues: new Dictionary<string, object?> { ["destinationFundId"] = previousFundId },
            newValues: new Dictionary<string, object?> { ["destinationFundId"] = requestedFundId });
        return DictionaryResult<bool>.Success(true);
    }

    private async Task<bool> SynchronizeManagedServiceIncomeTypeAsync(
        ChargeServiceSetting setting,
        string serviceName,
        Guid? requestedFundId,
        Guid? actorUserId,
        CancellationToken cancellationToken)
    {
        if (!setting.IncomeTypeId.HasValue)
        {
            return false;
        }

        var incomeType = await incomeTypeRepository.FindActiveAsync(setting.IncomeTypeId.Value, cancellationToken);
        if (incomeType?.Code?.StartsWith(ServiceIncomeTypeCodePrefix, StringComparison.Ordinal) != true)
        {
            return false;
        }

        var normalizedName = await ResolveManagedIncomeTypeNameAsync(incomeType.Id, serviceName, cancellationToken);
        var targetFundId = requestedFundId ?? incomeType.DestinationFundId;
        if (string.Equals(incomeType.Name, normalizedName, StringComparison.Ordinal) && incomeType.DestinationFundId == targetFundId)
        {
            return false;
        }

        var oldValues = new Dictionary<string, object?>
        {
            ["name"] = incomeType.Name,
            ["destinationFundId"] = incomeType.DestinationFundId
        };
        incomeType.Name = normalizedName;
        incomeType.DestinationFundId = targetFundId;
        incomeType.UpdatedAtUtc = DateTimeOffset.UtcNow;
        AddAudit(
            actorUserId,
            "dictionary.service_income_type_updated",
            "income_type",
            incomeType.Id,
            $"Внутренняя категория поступления синхронизирована с услугой {normalizedName}.",
            oldValues: oldValues,
            newValues: new Dictionary<string, object?>
            {
                ["name"] = incomeType.Name,
                ["destinationFundId"] = incomeType.DestinationFundId
            });
        return true;
    }

    private async Task<string> ResolveManagedIncomeTypeNameAsync(Guid? ignoredId, string serviceName, CancellationToken cancellationToken)
    {
        var normalizedName = serviceName.Trim();
        if (!await incomeTypeRepository.ActiveDuplicateExistsAsync(ignoredId, normalizedName, cancellationToken))
        {
            return normalizedName;
        }

        const string suffix = " · услуга";
        var trimmedName = normalizedName[..Math.Min(normalizedName.Length, 200 - suffix.Length)];
        return $"{trimmedName}{suffix}";
    }

    private static void ApplyChargeServiceSetting(ChargeServiceSetting setting, UpsertChargeServiceSettingRequest request)
    {
        setting.MeterKind ??= MeterKinds.ForService(setting.Id);
        setting.Name = request.Name.Trim();
        setting.IsRegular = request.IsRegular;
        setting.PeriodicityMonths = request.IsRegular ? request.PeriodicityMonths : null;
        setting.AccrualStartMonth = request.IsRegular ? request.AccrualStartMonth : null;
        setting.PaymentDueDay = request.PaymentDueDay;
        setting.PaymentDueMonth = NormalizeChargeServicePaymentDueMonth(request);
        setting.OverdueGraceDays = request.OverdueGraceDays;
        setting.IncomeTypeId = request.IsRegular ? request.IncomeTypeId : null;
        setting.TariffId = request.IsRegular ? request.TariffId : null;
        setting.IsMetered = request.IsRegular && request.IsMetered;
        setting.HasTieredTariff = request.IsRegular && request.IsMetered && request.HasTieredTariff;
        setting.UnitName = NormalizeOptional(request.UnitName);
        setting.AppliesToSelectedGarages = request.AppliesToSelectedGarages;
        setting.GarageIds = request.AppliesToSelectedGarages ? request.GarageIds!.Order().ToArray() : [];
    }

    private static bool ChargeServiceSettingMatches(ChargeServiceSetting setting, UpsertChargeServiceSettingRequest request)
    {
        return StringEquals(setting.Name, request.Name.Trim()) &&
            setting.IsRegular == request.IsRegular &&
            setting.PeriodicityMonths == (request.IsRegular ? request.PeriodicityMonths : null) &&
            setting.AccrualStartMonth == (request.IsRegular ? request.AccrualStartMonth : null) &&
            setting.PaymentDueDay == request.PaymentDueDay &&
            setting.PaymentDueMonth == NormalizeChargeServicePaymentDueMonth(request) &&
            setting.OverdueGraceDays == request.OverdueGraceDays &&
            setting.IncomeTypeId == (request.IsRegular ? request.IncomeTypeId : null) &&
            setting.TariffId == (request.IsRegular ? request.TariffId : null) &&
            setting.IsMetered == (request.IsRegular && request.IsMetered) &&
            setting.HasTieredTariff == (request.IsRegular && request.IsMetered && request.HasTieredTariff) &&
            setting.AppliesToSelectedGarages == request.AppliesToSelectedGarages &&
            setting.GarageIds.Order().SequenceEqual((request.GarageIds ?? []).Order()) &&
            StringEquals(setting.UnitName, NormalizeOptional(request.UnitName));
    }

    private static int? NormalizeChargeServicePaymentDueMonth(UpsertChargeServiceSettingRequest request) =>
        request.IsRegular && request.PeriodicityMonths == 1 ? null : request.PaymentDueMonth;

    private static string CreateServiceTariffName(string serviceName)
    {
        const string suffix = " — тариф";
        var maxServiceNameLength = 200 - suffix.Length;
        return $"{serviceName[..Math.Min(serviceName.Length, maxServiceNameLength)]}{suffix}";
    }

    private static string CreateServiceTariffVersionName(string serviceName, string mode)
    {
        var suffix = $" — {FormatTariffMode(mode)}";
        var maxServiceNameLength = 200 - suffix.Length;
        return $"{serviceName[..Math.Min(serviceName.Length, maxServiceNameLength)]}{suffix}";
    }

    private static string FormatTariffMode(string mode) => mode switch
    {
        "regular" => "обычный",
        "metered" => "по счетчику",
        "metered_tiered" => "по счетчику с порогами",
        _ => mode
    };

    private static string? ResolveTariffModeCalculationBase(
        string mode,
        string? incomeTypeCode,
        string sourceCalculationBase,
        string? requestedCalculationBase)
    {
        if (mode == "regular")
        {
            return requestedCalculationBase is TariffCalculationBases.Fixed or TariffCalculationBases.People
                ? requestedCalculationBase
                : sourceCalculationBase is TariffCalculationBases.Fixed or TariffCalculationBases.People
                    ? sourceCalculationBase
                    : TariffCalculationBases.Fixed;
        }

        if (requestedCalculationBase is TariffCalculationBases.MeterWater or TariffCalculationBases.MeterElectricity)
        {
            return requestedCalculationBase;
        }

        return NormalizeOptional(incomeTypeCode)?.Trim().ToLowerInvariant() switch
        {
            "water" => TariffCalculationBases.MeterWater,
            "electricity" => TariffCalculationBases.MeterElectricity,
            _ when sourceCalculationBase is TariffCalculationBases.MeterWater or TariffCalculationBases.MeterElectricity => sourceCalculationBase,
            _ => TariffCalculationBases.MeterElectricity
        };
    }

    private static bool IsMeterCalculationBase(string calculationBase) =>
        calculationBase is TariffCalculationBases.MeterWater or TariffCalculationBases.MeterElectricity;

    private static IReadOnlyList<UpsertElectricityTariffTierRequest> BuildTariffModeElectricityTiers(
        IReadOnlyList<UpsertElectricityTariffTierRequest>? requestedTiers,
        Tariff? sourceTariff,
        decimal rate)
    {
        if (requestedTiers is { Count: > 0 })
        {
            return requestedTiers;
        }

        var sourceTiers = sourceTariff is null ? [] : ReadElectricityTiers(sourceTariff);
        if (sourceTiers.Count >= 2)
        {
            return sourceTiers
                .Select(tier => new UpsertElectricityTariffTierRequest(tier.Id, tier.Name, tier.UpperBound, tier.Rate))
                .ToList();
        }

        return
        [
            new UpsertElectricityTariffTierRequest(null, "0–1100 кВт·ч", 1100m, rate),
            new UpsertElectricityTariffTierRequest(null, "1100–1700 кВт·ч", 1700m, rate),
            new UpsertElectricityTariffTierRequest(null, "1700+ кВт·ч", null, rate)
        ];
    }

    private static bool IsIncomeTypeCompatibleWithTariff(string? incomeTypeCode, string calculationBase)
    {
        return NormalizeOptional(incomeTypeCode)?.Trim().ToLowerInvariant() switch
        {
            "water" => calculationBase is TariffCalculationBases.Fixed or TariffCalculationBases.MeterWater or TariffCalculationBases.MeterElectricity,
            "trash" => calculationBase is TariffCalculationBases.Fixed or TariffCalculationBases.People or TariffCalculationBases.MeterWater or TariffCalculationBases.MeterElectricity,
            "electricity" => calculationBase is TariffCalculationBases.Fixed or TariffCalculationBases.MeterWater or TariffCalculationBases.MeterElectricity,
            "membership" or "target" or "entry" or "connection" => calculationBase is TariffCalculationBases.Fixed or TariffCalculationBases.MeterWater or TariffCalculationBases.MeterElectricity,
            _ => true
        };
    }

    private static Dictionary<string, object?> ToChargeServiceAuditValues(ChargeServiceSetting setting)
    {
        return new Dictionary<string, object?>
        {
            ["name"] = setting.Name,
            ["isRegular"] = setting.IsRegular,
            ["periodicityMonths"] = setting.PeriodicityMonths,
            ["accrualStartMonth"] = setting.AccrualStartMonth,
            ["paymentDueDay"] = setting.PaymentDueDay,
            ["paymentDueMonth"] = setting.PaymentDueMonth,
            ["overdueGraceDays"] = setting.OverdueGraceDays,
            ["incomeTypeId"] = setting.IncomeTypeId,
            ["tariffId"] = setting.TariffId,
            ["isMetered"] = setting.IsMetered,
            ["meterKind"] = setting.MeterKind,
            ["hasTieredTariff"] = setting.HasTieredTariff,
            ["unitName"] = setting.UnitName,
            ["appliesToSelectedGarages"] = setting.AppliesToSelectedGarages,
            ["garageIds"] = setting.GarageIds.ToArray()
        };
    }

    private static DictionaryResult<FeeCampaignDto>? ValidateFeeCampaignRequest(UpsertFeeCampaignRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_name_required", "Наименование сбора обязательно.");
        }

        if (MoneyMath.RoundMoney(request.ContributionAmount) < 0m)
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_contribution_amount_invalid", "Сумма взноса не может быть отрицательной.");
        }

        if (request.AmountCalculationMode is not null
            && request.AmountCalculationMode is not FeeCampaignAmountCalculationModes.Contribution and not FeeCampaignAmountCalculationModes.Target)
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_amount_mode_invalid", "Неизвестный способ расчёта суммы сбора.");
        }

        if (request.AmountCalculationMode == FeeCampaignAmountCalculationModes.Target
            && MoneyMath.RoundMoney(request.TargetAmount) <= 0m)
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_target_amount_invalid", "Сумма сбора должна быть больше нуля.");
        }

        if (request.OverdueGraceDays is < 0 or > 366)
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_overdue_days_invalid", "Перенос долга в просроченный должен быть в диапазоне от 0 до 366 дней.");
        }

        if (request.EndsOn.HasValue && request.EndsOn.Value < request.StartsOn)
        {
            return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_period_invalid", "Дата окончания сбора не может быть раньше даты начала.");
        }

        if (!request.AppliesToAllGarages)
        {
            var participantIds = request.ParticipantGarageIds ?? [];
            if (participantIds.Count == 0)
            {
                return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_participants_required", "Для сбора не по всем гаражам нужно выбрать хотя бы один гараж.");
            }

            if (participantIds.Any(id => id == Guid.Empty) || participantIds.Distinct().Count() != participantIds.Count)
            {
                return DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_participants_invalid", "Список участников сбора содержит некорректные или повторяющиеся гаражи.");
            }
        }

        return null;
    }

    private async Task<DictionaryResult<IReadOnlyList<Garage>>> ResolveFeeCampaignParticipantsAsync(
        UpsertFeeCampaignRequest request,
        CancellationToken cancellationToken,
        FeeCampaign? currentCampaign = null)
    {
        if (request.AppliesToAllGarages)
        {
            if (currentCampaign?.AppliesToAllGarages == true)
            {
                return DictionaryResult<IReadOnlyList<Garage>>.Success(
                    currentCampaign.ParticipantGarages
                        .Select(participant => participant.Garage)
                        .OrderBy(garage => garage.Number)
                        .ToArray());
            }

            return DictionaryResult<IReadOnlyList<Garage>>.Success(
                await garageRepository.GetAllActiveWithOwnerAsync(cancellationToken));
        }

        var participantIds = request.ParticipantGarageIds ?? [];
        var garages = await garageRepository.GetActiveByIdsAsync(participantIds, cancellationToken);

        if (garages.Count != participantIds.Count)
        {
            return DictionaryResult<IReadOnlyList<Garage>>.Failure("fee_campaign_participant_garage_not_found", "Один из выбранных гаражей не найден или архивирован.");
        }

        return DictionaryResult<IReadOnlyList<Garage>>.Success(garages);
    }

    private async Task<(decimal ContributionAmount, decimal TargetAmount)> CalculateFeeCampaignAmountsAsync(
        UpsertFeeCampaignRequest request,
        IReadOnlyList<Garage> participants,
        CancellationToken cancellationToken)
    {
        var participantCount = participants.Count;

        if (request.AmountCalculationMode == FeeCampaignAmountCalculationModes.Target)
        {
            var targetAmount = MoneyMath.RoundMoney(request.TargetAmount);
            var contributionAmount = participantCount <= 0
                ? 0m
                : decimal.Ceiling(targetAmount * 100m / participantCount) / 100m;
            return (MoneyMath.RoundMoney(contributionAmount), targetAmount);
        }

        var roundedContribution = MoneyMath.RoundMoney(request.ContributionAmount);
        return (roundedContribution, MoneyMath.RoundMoney(roundedContribution * participantCount));
    }

    private static void ApplyFeeCampaign(
        FeeCampaign campaign,
        UpsertFeeCampaignRequest request,
        Guid incomeTypeId,
        decimal contributionAmount,
        decimal targetAmount)
    {
        campaign.Name = request.Name.Trim();
        campaign.IncomeTypeId = incomeTypeId;
        campaign.Goal = NormalizeOptional(request.Goal);
        campaign.ContributionAmount = contributionAmount;
        campaign.TargetAmount = targetAmount;
        campaign.StartsOn = request.StartsOn;
        campaign.EndsOn = request.EndsOn;
        campaign.AppliesToAllGarages = request.AppliesToAllGarages;
        campaign.OverdueGraceDays = request.OverdueGraceDays;
    }

    private static void SyncFeeCampaignParticipants(FeeCampaign campaign, IReadOnlyList<Garage> participants)
    {
        campaign.ParticipantGarages.Clear();
        foreach (var garage in participants)
        {
            campaign.ParticipantGarages.Add(new FeeCampaignGarage
            {
                FeeCampaign = campaign,
                FeeCampaignId = campaign.Id,
                Garage = garage,
                GarageId = garage.Id
            });
        }
    }

    private static bool FeeCampaignMatches(
        FeeCampaign campaign,
        UpsertFeeCampaignRequest request,
        IReadOnlyList<Garage> participants,
        Guid incomeTypeId,
        decimal contributionAmount,
        decimal targetAmount)
    {
        return StringEquals(campaign.Name, request.Name.Trim()) &&
            campaign.IncomeTypeId == incomeTypeId &&
            StringEquals(campaign.Goal, NormalizeOptional(request.Goal)) &&
            campaign.ContributionAmount == contributionAmount &&
            campaign.TargetAmount == targetAmount &&
            campaign.StartsOn == request.StartsOn &&
            campaign.EndsOn == request.EndsOn &&
            campaign.OverdueGraceDays == request.OverdueGraceDays &&
            FeeCampaignParticipantsMatch(campaign, request, participants);
    }

    private static bool FeeCampaignParticipantsMatch(
        FeeCampaign campaign,
        UpsertFeeCampaignRequest request,
        IReadOnlyList<Garage> participants)
    {
        if (campaign.AppliesToAllGarages != request.AppliesToAllGarages)
        {
            return false;
        }

        var currentParticipantIds = campaign.ParticipantGarages
            .Select(participant => participant.GarageId)
            .Order()
            .ToArray();
        var nextParticipantIds = participants
            .Select(garage => garage.Id)
            .Order()
            .ToArray();
        return currentParticipantIds.SequenceEqual(nextParticipantIds);
    }

    private static Dictionary<string, object?> ToFeeCampaignAuditValues(FeeCampaign campaign)
    {
        return new Dictionary<string, object?>
        {
            ["name"] = campaign.Name,
            ["incomeTypeId"] = campaign.IncomeTypeId,
            ["incomeTypeName"] = campaign.IncomeType?.Name,
            ["goal"] = campaign.Goal,
            ["contributionAmount"] = campaign.ContributionAmount,
            ["targetAmount"] = campaign.TargetAmount,
            ["startsOn"] = campaign.StartsOn,
            ["endsOn"] = campaign.EndsOn,
            ["appliesToAllGarages"] = campaign.AppliesToAllGarages,
            ["participantGarageIds"] = string.Join(", ", campaign.ParticipantGarages
                .Select(participant => participant.GarageId)
                .Order()),
            ["participantGarageNumbers"] = string.Join(", ", campaign.ParticipantGarages
                .Select(participant => participant.Garage?.Number)
                .Where(number => !string.IsNullOrWhiteSpace(number))
                .Order(StringComparer.Ordinal)),
            ["overdueGraceDays"] = campaign.OverdueGraceDays,
            ["closedAtUtc"] = campaign.ClosedAtUtc,
            ["closedByUserId"] = campaign.ClosedByUserId,
            ["isClosedEarly"] = campaign.IsClosedEarly,
            ["closureComment"] = campaign.ClosureComment
        };
    }

    private static bool HasElectricityTiers(Tariff tariff)
    {
        return tariff.ElectricityFirstThreshold.HasValue
            && tariff.ElectricitySecondThreshold.HasValue
            && tariff.ElectricityFirstRate.HasValue
            && tariff.ElectricitySecondRate.HasValue
            && tariff.ElectricityThirdRate.HasValue;
    }

    private static bool OwnerMatches(Owner owner, string lastName, string firstName, string? middleName, IReadOnlyList<string> phones, string? address, string? meterNotes)
    {
        return StringEquals(owner.LastName, lastName) &&
            StringEquals(owner.FirstName, firstName) &&
            StringEquals(owner.MiddleName, middleName) &&
            owner.AllPhones.SequenceEqual(phones, StringComparer.Ordinal) &&
            StringEquals(owner.Address, address) &&
            StringEquals(owner.MeterNotes, meterNotes);
    }

    private static bool GarageMatches(Garage garage, string number, int peopleCount, int floorCount, Guid? ownerId, decimal startingBalance, decimal startingOverdueDebt, decimal? initialWaterMeterValue, decimal? initialElectricityMeterValue, string? comment)
    {
        return StringEquals(garage.Number, number) &&
            garage.PeopleCount == peopleCount &&
            garage.FloorCount == floorCount &&
            garage.OwnerId == ownerId &&
            garage.StartingBalance == startingBalance &&
            GetStartingOverdueDebt(garage.StartingBalance, garage.StartingOverdueDebt) == startingOverdueDebt &&
            garage.InitialWaterMeterValue == initialWaterMeterValue &&
            garage.InitialElectricityMeterValue == initialElectricityMeterValue &&
            StringEquals(garage.Comment, comment);
    }

    private async Task<DictionaryResult<ExpenseType?>> ResolveSupplierExpenseTypeAsync(
        SupplierService? supplierService,
        Guid? requestedExpenseTypeId,
        ExpenseType? currentExpenseType,
        Guid? actorUserId,
        CancellationToken cancellationToken)
    {
        if (supplierService is null)
        {
            return DictionaryResult<ExpenseType?>.Success(null);
        }

        if (currentExpenseType is { IsArchived: false } &&
            (!requestedExpenseTypeId.HasValue || requestedExpenseTypeId == currentExpenseType.Id))
        {
            return DictionaryResult<ExpenseType?>.Success(currentExpenseType);
        }

        if (requestedExpenseTypeId.HasValue)
        {
            var requested = await expenseTypeRepository.FindActiveAsync(requestedExpenseTypeId.Value, cancellationToken);
            return requested is null
                ? DictionaryResult<ExpenseType?>.Failure(
                    "supplier_expense_type_not_found",
                    "Внутренняя категория расхода поставщика не найдена.")
                : DictionaryResult<ExpenseType?>.Success(requested);
        }

        var managedCode = $"{SupplierServiceExpenseTypeCodePrefix}{supplierService.Id:N}";
        var existing = await expenseTypeRepository.FindActiveByCodeAsync(managedCode, cancellationToken)
            ?? await expenseTypeRepository.FindActiveByNameAsync(supplierService.Name, cancellationToken);
        if (existing is not null)
        {
            return DictionaryResult<ExpenseType?>.Success(existing);
        }

        var created = new ExpenseType
        {
            Name = supplierService.Name,
            Code = managedCode,
            IsSystem = true
        };
        expenseTypeRepository.Add(created);
        AddAudit(
            actorUserId,
            "dictionary.supplier_expense_type_created",
            "expense_type",
            created.Id,
            $"Для услуги {supplierService.Name} создана внутренняя категория расходов поставщиков.");
        return DictionaryResult<ExpenseType?>.Success(created);
    }

    private static bool SupplierMatches(Supplier supplier, string name, Guid groupId, Guid? supplierServiceId, Guid? expenseTypeId, Guid? expenseFundId, string? inn, string? legalAddress, string? contactPerson, string? phone, string? email, decimal startingBalance, decimal startingDebt, string? comment)
    {
        return StringEquals(supplier.Name, name) &&
            supplier.GroupId == groupId &&
            supplier.SupplierServiceId == supplierServiceId &&
            supplier.ExpenseTypeId == expenseTypeId &&
            supplier.ExpenseFundId == expenseFundId &&
            StringEquals(supplier.Inn, inn) &&
            StringEquals(supplier.LegalAddress, legalAddress) &&
            StringEquals(supplier.ContactPerson, contactPerson) &&
            StringEquals(supplier.Phone, phone) &&
            StringEquals(supplier.Email, email) &&
            supplier.StartingBalance == startingBalance &&
            GetSupplierStartingDebt(supplier.StartingBalance, supplier.StartingDebt) == startingDebt &&
            StringEquals(supplier.Comment, comment);
    }

    private static void ApplySupplierContact(SupplierContact contact, UpsertSupplierContactRequest request, string? phone)
    {
        contact.FullName = request.FullName.Trim();
        contact.Position = NormalizeOptional(request.Position);
        contact.Phone = phone;
        contact.Email = NormalizeOptional(request.Email);
        contact.Status = request.Status.Trim();
        contact.Comment = NormalizeOptional(request.Comment);
    }

    private static bool SupplierContactMatches(SupplierContact contact, UpsertSupplierContactRequest request, Guid supplierId, string? phone)
    {
        return contact.SupplierId == supplierId &&
            StringEquals(contact.FullName, request.FullName.Trim()) &&
            StringEquals(contact.Position, NormalizeOptional(request.Position)) &&
            StringEquals(contact.Phone, phone) &&
            StringEquals(contact.Email, NormalizeOptional(request.Email)) &&
            StringEquals(contact.Status, request.Status.Trim()) &&
            StringEquals(contact.Comment, NormalizeOptional(request.Comment));
    }

    private static Dictionary<string, object?> ToSupplierContactAuditValues(SupplierContact contact)
    {
        return new Dictionary<string, object?>
        {
            ["name"] = contact.Supplier.Name,
            ["fullName"] = contact.FullName,
            ["position"] = contact.Position,
            ["phone"] = contact.Phone,
            ["email"] = contact.Email,
            ["status"] = contact.Status,
            ["comment"] = contact.Comment
        };
    }

    private static bool AccountingTypeMatches(IncomeType accountingType, string name, string? code)
    {
        return StringEquals(accountingType.Name, name) && StringEquals(accountingType.Code, code);
    }

    private static bool AccountingTypeMatches(ExpenseType accountingType, string name, string? code)
    {
        return StringEquals(accountingType.Name, name) && StringEquals(accountingType.Code, code);
    }

    private static bool TariffMatches(Tariff tariff, string name, string calculationBase, decimal rate, DateOnly effectiveFrom, string? comment, ElectricityTierConfig? tiers)
    {
        return StringEquals(tariff.Name, name) &&
            StringEquals(tariff.CalculationBase, calculationBase) &&
            tariff.Rate == rate &&
            tariff.EffectiveFrom == effectiveFrom &&
            StringEquals(tariff.Comment, comment) &&
            StringEquals(
                tariff.ElectricityTiersJson,
                tiers?.UsesGenericConfiguration == true ? JsonSerializer.Serialize(tiers.Items) : null) &&
            tariff.ElectricityFirstThreshold == tiers?.FirstThreshold &&
            tariff.ElectricitySecondThreshold == tiers?.SecondThreshold &&
            StringEquals(tariff.ElectricityFirstTierName, tiers?.FirstTierName) &&
            StringEquals(tariff.ElectricitySecondTierName, tiers?.SecondTierName) &&
            StringEquals(tariff.ElectricityThirdTierName, tiers?.ThirdTierName) &&
            tariff.ElectricityFirstRate == tiers?.FirstRate &&
            tariff.ElectricitySecondRate == tiers?.SecondRate &&
            tariff.ElectricityThirdRate == tiers?.ThirdRate;
    }

    private static bool StringEquals(string? left, string? right)
    {
        return string.Equals(left, right, StringComparison.Ordinal);
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string? NormalizeSearch(string? search)
    {
        return string.IsNullOrWhiteSpace(search) ? null : search.Trim().ToLowerInvariant();
    }

    private static bool TryNormalizeOwnerPhones(UpsertOwnerRequest request, out IReadOnlyList<string> phones)
    {
        var requestedPhones = request.Phones is null
            ? new[] { request.Phone }
            : request.Phones.Cast<string?>();
        var normalizedPhones = new List<string>();
        foreach (var requestedPhone in requestedPhones)
        {
            if (!PhoneNumberNormalizer.TryNormalize(requestedPhone, out var normalizedPhone))
            {
                phones = [];
                return false;
            }
            if (normalizedPhone is not null && !normalizedPhones.Contains(normalizedPhone, StringComparer.Ordinal))
            {
                normalizedPhones.Add(normalizedPhone);
            }
        }

        phones = normalizedPhones;
        return true;
    }

    private static IReadOnlyList<OwnerAdditionalPhone> SyncOwnerAdditionalPhones(Owner owner, IEnumerable<string> requestedPhones)
    {
        var desiredPhones = requestedPhones.ToList();
        var addedPhones = new List<OwnerAdditionalPhone>();
        for (var index = 0; index < desiredPhones.Count; index++)
        {
            var phone = desiredPhones[index];
            var existing = owner.AdditionalPhones.FirstOrDefault(item => string.Equals(item.Phone, phone, StringComparison.Ordinal));
            if (existing is null)
            {
                var addedPhone = new OwnerAdditionalPhone
                {
                    OwnerId = owner.Id,
                    Owner = owner,
                    Phone = phone,
                    SortOrder = index
                };
                owner.AdditionalPhones.Add(addedPhone);
                addedPhones.Add(addedPhone);
                continue;
            }

            existing.SortOrder = index;
            existing.IsArchived = false;
        }

        return addedPhones;
    }

    private static OwnerDto ToOwnerDto(Owner owner)
    {
        return new OwnerDto(owner.Id, owner.LastName, owner.FirstName, owner.MiddleName, owner.FullName, owner.Phone, owner.Address, owner.MeterNotes, owner.IsArchived)
        {
            Phones = owner.AllPhones,
            GarageNumbers = owner.Garages
                .Where(garage => !garage.IsArchived)
                .OrderBy(garage => garage.Number)
                .Select(garage => garage.Number)
                .ToList()
        };
    }

    private static SupplierGroupDto ToSupplierGroupDto(SupplierGroup group) =>
        new(group.Id, group.Name, group.IsSystem, group.IsArchived);

    private static StaffDepartmentDto ToStaffDepartmentDto(StaffDepartment department) =>
        new(department.Id, department.Name, department.IsArchived);

    private GarageDto ToGarageDto(Garage garage, decimal? balance = null, decimal? overdueDebt = null)
    {
        var calculatedBalance = balance ?? garage.StartingBalance;
        return new GarageDto(
            garage.Id,
            garage.Number,
            garage.PeopleCount,
            garage.FloorCount,
            garage.OwnerId,
            garage.Owner?.FullName,
            garage.StartingBalance,
            garage.InitialWaterMeterValue,
            garage.InitialElectricityMeterValue,
            garage.Comment,
            garage.IsArchived,
            calculatedBalance,
            overdueDebt ?? GetStartingOverdueDebt(garage.StartingBalance, garage.StartingOverdueDebt),
            garage.Owner?.Phone,
            garage.Version,
            GetStartingOverdueDebt(garage.StartingBalance, garage.StartingOverdueDebt),
            GarageAccountingPeriod.ResolveStartMonth(garage.AccountingStartMonth,
                garage.RegisteredOn ?? businessDateProvider.ToBusinessDate(garage.CreatedAtUtc)));
    }

    private static DictionaryResult<T> InvalidPhone<T>() =>
        DictionaryResult<T>.Failure("phone_invalid", $"Укажите каждый телефон в формате {PhoneNumberNormalizer.FormatHint}.");

    private static DictionaryResult<T> OwnerPhoneLimitExceeded<T>() =>
        DictionaryResult<T>.Failure("owner_phone_limit", "Для владельца можно указать не более 10 телефонов.");

    private GarageDto ToGarageDto(GarageListItemData garage, decimal balance, decimal overdueDebt) =>
        new(
            garage.Id,
            garage.Number,
            garage.PeopleCount,
            garage.FloorCount,
            garage.OwnerId,
            garage.OwnerName,
            garage.StartingBalance,
            garage.InitialWaterMeterValue,
            garage.InitialElectricityMeterValue,
            garage.Comment,
            garage.IsArchived,
            balance,
            overdueDebt,
            garage.OwnerPhone,
            garage.Version,
            GetStartingOverdueDebt(garage.StartingBalance, garage.StartingOverdueDebt),
            garage.AccountingStartMonth ?? (garage.RegisteredOn is { } registration
                ? MonthPeriod.Normalize(registration)
                : garage.CreatedAtUtc is { } createdAt && createdAt != default ? MonthPeriod.Normalize(businessDateProvider.ToBusinessDate(createdAt)) : null));

    private static decimal GetStartingOverdueDebt(decimal startingBalance, decimal? startingOverdueDebt) =>
        startingOverdueDebt ?? Math.Max(startingBalance, 0m);

    private static decimal NormalizeGarageStartingBalance(decimal requestedStartingBalance, decimal startingOverdueDebt)
    {
        if (startingOverdueDebt <= 0m || requestedStartingBalance > 0m)
        {
            return requestedStartingBalance;
        }

        if (requestedStartingBalance == 0m)
        {
            return startingOverdueDebt;
        }

        return Math.Abs(requestedStartingBalance);
    }

    private static decimal GetSupplierStartingDebt(decimal startingBalance, decimal? startingDebt) =>
        startingDebt ?? Math.Max(startingBalance, 0m);

    private static decimal NormalizeSupplierStartingBalance(decimal requestedStartingBalance, decimal startingDebt)
    {
        if (startingDebt <= 0m || requestedStartingBalance > 0m)
        {
            return requestedStartingBalance;
        }

        if (requestedStartingBalance == 0m)
        {
            return startingDebt;
        }

        return Math.Abs(requestedStartingBalance);
    }

    private static SupplierDto ToSupplierDto(Supplier supplier, decimal? debt = null)
    {
        return new SupplierDto(
            supplier.Id,
            supplier.Name,
            supplier.GroupId,
            supplier.Group.Name,
            supplier.Inn,
            supplier.LegalAddress,
            supplier.ContactPerson,
            supplier.Phone,
            supplier.Email,
            supplier.StartingBalance,
            supplier.Comment,
            supplier.IsArchived,
            debt ?? supplier.StartingBalance,
            supplier.SupplierServiceId,
            supplier.SupplierService?.Name,
            supplier.Version,
            supplier.ExpenseTypeId,
            supplier.ExpenseType?.Name,
            supplier.ExpenseFundId,
            supplier.ExpenseFund?.Name,
            supplier.ExpenseFund?.Balance,
            GetSupplierStartingDebt(supplier.StartingBalance, supplier.StartingDebt));
    }

    private async Task<SupplierDto> ToSupplierDtoWithDebtAsync(Supplier supplier, CancellationToken cancellationToken)
    {
        var debtTotals = await supplierRepository.GetDebtTotalsAsync([supplier.Id], cancellationToken);
        return ToSupplierDto(supplier, debtTotals.GetValueOrDefault(supplier.Id, supplier.StartingBalance));
    }

    private static SupplierDto ToSupplierDto(Supplier supplier, SupplierPrimaryContactData? primaryContact, decimal? debt = null)
    {
        return ToSupplierDto(supplier, debt) with
        {
            ContactPerson = primaryContact?.FullName ?? supplier.ContactPerson,
            Phone = primaryContact?.Phone ?? supplier.Phone,
            Email = primaryContact?.Email ?? supplier.Email
        };
    }

    private static SupplierContactDto ToSupplierContactDto(SupplierContact contact)
    {
        return new SupplierContactDto(
            contact.Id,
            contact.SupplierId,
            contact.Supplier.Name,
            contact.FullName,
            contact.Position,
            contact.Phone,
            contact.Email,
            contact.Status,
            contact.Comment,
            contact.IsArchived);
    }

    private static StaffMemberDto ToStaffMemberDto(StaffMember member)
    {
        var employmentPeriod = member.EmploymentPeriods.OrderByDescending(period => period.EffectiveFrom).FirstOrDefault();
        return new StaffMemberDto(
            member.Id,
            member.FullName,
            member.DepartmentId,
            member.Department.Name,
            member.Rate,
            member.IsArchived,
            employmentPeriod?.EffectiveFrom,
            employmentPeriod?.EffectiveTo);
    }

    private static ChargeServiceSettingDto ToChargeServiceSettingDto(ChargeServiceSetting setting)
    {
        return new ChargeServiceSettingDto(
            setting.Id,
            setting.Name,
            setting.IsRegular,
            setting.PeriodicityMonths,
            setting.AccrualStartMonth,
            setting.PaymentDueDay,
            setting.PaymentDueMonth,
            setting.OverdueGraceDays,
            setting.IncomeTypeId,
            setting.TariffId,
            setting.IsMetered,
            setting.HasTieredTariff,
            setting.UnitName,
            setting.IsArchived,
            setting.Tariff?.CalculationBase,
            setting.Version,
            setting.MeterKind,
            setting.AppliesToSelectedGarages,
            setting.GarageIds.ToArray());
    }

    private async Task<IReadOnlyList<IrregularPaymentDto>> ToIrregularPaymentDtosAsync(IReadOnlyList<IrregularPayment> payments, CancellationToken cancellationToken)
    {
        var usedNames = await irregularPaymentRepository.GetUsedNamesAsync(
            payments.Select(payment => payment.Name).Distinct(StringComparer.Ordinal).ToArray(),
            cancellationToken);

        return payments
            .Select(payment => new IrregularPaymentDto(
                payment.Id,
                payment.Name,
                payment.Amount,
                payment.IsActive,
                payment.IsArchived,
                usedNames.Contains(payment.Name)))
            .ToList();
    }

    private async Task<IrregularPaymentDto> ToIrregularPaymentDtoAsync(IrregularPayment payment, CancellationToken cancellationToken)
    {
        return new IrregularPaymentDto(
            payment.Id,
            payment.Name,
            payment.Amount,
            payment.IsActive,
            payment.IsArchived,
            await irregularPaymentRepository.IsUsedAsync(payment.Id, cancellationToken));
    }

    private static FeeCampaignDto ToFeeCampaignDto(FeeCampaign campaign, decimal collectedAmount = 0m)
    {
        return new FeeCampaignDto(
            campaign.Id,
            campaign.Name,
            campaign.IncomeTypeId,
            campaign.IncomeType?.Name ?? string.Empty,
            campaign.Goal,
            campaign.ContributionAmount,
            campaign.TargetAmount,
            campaign.StartsOn,
            campaign.EndsOn,
            campaign.AppliesToAllGarages,
            campaign.ParticipantGarages
                .OrderBy(participant => participant.Garage?.Number)
                .Select(participant => participant.GarageId)
                .ToArray(),
            campaign.OverdueGraceDays,
            campaign.IsArchived,
            campaign.ClosedAtUtc,
            campaign.IsClosedEarly,
            campaign.ClosureComment,
            collectedAmount,
            campaign.IncomeType?.DestinationFundId,
            campaign.IncomeType?.DestinationFund?.Name);
    }

    private static TariffDto ToTariffDto(Tariff tariff)
    {
        return new TariffDto(
            tariff.Id,
            tariff.Name,
            tariff.CalculationBase,
            tariff.Rate,
            tariff.EffectiveFrom,
            tariff.Comment,
            tariff.IsArchived,
            tariff.ElectricityFirstThreshold,
            tariff.ElectricitySecondThreshold,
            tariff.ElectricityFirstTierName,
            tariff.ElectricitySecondTierName,
            tariff.ElectricityThirdTierName,
            tariff.ElectricityFirstRate,
            tariff.ElectricitySecondRate,
            tariff.ElectricityThirdRate,
            ReadElectricityTiers(tariff)
                .Select(tier => new ElectricityTariffTierDto(tier.Id, tier.Name, tier.UpperBound, tier.Rate, tier.IsCustom))
                .ToArray(),
            tariff.Version);
    }

    private sealed record ElectricityTierConfig(
        IReadOnlyList<ElectricityTierConfigItem> Items,
        bool UsesGenericConfiguration)
    {
        private bool HasLegacyShape => Items.Count == 3;
        public decimal? FirstThreshold => HasLegacyShape ? Items[0].UpperBound : null;
        public decimal? SecondThreshold => HasLegacyShape ? Items[1].UpperBound : null;
        public string? FirstTierName => HasLegacyShape ? Items[0].Name : null;
        public string? SecondTierName => HasLegacyShape ? Items[1].Name : null;
        public string? ThirdTierName => HasLegacyShape ? Items[2].Name : null;
        public decimal? FirstRate => HasLegacyShape ? Items[0].Rate : null;
        public decimal? SecondRate => HasLegacyShape ? Items[1].Rate : null;
        public decimal? ThirdRate => HasLegacyShape ? Items[2].Rate : null;
    }

    private sealed record ElectricityTierConfigItem(
        Guid Id,
        string Name,
        decimal? UpperBound,
        decimal Rate,
        bool IsCustom);
}
