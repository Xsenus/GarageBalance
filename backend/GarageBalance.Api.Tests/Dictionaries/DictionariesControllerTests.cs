using System.Security.Claims;
using GarageBalance.Api.Application.Dictionaries;
using GarageBalance.Api.Application.Finance;
using GarageBalance.Api.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using GarageBalance.Api.Domain.Security;

namespace GarageBalance.Api.Tests.Dictionaries;

public sealed class DictionariesControllerTests
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public async Task DatedMeterStartValues_CannotBypassDedicatedPermissionsThroughGarageEndpoints(bool opening, bool payments, bool accountingStart)
    {
        var fake = new FakeDictionaryService();
        var onboarding = new FakeGarageOnboardingService();
        var controller = CreateController(fake, onboardingService: onboarding);
        var claims = new List<Claim>();
        if (opening) claims.Add(new Claim("permission", SystemPermissions.OpeningDataAdjust));
        if (payments) claims.Add(new Claim("permission", SystemPermissions.PaymentsWrite));
        controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
        var request = new UpsertGarageRequest("12", 1, 1, null, 0, null, null, null,
            MeterStartValues: accountingStart ? null : [new("water", 0, new DateOnly(2026, 9, 10))],
            AccountingStartMonth: accountingStart ? new DateOnly(2026, 9, 1) : null);
        var results = new[]
        {
            await controller.CreateGarage(request, CancellationToken.None),
            await controller.UpdateGarage(Guid.NewGuid(), request, CancellationToken.None),
            await controller.CreateGarageWithAnnualPayments(new(request, 2026, []), CancellationToken.None),
            await controller.UpdateGarageWithAnnualPayments(Guid.NewGuid(), new(request, 2026, []), CancellationToken.None)
        };
        Assert.All(results, result =>
        {
            var denied = Assert.IsType<ObjectResult>(result.Result);
            Assert.Equal(StatusCodes.Status403Forbidden, denied.StatusCode);
            Assert.Equal(accountingStart ? "garage_accounting_start_permission_denied" : "meter_connection_permission_denied", Assert.IsType<ProblemDetails>(denied.Value).Extensions["code"]);
        });
        Assert.Null(onboarding.LastRequest);
        Assert.Null(onboarding.LastUpdateRequest);
        Assert.Null(fake.LastActorUserId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DatedMeterStartValues_ReachAllGarageEndpointsWithBothPermissions(bool accountingStart)
    {
        var dto = new GarageDto(Guid.NewGuid(), "12", 1, 1, null, null, 0, null, null, null, false);
        var fake = new FakeDictionaryService
        {
            CreateGarageResult = DictionaryResult<GarageDto>.Success(dto),
            UpdateGarageResult = DictionaryResult<GarageDto>.Success(dto)
        };
        var onboarding = new FakeGarageOnboardingService { Result = DictionaryResult<GarageDto>.Success(dto) };
        var actor = Guid.NewGuid();
        var controller = CreateController(fake, actor, onboarding);
        ((ClaimsIdentity)controller.User.Identity!).AddClaims([
            new Claim("permission", SystemPermissions.OpeningDataAdjust), new Claim("permission", SystemPermissions.PaymentsWrite)]);
        var request = new UpsertGarageRequest("12", 1, 1, null, 0, null, null, null,
            MeterStartValues: accountingStart ? null : [new("water", 0, new DateOnly(2026, 9, 10))],
            AccountingStartMonth: accountingStart ? new DateOnly(2026, 9, 1) : null);
        Assert.IsType<CreatedAtActionResult>((await controller.CreateGarage(request, CancellationToken.None)).Result);
        Assert.IsType<OkObjectResult>((await controller.UpdateGarage(dto.Id, request, CancellationToken.None)).Result);
        Assert.IsType<CreatedAtActionResult>((await controller.CreateGarageWithAnnualPayments(new(request, 2026, []), CancellationToken.None)).Result);
        Assert.IsType<OkObjectResult>((await controller.UpdateGarageWithAnnualPayments(dto.Id, new(request, 2026, []), CancellationToken.None)).Result);
        Assert.Equal(actor, fake.LastActorUserId);
        Assert.Equal(actor, onboarding.LastActorUserId);
    }

    [Fact]
    public void OpeningBalanceAdjustments_RequireDictionaryWriteAndDedicatedPermission()
    {
        foreach (var actionName in new[] { nameof(DictionariesController.AdjustGarageOpeningBalance), nameof(DictionariesController.AdjustSupplierOpeningBalance) })
        {
            var action = typeof(DictionariesController).GetMethod(actionName);
            Assert.NotNull(action);
            var policies = action!.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
                .Cast<AuthorizeAttribute>()
                .Select(attribute => attribute.Policy)
                .ToArray();
            Assert.Contains(SystemPermissions.DictionariesWrite, policies);
            Assert.Contains(SystemPermissions.OpeningDataAdjust, policies);
        }
    }

    [Fact]
    public void GarageWithAnnualPaymentsEndpoints_RequireDictionaryAndPaymentWritePermissions()
    {
        foreach (var actionName in new[] { nameof(DictionariesController.CreateGarageWithAnnualPayments), nameof(DictionariesController.UpdateGarageWithAnnualPayments) })
        {
            var action = typeof(DictionariesController).GetMethod(actionName);
            Assert.NotNull(action);
            var policies = action!.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
                .Cast<AuthorizeAttribute>()
                .Select(attribute => attribute.Policy)
                .ToArray();

            Assert.Contains(SystemPermissions.DictionariesWrite, policies);
            Assert.Contains(SystemPermissions.PaymentsWrite, policies);
        }
    }

    [Fact]
    public async Task AdjustGarageOpeningBalance_ReturnsCreatedAndPassesActor()
    {
        var actorId = Guid.NewGuid();
        var garageId = Guid.NewGuid();
        var adjustment = new OpeningBalanceAdjustmentDto(Guid.NewGuid(), "garage", garageId, new DateOnly(2026, 7, 1), 100m, 120m, "Сверка", actorId, DateTimeOffset.UtcNow);
        var service = new FakeDictionaryService { GarageOpeningBalanceAdjustmentResult = DictionaryResult<OpeningBalanceAdjustmentDto>.Success(adjustment) };
        var controller = CreateController(service, actorId);

        var response = await controller.AdjustGarageOpeningBalance(
            garageId,
            new CreateOpeningBalanceAdjustmentRequest(new DateOnly(2026, 7, 1), 120m, "Сверка"),
            CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(response.Result);
        Assert.Equal(nameof(DictionariesController.GetGarageOpeningBalanceAdjustments), created.ActionName);
        Assert.Equal(actorId, service.LastActorUserId);
    }
    [Fact]
    public async Task ListEndpoints_PassLimitToService()
    {
        var service = new FakeDictionaryService();
        var controller = CreateController(service);
        var groupId = Guid.NewGuid();

        await controller.GetOwners("ivan", 40, true, CancellationToken.None);
        await controller.GetGarages("12", 41, true, CancellationToken.None);
        await controller.GetGaragesPage("12", 25, 10, "owner", "desc", true, true, CancellationToken.None);
        await controller.GetSupplierGroups("group", 42, true, CancellationToken.None);
        await controller.GetSuppliers(groupId, "water", 43, true, CancellationToken.None);
        await controller.GetSuppliersPage(groupId, "water", 25, 10, "debt", "desc", true, CancellationToken.None);
        await controller.GetIncomeTypes("income", 44, true, CancellationToken.None);
        await controller.GetExpenseTypes("expense", 45, true, CancellationToken.None);
        await controller.GetTariffs("meter", 46, true, CancellationToken.None);
        await controller.GetTariffsPage("meter", 20, 15, true, CancellationToken.None);
        await controller.GetIrregularPayments("fine", 47, true, CancellationToken.None);
        await controller.GetFeeCampaigns("gate", 48, true, CancellationToken.None);

        Assert.Equal(("ivan", 40, true), service.LastOwnerListRequest);
        Assert.Equal(("12", 41, true), service.LastGarageListRequest);
        Assert.Equal(("12", 25, 10, "owner", "desc", true, true), service.LastGaragePageRequest);
        Assert.Equal(("group", 42, true), service.LastSupplierGroupListRequest);
        Assert.Equal((groupId, "water", 43, true), service.LastSupplierListRequest);
        Assert.Equal((groupId, "water", 25, 10, "debt", "desc", true), service.LastSupplierPageRequest);
        Assert.Equal(("income", 44, true), service.LastIncomeTypeListRequest);
        Assert.Equal(("expense", 45, true), service.LastExpenseTypeListRequest);
        Assert.Equal(("meter", 46, true), service.LastTariffListRequest);
        Assert.Equal(("meter", 20, 15, true), service.LastTariffPageRequest);
        Assert.Equal(("fine", 47, true), service.LastIrregularPaymentListRequest);
        Assert.Equal(("gate", 48, true), service.LastFeeCampaignListRequest);
    }

    [Fact]
    public async Task GetGaragesPage_ForwardsGreenColumnFiltersAndRejectsInvalidRanges()
    {
        var service = new FakeDictionaryService();
        var controller = CreateController(service);

        var response = await controller.GetGaragesPage(
            null, 25, 10, "peopleCount", "asc", true, true, CancellationToken.None,
            number: "А-", peopleCountMin: 2, peopleCountMax: 4, floorCountMin: 1, floorCountMax: 2);
        var invalid = await controller.GetGaragesPage(
            null, 0, 25, null, null, true, false, CancellationToken.None,
            peopleCountMin: 5, peopleCountMax: 2);

        Assert.IsType<OkObjectResult>(response.Result);
        Assert.Equal(("А-", 2, 4, 1, 2), service.LastGarageColumnFilters);
        Assert.IsType<BadRequestObjectResult>(invalid.Result);
    }

    [Fact]
    public async Task CreateGarage_ReturnsConflictForDuplicateNumber()
    {
        var controller = CreateController(new FakeDictionaryService
        {
            CreateGarageResult = DictionaryResult<GarageDto>.Failure("garage_number_duplicate", "Гараж с таким номером уже существует.")
        });

        var result = await controller.CreateGarage(new UpsertGarageRequest("12", 1, 1, null, 0, null, null, null), CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("garage_number_duplicate", problem.Title);
    }

    [Fact]
    public async Task CreateGarage_ReturnsCreatedAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var garageId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            CreateGarageResult = DictionaryResult<GarageDto>.Success(new GarageDto(garageId, "12", 3, 1, ownerId, "Иванов Иван", 5300m, 11m, 22m, "Угловой", false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateGarage(new UpsertGarageRequest("12", 3, 1, ownerId, 5300m, 11m, 22m, "Угловой"), CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        var dto = Assert.IsType<GarageDto>(created.Value);
        Assert.Equal(garageId, dto.Id);
        Assert.Equal(nameof(DictionariesController.GetGarages), created.ActionName);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task CreateGarageWithAnnualPayments_ReturnsCreatedAndPassesRequestAndActor()
    {
        var actorUserId = Guid.NewGuid();
        var garage = new GarageDto(Guid.NewGuid(), "ГОД-1", 2, 1, null, null, 0m, null, null, null, false);
        var onboarding = new FakeGarageOnboardingService
        {
            Result = DictionaryResult<GarageDto>.Success(garage)
        };
        var request = new CreateGarageWithAnnualPaymentsRequest(
            new UpsertGarageRequest("ГОД-1", 2, 1, null, 0m, null, null, null),
            2026,
            [new InitialGarageAnnualPaymentRequest(Guid.NewGuid(), 400m)]);
        var controller = CreateController(new FakeDictionaryService(), actorUserId, onboarding);

        var result = await controller.CreateGarageWithAnnualPayments(request, CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Same(garage, created.Value);
        Assert.Equal(request, onboarding.LastRequest);
        Assert.Equal(actorUserId, onboarding.LastActorUserId);
    }

    [Fact]
    public async Task UpdateGarageWithAnnualPayments_ReturnsOkAndPassesIdRequestAndActor()
    {
        var actorUserId = Guid.NewGuid();
        var garage = new GarageDto(Guid.NewGuid(), "ГОД-2", 2, 1, null, null, 0m, null, null, null, false, Version: Guid.NewGuid());
        var onboarding = new FakeGarageOnboardingService
        {
            Result = DictionaryResult<GarageDto>.Success(garage)
        };
        var request = new UpdateGarageWithAnnualPaymentsRequest(
            new UpsertGarageRequest(garage.Number, 2, 1, null, 0m, null, null, null, garage.Version),
            2026,
            [new InitialGarageAnnualPaymentRequest(Guid.NewGuid(), 500m)]);
        var controller = CreateController(new FakeDictionaryService(), actorUserId, onboarding);

        var result = await controller.UpdateGarageWithAnnualPayments(garage.Id, request, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(garage, ok.Value);
        Assert.Equal(garage.Id, onboarding.LastGarageId);
        Assert.Equal(request, onboarding.LastUpdateRequest);
        Assert.Equal(actorUserId, onboarding.LastActorUserId);
    }

    [Fact]
    public async Task CreateGarage_ReturnsNotFoundForMissingOwner()
    {
        var actorUserId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            CreateGarageResult = DictionaryResult<GarageDto>.Failure("owner_not_found", "Владелец гаража не найден.")
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateGarage(new UpsertGarageRequest("12", 3, 1, ownerId, 5300m, 11m, 22m, "Угловой"), CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("owner_not_found", problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task UpdateGarage_ReturnsOkAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var garageId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            UpdateGarageResult = DictionaryResult<GarageDto>.Success(new GarageDto(garageId, "12", 4, 2, ownerId, "Иванов Иван", 5300m, 12m, 23m, "Обновлен", false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.UpdateGarage(garageId, new UpsertGarageRequest("12", 4, 2, ownerId, 5300m, 12m, 23m, "Обновлен"), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<GarageDto>(ok.Value);
        Assert.Equal(garageId, dto.Id);
        Assert.Equal(4, dto.PeopleCount);
        Assert.Equal(2, dto.FloorCount);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(garageId, service.LastGarageId);
    }

    [Fact]
    public async Task GetGarageMeterStartValues_ReturnsApplicableServiceValues()
    {
        var garageId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            GarageMeterStartValuesResult = DictionaryResult<IReadOnlyList<GarageMeterStartValueDto>>.Success(
            [
                new GarageMeterStartValueDto("water", "Вода", "м³", 10m, false),
                new GarageMeterStartValueDto("service_0123456789abcdef0123456789abcdef", "Коммерческий тариф", "кВт·ч", null, true)
            ])
        };
        var controller = CreateController(service, Guid.NewGuid());

        var result = await controller.GetGarageMeterStartValues(garageId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var values = Assert.IsAssignableFrom<IReadOnlyList<GarageMeterStartValueDto>>(ok.Value);
        Assert.Equal(2, values.Count);
        Assert.Equal(garageId, service.LastMeterStartValuesGarageId);
    }

    [Fact]
    public async Task GetMeterStartServicesForNewGarage_ReturnsServiceList()
    {
        var service = new FakeDictionaryService { NewGarageStartServices = [new GarageMeterStartValueDto("water", "Вода", "м³", null, false)] };
        var controller = CreateController(service, Guid.NewGuid());

        var result = await controller.GetMeterStartServicesForNewGarage(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal("Вода", Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<GarageMeterStartValueDto>>(ok.Value)).ServiceName);
    }

    [Fact]
    public async Task GetGarageMeterStartValues_ReturnsNotFoundForUnknownGarage()
    {
        var service = new FakeDictionaryService
        {
            GarageMeterStartValuesResult = DictionaryResult<IReadOnlyList<GarageMeterStartValueDto>>.Failure("garage_not_found", "Гараж не найден.")
        };
        var controller = CreateController(service, Guid.NewGuid());

        var result = await controller.GetGarageMeterStartValues(Guid.NewGuid(), CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        Assert.Equal("garage_not_found", Assert.IsType<ProblemDetails>(notFound.Value).Title);
    }

    [Fact]
    public async Task ArchiveGarage_ReturnsNoContentAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var garageId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            ArchiveGarageResult = DictionaryResult<GarageDto>.Success(new GarageDto(garageId, "12", 3, 1, null, null, 0, null, null, null, true))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.ArchiveGarage(garageId, new ArchiveDictionaryEntryRequest("Гараж больше не используется"), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(garageId, service.LastGarageId);
        Assert.Equal("Гараж больше не используется", service.LastArchiveReason);
    }

    [Fact]
    public async Task UpdateSupplier_ReturnsNotFoundForMissingSupplier()
    {
        var controller = CreateController(new FakeDictionaryService
        {
            UpdateSupplierResult = DictionaryResult<SupplierDto>.Failure("supplier_not_found", "Поставщик не найден.")
        });

        var result = await controller.UpdateSupplier(
            Guid.NewGuid(),
            new UpsertSupplierRequest("Поставщик", Guid.NewGuid(), null, null, null, null, null, 0, null),
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("supplier_not_found", problem.Title);
    }

    [Fact]
    public async Task CreateSupplier_ReturnsCreatedAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var supplierId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            CreateSupplierResult = DictionaryResult<SupplierDto>.Success(new SupplierDto(supplierId, "Водоканал", groupId, "Коммунальные услуги", "5401000000", "Юр. адрес", "Петров", "+7", "mail@example.com", 32000m, "Основной", false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateSupplier(
            new UpsertSupplierRequest("Водоканал", groupId, "5401000000", "Юр. адрес", "Петров", "+7", "mail@example.com", 32000m, "Основной"),
            CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        var dto = Assert.IsType<SupplierDto>(created.Value);
        Assert.Equal(supplierId, dto.Id);
        Assert.Equal(nameof(DictionariesController.GetSuppliers), created.ActionName);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Theory]
    [InlineData("supplier_group_not_found")]
    [InlineData("supplier_service_not_found")]
    public async Task CreateSupplier_ReturnsNotFoundForMissingGroupOrService(string errorCode)
    {
        var actorUserId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            CreateSupplierResult = DictionaryResult<SupplierDto>.Failure(errorCode, "Группа поставщика не найдена.")
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateSupplier(
            new UpsertSupplierRequest("Водоканал", groupId, null, null, null, null, null, 0, null),
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal(errorCode, problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task CreateSupplier_ReturnsNotFoundForMissingManualExpenseFund()
    {
        var actorUserId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var expenseFundId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            CreateSupplierResult = DictionaryResult<SupplierDto>.Failure("supplier_expense_fund_not_found", "Фонд расходования поставщика не найден или недоступен.")
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateSupplier(
            new UpsertSupplierRequest("Водоканал", groupId, null, null, null, null, null, 0, null, ExpenseFundId: expenseFundId),
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("supplier_expense_fund_not_found", problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task CreateSupplier_ReturnsConflictForDuplicateSupplier()
    {
        var actorUserId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            CreateSupplierResult = DictionaryResult<SupplierDto>.Failure("supplier_duplicate", "Active supplier already exists.")
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateSupplier(
            new UpsertSupplierRequest("Water", groupId, null, null, null, null, null, 0, null),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("supplier_duplicate", problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task UpdateSupplier_ReturnsOkAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var supplierId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            UpdateSupplierResult = DictionaryResult<SupplierDto>.Success(new SupplierDto(supplierId, "Водоканал", groupId, "Коммунальные услуги", "5401000000", "Новый адрес", "Петров", "+7", "mail@example.com", 32000m, "Обновлен", false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.UpdateSupplier(
            supplierId,
            new UpsertSupplierRequest("Водоканал", groupId, "5401000000", "Новый адрес", "Петров", "+7", "mail@example.com", 32000m, "Обновлен"),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<SupplierDto>(ok.Value);
        Assert.Equal(supplierId, dto.Id);
        Assert.Equal("Новый адрес", dto.LegalAddress);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(supplierId, service.LastSupplierId);
    }

    [Fact]
    public async Task ArchiveSupplier_ReturnsNoContentAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var supplierId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            ArchiveSupplierResult = DictionaryResult<SupplierDto>.Success(new SupplierDto(supplierId, "Водоканал", groupId, "Коммунальные услуги", null, null, null, null, null, 0, null, true))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.ArchiveSupplier(supplierId, new ArchiveDictionaryEntryRequest("Поставщик больше не используется"), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(supplierId, service.LastSupplierId);
        Assert.Equal("Поставщик больше не используется", service.LastArchiveReason);
    }

    [Fact]
    public async Task ArchiveIrregularPayment_ReturnsConflictWhenPaymentIsUsed()
    {
        var controller = CreateController(new FakeDictionaryService
        {
            ArchiveIrregularPaymentResult = DictionaryResult<IrregularPaymentDto>.Failure("irregular_payment_used", "Удаление недоступно.")
        });

        var result = await controller.ArchiveIrregularPayment(Guid.NewGuid(), new ArchiveDictionaryEntryRequest("Причина"), CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("irregular_payment_used", problem.Title);
    }

    [Theory]
    [InlineData("owner", "owner_has_active_garages")]
    [InlineData("supplierGroup", "supplier_group_has_active_suppliers")]
    [InlineData("supplier", "supplier_has_active_contacts")]
    [InlineData("incomeType", "income_type_has_active_services")]
    [InlineData("expenseType", "expense_type_has_active_services")]
    [InlineData("tariff", "tariff_has_active_services")]
    [InlineData("chargeService", "charge_service_has_active_suppliers")]
    public async Task ArchiveParentDictionaries_ReturnConflictForActiveDependencies(string operation, string errorCode)
    {
        var service = operation switch
        {
            "owner" => new FakeDictionaryService { ArchiveOwnerResult = DictionaryResult<OwnerDto>.Failure(errorCode, "Есть активные зависимости.") },
            "supplierGroup" => new FakeDictionaryService { SupplierGroupMutationResult = DictionaryResult<SupplierGroupDto>.Failure(errorCode, "Есть активные зависимости.") },
            "supplier" => new FakeDictionaryService { ArchiveSupplierResult = DictionaryResult<SupplierDto>.Failure(errorCode, "Есть активные зависимости.") },
            "incomeType" => new FakeDictionaryService { ArchiveIncomeTypeResult = DictionaryResult<AccountingTypeDto>.Failure(errorCode, "Есть активные зависимости.") },
            "expenseType" => new FakeDictionaryService { ExpenseTypeMutationResult = DictionaryResult<AccountingTypeDto>.Failure(errorCode, "Есть активные зависимости.") },
            "tariff" => new FakeDictionaryService { TariffMutationResult = DictionaryResult<TariffDto>.Failure(errorCode, "Есть активные зависимости.") },
            "chargeService" => new FakeDictionaryService { ArchiveChargeServiceSettingResult = DictionaryResult<ChargeServiceSettingDto>.Failure(errorCode, "Есть активные зависимости.") },
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unsupported archive operation.")
        };
        var controller = CreateController(service);
        var id = Guid.NewGuid();

        var result = operation switch
        {
            "owner" => await controller.ArchiveOwner(id, new ArchiveDictionaryEntryRequest("Причина"), CancellationToken.None),
            "supplierGroup" => await controller.ArchiveSupplierGroup(id, new ArchiveDictionaryEntryRequest("Причина"), CancellationToken.None),
            "supplier" => await controller.ArchiveSupplier(id, new ArchiveDictionaryEntryRequest("Причина"), CancellationToken.None),
            "incomeType" => await controller.ArchiveIncomeType(id, new ArchiveDictionaryEntryRequest("Причина"), CancellationToken.None),
            "expenseType" => await controller.ArchiveExpenseType(id, new ArchiveDictionaryEntryRequest("Причина"), CancellationToken.None),
            "tariff" => await controller.ArchiveTariff(id, new ArchiveDictionaryEntryRequest("Причина"), CancellationToken.None),
            "chargeService" => await controller.ArchiveChargeServiceSetting(id, new ArchiveDictionaryEntryRequest("Причина"), CancellationToken.None),
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unsupported archive operation.")
        };

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal(errorCode, problem.Title);
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);
    }

    [Fact]
    public async Task ArchiveIrregularPayment_ReturnsNoContentAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            ArchiveIrregularPaymentResult = DictionaryResult<IrregularPaymentDto>.Success(new IrregularPaymentDto(paymentId, "Gate repair", 500m, true, true, false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.ArchiveIrregularPayment(paymentId, new ArchiveDictionaryEntryRequest("No longer used"), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal("No longer used", service.LastArchiveReason);
    }

    [Fact]
    public async Task RestoreIrregularPayment_ReturnsOkActiveRecordAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            RestoreIrregularPaymentResult = DictionaryResult<IrregularPaymentDto>.Success(new IrregularPaymentDto(paymentId, "Gate repair", 500m, true, false, false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.RestoreIrregularPayment(paymentId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var payment = Assert.IsType<IrregularPaymentDto>(ok.Value);
        Assert.Equal(paymentId, payment.Id);
        Assert.False(payment.IsArchived);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(paymentId, service.LastRestoreId);
    }

    [Fact]
    public async Task CreateFeeCampaign_ReturnsCreatedAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var campaignId = Guid.NewGuid();
        var incomeTypeId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            CreateFeeCampaignResult = DictionaryResult<FeeCampaignDto>.Success(new FeeCampaignDto(
                campaignId,
                "Gate campaign",
                incomeTypeId,
                "Gate fee",
                "Gate replacement",
                500m,
                33500m,
                new DateOnly(2026, 5, 4),
                new DateOnly(2026, 6, 30),
                true,
                [],
                30,
                false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateFeeCampaign(
            new UpsertFeeCampaignRequest("Gate campaign", incomeTypeId, "Gate replacement", 500m, 33500m, new DateOnly(2026, 5, 4), new DateOnly(2026, 6, 30), true, 30),
            CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        var campaign = Assert.IsType<FeeCampaignDto>(created.Value);
        Assert.Equal(campaignId, campaign.Id);
        Assert.Equal(nameof(DictionariesController.GetFeeCampaigns), created.ActionName);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task UpdateFeeCampaign_ReturnsConflictForDuplicateName()
    {
        var actorUserId = Guid.NewGuid();
        var campaignId = Guid.NewGuid();
        var incomeTypeId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            UpdateFeeCampaignResult = DictionaryResult<FeeCampaignDto>.Failure("fee_campaign_duplicate", "Duplicate.")
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.UpdateFeeCampaign(
            campaignId,
            new UpsertFeeCampaignRequest("Gate campaign", incomeTypeId, null, 500m, 33500m, new DateOnly(2026, 5, 4), null, true, 30),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("fee_campaign_duplicate", problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(campaignId, service.LastFeeCampaignId);
    }

    [Fact]
    public async Task UpdateFeeCampaign_ReturnsConflictWhenHistoricalParticipantsAreChanged()
    {
        var campaignId = Guid.NewGuid();
        var incomeTypeId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            UpdateFeeCampaignResult = DictionaryResult<FeeCampaignDto>.Failure(
                "fee_campaign_participants_locked",
                "Нельзя изменить состав участников сбора после создания начислений.")
        };
        var controller = CreateController(service, Guid.NewGuid());

        var result = await controller.UpdateFeeCampaign(
            campaignId,
            new UpsertFeeCampaignRequest("Gate campaign", incomeTypeId, null, 500m, 33500m, new DateOnly(2026, 5, 4), null, false, 30, [Guid.NewGuid()]),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("fee_campaign_participants_locked", problem.Title);
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);
    }

    [Fact]
    public async Task CloseFeeCampaign_ReturnsClosedCampaignAndPassesCommentAndActor()
    {
        var actorUserId = Guid.NewGuid();
        var campaignId = Guid.NewGuid();
        var incomeTypeId = Guid.NewGuid();
        var closedAtUtc = DateTimeOffset.UtcNow;
        var service = new FakeDictionaryService
        {
            CloseFeeCampaignResult = DictionaryResult<FeeCampaignDto>.Success(
                new FeeCampaignDto(campaignId, "Gate campaign", incomeTypeId, "Gate fee", null, 500m, 33500m, new DateOnly(2026, 5, 4), null, true, [], 30, false, closedAtUtc, true, "Board decision"))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CloseFeeCampaign(
            campaignId,
            new CloseFeeCampaignRequest("Board decision"),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var campaign = Assert.IsType<FeeCampaignDto>(ok.Value);
        Assert.Equal(closedAtUtc, campaign.ClosedAtUtc);
        Assert.True(campaign.IsClosedEarly);
        Assert.Equal(campaignId, service.LastFeeCampaignId);
        Assert.Equal("Board decision", service.LastFeeCampaignClosureComment);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task CloseFeeCampaign_ReturnsBadRequestWhenEarlyClosureCommentIsMissing()
    {
        var service = new FakeDictionaryService
        {
            CloseFeeCampaignResult = DictionaryResult<FeeCampaignDto>.Failure(
                "fee_campaign_closure_comment_required",
                "Comment required.")
        };
        var controller = CreateController(service, Guid.NewGuid());

        var result = await controller.CloseFeeCampaign(
            Guid.NewGuid(),
            new CloseFeeCampaignRequest(null),
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
        Assert.Equal("fee_campaign_closure_comment_required", problem.Title);
    }

    [Fact]
    public async Task ArchiveFeeCampaign_ReturnsNoContentAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var campaignId = Guid.NewGuid();
        var incomeTypeId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            ArchiveFeeCampaignResult = DictionaryResult<FeeCampaignDto>.Success(new FeeCampaignDto(campaignId, "Gate campaign", incomeTypeId, "Gate fee", null, 500m, 33500m, new DateOnly(2026, 5, 4), null, true, [], 30, true))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.ArchiveFeeCampaign(campaignId, new ArchiveDictionaryEntryRequest("No longer used"), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(campaignId, service.LastFeeCampaignId);
        Assert.Equal("No longer used", service.LastArchiveReason);
    }

    [Fact]
    public async Task RestoreFeeCampaign_ReturnsOkActiveRecordAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var campaignId = Guid.NewGuid();
        var incomeTypeId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            RestoreFeeCampaignResult = DictionaryResult<FeeCampaignDto>.Success(new FeeCampaignDto(campaignId, "Gate campaign", incomeTypeId, "Gate fee", null, 500m, 33500m, new DateOnly(2026, 5, 4), null, true, [], 30, false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.RestoreFeeCampaign(campaignId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var campaign = Assert.IsType<FeeCampaignDto>(ok.Value);
        Assert.Equal(campaignId, campaign.Id);
        Assert.False(campaign.IsArchived);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(campaignId, service.LastRestoreId);
    }

    [Fact]
    public async Task CreateIrregularPayment_ReturnsCreatedAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            CreateIrregularPaymentResult = DictionaryResult<IrregularPaymentDto>.Success(new IrregularPaymentDto(paymentId, "Gate repair", 500m, true, false, false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateIrregularPayment(new UpsertIrregularPaymentRequest("Gate repair", 500m), CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        var payment = Assert.IsType<IrregularPaymentDto>(created.Value);
        Assert.Equal(paymentId, payment.Id);
        Assert.Equal(nameof(DictionariesController.GetIrregularPayments), created.ActionName);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task CreateIrregularPayment_ReturnsConflictForDuplicateName()
    {
        var actorUserId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            CreateIrregularPaymentResult = DictionaryResult<IrregularPaymentDto>.Failure("irregular_payment_duplicate", "Нерегулярный платеж с таким названием уже существует.")
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateIrregularPayment(new UpsertIrregularPaymentRequest("Gate repair", 500m), CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("irregular_payment_duplicate", problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task UpdateIrregularPayment_ReturnsOkAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            UpdateIrregularPaymentResult = DictionaryResult<IrregularPaymentDto>.Success(new IrregularPaymentDto(paymentId, "Gate repair", 700m, true, false, false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.UpdateIrregularPayment(paymentId, new UpsertIrregularPaymentRequest("Gate repair", 700m), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var payment = Assert.IsType<IrregularPaymentDto>(ok.Value);
        Assert.Equal(paymentId, payment.Id);
        Assert.Equal(700m, payment.Amount);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(paymentId, service.LastIrregularPaymentId);
    }

    [Fact]
    public async Task UpdateIrregularPayment_ReturnsNotFoundForMissingPayment()
    {
        var actorUserId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            UpdateIrregularPaymentResult = DictionaryResult<IrregularPaymentDto>.Failure("irregular_payment_not_found", "Нерегулярный платеж не найден.")
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.UpdateIrregularPayment(paymentId, new UpsertIrregularPaymentRequest("Gate repair", 700m), CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("irregular_payment_not_found", problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(paymentId, service.LastIrregularPaymentId);
    }

    [Fact]
    public async Task UpdateIrregularPayment_ReturnsConflictForDuplicateName()
    {
        var actorUserId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            UpdateIrregularPaymentResult = DictionaryResult<IrregularPaymentDto>.Failure("irregular_payment_duplicate", "Нерегулярный платеж с таким названием уже существует.")
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.UpdateIrregularPayment(paymentId, new UpsertIrregularPaymentRequest("Gate repair", 700m), CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("irregular_payment_duplicate", problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(paymentId, service.LastIrregularPaymentId);
    }

    [Fact]
    public async Task SetIrregularPaymentStatus_ReturnsOkAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            SetIrregularPaymentStatusResult = DictionaryResult<IrregularPaymentDto>.Success(new IrregularPaymentDto(paymentId, "Gate repair", 500m, false, false, false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.SetIrregularPaymentStatus(paymentId, new UpdateIrregularPaymentStatusRequest(false, "Temporarily disabled"), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var payment = Assert.IsType<IrregularPaymentDto>(ok.Value);
        Assert.Equal(paymentId, payment.Id);
        Assert.False(payment.IsActive);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(paymentId, service.LastIrregularPaymentId);
    }

    [Fact]
    public async Task SetIrregularPaymentStatus_ReturnsNotFoundForMissingPayment()
    {
        var actorUserId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            SetIrregularPaymentStatusResult = DictionaryResult<IrregularPaymentDto>.Failure("irregular_payment_not_found", "Нерегулярный платеж не найден.")
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.SetIrregularPaymentStatus(paymentId, new UpdateIrregularPaymentStatusRequest(false, "Temporarily disabled"), CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("irregular_payment_not_found", problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(paymentId, service.LastIrregularPaymentId);
    }

    [Fact]
    public async Task CreateOwner_PassesActorUserIdToService()
    {
        var actorUserId = Guid.NewGuid();
        var owner = new OwnerDto(Guid.NewGuid(), "Иванов", "Иван", null, "Иванов Иван", null, null, null, false);
        var service = new FakeDictionaryService
        {
            CreateOwnerResult = DictionaryResult<OwnerDto>.Success(owner)
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateOwner(new UpsertOwnerRequest("Иванов", "Иван", null, null, null, null), CancellationToken.None);

        Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Theory]
    [InlineData("updateOwner")]
    [InlineData("createSupplierGroup")]
    [InlineData("updateSupplierGroup")]
    [InlineData("archiveSupplierGroup")]
    [InlineData("createIncomeType")]
    [InlineData("updateIncomeType")]
    [InlineData("archiveIncomeType")]
    [InlineData("createExpenseType")]
    [InlineData("updateExpenseType")]
    [InlineData("archiveExpenseType")]
    [InlineData("createTariff")]
    [InlineData("updateTariff")]
    [InlineData("archiveTariff")]
    [InlineData("createSupplierContact")]
    [InlineData("createStaffDepartment")]
    [InlineData("createStaffMember")]
    public async Task CoreDictionaryMutationEndpoints_ReturnSuccessAndPassActorUserId(string operation)
    {
        var actorUserId = Guid.NewGuid();
        var recordId = Guid.NewGuid();
        var service = CreateCoreMutationSuccessService(operation, recordId);
        var controller = CreateController(service, actorUserId);

        var result = await InvokeCoreMutation(controller, operation, recordId);

        if (operation.StartsWith("create", StringComparison.Ordinal))
        {
            Assert.IsType<CreatedAtActionResult>(result);
        }
        else if (operation.StartsWith("update", StringComparison.Ordinal))
        {
            Assert.IsType<OkObjectResult>(result);
        }
        else
        {
            Assert.IsType<NoContentResult>(result);
            Assert.Equal("Проверка архивирования", service.LastArchiveReason);
        }

        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task ArchiveOwner_ReturnsNoContentAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            ArchiveOwnerResult = DictionaryResult<OwnerDto>.Success(new OwnerDto(ownerId, "Иванов", "Иван", null, "Иванов Иван", null, null, null, true))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.ArchiveOwner(ownerId, new ArchiveDictionaryEntryRequest("Дубликат"), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal("Дубликат", service.LastArchiveReason);
    }

    [Fact]
    public async Task ArchiveOwner_ReturnsBadRequestWhenReasonIsEmpty()
    {
        var service = new FakeDictionaryService();
        var controller = CreateController(service);

        var result = await controller.ArchiveOwner(Guid.NewGuid(), new ArchiveDictionaryEntryRequest("   "), CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
        Assert.Equal("dictionary_archive_reason_required", problem.Title);
        Assert.Null(service.LastArchiveReason);
    }

    [Fact]
    public async Task RestoreOwner_ReturnsOkAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            RestoreOwnerResult = DictionaryResult<OwnerDto>.Success(new OwnerDto(ownerId, "Иванов", "Иван", null, "Иванов Иван", null, null, null, false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.RestoreOwner(ownerId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var restored = Assert.IsType<OwnerDto>(ok.Value);
        Assert.False(restored.IsArchived);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Theory]
    [InlineData("garage")]
    [InlineData("supplierGroup")]
    [InlineData("supplier")]
    [InlineData("incomeType")]
    [InlineData("expenseType")]
    [InlineData("tariff")]
    public async Task RestoreEndpoints_ReturnOkActiveRecordAndPassActorUserId(string dictionaryKind)
    {
        var actorUserId = Guid.NewGuid();
        var id = Guid.NewGuid();
        var service = CreateRestoreService(dictionaryKind, id);
        var controller = CreateController(service, actorUserId);

        var result = await RestoreDictionaryRecord(controller, dictionaryKind, id);

        var ok = Assert.IsType<OkObjectResult>(result);
        AssertDictionaryRecordIsActive(dictionaryKind, ok.Value);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(id, service.LastRestoreId);
    }

    [Theory]
    [InlineData("owner", "owner_not_found")]
    [InlineData("garage", "garage_not_found")]
    [InlineData("supplierGroup", "supplier_group_not_found")]
    [InlineData("supplier", "supplier_not_found")]
    [InlineData("incomeType", "income_type_not_found")]
    [InlineData("expenseType", "expense_type_not_found")]
    [InlineData("tariff", "tariff_not_found")]
    public async Task RestoreEndpoints_ReturnNotFoundWhenArchivedRecordDoesNotExist(string dictionaryKind, string errorCode)
    {
        var actorUserId = Guid.NewGuid();
        var id = Guid.NewGuid();
        var service = CreateRestoreFailureService(dictionaryKind, errorCode);
        var controller = CreateController(service, actorUserId);

        var result = await RestoreDictionaryRecord(controller, dictionaryKind, id);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal(errorCode, problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(id, service.LastRestoreId);
    }

    [Fact]
    public async Task RestoreTariff_ReturnsConflictForDuplicateTariff()
    {
        var controller = CreateController(new FakeDictionaryService
        {
            RestoreTariffResult = DictionaryResult<TariffDto>.Failure("tariff_duplicate", "Активный тариф с таким названием и датой действия уже существует.")
        });

        var result = await controller.RestoreTariff(Guid.NewGuid(), CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("tariff_duplicate", problem.Title);
    }

    [Fact]
    public async Task ArchiveIncomeType_ReturnsConflictForSystemType()
    {
        var controller = CreateController(new FakeDictionaryService
        {
            ArchiveIncomeTypeResult = DictionaryResult<AccountingTypeDto>.Failure("income_type_system", "Системный вид поступления нельзя архивировать.")
        });

        var result = await controller.ArchiveIncomeType(Guid.NewGuid(), new ArchiveDictionaryEntryRequest("Дубль"), CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("income_type_system", problem.Title);
    }

    [Theory]
    [InlineData("income", "income_type_code_duplicate")]
    [InlineData("income", "income_type_code_reserved")]
    [InlineData("expense", "expense_type_code_duplicate")]
    [InlineData("expense", "expense_type_code_reserved")]
    public async Task AccountingTypeCodeConflicts_ReturnConflict(string kind, string errorCode)
    {
        var failure = DictionaryResult<AccountingTypeDto>.Failure(errorCode, "Конфликт кода.");
        var service = new FakeDictionaryService
        {
            IncomeTypeMutationResult = failure,
            ExpenseTypeMutationResult = failure
        };
        var controller = CreateController(service);

        var result = kind == "income"
            ? (await controller.CreateIncomeType(new UpsertAccountingTypeRequest("Тип", "custom_code"), CancellationToken.None)).Result
            : (await controller.CreateExpenseType(new UpsertAccountingTypeRequest("Статья", "custom_code"), CancellationToken.None)).Result;

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal(errorCode, problem.Title);
        Assert.Equal(StatusCodes.Status409Conflict, problem.Status);
    }

    [Fact]
    public async Task CreateTariff_ReturnsConflictForDuplicateTariff()
    {
        var controller = CreateController(new FakeDictionaryService
        {
            CreateTariffResult = DictionaryResult<TariffDto>.Failure("tariff_duplicate", "Тариф с таким названием и датой действия уже существует.")
        });

        var result = await controller.CreateTariff(
            new UpsertTariffRequest("Вода", "meter_water", 50m, new DateOnly(2026, 7, 1), null),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("tariff_duplicate", problem.Title);
    }

    [Fact]
    public async Task UpdateTariff_ReturnsConflictForDuplicateTariff()
    {
        var controller = CreateController(new FakeDictionaryService
        {
            UpdateTariffResult = DictionaryResult<TariffDto>.Failure("tariff_duplicate", "Тариф с таким названием и датой действия уже существует.")
        });

        var result = await controller.UpdateTariff(
            Guid.NewGuid(),
            new UpsertTariffRequest("Вода", "meter_water", 50m, new DateOnly(2026, 7, 1), null),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("tariff_duplicate", problem.Title);
    }

    [Fact]
    public async Task UpdateTariff_ReturnsConflictWhenEffectiveDateMovesAfterAccruals()
    {
        var controller = CreateController(new FakeDictionaryService
        {
            UpdateTariffResult = DictionaryResult<TariffDto>.Failure("tariff_effective_from_after_accrual", "Дата начала тарифа не может быть позже уже созданного начисления за 06.2026.")
        });

        var result = await controller.UpdateTariff(
            Guid.NewGuid(),
            new UpsertTariffRequest("Вода", "meter_water", 50m, new DateOnly(2026, 7, 1), null),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("tariff_effective_from_after_accrual", problem.Title);
    }

    [Fact]
    public async Task CreateTariff_ReturnsBadRequestForUnsupportedCalculationBase()
    {
        var controller = CreateController(new FakeDictionaryService
        {
            CreateTariffResult = DictionaryResult<TariffDto>.Failure("tariff_calculation_base_invalid", "База расчета тарифа должна быть fixed, people, meter_water или meter_electricity.")
        });

        var result = await controller.CreateTariff(
            new UpsertTariffRequest("Непонятный тариф", "unknown_base", 50m, new DateOnly(2026, 7, 1), null),
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
        Assert.Equal("tariff_calculation_base_invalid", problem.Title);
    }

    [Fact]
    public async Task GetChargeServiceSettings_PassesFiltersToService()
    {
        var service = new FakeDictionaryService();
        var controller = CreateController(service);

        var result = await controller.GetChargeServiceSettings("электро", 25, true, true, false, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(("электро", 25, true, true, false), service.LastChargeServiceListRequest);
    }

    [Fact]
    public async Task MeasurementUnitEndpoints_ReturnExpectedResultsAndDuplicateConflict()
    {
        var actorUserId = Guid.NewGuid();
        var unitId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            MeasurementUnitMutationResult = DictionaryResult<MeasurementUnitDto>.Failure(
                "measurement_unit_duplicate",
                "Единица измерения с таким обозначением уже существует.")
        };
        var controller = CreateController(service, actorUserId);

        var list = await controller.GetMeasurementUnits("руб", 25, true, CancellationToken.None);
        var page = await controller.GetMeasurementUnitsPage("руб", 0, 25, true, CancellationToken.None);
        var create = await controller.CreateMeasurementUnit(new UpsertMeasurementUnitRequest("руб."), CancellationToken.None);
        var update = await controller.UpdateMeasurementUnit(unitId, new UpsertMeasurementUnitRequest("рубль"), CancellationToken.None);
        var archive = await controller.ArchiveMeasurementUnit(unitId, new ArchiveDictionaryEntryRequest("Замена обозначения"), CancellationToken.None);
        var restore = await controller.RestoreMeasurementUnit(unitId, CancellationToken.None);

        Assert.IsType<OkObjectResult>(list.Result);
        Assert.IsType<OkObjectResult>(page.Result);
        Assert.IsType<ConflictObjectResult>(create.Result);
        Assert.IsType<ConflictObjectResult>(update.Result);
        Assert.IsType<ConflictObjectResult>(archive);
        Assert.IsType<ConflictObjectResult>(restore.Result);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task CreateChargeServiceWithTariff_ReturnsCreatedCompositeAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var tariffId = Guid.NewGuid();
        var createdService = new ChargeServiceSettingDto(serviceId, "Охрана", true, 1, 1, 30, null, 30, Guid.NewGuid(), tariffId, false, false, "руб.", false);
        var createdTariff = new TariffDto(tariffId, "Охрана — тариф", "fixed", 1750m, new DateOnly(2026, 7, 23), null, false);
        var service = new FakeDictionaryService
        {
            CreateChargeServiceWithTariffResult = DictionaryResult<CreatedChargeServiceWithTariffDto>.Success(
                new CreatedChargeServiceWithTariffDto(createdService, createdTariff))
        };
        var controller = CreateController(service, actorUserId);
        var request = new CreateChargeServiceWithTariffRequest(
            new UpsertChargeServiceSettingRequest("Охрана", true, 1, 1, 30, null, 30, false, false, "руб.", createdService.IncomeTypeId, Guid.NewGuid()),
            1750m,
            new DateOnly(2026, 7, 23));

        var result = await controller.CreateChargeServiceWithTariff(request, CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        var dto = Assert.IsType<CreatedChargeServiceWithTariffDto>(created.Value);
        Assert.Equal(serviceId, dto.Service.Id);
        Assert.Equal(1750m, dto.Tariff.Rate);
        Assert.Equal(nameof(DictionariesController.GetChargeServiceSettings), created.ActionName);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task CreateOwner_ReturnsBadRequestForInvalidPhone()
    {
        var service = new FakeDictionaryService
        {
            CreateOwnerResult = DictionaryResult<OwnerDto>.Failure("phone_invalid", "Укажите телефон в формате +7 (999) 123-45-67.")
        };
        var controller = CreateController(service);

        var result = await controller.CreateOwner(
            new UpsertOwnerRequest("Иванов", "Иван", null, "+7 913", null, null),
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
        Assert.Equal("phone_invalid", problem.Title);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.Status);
    }

    [Fact]
    public async Task CreateChargeServiceWithTariff_ReturnsConflictWithoutPartialResponse()
    {
        var controller = CreateController(new FakeDictionaryService
        {
            CreateChargeServiceWithTariffResult = DictionaryResult<CreatedChargeServiceWithTariffDto>.Failure(
                "charge_service_duplicate",
                "Услуга с таким наименованием уже существует.")
        });
        var request = new CreateChargeServiceWithTariffRequest(
            new UpsertChargeServiceSettingRequest("Охрана", true, 1, 1, 30, null, 30, false, false, "руб.", Guid.NewGuid(), Guid.NewGuid()),
            1750m,
            new DateOnly(2026, 7, 23));

        var result = await controller.CreateChargeServiceWithTariff(request, CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("charge_service_duplicate", problem.Title);
    }

    [Fact]
    public async Task CreateChargeServiceSetting_ReturnsCreatedAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            CreateChargeServiceSettingResult = DictionaryResult<ChargeServiceSettingDto>.Success(new ChargeServiceSettingDto(serviceId, "Электроэнергия", true, 1, 1, 30, 6, 30, null, null, true, true, "кВт·ч", false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateChargeServiceSetting(
            new UpsertChargeServiceSettingRequest("Электроэнергия", true, 1, 1, 30, 6, 30, true, true, "кВт·ч"),
            CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        var dto = Assert.IsType<ChargeServiceSettingDto>(created.Value);
        Assert.Equal(serviceId, dto.Id);
        Assert.Equal(nameof(DictionariesController.GetChargeServiceSettings), created.ActionName);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task CreateChargeServiceSetting_ReturnsConflictForDuplicateName()
    {
        var actorUserId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            CreateChargeServiceSettingResult = DictionaryResult<ChargeServiceSettingDto>.Failure("charge_service_duplicate", "Активная услуга с таким названием уже существует.")
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateChargeServiceSetting(
            new UpsertChargeServiceSettingRequest("Электроэнергия", true, 1, 1, 30, 6, 30, true, true, "кВт·ч"),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("charge_service_duplicate", problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task UpdateChargeServiceSetting_ReturnsBadRequestForInvalidPaymentDay()
    {
        var controller = CreateController(new FakeDictionaryService
        {
            UpdateChargeServiceSettingResult = DictionaryResult<ChargeServiceSettingDto>.Failure("charge_service_payment_day_invalid", "В выбранном месяце нельзя указать день больше 28.")
        });

        var result = await controller.UpdateChargeServiceSetting(
            Guid.NewGuid(),
            new UpsertChargeServiceSettingRequest("Членский взнос", true, 1, 1, 29, 2, 30, false, false, "руб."),
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
        Assert.Equal("charge_service_payment_day_invalid", problem.Title);
    }

    [Fact]
    public async Task UpdateChargeServiceSetting_ReturnsNotFoundForMissingSetting()
    {
        var actorUserId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            UpdateChargeServiceSettingResult = DictionaryResult<ChargeServiceSettingDto>.Failure("charge_service_not_found", "Услуга не найдена.")
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.UpdateChargeServiceSetting(
            serviceId,
            new UpsertChargeServiceSettingRequest("Электроэнергия", true, 1, 1, 30, 6, 30, true, true, "кВт·ч"),
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("charge_service_not_found", problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(serviceId, service.LastChargeServiceSettingId);
    }

    [Fact]
    public async Task UpdateChargeServiceSetting_ReturnsConflictForDuplicateName()
    {
        var actorUserId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            UpdateChargeServiceSettingResult = DictionaryResult<ChargeServiceSettingDto>.Failure("charge_service_duplicate", "Активная услуга с таким названием уже существует.")
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.UpdateChargeServiceSetting(
            serviceId,
            new UpsertChargeServiceSettingRequest("Электроэнергия", true, 1, 1, 30, 6, 30, true, true, "кВт·ч"),
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal("charge_service_duplicate", problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(serviceId, service.LastChargeServiceSettingId);
    }

    [Fact]
    public async Task UpdateChargeServiceSetting_ReturnsOkAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            UpdateChargeServiceSettingResult = DictionaryResult<ChargeServiceSettingDto>.Success(new ChargeServiceSettingDto(serviceId, "Water", true, 12, 2, 31, 12, 45, null, null, true, false, "m3", false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.UpdateChargeServiceSetting(
            serviceId,
            new UpsertChargeServiceSettingRequest("Water", true, 12, 2, 31, 12, 45, true, false, "m3"),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<ChargeServiceSettingDto>(ok.Value);
        Assert.Equal(serviceId, dto.Id);
        Assert.Equal(45, dto.OverdueGraceDays);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(serviceId, service.LastChargeServiceSettingId);
    }

    [Fact]
    public async Task UpdateChargeServiceWithTariff_ReturnsCompositeAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var tariffId = Guid.NewGuid();
        var incomeTypeId = Guid.NewGuid();
        var updatedService = new ChargeServiceSettingDto(serviceId, "Вода", true, 1, 1, 30, null, 30, incomeTypeId, tariffId, true, false, "м³", false);
        var updatedTariff = new TariffDto(tariffId, "Вода — тариф", "meter_water", 100.8m, new DateOnly(2026, 1, 1), null, false);
        var service = new FakeDictionaryService
        {
            UpdateChargeServiceWithTariffResult = DictionaryResult<UpdatedChargeServiceWithTariffDto>.Success(
                new UpdatedChargeServiceWithTariffDto(updatedService, updatedTariff))
        };
        var controller = CreateController(service, actorUserId);
        var request = new UpdateChargeServiceWithTariffRequest(
            new UpsertChargeServiceSettingRequest("Вода", true, 1, 1, 30, null, 30, true, false, "м³", incomeTypeId, tariffId),
            100.8m,
            "metered",
            new DateOnly(2026, 8, 1),
            ChangeReason: "Смена режима",
            CalculationBase: "meter_water");

        var result = await controller.UpdateChargeServiceWithTariff(serviceId, request, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<UpdatedChargeServiceWithTariffDto>(ok.Value);
        Assert.Equal(serviceId, dto.Service.Id);
        Assert.Equal(100.8m, dto.Tariff.Rate);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(serviceId, service.LastChargeServiceSettingId);
        Assert.Same(request, service.LastUpdateChargeServiceWithTariffRequest);
    }

    [Theory]
    [InlineData("charge_service_fund_required", "Для вида поступления услуги должен быть назначен действующий фонд.")]
    [InlineData("charge_service_tariff_date_before_source", "Дата новой ставки не может быть раньше 01.08.2026 — начала исходного тарифа.")]
    public async Task UpdateChargeServiceWithTariff_ReturnsValidationError(string errorCode, string message)
    {
        var serviceId = Guid.NewGuid();
        var controller = CreateController(new FakeDictionaryService
        {
            UpdateChargeServiceWithTariffResult = DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure(
                errorCode,
                message)
        });
        var request = new UpdateChargeServiceWithTariffRequest(
            new UpsertChargeServiceSettingRequest("Вода", true, 1, 1, 30, null, 30, true, false, "м³", Guid.NewGuid(), Guid.NewGuid()),
            100.8m);

        var result = await controller.UpdateChargeServiceWithTariff(serviceId, request, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
        Assert.Equal(errorCode, problem.Title);
        Assert.Equal(message, problem.Detail);
    }

    [Fact]
    public async Task GetChargeServiceTariffSchedule_ReturnsPeriodsFromService()
    {
        var serviceId = Guid.NewGuid();
        var period = new ChargeServiceTariffPeriodDto(Guid.NewGuid(), null, null, 100m, Guid.NewGuid());
        var service = new FakeDictionaryService
        {
            ChargeServiceTariffScheduleResult = DictionaryResult<IReadOnlyList<ChargeServiceTariffPeriodDto>>.Success([period])
        };
        var controller = CreateController(service, Guid.NewGuid());

        var response = await controller.GetChargeServiceTariffSchedule(serviceId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(response.Result);
        Assert.Same(period, Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<ChargeServiceTariffPeriodDto>>(ok.Value)));
        Assert.Equal(serviceId, service.LastChargeServiceSettingId);
    }

    [Fact]
    public async Task ArchiveChargeServiceSetting_ReturnsNoContentAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            ArchiveChargeServiceSettingResult = DictionaryResult<ChargeServiceSettingDto>.Success(new ChargeServiceSettingDto(serviceId, "Electricity", true, 1, 1, 30, 6, 30, null, null, true, true, "kWh", true))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.ArchiveChargeServiceSetting(serviceId, new ArchiveDictionaryEntryRequest("No longer used"), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal("No longer used", service.LastArchiveReason);
    }

    [Fact]
    public async Task RestoreChargeServiceSetting_ReturnsOkActiveRecordAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            RestoreChargeServiceSettingResult = DictionaryResult<ChargeServiceSettingDto>.Success(new ChargeServiceSettingDto(serviceId, "Electricity", true, 1, 1, 30, 6, 30, null, null, true, true, "kWh", false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.RestoreChargeServiceSetting(serviceId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<ChargeServiceSettingDto>(ok.Value);
        Assert.Equal(serviceId, dto.Id);
        Assert.False(dto.IsArchived);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(serviceId, service.LastRestoreId);
    }

    [Theory]
    [InlineData("chargeService", "charge_service_not_found")]
    [InlineData("irregularPayment", "irregular_payment_not_found")]
    public async Task RecentRestoreEndpoints_ReturnNotFoundWhenArchivedRecordDoesNotExist(string dictionaryKind, string errorCode)
    {
        var actorUserId = Guid.NewGuid();
        var id = Guid.NewGuid();
        var service = dictionaryKind switch
        {
            "chargeService" => new FakeDictionaryService
            {
                RestoreChargeServiceSettingResult = DictionaryResult<ChargeServiceSettingDto>.Failure(errorCode, "Not found.")
            },
            "irregularPayment" => new FakeDictionaryService
            {
                RestoreIrregularPaymentResult = DictionaryResult<IrregularPaymentDto>.Failure(errorCode, "Not found.")
            },
            _ => throw new ArgumentOutOfRangeException(nameof(dictionaryKind), dictionaryKind, "Unsupported dictionary kind.")
        };
        var controller = CreateController(service, actorUserId);

        var result = await RestoreRecentDictionaryRecord(controller, dictionaryKind, id);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal(errorCode, problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(id, service.LastRestoreId);
    }

    [Theory]
    [InlineData("chargeService", "charge_service_duplicate")]
    [InlineData("irregularPayment", "irregular_payment_duplicate")]
    public async Task RecentRestoreEndpoints_ReturnConflictForDuplicateActiveRecord(string dictionaryKind, string errorCode)
    {
        var actorUserId = Guid.NewGuid();
        var id = Guid.NewGuid();
        var service = dictionaryKind switch
        {
            "chargeService" => new FakeDictionaryService
            {
                RestoreChargeServiceSettingResult = DictionaryResult<ChargeServiceSettingDto>.Failure(errorCode, "Duplicate.")
            },
            "irregularPayment" => new FakeDictionaryService
            {
                RestoreIrregularPaymentResult = DictionaryResult<IrregularPaymentDto>.Failure(errorCode, "Duplicate.")
            },
            _ => throw new ArgumentOutOfRangeException(nameof(dictionaryKind), dictionaryKind, "Unsupported dictionary kind.")
        };
        var controller = CreateController(service, actorUserId);

        var result = await RestoreRecentDictionaryRecord(controller, dictionaryKind, id);

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(conflict.Value);
        Assert.Equal(errorCode, problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(id, service.LastRestoreId);
    }

    [Fact]
    public async Task SupplierContactsAndStaffEndpoints_PassFiltersAndActorToService()
    {
        var actorId = Guid.NewGuid();
        var supplierId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            CreateSupplierContactResult = DictionaryResult<SupplierContactDto>.Success(new SupplierContactDto(contactId, supplierId, "Водоканал", "Петров", "Директор", "+7", "mail@example.com", "Работает", null, false)),
            CreateStaffDepartmentResult = DictionaryResult<StaffDepartmentDto>.Success(new StaffDepartmentDto(departmentId, "Бухгалтерия", false)),
            CreateStaffMemberResult = DictionaryResult<StaffMemberDto>.Success(new StaffMemberDto(staffId, "Петрова Ольга", departmentId, "Бухгалтерия", 40000, false))
        };
        var controller = CreateController(service, actorId);

        await controller.GetSupplierContacts(supplierId, "петр", 11, true, CancellationToken.None);
        var contactPageResult = await controller.GetSupplierContactsPage(supplierId, "петр", 20, 10, "status", "desc", true, CancellationToken.None);
        await controller.GetStaffDepartments(12, true, CancellationToken.None);
        var salaryFundResult = await controller.GetStaffDepartmentSalaryFund(CancellationToken.None);
        await controller.GetStaffMembers(departmentId, "ольга", 13, true, CancellationToken.None);
        var staffPageResult = await controller.GetStaffMembersPage(departmentId, "ольга", 25, 10, "rate", "desc", true, CancellationToken.None);
        var contactResult = await controller.CreateSupplierContact(new UpsertSupplierContactRequest(supplierId, "Петров", "Директор", "+7", "mail@example.com", "Работает", null), CancellationToken.None);
        var departmentResult = await controller.CreateStaffDepartment(new UpsertStaffDepartmentRequest("Бухгалтерия"), CancellationToken.None);
        var staffResult = await controller.CreateStaffMember(new UpsertStaffMemberRequest("Петрова Ольга", departmentId, 40000), CancellationToken.None);

        Assert.Equal((supplierId, "петр", 11, true), service.LastSupplierContactListRequest);
        Assert.Equal((supplierId, "петр", 20, 10, "status", "desc", true), service.LastSupplierContactPageRequest);
        var contactPageOk = Assert.IsType<OkObjectResult>(contactPageResult.Result);
        Assert.IsType<PagedResult<SupplierContactDto>>(contactPageOk.Value);
        Assert.Equal((12, true), service.LastStaffDepartmentListRequest);
        Assert.Equal(service.StaffDepartmentSalaryFund, Assert.IsType<OkObjectResult>(salaryFundResult.Result).Value);
        Assert.Equal((departmentId, "ольга", 13, true), service.LastStaffMemberListRequest);
        Assert.Equal((departmentId, "ольга", 25, 10, "rate", "desc", true), service.LastStaffMemberPageRequest);
        var staffPageOk = Assert.IsType<OkObjectResult>(staffPageResult.Result);
        Assert.IsType<PagedResult<StaffMemberDto>>(staffPageOk.Value);
        Assert.Equal(actorId, service.LastActorUserId);
        Assert.IsType<CreatedAtActionResult>(contactResult.Result);
        Assert.IsType<CreatedAtActionResult>(departmentResult.Result);
        Assert.IsType<CreatedAtActionResult>(staffResult.Result);
    }

    [Fact]
    public async Task CreateSupplierContact_ReturnsNotFoundForMissingSupplier()
    {
        var actorUserId = Guid.NewGuid();
        var supplierId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            CreateSupplierContactResult = DictionaryResult<SupplierContactDto>.Failure("supplier_not_found", "Поставщик не найден.")
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateSupplierContact(
            new UpsertSupplierContactRequest(supplierId, "Петров", "Директор", "+7", "mail@example.com", "Работает", null),
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("supplier_not_found", problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task UpdateSupplierContact_ReturnsOkAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var supplierId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            UpdateSupplierContactResult = DictionaryResult<SupplierContactDto>.Success(new SupplierContactDto(contactId, supplierId, "Водоканал", "Петров", "Менеджер", "+7", "mail@example.com", "Не работает", "Уволен", false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.UpdateSupplierContact(
            contactId,
            new UpsertSupplierContactRequest(supplierId, "Петров", "Менеджер", "+7", "mail@example.com", "Не работает", "Уволен"),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<SupplierContactDto>(ok.Value);
        Assert.Equal(contactId, dto.Id);
        Assert.Equal("Менеджер", dto.Position);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(contactId, service.LastSupplierContactId);
    }

    [Fact]
    public async Task ArchiveSupplierContact_ReturnsNoContentAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var supplierId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            ArchiveSupplierContactResult = DictionaryResult<SupplierContactDto>.Success(new SupplierContactDto(contactId, supplierId, "Водоканал", "Петров", "Директор", "+7", "mail@example.com", "Работает", null, true))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.ArchiveSupplierContact(contactId, new ArchiveDictionaryEntryRequest("Контакт больше не работает"), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(contactId, service.LastSupplierContactId);
        Assert.Equal("Контакт больше не работает", service.LastArchiveReason);
    }

    [Fact]
    public async Task RestoreSupplierContact_ReturnsOkActiveRecordAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var supplierId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            RestoreSupplierContactResult = DictionaryResult<SupplierContactDto>.Success(new SupplierContactDto(contactId, supplierId, "Водоканал", "Петров", "Директор", "+7", "mail@example.com", "Работает", null, false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.RestoreSupplierContact(contactId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<SupplierContactDto>(ok.Value);
        Assert.Equal(contactId, dto.Id);
        Assert.False(dto.IsArchived);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(contactId, service.LastRestoreId);
    }

    [Fact]
    public async Task UpdateStaffDepartment_ReturnsOkAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            UpdateStaffDepartmentResult = DictionaryResult<StaffDepartmentDto>.Success(new StaffDepartmentDto(departmentId, "Руководство", false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.UpdateStaffDepartment(departmentId, new UpsertStaffDepartmentRequest("Руководство"), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<StaffDepartmentDto>(ok.Value);
        Assert.Equal(departmentId, dto.Id);
        Assert.Equal("Руководство", dto.Name);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(departmentId, service.LastStaffDepartmentId);
    }

    [Fact]
    public async Task ArchiveStaffDepartment_ReturnsNoContentAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            ArchiveStaffDepartmentResult = DictionaryResult<StaffDepartmentDto>.Success(new StaffDepartmentDto(departmentId, "Бухгалтерия", true))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.ArchiveStaffDepartment(departmentId, new ArchiveDictionaryEntryRequest("Отдел больше не используется"), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(departmentId, service.LastStaffDepartmentId);
        Assert.Equal("Отдел больше не используется", service.LastArchiveReason);
    }

    [Fact]
    public async Task RestoreStaffDepartment_ReturnsOkActiveRecordAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            RestoreStaffDepartmentResult = DictionaryResult<StaffDepartmentDto>.Success(new StaffDepartmentDto(departmentId, "Бухгалтерия", false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.RestoreStaffDepartment(departmentId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<StaffDepartmentDto>(ok.Value);
        Assert.Equal(departmentId, dto.Id);
        Assert.False(dto.IsArchived);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(departmentId, service.LastRestoreId);
    }

    [Fact]
    public async Task CreateStaffMember_ReturnsNotFoundForMissingDepartment()
    {
        var actorUserId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            CreateStaffMemberResult = DictionaryResult<StaffMemberDto>.Failure("staff_department_not_found", "Отдел не найден.")
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.CreateStaffMember(new UpsertStaffMemberRequest("Петрова Ольга", departmentId, 40000), CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result.Result);
        var problem = Assert.IsType<ProblemDetails>(notFound.Value);
        Assert.Equal("staff_department_not_found", problem.Title);
        Assert.Equal(actorUserId, service.LastActorUserId);
    }

    [Fact]
    public async Task UpdateStaffMember_ReturnsOkAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            UpdateStaffMemberResult = DictionaryResult<StaffMemberDto>.Success(new StaffMemberDto(staffId, "Петрова Ольга", departmentId, "Бухгалтерия", 41000, false))
        };
        var controller = CreateController(service, actorUserId);

        var hiredOn = new DateOnly(2026, 2, 17);
        var dismissedOn = new DateOnly(2026, 8, 20);
        var result = await controller.UpdateStaffMember(staffId, new UpsertStaffMemberRequest("Петрова Ольга", departmentId, 41000, hiredOn, dismissedOn), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<StaffMemberDto>(ok.Value);
        Assert.Equal(staffId, dto.Id);
        Assert.Equal(41000, dto.Rate);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(staffId, service.LastStaffMemberId);
        Assert.Equal(hiredOn, service.LastStaffMemberRequest?.EmploymentStartDate);
        Assert.Equal(dismissedOn, service.LastStaffMemberRequest?.EmploymentEndDate);
    }

    [Fact]
    public async Task ArchiveStaffMember_ReturnsNoContentAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            ArchiveStaffMemberResult = DictionaryResult<StaffMemberDto>.Success(new StaffMemberDto(staffId, "Петрова Ольга", departmentId, "Бухгалтерия", 40000, true))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.ArchiveStaffMember(staffId, new ArchiveDictionaryEntryRequest("Сотрудник уволен"), CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(staffId, service.LastStaffMemberId);
        Assert.Equal("Сотрудник уволен", service.LastArchiveReason);
    }

    [Fact]
    public async Task RestoreStaffMember_ReturnsOkActiveRecordAndPassesActorUserId()
    {
        var actorUserId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var service = new FakeDictionaryService
        {
            RestoreStaffMemberResult = DictionaryResult<StaffMemberDto>.Success(new StaffMemberDto(staffId, "Петрова Ольга", departmentId, "Бухгалтерия", 40000, false))
        };
        var controller = CreateController(service, actorUserId);

        var result = await controller.RestoreStaffMember(staffId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<StaffMemberDto>(ok.Value);
        Assert.Equal(staffId, dto.Id);
        Assert.False(dto.IsArchived);
        Assert.Equal(actorUserId, service.LastActorUserId);
        Assert.Equal(staffId, service.LastRestoreId);
    }

    private static DictionariesController CreateController(FakeDictionaryService service, Guid? actorUserId = null, IGarageOnboardingService? onboardingService = null)
    {
        var controller = new DictionariesController(service, onboardingService);
        var claims = actorUserId is null ? [] : new[] { new Claim(ClaimTypes.NameIdentifier, actorUserId.Value.ToString()) };
        controller.ControllerContext.HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"))
        };
        return controller;
    }

    private sealed class FakeGarageOnboardingService : IGarageOnboardingService
    {
        public DictionaryResult<GarageDto> Result { get; init; } = DictionaryResult<GarageDto>.Failure("not_configured", "Not configured.");
        public CreateGarageWithAnnualPaymentsRequest? LastRequest { get; private set; }
        public UpdateGarageWithAnnualPaymentsRequest? LastUpdateRequest { get; private set; }
        public Guid? LastGarageId { get; private set; }
        public Guid? LastActorUserId { get; private set; }

        public Task<DictionaryResult<GarageDto>> CreateWithAnnualPaymentsAsync(
            CreateGarageWithAnnualPaymentsRequest request,
            Guid? actorUserId,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastActorUserId = actorUserId;
            return Task.FromResult(Result);
        }

        public Task<DictionaryResult<GarageDto>> UpdateWithAnnualPaymentsAsync(
            Guid garageId,
            UpdateGarageWithAnnualPaymentsRequest request,
            Guid? actorUserId,
            CancellationToken cancellationToken)
        {
            LastGarageId = garageId;
            LastUpdateRequest = request;
            LastActorUserId = actorUserId;
            return Task.FromResult(Result);
        }
    }

    private static FakeDictionaryService CreateCoreMutationSuccessService(string operation, Guid recordId)
    {
        var groupId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();
        return operation switch
        {
            "updateOwner" => new FakeDictionaryService
            {
                UpdateOwnerResult = DictionaryResult<OwnerDto>.Success(new OwnerDto(recordId, "Иванов", "Иван", null, "Иванов Иван", null, null, null, false))
            },
            "createSupplierGroup" or "updateSupplierGroup" or "archiveSupplierGroup" => new FakeDictionaryService
            {
                SupplierGroupMutationResult = DictionaryResult<SupplierGroupDto>.Success(new SupplierGroupDto(recordId, "Коммунальные услуги", false, false))
            },
            "createIncomeType" or "updateIncomeType" or "archiveIncomeType" => new FakeDictionaryService
            {
                IncomeTypeMutationResult = DictionaryResult<AccountingTypeDto>.Success(new AccountingTypeDto(recordId, "Членский взнос", "membership", false, false))
            },
            "createExpenseType" or "updateExpenseType" or "archiveExpenseType" => new FakeDictionaryService
            {
                ExpenseTypeMutationResult = DictionaryResult<AccountingTypeDto>.Success(new AccountingTypeDto(recordId, "Электроэнергия", "electricity", false, false))
            },
            "createTariff" or "updateTariff" or "archiveTariff" => new FakeDictionaryService
            {
                TariffMutationResult = DictionaryResult<TariffDto>.Success(new TariffDto(recordId, "Вода", "meter_water", 25m, new DateOnly(2026, 1, 1), null, false))
            },
            "createSupplierContact" => new FakeDictionaryService
            {
                CreateSupplierContactResult = DictionaryResult<SupplierContactDto>.Success(new SupplierContactDto(recordId, groupId, "Водоканал", "Петров", null, null, null, "Работает", null, false))
            },
            "createStaffDepartment" => new FakeDictionaryService
            {
                CreateStaffDepartmentResult = DictionaryResult<StaffDepartmentDto>.Success(new StaffDepartmentDto(recordId, "Бухгалтерия", false))
            },
            "createStaffMember" => new FakeDictionaryService
            {
                CreateStaffMemberResult = DictionaryResult<StaffMemberDto>.Success(new StaffMemberDto(recordId, "Петрова Ольга", departmentId, "Бухгалтерия", 40000m, false))
            },
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unsupported dictionary mutation.")
        };
    }

    private static async Task<IActionResult> InvokeCoreMutation(DictionariesController controller, string operation, Guid recordId)
    {
        return operation switch
        {
            "updateOwner" => (await controller.UpdateOwner(recordId, new UpsertOwnerRequest("Иванов", "Иван", null, null, null, null), CancellationToken.None)).Result!,
            "createSupplierGroup" => (await controller.CreateSupplierGroup(new UpsertSupplierGroupRequest("Коммунальные услуги"), CancellationToken.None)).Result!,
            "updateSupplierGroup" => (await controller.UpdateSupplierGroup(recordId, new UpsertSupplierGroupRequest("Коммунальные услуги"), CancellationToken.None)).Result!,
            "archiveSupplierGroup" => await controller.ArchiveSupplierGroup(recordId, new ArchiveDictionaryEntryRequest("Проверка архивирования"), CancellationToken.None),
            "createIncomeType" => (await controller.CreateIncomeType(new UpsertAccountingTypeRequest("Членский взнос", "membership"), CancellationToken.None)).Result!,
            "updateIncomeType" => (await controller.UpdateIncomeType(recordId, new UpsertAccountingTypeRequest("Членский взнос", "membership"), CancellationToken.None)).Result!,
            "archiveIncomeType" => await controller.ArchiveIncomeType(recordId, new ArchiveDictionaryEntryRequest("Проверка архивирования"), CancellationToken.None),
            "createExpenseType" => (await controller.CreateExpenseType(new UpsertAccountingTypeRequest("Электроэнергия", "electricity"), CancellationToken.None)).Result!,
            "updateExpenseType" => (await controller.UpdateExpenseType(recordId, new UpsertAccountingTypeRequest("Электроэнергия", "electricity"), CancellationToken.None)).Result!,
            "archiveExpenseType" => await controller.ArchiveExpenseType(recordId, new ArchiveDictionaryEntryRequest("Проверка архивирования"), CancellationToken.None),
            "createTariff" => (await controller.CreateTariff(new UpsertTariffRequest("Вода", "meter_water", 25m, new DateOnly(2026, 1, 1), null), CancellationToken.None)).Result!,
            "updateTariff" => (await controller.UpdateTariff(recordId, new UpsertTariffRequest("Вода", "meter_water", 25m, new DateOnly(2026, 1, 1), null), CancellationToken.None)).Result!,
            "archiveTariff" => await controller.ArchiveTariff(recordId, new ArchiveDictionaryEntryRequest("Проверка архивирования"), CancellationToken.None),
            "createSupplierContact" => (await controller.CreateSupplierContact(new UpsertSupplierContactRequest(recordId, "Петров", null, null, null, "Работает", null), CancellationToken.None)).Result!,
            "createStaffDepartment" => (await controller.CreateStaffDepartment(new UpsertStaffDepartmentRequest("Бухгалтерия"), CancellationToken.None)).Result!,
            "createStaffMember" => (await controller.CreateStaffMember(new UpsertStaffMemberRequest("Петрова Ольга", recordId, 40000m), CancellationToken.None)).Result!,
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unsupported dictionary mutation.")
        };
    }

    private static async Task<IActionResult> RestoreRecentDictionaryRecord(DictionariesController controller, string dictionaryKind, Guid id)
    {
        return dictionaryKind switch
        {
            "chargeService" => (await controller.RestoreChargeServiceSetting(id, CancellationToken.None)).Result!,
            "irregularPayment" => (await controller.RestoreIrregularPayment(id, CancellationToken.None)).Result!,
            _ => throw new ArgumentOutOfRangeException(nameof(dictionaryKind), dictionaryKind, "Unsupported dictionary kind.")
        };
    }

    private static FakeDictionaryService CreateRestoreService(string dictionaryKind, Guid id)
    {
        var groupId = Guid.NewGuid();
        return dictionaryKind switch
        {
            "garage" => new FakeDictionaryService
            {
                RestoreGarageResult = DictionaryResult<GarageDto>.Success(new GarageDto(id, "12", 1, 1, null, null, 0, null, null, null, false))
            },
            "supplierGroup" => new FakeDictionaryService
            {
                RestoreSupplierGroupResult = DictionaryResult<SupplierGroupDto>.Success(new SupplierGroupDto(id, "Коммунальные услуги", false, false))
            },
            "supplier" => new FakeDictionaryService
            {
                RestoreSupplierResult = DictionaryResult<SupplierDto>.Success(new SupplierDto(id, "Водоканал", groupId, "Коммунальные услуги", null, null, null, null, null, 0, null, false))
            },
            "incomeType" => new FakeDictionaryService
            {
                RestoreIncomeTypeResult = DictionaryResult<AccountingTypeDto>.Success(new AccountingTypeDto(id, "Членский взнос", null, false, false))
            },
            "expenseType" => new FakeDictionaryService
            {
                RestoreExpenseTypeResult = DictionaryResult<AccountingTypeDto>.Success(new AccountingTypeDto(id, "Электроэнергия", null, false, false))
            },
            "tariff" => new FakeDictionaryService
            {
                RestoreTariffResult = DictionaryResult<TariffDto>.Success(new TariffDto(id, "Электроэнергия", "meter_electricity", 3.5m, new DateOnly(2026, 1, 1), null, false))
            },
            _ => throw new ArgumentOutOfRangeException(nameof(dictionaryKind), dictionaryKind, "Unsupported dictionary kind.")
        };
    }

    private static FakeDictionaryService CreateRestoreFailureService(string dictionaryKind, string errorCode)
    {
        var errorMessage = "Архивная запись не найдена.";
        return dictionaryKind switch
        {
            "owner" => new FakeDictionaryService
            {
                RestoreOwnerResult = DictionaryResult<OwnerDto>.Failure(errorCode, errorMessage)
            },
            "garage" => new FakeDictionaryService
            {
                RestoreGarageResult = DictionaryResult<GarageDto>.Failure(errorCode, errorMessage)
            },
            "supplierGroup" => new FakeDictionaryService
            {
                RestoreSupplierGroupResult = DictionaryResult<SupplierGroupDto>.Failure(errorCode, errorMessage)
            },
            "supplier" => new FakeDictionaryService
            {
                RestoreSupplierResult = DictionaryResult<SupplierDto>.Failure(errorCode, errorMessage)
            },
            "incomeType" => new FakeDictionaryService
            {
                RestoreIncomeTypeResult = DictionaryResult<AccountingTypeDto>.Failure(errorCode, errorMessage)
            },
            "expenseType" => new FakeDictionaryService
            {
                RestoreExpenseTypeResult = DictionaryResult<AccountingTypeDto>.Failure(errorCode, errorMessage)
            },
            "tariff" => new FakeDictionaryService
            {
                RestoreTariffResult = DictionaryResult<TariffDto>.Failure(errorCode, errorMessage)
            },
            _ => throw new ArgumentOutOfRangeException(nameof(dictionaryKind), dictionaryKind, "Unsupported dictionary kind.")
        };
    }

    private static async Task<IActionResult> RestoreDictionaryRecord(DictionariesController controller, string dictionaryKind, Guid id)
    {
        return dictionaryKind switch
        {
            "owner" => (await controller.RestoreOwner(id, CancellationToken.None)).Result!,
            "garage" => (await controller.RestoreGarage(id, CancellationToken.None)).Result!,
            "supplierGroup" => (await controller.RestoreSupplierGroup(id, CancellationToken.None)).Result!,
            "supplier" => (await controller.RestoreSupplier(id, CancellationToken.None)).Result!,
            "incomeType" => (await controller.RestoreIncomeType(id, CancellationToken.None)).Result!,
            "expenseType" => (await controller.RestoreExpenseType(id, CancellationToken.None)).Result!,
            "tariff" => (await controller.RestoreTariff(id, CancellationToken.None)).Result!,
            _ => throw new ArgumentOutOfRangeException(nameof(dictionaryKind), dictionaryKind, "Unsupported dictionary kind.")
        };
    }

    private static void AssertDictionaryRecordIsActive(string dictionaryKind, object? value)
    {
        switch (dictionaryKind)
        {
            case "garage":
                Assert.False(Assert.IsType<GarageDto>(value).IsArchived);
                break;
            case "supplierGroup":
                Assert.False(Assert.IsType<SupplierGroupDto>(value).IsArchived);
                break;
            case "supplier":
                Assert.False(Assert.IsType<SupplierDto>(value).IsArchived);
                break;
            case "incomeType":
            case "expenseType":
                Assert.False(Assert.IsType<AccountingTypeDto>(value).IsArchived);
                break;
            case "tariff":
                Assert.False(Assert.IsType<TariffDto>(value).IsArchived);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(dictionaryKind), dictionaryKind, "Unsupported dictionary kind.");
        }
    }

    private sealed class FakeDictionaryService : IDictionaryService
    {
        public Guid? LastActorUserId { get; private set; }
        public Guid? LastRestoreId { get; private set; }
        public (string? Search, int? Limit, bool IncludeArchived) LastOwnerListRequest { get; private set; }
        public (string? Search, int? Limit, bool IncludeArchived) LastGarageListRequest { get; private set; }
        public (string? Search, int? Offset, int? Limit, string? SortBy, string? SortDirection, bool IncludeArchived, bool DebtorsOnly) LastGaragePageRequest { get; private set; }
        public (string? Number, int? PeopleCountMin, int? PeopleCountMax, int? FloorCountMin, int? FloorCountMax) LastGarageColumnFilters { get; private set; }
        public (string? Search, int? Limit, bool IncludeArchived) LastSupplierGroupListRequest { get; private set; }
        public (Guid? GroupId, string? Search, int? Limit, bool IncludeArchived) LastSupplierListRequest { get; private set; }
        public (Guid? GroupId, string? Search, int? Offset, int? Limit, string? SortBy, string? SortDirection, bool IncludeArchived) LastSupplierPageRequest { get; private set; }
        public (Guid? SupplierId, string? Search, int? Limit, bool IncludeArchived) LastSupplierContactListRequest { get; private set; }
        public (Guid? SupplierId, string? Search, int? Offset, int? Limit, string? SortBy, string? SortDirection, bool IncludeArchived) LastSupplierContactPageRequest { get; private set; }
        public (int? Limit, bool IncludeArchived) LastStaffDepartmentListRequest { get; private set; }
        public IReadOnlyList<StaffDepartmentSalaryFundDto> StaffDepartmentSalaryFund { get; init; } =
            [new(Guid.Parse("10000000-0000-4000-8000-000000000001"), "Бухгалтерия", 2, 1500m)];
        public (Guid? DepartmentId, string? Search, int? Limit, bool IncludeArchived) LastStaffMemberListRequest { get; private set; }
        public (Guid? DepartmentId, string? Search, int? Offset, int? Limit, string? SortBy, string? SortDirection, bool IncludeArchived) LastStaffMemberPageRequest { get; private set; }
        public (string? Search, int? Limit, bool IncludeArchived) LastIncomeTypeListRequest { get; private set; }
        public (string? Search, int? Limit, bool IncludeArchived) LastExpenseTypeListRequest { get; private set; }
        public (string? Search, int? Limit, bool IncludeArchived) LastTariffListRequest { get; private set; }
        public (string? Search, int? Offset, int? Limit, bool IncludeArchived) LastTariffPageRequest { get; private set; }
        public (string? Search, int? Limit, bool IncludeArchived, bool? IsRegular, bool? IsMetered) LastChargeServiceListRequest { get; private set; }
        public (string? Search, int? Limit, bool IncludeArchived) LastIrregularPaymentListRequest { get; private set; }
        public (string? Search, int? Limit, bool IncludeArchived) LastFeeCampaignListRequest { get; private set; }
        public string? LastArchiveReason { get; private set; }
        public string? LastFeeCampaignClosureComment { get; private set; }
        public Guid? LastGarageId { get; private set; }
        public Guid? LastSupplierId { get; private set; }
        public Guid? LastChargeServiceSettingId { get; private set; }
        public UpdateChargeServiceWithTariffRequest? LastUpdateChargeServiceWithTariffRequest { get; private set; }
        public Guid? LastIrregularPaymentId { get; private set; }
        public Guid? LastFeeCampaignId { get; private set; }
        public Guid? LastSupplierContactId { get; private set; }
        public Guid? LastStaffDepartmentId { get; private set; }
        public Guid? LastStaffMemberId { get; private set; }
        public UpsertStaffMemberRequest? LastStaffMemberRequest { get; private set; }
        public DictionaryResult<OwnerDto> CreateOwnerResult { get; init; } = DictionaryResult<OwnerDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<OwnerDto> UpdateOwnerResult { get; init; } = DictionaryResult<OwnerDto>.Failure("owner_not_found", "Not found.");
        public DictionaryResult<OwnerDto> ArchiveOwnerResult { get; init; } = DictionaryResult<OwnerDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<OwnerDto> RestoreOwnerResult { get; init; } = DictionaryResult<OwnerDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<GarageDto> CreateGarageResult { get; init; } = DictionaryResult<GarageDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<GarageDto> UpdateGarageResult { get; init; } = DictionaryResult<GarageDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<GarageDto> ArchiveGarageResult { get; init; } = DictionaryResult<GarageDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<GarageDto> RestoreGarageResult { get; init; } = DictionaryResult<GarageDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<OpeningBalanceAdjustmentDto> GarageOpeningBalanceAdjustmentResult { get; init; } = DictionaryResult<OpeningBalanceAdjustmentDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<SupplierGroupDto> SupplierGroupMutationResult { get; init; } = DictionaryResult<SupplierGroupDto>.Failure("supplier_group_not_found", "Not found.");
        public DictionaryResult<SupplierGroupDto> RestoreSupplierGroupResult { get; init; } = DictionaryResult<SupplierGroupDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<SupplierDto> CreateSupplierResult { get; init; } = DictionaryResult<SupplierDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<SupplierDto> UpdateSupplierResult { get; init; } = DictionaryResult<SupplierDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<SupplierDto> ArchiveSupplierResult { get; init; } = DictionaryResult<SupplierDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<SupplierDto> RestoreSupplierResult { get; init; } = DictionaryResult<SupplierDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<OpeningBalanceAdjustmentDto> SupplierOpeningBalanceAdjustmentResult { get; init; } = DictionaryResult<OpeningBalanceAdjustmentDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<SupplierContactDto> CreateSupplierContactResult { get; init; } = DictionaryResult<SupplierContactDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<SupplierContactDto> UpdateSupplierContactResult { get; init; } = DictionaryResult<SupplierContactDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<SupplierContactDto> ArchiveSupplierContactResult { get; init; } = DictionaryResult<SupplierContactDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<SupplierContactDto> RestoreSupplierContactResult { get; init; } = DictionaryResult<SupplierContactDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<StaffDepartmentDto> CreateStaffDepartmentResult { get; init; } = DictionaryResult<StaffDepartmentDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<StaffDepartmentDto> UpdateStaffDepartmentResult { get; init; } = DictionaryResult<StaffDepartmentDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<StaffDepartmentDto> ArchiveStaffDepartmentResult { get; init; } = DictionaryResult<StaffDepartmentDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<StaffDepartmentDto> RestoreStaffDepartmentResult { get; init; } = DictionaryResult<StaffDepartmentDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<StaffMemberDto> CreateStaffMemberResult { get; init; } = DictionaryResult<StaffMemberDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<StaffMemberDto> UpdateStaffMemberResult { get; init; } = DictionaryResult<StaffMemberDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<StaffMemberDto> ArchiveStaffMemberResult { get; init; } = DictionaryResult<StaffMemberDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<StaffMemberDto> RestoreStaffMemberResult { get; init; } = DictionaryResult<StaffMemberDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<AccountingTypeDto> IncomeTypeMutationResult { get; init; } = DictionaryResult<AccountingTypeDto>.Failure("income_type_not_found", "Not found.");
        public DictionaryResult<AccountingTypeDto> ExpenseTypeMutationResult { get; init; } = DictionaryResult<AccountingTypeDto>.Failure("expense_type_not_found", "Not found.");
        public DictionaryResult<AccountingTypeDto> ArchiveIncomeTypeResult { get; init; } = DictionaryResult<AccountingTypeDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<AccountingTypeDto> RestoreIncomeTypeResult { get; init; } = DictionaryResult<AccountingTypeDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<AccountingTypeDto> RestoreExpenseTypeResult { get; init; } = DictionaryResult<AccountingTypeDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<MeasurementUnitDto> MeasurementUnitMutationResult { get; init; } = DictionaryResult<MeasurementUnitDto>.Success(new MeasurementUnitDto(Guid.NewGuid(), "ед.", false));
        public DictionaryResult<TariffDto> CreateTariffResult { get; init; } = DictionaryResult<TariffDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<TariffDto> UpdateTariffResult { get; init; } = DictionaryResult<TariffDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<TariffDto> RestoreTariffResult { get; init; } = DictionaryResult<TariffDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<TariffDto> TariffMutationResult { get; init; } = DictionaryResult<TariffDto>.Failure("tariff_not_found", "Not found.");
        public DictionaryResult<CreatedChargeServiceWithTariffDto> CreateChargeServiceWithTariffResult { get; init; } = DictionaryResult<CreatedChargeServiceWithTariffDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<UpdatedChargeServiceWithTariffDto> UpdateChargeServiceWithTariffResult { get; init; } = DictionaryResult<UpdatedChargeServiceWithTariffDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<IReadOnlyList<ChargeServiceTariffPeriodDto>> ChargeServiceTariffScheduleResult { get; init; } = DictionaryResult<IReadOnlyList<ChargeServiceTariffPeriodDto>>.Failure("not_configured", "Not configured.");
        public DictionaryResult<UpdatedChargeServiceTariffScheduleDto> UpdateChargeServiceTariffScheduleResult { get; init; } = DictionaryResult<UpdatedChargeServiceTariffScheduleDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<ChargeServiceSettingDto> CreateChargeServiceSettingResult { get; init; } = DictionaryResult<ChargeServiceSettingDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<ChargeServiceSettingDto> UpdateChargeServiceSettingResult { get; init; } = DictionaryResult<ChargeServiceSettingDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<ChargeServiceSettingDto> ArchiveChargeServiceSettingResult { get; init; } = DictionaryResult<ChargeServiceSettingDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<ChargeServiceSettingDto> RestoreChargeServiceSettingResult { get; init; } = DictionaryResult<ChargeServiceSettingDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<IrregularPaymentDto> CreateIrregularPaymentResult { get; init; } = DictionaryResult<IrregularPaymentDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<IrregularPaymentDto> UpdateIrregularPaymentResult { get; init; } = DictionaryResult<IrregularPaymentDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<IrregularPaymentDto> SetIrregularPaymentStatusResult { get; init; } = DictionaryResult<IrregularPaymentDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<IrregularPaymentDto> ArchiveIrregularPaymentResult { get; init; } = DictionaryResult<IrregularPaymentDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<IrregularPaymentDto> RestoreIrregularPaymentResult { get; init; } = DictionaryResult<IrregularPaymentDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<FeeCampaignDto> CreateFeeCampaignResult { get; init; } = DictionaryResult<FeeCampaignDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<FeeCampaignDto> UpdateFeeCampaignResult { get; init; } = DictionaryResult<FeeCampaignDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<FeeCampaignDto> CloseFeeCampaignResult { get; init; } = DictionaryResult<FeeCampaignDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<FeeCampaignDto> ArchiveFeeCampaignResult { get; init; } = DictionaryResult<FeeCampaignDto>.Failure("not_configured", "Not configured.");
        public DictionaryResult<FeeCampaignDto> RestoreFeeCampaignResult { get; init; } = DictionaryResult<FeeCampaignDto>.Failure("not_configured", "Not configured.");

        public Task<IReadOnlyList<OwnerDto>> GetOwnersAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
        {
            LastOwnerListRequest = (search, limit, includeArchived);
            return Task.FromResult<IReadOnlyList<OwnerDto>>([]);
        }

        public Task<PagedResult<OwnerDto>> GetOwnersPageAsync(string? search, int? offset, int? limit, CancellationToken cancellationToken, bool includeArchived = false)
        {
            return Task.FromResult(new PagedResult<OwnerDto>([], 0, offset ?? 0, limit ?? 100));
        }

        public Task<DictionaryResult<OwnerDto>> CreateOwnerAsync(UpsertOwnerRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(CreateOwnerResult);
        }

        public Task<DictionaryResult<OwnerDto>> UpdateOwnerAsync(Guid id, UpsertOwnerRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(UpdateOwnerResult);
        }

        public Task<DictionaryResult<OwnerDto>> ArchiveOwnerAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastArchiveReason = reason;
            return Task.FromResult(ArchiveOwnerResult);
        }

        public Task<DictionaryResult<OwnerDto>> RestoreOwnerAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastRestoreId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(RestoreOwnerResult);
        }

        public Task<IReadOnlyList<GarageDto>> GetGaragesAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
        {
            LastGarageListRequest = (search, limit, includeArchived);
            return Task.FromResult<IReadOnlyList<GarageDto>>([]);
        }

        public Task<PagedResult<GarageDto>> GetGaragesPageAsync(string? search, int? offset, int? limit, string? sortBy, string? sortDirection, CancellationToken cancellationToken, bool includeArchived = false, bool debtorsOnly = false, string? number = null, int? peopleCountMin = null, int? peopleCountMax = null, int? floorCountMin = null, int? floorCountMax = null)
        {
            LastGaragePageRequest = (search, offset, limit, sortBy, sortDirection, includeArchived, debtorsOnly);
            LastGarageColumnFilters = (number, peopleCountMin, peopleCountMax, floorCountMin, floorCountMax);
            return Task.FromResult(new PagedResult<GarageDto>([], 0, offset ?? 0, limit ?? 100));
        }

        public Task<DictionaryResult<GarageDto>> CreateGarageAsync(UpsertGarageRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(CreateGarageResult);
        }

        public DictionaryResult<IReadOnlyList<GarageMeterStartValueDto>> GarageMeterStartValuesResult { get; init; } =
            DictionaryResult<IReadOnlyList<GarageMeterStartValueDto>>.Failure("not_configured", "Not configured.");

        public Guid? LastMeterStartValuesGarageId { get; private set; }

        public IReadOnlyList<GarageMeterStartValueDto> NewGarageStartServices { get; init; } = [];

        public Task<IReadOnlyList<GarageMeterStartValueDto>> GetMeterStartServicesForNewGarageAsync(CancellationToken cancellationToken) =>
            Task.FromResult(NewGarageStartServices);

        public Task<DictionaryResult<IReadOnlyList<GarageMeterStartValueDto>>> GetGarageMeterStartValuesAsync(Guid id, CancellationToken cancellationToken)
        {
            LastMeterStartValuesGarageId = id;
            return Task.FromResult(GarageMeterStartValuesResult);
        }

        public Task<DictionaryResult<GarageDto>> UpdateGarageAsync(Guid id, UpsertGarageRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastGarageId = id;
            return Task.FromResult(UpdateGarageResult);
        }

        public Task<DictionaryResult<GarageDto>> ArchiveGarageAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastGarageId = id;
            LastArchiveReason = reason;
            return Task.FromResult(ArchiveGarageResult);
        }

        public Task<DictionaryResult<GarageDto>> RestoreGarageAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastRestoreId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(RestoreGarageResult);
        }

        public Task<DictionaryResult<OpeningBalanceAdjustmentDto>> AdjustGarageOpeningBalanceAsync(Guid id, CreateOpeningBalanceAdjustmentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(GarageOpeningBalanceAdjustmentResult);
        }

        public Task<IReadOnlyList<OpeningBalanceAdjustmentDto>> GetGarageOpeningBalanceAdjustmentsAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<OpeningBalanceAdjustmentDto>>([]);

        public Task<IReadOnlyList<SupplierGroupDto>> GetSupplierGroupsAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
        {
            LastSupplierGroupListRequest = (search, limit, includeArchived);
            return Task.FromResult<IReadOnlyList<SupplierGroupDto>>([]);
        }

        public Task<PagedResult<SupplierGroupDto>> GetSupplierGroupsPageAsync(string? search, int? offset, int? limit, CancellationToken cancellationToken, bool includeArchived = false)
        {
            return Task.FromResult(new PagedResult<SupplierGroupDto>([], 0, offset ?? 0, limit ?? 100));
        }

        public Task<DictionaryResult<SupplierGroupDto>> CreateSupplierGroupAsync(UpsertSupplierGroupRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(SupplierGroupMutationResult);
        }

        public Task<DictionaryResult<SupplierGroupDto>> UpdateSupplierGroupAsync(Guid id, UpsertSupplierGroupRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(SupplierGroupMutationResult);
        }

        public Task<DictionaryResult<SupplierGroupDto>> ArchiveSupplierGroupAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastArchiveReason = reason;
            return Task.FromResult(SupplierGroupMutationResult);
        }

        public Task<DictionaryResult<SupplierGroupDto>> RestoreSupplierGroupAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastRestoreId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(RestoreSupplierGroupResult);
        }

        public Task<IReadOnlyList<SupplierDto>> GetSuppliersAsync(Guid? groupId, string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
        {
            LastSupplierListRequest = (groupId, search, limit, includeArchived);
            return Task.FromResult<IReadOnlyList<SupplierDto>>([]);
        }

        public Task<PagedResult<SupplierDto>> GetSuppliersPageAsync(Guid? groupId, string? search, int? offset, int? limit, string? sortBy, string? sortDirection, CancellationToken cancellationToken, bool includeArchived = false)
        {
            LastSupplierPageRequest = (groupId, search, offset, limit, sortBy, sortDirection, includeArchived);
            return Task.FromResult(new PagedResult<SupplierDto>([], 0, offset ?? 0, limit ?? 100));
        }

        public Task<DictionaryResult<IReadOnlyList<SupplierServiceAssignmentDto>>> GetSupplierServicesAsync(Guid supplierId, CancellationToken cancellationToken) =>
            Task.FromResult(DictionaryResult<IReadOnlyList<SupplierServiceAssignmentDto>>.Success([]));

        public Task<DictionaryResult<SupplierDto>> CreateSupplierAsync(UpsertSupplierRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(CreateSupplierResult);
        }

        public Task<DictionaryResult<SupplierDto>> UpdateSupplierAsync(Guid id, UpsertSupplierRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastSupplierId = id;
            return Task.FromResult(UpdateSupplierResult);
        }

        public Task<DictionaryResult<SupplierDto>> ArchiveSupplierAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastSupplierId = id;
            LastArchiveReason = reason;
            return Task.FromResult(ArchiveSupplierResult);
        }

        public Task<DictionaryResult<SupplierDto>> RestoreSupplierAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastRestoreId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(RestoreSupplierResult);
        }

        public Task<DictionaryResult<OpeningBalanceAdjustmentDto>> AdjustSupplierOpeningBalanceAsync(Guid id, CreateOpeningBalanceAdjustmentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(SupplierOpeningBalanceAdjustmentResult);
        }

        public Task<IReadOnlyList<OpeningBalanceAdjustmentDto>> GetSupplierOpeningBalanceAdjustmentsAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<OpeningBalanceAdjustmentDto>>([]);

        public Task<IReadOnlyList<SupplierContactDto>> GetSupplierContactsAsync(Guid? supplierId, string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
        {
            LastSupplierContactListRequest = (supplierId, search, limit, includeArchived);
            return Task.FromResult<IReadOnlyList<SupplierContactDto>>([]);
        }

        public Task<PagedResult<SupplierContactDto>> GetSupplierContactsPageAsync(Guid? supplierId, string? search, int? offset, int? limit, string? sortBy, string? sortDirection, CancellationToken cancellationToken, bool includeArchived = false)
        {
            LastSupplierContactPageRequest = (supplierId, search, offset, limit, sortBy, sortDirection, includeArchived);
            return Task.FromResult(new PagedResult<SupplierContactDto>([], 0, offset ?? 0, limit ?? 100));
        }

        public Task<DictionaryResult<SupplierContactDto>> CreateSupplierContactAsync(UpsertSupplierContactRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(CreateSupplierContactResult);
        }

        public Task<DictionaryResult<SupplierContactDto>> UpdateSupplierContactAsync(Guid id, UpsertSupplierContactRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastSupplierContactId = id;
            return Task.FromResult(UpdateSupplierContactResult);
        }

        public Task<DictionaryResult<SupplierContactDto>> ArchiveSupplierContactAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastSupplierContactId = id;
            LastArchiveReason = reason;
            return Task.FromResult(ArchiveSupplierContactResult);
        }

        public Task<DictionaryResult<SupplierContactDto>> RestoreSupplierContactAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastRestoreId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(RestoreSupplierContactResult);
        }

        public Task<IReadOnlyList<StaffDepartmentDto>> GetStaffDepartmentsAsync(CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
        {
            LastStaffDepartmentListRequest = (limit, includeArchived);
            return Task.FromResult<IReadOnlyList<StaffDepartmentDto>>([]);
        }

        public Task<IReadOnlyList<StaffDepartmentSalaryFundDto>> GetStaffDepartmentSalaryFundAsync(CancellationToken cancellationToken) =>
            Task.FromResult(StaffDepartmentSalaryFund);

        public Task<DictionaryResult<StaffDepartmentDto>> CreateStaffDepartmentAsync(UpsertStaffDepartmentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(CreateStaffDepartmentResult);
        }

        public Task<DictionaryResult<StaffDepartmentDto>> UpdateStaffDepartmentAsync(Guid id, UpsertStaffDepartmentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastStaffDepartmentId = id;
            return Task.FromResult(UpdateStaffDepartmentResult);
        }

        public Task<DictionaryResult<StaffDepartmentDto>> ArchiveStaffDepartmentAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastStaffDepartmentId = id;
            LastArchiveReason = reason;
            return Task.FromResult(ArchiveStaffDepartmentResult);
        }

        public Task<DictionaryResult<StaffDepartmentDto>> RestoreStaffDepartmentAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastRestoreId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(RestoreStaffDepartmentResult);
        }

        public Task<IReadOnlyList<StaffMemberDto>> GetStaffMembersAsync(Guid? departmentId, string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
        {
            LastStaffMemberListRequest = (departmentId, search, limit, includeArchived);
            return Task.FromResult<IReadOnlyList<StaffMemberDto>>([]);
        }

        public Task<PagedResult<StaffMemberDto>> GetStaffMembersPageAsync(Guid? departmentId, string? search, int? offset, int? limit, string? sortBy, string? sortDirection, CancellationToken cancellationToken, bool includeArchived = false)
        {
            LastStaffMemberPageRequest = (departmentId, search, offset, limit, sortBy, sortDirection, includeArchived);
            return Task.FromResult(new PagedResult<StaffMemberDto>([], 0, offset ?? 0, limit ?? 25));
        }

        public Task<DictionaryResult<StaffMemberDto>> CreateStaffMemberAsync(UpsertStaffMemberRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastStaffMemberRequest = request;
            return Task.FromResult(CreateStaffMemberResult);
        }

        public Task<DictionaryResult<StaffMemberDto>> UpdateStaffMemberAsync(Guid id, UpsertStaffMemberRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastStaffMemberId = id;
            LastStaffMemberRequest = request;
            return Task.FromResult(UpdateStaffMemberResult);
        }

        public Task<DictionaryResult<StaffMemberDto>> ArchiveStaffMemberAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastStaffMemberId = id;
            LastArchiveReason = reason;
            return Task.FromResult(ArchiveStaffMemberResult);
        }

        public Task<DictionaryResult<StaffMemberDto>> RestoreStaffMemberAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastRestoreId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(RestoreStaffMemberResult);
        }

        public Task<IReadOnlyList<AccountingTypeDto>> GetIncomeTypesAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
        {
            LastIncomeTypeListRequest = (search, limit, includeArchived);
            return Task.FromResult<IReadOnlyList<AccountingTypeDto>>([]);
        }

        public Task<PagedResult<AccountingTypeDto>> GetIncomeTypesPageAsync(string? search, int? offset, int? limit, CancellationToken cancellationToken, bool includeArchived = false)
        {
            return Task.FromResult(new PagedResult<AccountingTypeDto>([], 0, offset ?? 0, limit ?? 100));
        }

        public Task<DictionaryResult<AccountingTypeDto>> CreateIncomeTypeAsync(UpsertAccountingTypeRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(IncomeTypeMutationResult);
        }

        public Task<DictionaryResult<AccountingTypeDto>> UpdateIncomeTypeAsync(Guid id, UpsertAccountingTypeRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(IncomeTypeMutationResult);
        }

        public Task<DictionaryResult<AccountingTypeDto>> ArchiveIncomeTypeAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastArchiveReason = reason;
            return Task.FromResult(IncomeTypeMutationResult.Succeeded ? IncomeTypeMutationResult : ArchiveIncomeTypeResult);
        }

        public Task<DictionaryResult<AccountingTypeDto>> RestoreIncomeTypeAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastRestoreId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(RestoreIncomeTypeResult);
        }

        public Task<IReadOnlyList<AccountingTypeDto>> GetExpenseTypesAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
        {
            LastExpenseTypeListRequest = (search, limit, includeArchived);
            return Task.FromResult<IReadOnlyList<AccountingTypeDto>>([]);
        }

        public Task<PagedResult<AccountingTypeDto>> GetExpenseTypesPageAsync(string? search, int? offset, int? limit, CancellationToken cancellationToken, bool includeArchived = false)
        {
            return Task.FromResult(new PagedResult<AccountingTypeDto>([], 0, offset ?? 0, limit ?? 100));
        }

        public Task<DictionaryResult<AccountingTypeDto>> CreateExpenseTypeAsync(UpsertAccountingTypeRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(ExpenseTypeMutationResult);
        }

        public Task<DictionaryResult<AccountingTypeDto>> UpdateExpenseTypeAsync(Guid id, UpsertAccountingTypeRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(ExpenseTypeMutationResult);
        }

        public Task<DictionaryResult<AccountingTypeDto>> ArchiveExpenseTypeAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastArchiveReason = reason;
            return Task.FromResult(ExpenseTypeMutationResult);
        }

        public Task<DictionaryResult<AccountingTypeDto>> RestoreExpenseTypeAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastRestoreId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(RestoreExpenseTypeResult);
        }

        public Task<IReadOnlyList<MeasurementUnitDto>> GetMeasurementUnitsAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false) =>
            Task.FromResult<IReadOnlyList<MeasurementUnitDto>>([]);

        public Task<PagedResult<MeasurementUnitDto>> GetMeasurementUnitsPageAsync(string? search, int? offset, int? limit, CancellationToken cancellationToken, bool includeArchived = false) =>
            Task.FromResult(new PagedResult<MeasurementUnitDto>([], 0, offset ?? 0, limit ?? 100));

        public Task<DictionaryResult<MeasurementUnitDto>> CreateMeasurementUnitAsync(UpsertMeasurementUnitRequest request, Guid? actorUserId, CancellationToken cancellationToken) =>
            TrackMeasurementUnitMutation(actorUserId);

        public Task<DictionaryResult<MeasurementUnitDto>> UpdateMeasurementUnitAsync(Guid id, UpsertMeasurementUnitRequest request, Guid? actorUserId, CancellationToken cancellationToken) =>
            TrackMeasurementUnitMutation(actorUserId);

        public Task<DictionaryResult<MeasurementUnitDto>> ArchiveMeasurementUnitAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken) =>
            TrackMeasurementUnitMutation(actorUserId, reason);

        public Task<DictionaryResult<MeasurementUnitDto>> RestoreMeasurementUnitAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken) =>
            TrackMeasurementUnitMutation(actorUserId);

        private Task<DictionaryResult<MeasurementUnitDto>> TrackMeasurementUnitMutation(Guid? actorUserId, string? reason = null)
        {
            LastActorUserId = actorUserId;
            LastArchiveReason = reason;
            return Task.FromResult(MeasurementUnitMutationResult);
        }

        public Task<IReadOnlyList<TariffDto>> GetTariffsAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
        {
            LastTariffListRequest = (search, limit, includeArchived);
            return Task.FromResult<IReadOnlyList<TariffDto>>([]);
        }

        public Task<PagedResult<TariffDto>> GetTariffsPageAsync(string? search, int? offset, int? limit, CancellationToken cancellationToken, bool includeArchived = false)
        {
            LastTariffPageRequest = (search, offset, limit, includeArchived);
            return Task.FromResult(new PagedResult<TariffDto>([], 0, offset ?? 0, limit ?? 100));
        }

        public Task<DictionaryResult<TariffDto>> CreateTariffAsync(UpsertTariffRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(TariffMutationResult.Succeeded ? TariffMutationResult : CreateTariffResult);
        }

        public Task<DictionaryResult<TariffDto>> UpdateTariffAsync(Guid id, UpsertTariffRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(TariffMutationResult.Succeeded ? TariffMutationResult : UpdateTariffResult);
        }

        public Task<DictionaryResult<TariffDto>> ArchiveTariffAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastArchiveReason = reason;
            return Task.FromResult(TariffMutationResult);
        }

        public Task<DictionaryResult<TariffDto>> RestoreTariffAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastRestoreId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(RestoreTariffResult);
        }

        public Task<IReadOnlyList<ChargeServiceSettingDto>> GetChargeServiceSettingsAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false, bool? isRegular = null, bool? isMetered = null)
        {
            LastChargeServiceListRequest = (search, limit, includeArchived, isRegular, isMetered);
            return Task.FromResult<IReadOnlyList<ChargeServiceSettingDto>>([]);
        }

        public Task<DictionaryResult<ChargeServiceSettingDto>> CreateChargeServiceSettingAsync(UpsertChargeServiceSettingRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(CreateChargeServiceSettingResult);
        }

        public Task<DictionaryResult<CreatedChargeServiceWithTariffDto>> CreateChargeServiceWithTariffAsync(CreateChargeServiceWithTariffRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(CreateChargeServiceWithTariffResult);
        }

        public Task<DictionaryResult<ChargeServiceSettingDto>> UpdateChargeServiceSettingAsync(Guid id, UpsertChargeServiceSettingRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastChargeServiceSettingId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(UpdateChargeServiceSettingResult);
        }

        public Task<DictionaryResult<UpdatedChargeServiceWithTariffDto>> UpdateChargeServiceWithTariffAsync(Guid id, UpdateChargeServiceWithTariffRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastChargeServiceSettingId = id;
            LastActorUserId = actorUserId;
            LastUpdateChargeServiceWithTariffRequest = request;
            return Task.FromResult(UpdateChargeServiceWithTariffResult);
        }

        public Task<DictionaryResult<IReadOnlyList<ChargeServiceTariffPeriodDto>>> GetChargeServiceTariffScheduleAsync(Guid id, CancellationToken cancellationToken)
        {
            LastChargeServiceSettingId = id;
            return Task.FromResult(ChargeServiceTariffScheduleResult);
        }

        public Task<DictionaryResult<UpdatedChargeServiceTariffScheduleDto>> UpdateChargeServiceTariffScheduleAsync(Guid id, UpsertChargeServiceTariffScheduleRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastChargeServiceSettingId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(UpdateChargeServiceTariffScheduleResult);
        }

        public Task<DictionaryResult<ChargeServiceSettingDto>> ArchiveChargeServiceSettingAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastArchiveReason = reason;
            return Task.FromResult(ArchiveChargeServiceSettingResult);
        }

        public Task<DictionaryResult<ChargeServiceSettingDto>> RestoreChargeServiceSettingAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastRestoreId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(RestoreChargeServiceSettingResult);
        }

        public Task<IReadOnlyList<IrregularPaymentDto>> GetIrregularPaymentsAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
        {
            LastIrregularPaymentListRequest = (search, limit, includeArchived);
            return Task.FromResult<IReadOnlyList<IrregularPaymentDto>>([]);
        }

        public Task<DictionaryResult<IrregularPaymentDto>> CreateIrregularPaymentAsync(UpsertIrregularPaymentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(CreateIrregularPaymentResult);
        }

        public Task<DictionaryResult<IrregularPaymentDto>> UpdateIrregularPaymentAsync(Guid id, UpsertIrregularPaymentRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastIrregularPaymentId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(UpdateIrregularPaymentResult);
        }

        public Task<DictionaryResult<IrregularPaymentDto>> SetIrregularPaymentStatusAsync(Guid id, UpdateIrregularPaymentStatusRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastIrregularPaymentId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(SetIrregularPaymentStatusResult);
        }

        public Task<DictionaryResult<IrregularPaymentDto>> ArchiveIrregularPaymentAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            LastArchiveReason = reason;
            return Task.FromResult(ArchiveIrregularPaymentResult);
        }

        public Task<DictionaryResult<IrregularPaymentDto>> RestoreIrregularPaymentAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastRestoreId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(RestoreIrregularPaymentResult);
        }

        public Task<IReadOnlyList<FeeCampaignDto>> GetFeeCampaignsAsync(string? search, CancellationToken cancellationToken, int? limit = null, bool includeArchived = false)
        {
            LastFeeCampaignListRequest = (search, limit, includeArchived);
            return Task.FromResult<IReadOnlyList<FeeCampaignDto>>([]);
        }

        public Task<DictionaryResult<FeeCampaignDto>> CreateFeeCampaignAsync(UpsertFeeCampaignRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastActorUserId = actorUserId;
            return Task.FromResult(CreateFeeCampaignResult);
        }

        public Task<DictionaryResult<FeeCampaignDto>> UpdateFeeCampaignAsync(Guid id, UpsertFeeCampaignRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastFeeCampaignId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(UpdateFeeCampaignResult);
        }

        public Task<DictionaryResult<FeeCampaignDto>> CloseFeeCampaignAsync(Guid id, CloseFeeCampaignRequest request, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastFeeCampaignId = id;
            LastActorUserId = actorUserId;
            LastFeeCampaignClosureComment = request.Comment;
            return Task.FromResult(CloseFeeCampaignResult);
        }

        public Task<DictionaryResult<FeeCampaignDto>> ArchiveFeeCampaignAsync(Guid id, string reason, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastFeeCampaignId = id;
            LastActorUserId = actorUserId;
            LastArchiveReason = reason;
            return Task.FromResult(ArchiveFeeCampaignResult);
        }

        public Task<DictionaryResult<FeeCampaignDto>> RestoreFeeCampaignAsync(Guid id, Guid? actorUserId, CancellationToken cancellationToken)
        {
            LastRestoreId = id;
            LastActorUserId = actorUserId;
            return Task.FromResult(RestoreFeeCampaignResult);
        }
    }
}
