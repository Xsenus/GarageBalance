using GarageBalance.Api.Domain.Common;
using GarageBalance.Api.Domain.Finance;

namespace GarageBalance.Api.Domain.Dictionaries;

public sealed class Supplier : IOptimisticConcurrencyEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public string? Inn { get; set; }
    public string? LegalAddress { get; set; }
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public decimal StartingBalance { get; set; }
    public decimal? StartingDebt { get; set; }
    public string? Comment { get; set; }
    public bool IsArchived { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public Guid Version { get; set; } = Guid.NewGuid();

    public Guid GroupId { get; set; }
    public SupplierGroup Group { get; set; } = null!;
    public ICollection<SupplierServiceAssignment> AdditionalServices { get; set; } = [];
    public Guid? SupplierServiceId { get; set; }
    public SupplierService? SupplierService { get; set; }
    public Guid? ChargeServiceSettingId { get; set; }
    public ChargeServiceSetting? ChargeServiceSetting { get; set; }
    public Guid? ExpenseTypeId { get; set; }
    public ExpenseType? ExpenseType { get; set; }
    public Guid? ExpenseFundId { get; set; }
    public Fund? ExpenseFund { get; set; }
}
