using System.Security.Claims;
using GarageBalance.Api.Application.Dictionaries;
using GarageBalance.Api.Application.Finance;
using GarageBalance.Api.Application.Settings;
using GarageBalance.Api.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GarageBalance.Api.Controllers;

[ApiController]
[Authorize(Policy = SystemPermissions.DictionariesRead)]
[Route("api/dictionaries")]
public sealed class DictionariesController(
    IDictionaryService dictionaryService,
    IGarageOnboardingService? garageOnboardingService = null) : ControllerBase
{
    [HttpGet("owners")]
    [ProducesResponseType<IReadOnlyList<OwnerDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<OwnerDto>>> GetOwners([FromQuery] string? search, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetOwnersAsync(search, cancellationToken, limit, includeArchived));
    }

    [HttpGet("owners/page")]
    [ProducesResponseType<PagedResult<OwnerDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<OwnerDto>>> GetOwnersPage([FromQuery] string? search, [FromQuery] int? offset, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetOwnersPageAsync(search, offset, limit, cancellationToken, includeArchived));
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("owners")]
    [ProducesResponseType<OwnerDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<OwnerDto>> CreateOwner(UpsertOwnerRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.CreateOwnerAsync(request, GetActorUserId(), cancellationToken);
        if (!result.Succeeded)
        {
            return ToError(result);
        }

        return CreatedAtAction(nameof(GetOwners), new { search = result.Value!.LastName }, result.Value);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPut("owners/{id:guid}")]
    [ProducesResponseType<OwnerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OwnerDto>> UpdateOwner(Guid id, UpsertOwnerRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.UpdateOwnerAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpDelete("owners/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ArchiveOwner(Guid id, [FromBody] ArchiveDictionaryEntryRequest? request, CancellationToken cancellationToken)
    {
        if (ValidateArchiveRequest(request) is { } validationError)
        {
            return validationError;
        }

        var result = await dictionaryService.ArchiveOwnerAsync(id, request!.Reason, GetActorUserId(), cancellationToken);
        return result.Succeeded ? NoContent() : ToError(result).Result!;
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("owners/{id:guid}/restore")]
    [ProducesResponseType<OwnerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OwnerDto>> RestoreOwner(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.RestoreOwnerAsync(id, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("garages")]
    [ProducesResponseType<IReadOnlyList<GarageDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<GarageDto>>> GetGarages([FromQuery] string? search, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetGaragesAsync(search, cancellationToken, limit, includeArchived));
    }

    [HttpGet("garages/page")]
    [ProducesResponseType<PagedResult<GarageDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<GarageDto>>> GetGaragesPage([FromQuery] string? search, [FromQuery] int? offset, [FromQuery] int? limit, [FromQuery] string? sortBy, [FromQuery] string? sortDirection, [FromQuery] bool includeArchived, [FromQuery] bool debtorsOnly, CancellationToken cancellationToken, [FromQuery] string? number = null, [FromQuery] int? peopleCountMin = null, [FromQuery] int? peopleCountMax = null, [FromQuery] int? floorCountMin = null, [FromQuery] int? floorCountMax = null)
    {
        if (peopleCountMin < 0 || peopleCountMax < 0 || floorCountMin < 0 || floorCountMax < 0 || peopleCountMin > peopleCountMax || floorCountMin > floorCountMax)
        {
            return BadRequest(new ProblemDetails { Title = "Некорректный диапазон фильтра.", Detail = "Минимальные и максимальные значения должны быть неотрицательными, а минимум не может превышать максимум." });
        }

        return Ok(await dictionaryService.GetGaragesPageAsync(search, offset, limit, sortBy, sortDirection, cancellationToken, includeArchived, debtorsOnly, number, peopleCountMin, peopleCountMax, floorCountMin, floorCountMax));
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("garages")]
    [ProducesResponseType<GarageDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GarageDto>> CreateGarage(UpsertGarageRequest request, CancellationToken cancellationToken)
    {
        if (ValidateMeterConnectionPermission(request) is { } permissionError) return permissionError;
        var result = await dictionaryService.CreateGarageAsync(request, GetActorUserId(), cancellationToken);
        if (!result.Succeeded)
        {
            return ToError(result);
        }

        return CreatedAtAction(nameof(GetGarages), new { search = result.Value!.Number }, result.Value);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPost("garages/with-annual-payments")]
    [ProducesResponseType<GarageDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GarageDto>> CreateGarageWithAnnualPayments(
        CreateGarageWithAnnualPaymentsRequest request,
        CancellationToken cancellationToken)
    {
        if (ValidateMeterConnectionPermission(request.Garage) is { } permissionError) return permissionError;
        if (garageOnboardingService is null)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                ApiProblemDetails.Create("garage_onboarding_unavailable", "Сервис добавления гаража временно недоступен.", StatusCodes.Status503ServiceUnavailable));
        }

        var result = await garageOnboardingService.CreateWithAnnualPaymentsAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetGarages), new { search = result.Value!.Number }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPut("garages/{id:guid}")]
    [RequireConcurrencyVersion("request.Version")]
    [ProducesResponseType<GarageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GarageDto>> UpdateGarage(Guid id, UpsertGarageRequest request, CancellationToken cancellationToken)
    {
        if (ValidateMeterConnectionPermission(request) is { } permissionError) return permissionError;
        var result = await dictionaryService.UpdateGarageAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [Authorize(Policy = SystemPermissions.PaymentsWrite)]
    [HttpPut("garages/{id:guid}/with-annual-payments")]
    [RequireConcurrencyVersion("request.Garage.Version")]
    [ProducesResponseType<GarageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GarageDto>> UpdateGarageWithAnnualPayments(
        Guid id,
        UpdateGarageWithAnnualPaymentsRequest request,
        CancellationToken cancellationToken)
    {
        if (ValidateMeterConnectionPermission(request.Garage) is { } permissionError) return permissionError;
        if (garageOnboardingService is null)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                ApiProblemDetails.Create("garage_onboarding_unavailable", "Сервис сохранения гаража временно недоступен.", StatusCodes.Status503ServiceUnavailable));
        }

        var result = await garageOnboardingService.UpdateWithAnnualPaymentsAsync(
            id,
            request,
            GetActorUserId(),
            cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpDelete("garages/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ArchiveGarage(Guid id, [FromBody] ArchiveDictionaryEntryRequest? request, CancellationToken cancellationToken)
    {
        if (ValidateArchiveRequest(request) is { } validationError)
        {
            return validationError;
        }

        var result = await dictionaryService.ArchiveGarageAsync(id, request!.Reason, GetActorUserId(), cancellationToken);
        return result.Succeeded ? NoContent() : ToError(result).Result!;
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("garages/{id:guid}/restore")]
    [ProducesResponseType<GarageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GarageDto>> RestoreGarage(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.RestoreGarageAsync(id, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("garages/meter-start-services")]
    [ProducesResponseType<IReadOnlyList<GarageMeterStartValueDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<GarageMeterStartValueDto>>> GetMeterStartServicesForNewGarage(CancellationToken cancellationToken) =>
        Ok(await dictionaryService.GetMeterStartServicesForNewGarageAsync(cancellationToken));

    [HttpGet("garages/{id:guid}/meter-start-values")]
    [ProducesResponseType<IReadOnlyList<GarageMeterStartValueDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<GarageMeterStartValueDto>>> GetGarageMeterStartValues(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.GetGarageMeterStartValuesAsync(id, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("garages/{id:guid}/opening-balance-adjustments")]
    [ProducesResponseType<IReadOnlyList<OpeningBalanceAdjustmentDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<OpeningBalanceAdjustmentDto>>> GetGarageOpeningBalanceAdjustments(Guid id, CancellationToken cancellationToken) =>
        Ok(await dictionaryService.GetGarageOpeningBalanceAdjustmentsAsync(id, cancellationToken));

    [Authorize(Policy = SystemPermissions.OpeningDataAdjust)]
    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("garages/{id:guid}/opening-balance-adjustments")]
    [ProducesResponseType<OpeningBalanceAdjustmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OpeningBalanceAdjustmentDto>> AdjustGarageOpeningBalance(Guid id, CreateOpeningBalanceAdjustmentRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.AdjustGarageOpeningBalanceAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetGarageOpeningBalanceAdjustments), new { id }, result.Value)
            : ToError(result);
    }

    [HttpGet("supplier-groups")]
    [ProducesResponseType<IReadOnlyList<SupplierGroupDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SupplierGroupDto>>> GetSupplierGroups([FromQuery] string? search, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetSupplierGroupsAsync(search, cancellationToken, limit, includeArchived));
    }

    [HttpGet("supplier-groups/page")]
    [ProducesResponseType<PagedResult<SupplierGroupDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<SupplierGroupDto>>> GetSupplierGroupsPage([FromQuery] string? search, [FromQuery] int? offset, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetSupplierGroupsPageAsync(search, offset, limit, cancellationToken, includeArchived));
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("supplier-groups")]
    [ProducesResponseType<SupplierGroupDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SupplierGroupDto>> CreateSupplierGroup(UpsertSupplierGroupRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.CreateSupplierGroupAsync(request, GetActorUserId(), cancellationToken);
        if (!result.Succeeded)
        {
            return ToError(result);
        }

        return CreatedAtAction(nameof(GetSupplierGroups), result.Value);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPut("supplier-groups/{id:guid}")]
    [ProducesResponseType<SupplierGroupDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SupplierGroupDto>> UpdateSupplierGroup(Guid id, UpsertSupplierGroupRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.UpdateSupplierGroupAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpDelete("supplier-groups/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ArchiveSupplierGroup(Guid id, [FromBody] ArchiveDictionaryEntryRequest? request, CancellationToken cancellationToken)
    {
        if (ValidateArchiveRequest(request) is { } validationError)
        {
            return validationError;
        }

        var result = await dictionaryService.ArchiveSupplierGroupAsync(id, request!.Reason, GetActorUserId(), cancellationToken);
        return result.Succeeded ? NoContent() : ToError(result).Result!;
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("supplier-groups/{id:guid}/restore")]
    [ProducesResponseType<SupplierGroupDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SupplierGroupDto>> RestoreSupplierGroup(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.RestoreSupplierGroupAsync(id, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("suppliers")]
    [ProducesResponseType<IReadOnlyList<SupplierDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SupplierDto>>> GetSuppliers([FromQuery] Guid? groupId, [FromQuery] string? search, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetSuppliersAsync(groupId, search, cancellationToken, limit, includeArchived));
    }

    [HttpGet("suppliers/{id:guid}/services")]
    [ProducesResponseType<IReadOnlyList<SupplierServiceAssignmentDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<SupplierServiceAssignmentDto>>> GetSupplierServices(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.GetSupplierServicesAsync(id, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("suppliers/page")]
    [ProducesResponseType<PagedResult<SupplierDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<SupplierDto>>> GetSuppliersPage([FromQuery] Guid? groupId, [FromQuery] string? search, [FromQuery] int? offset, [FromQuery] int? limit, [FromQuery] string? sortBy, [FromQuery] string? sortDirection, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetSuppliersPageAsync(groupId, search, offset, limit, sortBy, sortDirection, cancellationToken, includeArchived));
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("suppliers")]
    [ProducesResponseType<SupplierDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SupplierDto>> CreateSupplier(UpsertSupplierRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.CreateSupplierAsync(request, GetActorUserId(), cancellationToken);
        if (!result.Succeeded)
        {
            return ToError(result);
        }

        return CreatedAtAction(nameof(GetSuppliers), new { groupId = result.Value!.GroupId, search = result.Value.Name }, result.Value);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPut("suppliers/{id:guid}")]
    [RequireConcurrencyVersion("request.Version")]
    [ProducesResponseType<SupplierDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SupplierDto>> UpdateSupplier(Guid id, UpsertSupplierRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.UpdateSupplierAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpDelete("suppliers/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ArchiveSupplier(Guid id, [FromBody] ArchiveDictionaryEntryRequest? request, CancellationToken cancellationToken)
    {
        if (ValidateArchiveRequest(request) is { } validationError)
        {
            return validationError;
        }

        var result = await dictionaryService.ArchiveSupplierAsync(id, request!.Reason, GetActorUserId(), cancellationToken);
        return result.Succeeded ? NoContent() : ToError(result).Result!;
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("suppliers/{id:guid}/restore")]
    [ProducesResponseType<SupplierDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SupplierDto>> RestoreSupplier(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.RestoreSupplierAsync(id, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("suppliers/{id:guid}/opening-balance-adjustments")]
    [ProducesResponseType<IReadOnlyList<OpeningBalanceAdjustmentDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<OpeningBalanceAdjustmentDto>>> GetSupplierOpeningBalanceAdjustments(Guid id, CancellationToken cancellationToken) =>
        Ok(await dictionaryService.GetSupplierOpeningBalanceAdjustmentsAsync(id, cancellationToken));

    [Authorize(Policy = SystemPermissions.OpeningDataAdjust)]
    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("suppliers/{id:guid}/opening-balance-adjustments")]
    [ProducesResponseType<OpeningBalanceAdjustmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OpeningBalanceAdjustmentDto>> AdjustSupplierOpeningBalance(Guid id, CreateOpeningBalanceAdjustmentRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.AdjustSupplierOpeningBalanceAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetSupplierOpeningBalanceAdjustments), new { id }, result.Value)
            : ToError(result);
    }

    [HttpGet("supplier-contacts")]
    [ProducesResponseType<IReadOnlyList<SupplierContactDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SupplierContactDto>>> GetSupplierContacts([FromQuery] Guid? supplierId, [FromQuery] string? search, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetSupplierContactsAsync(supplierId, search, cancellationToken, limit, includeArchived));
    }

    [HttpGet("supplier-contacts/page")]
    [ProducesResponseType<PagedResult<SupplierContactDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<SupplierContactDto>>> GetSupplierContactsPage([FromQuery] Guid? supplierId, [FromQuery] string? search, [FromQuery] int? offset, [FromQuery] int? limit, [FromQuery] string? sortBy, [FromQuery] string? sortDirection, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetSupplierContactsPageAsync(supplierId, search, offset, limit, sortBy, sortDirection, cancellationToken, includeArchived));
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("supplier-contacts")]
    [ProducesResponseType<SupplierContactDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SupplierContactDto>> CreateSupplierContact(UpsertSupplierContactRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.CreateSupplierContactAsync(request, GetActorUserId(), cancellationToken);
        if (!result.Succeeded)
        {
            return ToError(result);
        }

        return CreatedAtAction(nameof(GetSupplierContacts), new { supplierId = result.Value!.SupplierId }, result.Value);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPut("supplier-contacts/{id:guid}")]
    [ProducesResponseType<SupplierContactDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SupplierContactDto>> UpdateSupplierContact(Guid id, UpsertSupplierContactRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.UpdateSupplierContactAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpDelete("supplier-contacts/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ArchiveSupplierContact(Guid id, [FromBody] ArchiveDictionaryEntryRequest? request, CancellationToken cancellationToken)
    {
        if (ValidateArchiveRequest(request) is { } validationError)
        {
            return validationError;
        }

        var result = await dictionaryService.ArchiveSupplierContactAsync(id, request!.Reason, GetActorUserId(), cancellationToken);
        return result.Succeeded ? NoContent() : ToError(result).Result!;
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("supplier-contacts/{id:guid}/restore")]
    [ProducesResponseType<SupplierContactDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SupplierContactDto>> RestoreSupplierContact(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.RestoreSupplierContactAsync(id, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("staff-departments")]
    [ProducesResponseType<IReadOnlyList<StaffDepartmentDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StaffDepartmentDto>>> GetStaffDepartments([FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetStaffDepartmentsAsync(cancellationToken, limit, includeArchived));
    }

    [HttpGet("staff-departments/salary-fund")]
    [ProducesResponseType<IReadOnlyList<StaffDepartmentSalaryFundDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StaffDepartmentSalaryFundDto>>> GetStaffDepartmentSalaryFund(CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetStaffDepartmentSalaryFundAsync(cancellationToken));
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("staff-departments")]
    [ProducesResponseType<StaffDepartmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StaffDepartmentDto>> CreateStaffDepartment(UpsertStaffDepartmentRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.CreateStaffDepartmentAsync(request, GetActorUserId(), cancellationToken);
        if (!result.Succeeded)
        {
            return ToError(result);
        }

        return CreatedAtAction(nameof(GetStaffDepartments), result.Value);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPut("staff-departments/{id:guid}")]
    [ProducesResponseType<StaffDepartmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StaffDepartmentDto>> UpdateStaffDepartment(Guid id, UpsertStaffDepartmentRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.UpdateStaffDepartmentAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpDelete("staff-departments/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ArchiveStaffDepartment(Guid id, [FromBody] ArchiveDictionaryEntryRequest? request, CancellationToken cancellationToken)
    {
        if (ValidateArchiveRequest(request) is { } validationError)
        {
            return validationError;
        }

        var result = await dictionaryService.ArchiveStaffDepartmentAsync(id, request!.Reason, GetActorUserId(), cancellationToken);
        return result.Succeeded ? NoContent() : ToError(result).Result!;
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("staff-departments/{id:guid}/restore")]
    [ProducesResponseType<StaffDepartmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StaffDepartmentDto>> RestoreStaffDepartment(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.RestoreStaffDepartmentAsync(id, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("staff-members")]
    [ProducesResponseType<IReadOnlyList<StaffMemberDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StaffMemberDto>>> GetStaffMembers([FromQuery] Guid? departmentId, [FromQuery] string? search, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetStaffMembersAsync(departmentId, search, cancellationToken, limit, includeArchived));
    }

    [HttpGet("staff-members/page")]
    [ProducesResponseType<PagedResult<StaffMemberDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<StaffMemberDto>>> GetStaffMembersPage([FromQuery] Guid? departmentId, [FromQuery] string? search, [FromQuery] int? offset, [FromQuery] int? limit, [FromQuery] string? sortBy, [FromQuery] string? sortDirection, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetStaffMembersPageAsync(departmentId, search, offset, limit, sortBy, sortDirection, cancellationToken, includeArchived));
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("staff-members")]
    [ProducesResponseType<StaffMemberDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StaffMemberDto>> CreateStaffMember(UpsertStaffMemberRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.CreateStaffMemberAsync(request, GetActorUserId(), cancellationToken);
        if (!result.Succeeded)
        {
            return ToError(result);
        }

        return CreatedAtAction(nameof(GetStaffMembers), new { departmentId = result.Value!.DepartmentId }, result.Value);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPut("staff-members/{id:guid}")]
    [ProducesResponseType<StaffMemberDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StaffMemberDto>> UpdateStaffMember(Guid id, UpsertStaffMemberRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.UpdateStaffMemberAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpDelete("staff-members/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ArchiveStaffMember(Guid id, [FromBody] ArchiveDictionaryEntryRequest? request, CancellationToken cancellationToken)
    {
        if (ValidateArchiveRequest(request) is { } validationError)
        {
            return validationError;
        }

        var result = await dictionaryService.ArchiveStaffMemberAsync(id, request!.Reason, GetActorUserId(), cancellationToken);
        return result.Succeeded ? NoContent() : ToError(result).Result!;
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("staff-members/{id:guid}/restore")]
    [ProducesResponseType<StaffMemberDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StaffMemberDto>> RestoreStaffMember(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.RestoreStaffMemberAsync(id, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("income-types")]
    [ProducesResponseType<IReadOnlyList<AccountingTypeDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AccountingTypeDto>>> GetIncomeTypes([FromQuery] string? search, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetIncomeTypesAsync(search, cancellationToken, limit, includeArchived));
    }

    [HttpGet("income-types/page")]
    [ProducesResponseType<PagedResult<AccountingTypeDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AccountingTypeDto>>> GetIncomeTypesPage([FromQuery] string? search, [FromQuery] int? offset, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetIncomeTypesPageAsync(search, offset, limit, cancellationToken, includeArchived));
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("income-types")]
    [ProducesResponseType<AccountingTypeDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountingTypeDto>> CreateIncomeType(UpsertAccountingTypeRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.CreateIncomeTypeAsync(request, GetActorUserId(), cancellationToken);
        if (!result.Succeeded)
        {
            return ToError(result);
        }

        return CreatedAtAction(nameof(GetIncomeTypes), result.Value);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPut("income-types/{id:guid}")]
    [ProducesResponseType<AccountingTypeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountingTypeDto>> UpdateIncomeType(Guid id, UpsertAccountingTypeRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.UpdateIncomeTypeAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpDelete("income-types/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ArchiveIncomeType(Guid id, [FromBody] ArchiveDictionaryEntryRequest? request, CancellationToken cancellationToken)
    {
        if (ValidateArchiveRequest(request) is { } validationError)
        {
            return validationError;
        }

        var result = await dictionaryService.ArchiveIncomeTypeAsync(id, request!.Reason, GetActorUserId(), cancellationToken);
        return result.Succeeded ? NoContent() : ToError(result).Result!;
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("income-types/{id:guid}/restore")]
    [ProducesResponseType<AccountingTypeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountingTypeDto>> RestoreIncomeType(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.RestoreIncomeTypeAsync(id, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("expense-types")]
    [ProducesResponseType<IReadOnlyList<AccountingTypeDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AccountingTypeDto>>> GetExpenseTypes([FromQuery] string? search, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetExpenseTypesAsync(search, cancellationToken, limit, includeArchived));
    }

    [HttpGet("expense-types/page")]
    [ProducesResponseType<PagedResult<AccountingTypeDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<AccountingTypeDto>>> GetExpenseTypesPage([FromQuery] string? search, [FromQuery] int? offset, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetExpenseTypesPageAsync(search, offset, limit, cancellationToken, includeArchived));
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("expense-types")]
    [ProducesResponseType<AccountingTypeDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountingTypeDto>> CreateExpenseType(UpsertAccountingTypeRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.CreateExpenseTypeAsync(request, GetActorUserId(), cancellationToken);
        if (!result.Succeeded)
        {
            return ToError(result);
        }

        return CreatedAtAction(nameof(GetExpenseTypes), result.Value);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPut("expense-types/{id:guid}")]
    [ProducesResponseType<AccountingTypeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountingTypeDto>> UpdateExpenseType(Guid id, UpsertAccountingTypeRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.UpdateExpenseTypeAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpDelete("expense-types/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ArchiveExpenseType(Guid id, [FromBody] ArchiveDictionaryEntryRequest? request, CancellationToken cancellationToken)
    {
        if (ValidateArchiveRequest(request) is { } validationError)
        {
            return validationError;
        }

        var result = await dictionaryService.ArchiveExpenseTypeAsync(id, request!.Reason, GetActorUserId(), cancellationToken);
        return result.Succeeded ? NoContent() : ToError(result).Result!;
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("expense-types/{id:guid}/restore")]
    [ProducesResponseType<AccountingTypeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountingTypeDto>> RestoreExpenseType(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.RestoreExpenseTypeAsync(id, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("measurement-units")]
    [ProducesResponseType<IReadOnlyList<MeasurementUnitDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MeasurementUnitDto>>> GetMeasurementUnits([FromQuery] string? search, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetMeasurementUnitsAsync(search, cancellationToken, limit, includeArchived));
    }

    [HttpGet("measurement-units/page")]
    [ProducesResponseType<PagedResult<MeasurementUnitDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<MeasurementUnitDto>>> GetMeasurementUnitsPage([FromQuery] string? search, [FromQuery] int? offset, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetMeasurementUnitsPageAsync(search, offset, limit, cancellationToken, includeArchived));
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("measurement-units")]
    [ProducesResponseType<MeasurementUnitDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MeasurementUnitDto>> CreateMeasurementUnit(UpsertMeasurementUnitRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.CreateMeasurementUnitAsync(request, GetActorUserId(), cancellationToken);
        return result.Succeeded
            ? CreatedAtAction(nameof(GetMeasurementUnits), new { search = result.Value!.Name }, result.Value)
            : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPut("measurement-units/{id:guid}")]
    [ProducesResponseType<MeasurementUnitDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MeasurementUnitDto>> UpdateMeasurementUnit(Guid id, UpsertMeasurementUnitRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.UpdateMeasurementUnitAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpDelete("measurement-units/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ArchiveMeasurementUnit(Guid id, [FromBody] ArchiveDictionaryEntryRequest? request, CancellationToken cancellationToken)
    {
        if (ValidateArchiveRequest(request) is { } validationError)
        {
            return validationError;
        }

        var result = await dictionaryService.ArchiveMeasurementUnitAsync(id, request!.Reason, GetActorUserId(), cancellationToken);
        return result.Succeeded ? NoContent() : ToError(result).Result!;
    }

    [Authorize(Policy = SystemPermissions.DictionariesWrite)]
    [HttpPost("measurement-units/{id:guid}/restore")]
    [ProducesResponseType<MeasurementUnitDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<MeasurementUnitDto>> RestoreMeasurementUnit(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.RestoreMeasurementUnitAsync(id, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("tariffs")]
    [ProducesResponseType<IReadOnlyList<TariffDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TariffDto>>> GetTariffs([FromQuery] string? search, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetTariffsAsync(search, cancellationToken, limit, includeArchived));
    }

    [HttpGet("tariffs/page")]
    [ProducesResponseType<PagedResult<TariffDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<TariffDto>>> GetTariffsPage([FromQuery] string? search, [FromQuery] int? offset, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetTariffsPageAsync(search, offset, limit, cancellationToken, includeArchived));
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPost("tariffs")]
    [ProducesResponseType<TariffDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TariffDto>> CreateTariff(UpsertTariffRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.CreateTariffAsync(request, GetActorUserId(), cancellationToken);
        if (!result.Succeeded)
        {
            return ToError(result);
        }

        return CreatedAtAction(nameof(GetTariffs), new { search = result.Value!.Name }, result.Value);
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPut("tariffs/{id:guid}")]
    [RequireConcurrencyVersion("request.Version")]
    [ProducesResponseType<TariffDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TariffDto>> UpdateTariff(Guid id, UpsertTariffRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.UpdateTariffAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpDelete("tariffs/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ArchiveTariff(Guid id, [FromBody] ArchiveDictionaryEntryRequest? request, CancellationToken cancellationToken)
    {
        if (ValidateArchiveRequest(request) is { } validationError)
        {
            return validationError;
        }

        var result = await dictionaryService.ArchiveTariffAsync(id, request!.Reason, GetActorUserId(), cancellationToken);
        return result.Succeeded ? NoContent() : ToError(result).Result!;
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPost("tariffs/{id:guid}/restore")]
    [ProducesResponseType<TariffDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TariffDto>> RestoreTariff(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.RestoreTariffAsync(id, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("charge-services")]
    [ProducesResponseType<IReadOnlyList<ChargeServiceSettingDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ChargeServiceSettingDto>>> GetChargeServiceSettings([FromQuery] string? search, [FromQuery] int? limit, [FromQuery] bool includeArchived, [FromQuery] bool? isRegular, [FromQuery] bool? isMetered, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetChargeServiceSettingsAsync(search, cancellationToken, limit, includeArchived, isRegular, isMetered));
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPost("charge-services/with-tariff")]
    [ProducesResponseType<CreatedChargeServiceWithTariffDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreatedChargeServiceWithTariffDto>> CreateChargeServiceWithTariff(CreateChargeServiceWithTariffRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.CreateChargeServiceWithTariffAsync(request, GetActorUserId(), cancellationToken);
        if (!result.Succeeded)
        {
            return ToError(result);
        }

        return CreatedAtAction(nameof(GetChargeServiceSettings), new { search = result.Value!.Service.Name }, result.Value);
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPost("charge-services")]
    [ProducesResponseType<ChargeServiceSettingDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ChargeServiceSettingDto>> CreateChargeServiceSetting(UpsertChargeServiceSettingRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.CreateChargeServiceSettingAsync(request, GetActorUserId(), cancellationToken);
        if (!result.Succeeded)
        {
            return ToError(result);
        }

        return CreatedAtAction(nameof(GetChargeServiceSettings), new { search = result.Value!.Name }, result.Value);
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPut("charge-services/{id:guid}")]
    [RequireConcurrencyVersion("request.Version")]
    [ProducesResponseType<ChargeServiceSettingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ChargeServiceSettingDto>> UpdateChargeServiceSetting(Guid id, UpsertChargeServiceSettingRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.UpdateChargeServiceSettingAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPut("charge-services/{id:guid}/with-tariff")]
    [RequireConcurrencyVersion("request.Service.Version", "request.TariffVersion")]
    [ProducesResponseType<UpdatedChargeServiceWithTariffDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UpdatedChargeServiceWithTariffDto>> UpdateChargeServiceWithTariff(Guid id, UpdateChargeServiceWithTariffRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.UpdateChargeServiceWithTariffAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("charge-services/{id:guid}/tariff-schedule")]
    [ProducesResponseType<IReadOnlyList<ChargeServiceTariffPeriodDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ChargeServiceTariffPeriodDto>>> GetChargeServiceTariffSchedule(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.GetChargeServiceTariffScheduleAsync(id, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPut("charge-services/{id:guid}/tariff-schedule")]
    [RequireConcurrencyVersion("request.ServiceVersion")]
    [ProducesResponseType<UpdatedChargeServiceTariffScheduleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UpdatedChargeServiceTariffScheduleDto>> UpdateChargeServiceTariffSchedule(
        Guid id,
        UpsertChargeServiceTariffScheduleRequest request,
        CancellationToken cancellationToken)
    {
        var result = await dictionaryService.UpdateChargeServiceTariffScheduleAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpDelete("charge-services/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ArchiveChargeServiceSetting(Guid id, [FromBody] ArchiveDictionaryEntryRequest? request, CancellationToken cancellationToken)
    {
        if (ValidateArchiveRequest(request) is { } validationError)
        {
            return validationError;
        }

        var result = await dictionaryService.ArchiveChargeServiceSettingAsync(id, request!.Reason, GetActorUserId(), cancellationToken);
        return result.Succeeded ? NoContent() : ToError(result).Result!;
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPost("charge-services/{id:guid}/restore")]
    [ProducesResponseType<ChargeServiceSettingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ChargeServiceSettingDto>> RestoreChargeServiceSetting(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.RestoreChargeServiceSettingAsync(id, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("irregular-payments")]
    [ProducesResponseType<IReadOnlyList<IrregularPaymentDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<IrregularPaymentDto>>> GetIrregularPayments([FromQuery] string? search, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetIrregularPaymentsAsync(search, cancellationToken, limit, includeArchived));
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPost("irregular-payments")]
    [ProducesResponseType<IrregularPaymentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IrregularPaymentDto>> CreateIrregularPayment(UpsertIrregularPaymentRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.CreateIrregularPaymentAsync(request, GetActorUserId(), cancellationToken);
        if (!result.Succeeded)
        {
            return ToError(result);
        }

        return CreatedAtAction(nameof(GetIrregularPayments), new { search = result.Value!.Name }, result.Value);
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPut("irregular-payments/{id:guid}")]
    [ProducesResponseType<IrregularPaymentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IrregularPaymentDto>> UpdateIrregularPayment(Guid id, UpsertIrregularPaymentRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.UpdateIrregularPaymentAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPost("irregular-payments/{id:guid}/status")]
    [ProducesResponseType<IrregularPaymentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IrregularPaymentDto>> SetIrregularPaymentStatus(Guid id, UpdateIrregularPaymentStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.SetIrregularPaymentStatusAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpDelete("irregular-payments/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ArchiveIrregularPayment(Guid id, [FromBody] ArchiveDictionaryEntryRequest? request, CancellationToken cancellationToken)
    {
        if (ValidateArchiveRequest(request) is { } validationError)
        {
            return validationError;
        }

        var result = await dictionaryService.ArchiveIrregularPaymentAsync(id, request!.Reason, GetActorUserId(), cancellationToken);
        return result.Succeeded ? NoContent() : ToError(result).Result!;
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPost("irregular-payments/{id:guid}/restore")]
    [ProducesResponseType<IrregularPaymentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<IrregularPaymentDto>> RestoreIrregularPayment(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.RestoreIrregularPaymentAsync(id, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [HttpGet("fee-campaigns")]
    [ProducesResponseType<IReadOnlyList<FeeCampaignDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FeeCampaignDto>>> GetFeeCampaigns([FromQuery] string? search, [FromQuery] int? limit, [FromQuery] bool includeArchived, CancellationToken cancellationToken)
    {
        return Ok(await dictionaryService.GetFeeCampaignsAsync(search, cancellationToken, limit, includeArchived));
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPost("fee-campaigns")]
    [ProducesResponseType<FeeCampaignDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FeeCampaignDto>> CreateFeeCampaign(UpsertFeeCampaignRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.CreateFeeCampaignAsync(request, GetActorUserId(), cancellationToken);
        if (!result.Succeeded)
        {
            return ToError(result);
        }

        return CreatedAtAction(nameof(GetFeeCampaigns), new { search = result.Value!.Name }, result.Value);
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPut("fee-campaigns/{id:guid}")]
    [ProducesResponseType<FeeCampaignDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FeeCampaignDto>> UpdateFeeCampaign(Guid id, UpsertFeeCampaignRequest request, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.UpdateFeeCampaignAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPost("fee-campaigns/{id:guid}/close")]
    [ProducesResponseType<FeeCampaignDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FeeCampaignDto>> CloseFeeCampaign(
        Guid id,
        CloseFeeCampaignRequest request,
        CancellationToken cancellationToken)
    {
        var result = await dictionaryService.CloseFeeCampaignAsync(id, request, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpDelete("fee-campaigns/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ArchiveFeeCampaign(Guid id, [FromBody] ArchiveDictionaryEntryRequest? request, CancellationToken cancellationToken)
    {
        if (ValidateArchiveRequest(request) is { } validationError)
        {
            return validationError;
        }

        var result = await dictionaryService.ArchiveFeeCampaignAsync(id, request!.Reason, GetActorUserId(), cancellationToken);
        return result.Succeeded ? NoContent() : ToError(result).Result!;
    }

    [Authorize(Policy = SystemPermissions.TariffsManage)]
    [HttpPost("fee-campaigns/{id:guid}/restore")]
    [ProducesResponseType<FeeCampaignDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FeeCampaignDto>> RestoreFeeCampaign(Guid id, CancellationToken cancellationToken)
    {
        var result = await dictionaryService.RestoreFeeCampaignAsync(id, GetActorUserId(), cancellationToken);
        return result.Succeeded ? Ok(result.Value) : ToError(result);
    }

    private ActionResult<GarageDto>? ValidateMeterConnectionPermission(UpsertGarageRequest request)
    {
        if (request.AccountingStartMonth.HasValue &&
            (!User.HasClaim("permission", SystemPermissions.OpeningDataAdjust) || !User.HasClaim("permission", SystemPermissions.PaymentsWrite)))
            return StatusCode(StatusCodes.Status403Forbidden, ApiProblemDetails.Create(
                "garage_accounting_start_permission_denied", "Для выбора и исправления начала учёта нужны права на корректировку начальных данных и запись платежей.", StatusCodes.Status403Forbidden));
        if (request.MeterStartValues?.Any(value => value?.ConnectedOn.HasValue == true) != true ||
            User.HasClaim("permission", SystemPermissions.OpeningDataAdjust) && User.HasClaim("permission", SystemPermissions.PaymentsWrite))
        {
            return null;
        }
        return StatusCode(StatusCodes.Status403Forbidden, ApiProblemDetails.Create(
            "meter_connection_permission_denied", "Для подключения услуги и изменения её начальных данных нужны права на корректировку начальных данных и запись платежей.",
            StatusCodes.Status403Forbidden));
    }

    private Guid? GetActorUserId()
    {
        return Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ? userId : null;
    }

    private ActionResult? ValidateArchiveRequest(ArchiveDictionaryEntryRequest? request)
    {
        if (request is null)
        {
            return BadRequest(ApiProblemDetails.Create("dictionary_archive_request_required", "Передайте параметры удаления записи.", StatusCodes.Status400BadRequest));
        }

        if (ActionCommentRequirementContext.IsRequired && string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest(ApiProblemDetails.Create("dictionary_archive_reason_required", "Укажите причину удаления записи.", StatusCodes.Status400BadRequest));
        }

        return null;
    }

    private ActionResult<T> ToError<T>(DictionaryResult<T> result)
    {
        return result.ErrorCode switch
        {
            "owner_not_found" or "garage_not_found" or "supplier_group_not_found" or "supplier_not_found" or "supplier_service_not_found" or "supplier_expense_fund_not_found" or "supplier_contact_not_found" or "staff_department_not_found" or "staff_member_not_found" or "income_type_not_found" or "expense_type_not_found" or "tariff_not_found" or "charge_service_not_found" or "irregular_payment_not_found" or "fee_campaign_not_found" => NotFound(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status404NotFound)),
            "garage_number_duplicate" or "garage_onboarding_concurrency" or "owner_has_active_garages" or "supplier_group_duplicate" or "supplier_group_has_active_suppliers" or "supplier_duplicate" or "supplier_has_active_contacts" or "supplier_group_system" or "staff_department_duplicate" or "staff_department_used" or "income_type_duplicate" or "income_type_code_duplicate" or "income_type_code_reserved" or "income_type_has_active_services" or "income_type_system" or "expense_type_duplicate" or "expense_type_code_duplicate" or "expense_type_code_reserved" or "expense_type_has_active_services" or "expense_type_system" or "measurement_unit_duplicate" or "measurement_unit_in_use" or "tariff_duplicate" or "tariff_has_active_services" or "tariff_effective_from_after_accrual" or "charge_service_duplicate" or "charge_service_has_active_suppliers" or "irregular_payment_duplicate" or "irregular_payment_used" or "fee_campaign_duplicate" or "fee_campaign_participants_locked" or "fee_campaign_closed" or "fee_campaign_already_closed" => Conflict(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status409Conflict)),
            _ => BadRequest(ApiProblemDetails.Create(result.ErrorCode, result.ErrorMessage, StatusCodes.Status400BadRequest))
        };
    }
}
