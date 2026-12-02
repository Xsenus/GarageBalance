using GarageBalance.Api.Domain.Finance;

namespace GarageBalance.Api.Domain.Dictionaries;

public sealed class SupplierServiceAssignment
{
    public Guid SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;
    public Guid SupplierServiceId { get; set; }
    public SupplierService SupplierService { get; set; } = null!;
    public Guid ExpenseTypeId { get; set; }
    public ExpenseType ExpenseType { get; set; } = null!;
    public bool IsArchived { get; set; }
    public Guid ExpenseFundId { get; set; }
    public Fund ExpenseFund { get; set; } = null!;
}
